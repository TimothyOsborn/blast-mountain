using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// M0 game shell. The game renders at a native 640 x 360 into a SubViewport that is shown at the largest whole
/// multiple of 640 x 360 that fits the window, centred with black bars, nearest-neighbour. Debug UI draws on top
/// at window resolution. The simulation runs at a fixed 60 Hz from an accumulator; every live run is recorded as
/// a replay (inputs plus tuning changes).
/// Command line (after "--"):
///   --verify-replays DIR   headless: re-simulate every *.rpl in DIR, compare with its expectations, exit 0/1
///   --input-selftest       headless: check keyboard and gamepad bindings with synthetic events, exit 0/1
///   --play-replay FILES    start by playing replays (comma-separated plays them in order)
///   --loop-replay          restart the playlist when it ends
///   --quit-after-playlist  quit once the playlist has finished (for Movie Maker captures)
///   --level climb|gym      climb is the playable greybox (default). gym keeps the M0 movement gym.
///   --room N               start in a named room of the current level
///   --replay-dir DIR       where F6 saves replays (default user://replays)
///   --tuning FILE          load tuning overrides (Key=Value lines)
///   --default-tuning       ignore saved user tuning
///   --no-overlay           start with the debug overlay hidden
///   --fps-log              print the frame rate every 2 seconds
/// </summary>
public partial class Main : Node
{
    public const int ViewW = 640, ViewH = 360;

    private enum RunMode { Live, Playback }

    private static readonly (string Name, FxVec? Start)[] ClimbStarts =
    {
        ("BASE CAMP", null),
        ("JUNCTION", FxVec.FromPx(8 * 16, Climb.JunctionFloor * 16)),
        ("PRECISION", FxVec.FromPx(57 * 16, 56 * 16)),
        ("COMBAT", FxVec.FromPx(68 * 16, Climb.CombatFloor * 16)),
        ("BOSS GATE", FxVec.FromPx(68 * 16, Climb.BossFloor * 16)),
        ("CATCH", FxVec.FromPx(50 * 16, Climb.CampFloor * 16)),
    };

    private static readonly (string Name, FxVec? Start)[] GymStarts =
    {
        ("RUN AND JUMP", null),
        ("WALL SHAFT", FxVec.FromPx(1040, 672)),
        ("COMBAT", FxVec.FromPx(1600, 304)),
        ("BOSS GATE", FxVec.FromPx(2480, 304)),
        ("SLOPES", FxVec.FromPx(1840, 672)),
    };

    private Tuning _baseTuning = new();
    private World _world = null!;
    private ReplayRecorder? _recorder;
    private ReplayPlayer? _player;
    private Replay? _playingReplay;
    private string? _playingPath;
    private readonly List<string> _playlist = new();
    private int _playlistIndex;
    private RunMode _mode;
    private bool _playbackDone;
    private bool _loopReplay;
    private bool _quitAfterPlaylist;
    private int _roomStart;
    private string _levelId = Level.DefaultId;
    private (string Name, FxVec? Start)[] _roomStarts = ClimbStarts;

    private double _accumulator;
    private InputFrame _lastInput;
    private int _lastRoom = -1;
    private Vector2I _camera;
    private Vector2I _cameraFrom;
    private int _cameraBlend;
    private const int CameraBlendTicks = 18;

    private SubViewport _viewport = null!;
    private TextureRect _screen = null!;
    private int _scale = 1;
    private BackdropView _backdrop = null!;
    private WorldView _view = null!;
    private HudView _hud = null!;
    private DebugOverlay _overlay = null!;
    private TuningPanel _tuningPanel = null!;
    private string _replayDir = "user://replays";
    private string? _lastSavedReplay;

    private bool _saveLive;
    private string _slot = "";
    private readonly SoundBank _sounds = new();
    private const string UserTuningPath = "user://tuning.cfg";

    public override void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var args = OS.GetCmdlineUserArgs();

        string? verifyDir = ArgValue(args, "--verify-replays");
        if (verifyDir != null)
        {
            int code = HeadlessVerifier.VerifyDirectory(ResolvePath(verifyDir));
            SetProcess(false);
            GetTree().Quit(code);
            return;
        }

        if (args.Contains("--input-selftest"))
        {
            int code = InputSelfTest.Run();
            SetProcess(false);
            GetTree().Quit(code);
            return;
        }

        GameInput.EnsureActions();
        PixelArt.Build();
        _replayDir = ArgValue(args, "--replay-dir") ?? _replayDir;
        _loopReplay = args.Contains("--loop-replay");
        _quitAfterPlaylist = args.Contains("--quit-after-playlist");
        string? levelArg = ArgValue(args, "--level");
        if (levelArg == Gym.LevelId) { _levelId = Gym.LevelId; _roomStarts = GymStarts; }
        if (int.TryParse(ArgValue(args, "--room"), out int room)) _roomStart = Math.Clamp(room, 0, _roomStarts.Length - 1);

        _slot = ResolvePath("user://climb-v1.rpl");
        _saveLive = _levelId == Climb.LevelId && !args.Contains("--room") &&
            !args.Contains("--play-replay") && !args.Contains("--tuning") && !args.Contains("--default-tuning");
        if (!args.Contains("--default-tuning") && Godot.FileAccess.FileExists(UserTuningPath))
            LoadTuningFile(ProjectSettings.GlobalizePath(UserTuningPath), _baseTuning);
        string? tuningFile = ArgValue(args, "--tuning");
        if (tuningFile != null) LoadTuningFile(ResolvePath(tuningFile), _baseTuning);

        BuildScene();
        _sounds.Build(this);
        _fpsLog = args.Contains("--fps-log");
        StartLive(resume: _saveLive);

        string? play = ArgValue(args, "--play-replay");
        if (play != null)
        {
            _playlist.AddRange(play.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ResolvePath));
            _playlistIndex = 0;
            if (_playlist.Count > 0) StartPlayback(_playlist[0]);
        }
    }

    private void BuildScene()
    {
        _viewport = new SubViewport
        {
            Size = new Vector2I(ViewW, ViewH),
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,
            Snap2DTransformsToPixel = true,
            Snap2DVerticesToPixel = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            HandleInputLocally = false,
        };
        AddChild(_viewport);
        _backdrop = new BackdropView();
        _viewport.AddChild(_backdrop);
        _view = new WorldView();
        _viewport.AddChild(_view);
        _hud = new HudView();
        _viewport.AddChild(_hud);

        var screenLayer = new CanvasLayer { Layer = 0 };
        AddChild(screenLayer);
        screenLayer.AddChild(new ColorRect { Color = Colors.Black, AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore });
        _screen = new TextureRect
        {
            Texture = _viewport.GetTexture(),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        screenLayer.AddChild(_screen);
        GetViewport().SizeChanged += LayoutScreen;
        LayoutScreen();

        var ui = new CanvasLayer { Layer = 10 };
        AddChild(ui);
        _overlay = new DebugOverlay();
        ui.AddChild(_overlay);
        _tuningPanel = new TuningPanel { Visible = false };
        ui.AddChild(_tuningPanel);
        _tuningPanel.ValueChanged += (key, value) => ApplyTuning(key, value);
        _tuningPanel.ResetRequested += () =>
        {
            var defaults = new Tuning();
            foreach (var p in Tuning.Params) ApplyTuning(p.Key, p.Get(defaults));
            _tuningPanel.ShowStatus("Reset to built-in defaults.");
        };
        _tuningPanel.SaveRequested += SaveUserTuning;
    }

    /// <summary>Largest whole-number scale that fits; the rest is black bars.</summary>
    private void LayoutScreen()
    {
        var size = GetViewport().GetVisibleRect().Size;
        _scale = Math.Max(1, Math.Min((int)size.X / ViewW, (int)size.Y / ViewH));
        var shown = new Vector2(ViewW * _scale, ViewH * _scale);
        _screen.Size = shown;
        _screen.Position = ((size - shown) / 2).Floor();
    }

    // ------------------------------------------------------------------ run control

    public override void _ExitTree() => Autosave();

    private void Autosave()
    {
        if (!_saveLive || _mode != RunMode.Live || _recorder == null || _world.Tick == 0) return;
        try { _recorder.SaveClimb(_slot, _world); }
        catch (Exception ex)
        {
            _saveLive = false;
            GD.PushWarning(ex.Message);
            _hud.Toast("SAVE FAILED");
        }
    }

    private void StartLive(bool resume = false)
    {
        _hud.Paused = false;
        _mode = RunMode.Live;
        _player = null;
        _playingReplay = null;
        var level = Level.ById(_levelId);
        var start = _roomStarts[_roomStart].Start;
        if (start is { } s) level.Start = s;
        _world = new World(level, _baseTuning.Clone());
        _recorder = new ReplayRecorder(level.Id, _world.Tuning, start);
        _recorder.Replay.Comments.Add($"Recorded live in Redline Apex on {DateTime.Now:yyyy-MM-dd HH:mm}");
        string toast = _world.IsClimb ? "" : _roomStarts[_roomStart].Name;
        if (resume && File.Exists(_slot))
        {
            try
            {
                (_world, _recorder) = ReplayRecorder.ResumeClimb(_slot);
                if (_recorder.Replay.LegacyVentTiming && _baseTuning.HeldVentWindow != 0)
                {
                    _world.Tuning.HeldVentWindow = _baseTuning.HeldVentWindow;
                    _recorder.RecordTuningChange(_world.Tick, nameof(Tuning.HeldVentWindow), _world.Tuning.HeldVentWindow);
                }
                // Don't spend the player's remaining airtime or telegraph while
                // the window is still appearing. A safe idle camp needs no prompt.
                _hud.Paused = _world.Room != 0 || !_world.Player.Grounded;
                toast = "CLIMB RESUMED";
            }
            catch (Exception ex)
            {
                GD.PushWarning(ex.Message);
                _saveLive = false;
                toast = "SAVE INCOMPATIBLE - PRACTICE";
            }
        }
        AttachWorld();
        _hud.Tag = "";
        _hud.Practice = !_saveLive && _world.IsClimb;
        _hud.Toast(toast, toast.Length == 0 ? 0 : 120);
        _tuningPanel.Refresh(_world.Tuning);
        _tuningPanel.SetEditable(true);
    }

    private void StartPlayback(string path)
    {
        try
        {
            var replay = Replay.Load(path);
            _player = new ReplayPlayer(replay);
            _playingReplay = replay;
            _playingPath = path;
            _world = _player.World;
            _mode = RunMode.Playback;
            _playbackDone = false;
            _recorder = null;
            AttachWorld();
            _hud.Practice = false;
            string name = Path.GetFileNameWithoutExtension(path);
            _hud.Tag = "REPLAY " + name.ToUpperInvariant();
            _hud.Toast(name.ToUpperInvariant().Replace('-', ' '), 90);
            _tuningPanel.Refresh(_world.Tuning);
            _tuningPanel.SetEditable(false);
            GD.Print($"[replay] playing {path} ({replay.TickCount} ticks)");
        }
        catch (Exception e)
        {
            _overlay.ShowBanner("Could not load replay", new Color(1, 0.3f, 0.3f));
            GD.PrintErr($"[replay] failed to load {path}: {e.Message}");
        }
    }

    private void AttachWorld()
    {
        _accumulator = 0;
        _view.World = _world;
        _hud.World = _world;
        _view.ClearEffects();
        _lastRoom = _world.Room;
        _camera = CameraTarget();
        _cameraBlend = 0;
        PresentFrame();
    }

    // ------------------------------------------------------------------ frame loop

    private double _fpsLogClock;
    private bool _fpsLog;

    public override void _Notification(int what)
    {
        if (what != NotificationApplicationFocusOut || _hud == null || _mode != RunMode.Live || _hud.Paused) return;
        _hud.Paused = true;
        Autosave();
        _hud.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed(GameInput.Pause))
        {
            _hud.Paused = !_hud.Paused;
            if (_hud.Paused) Autosave();
            _hud.QueueRedraw();
        }
        if (_hud.Paused && !Input.IsActionJustPressed(GameInput.NextRoom) && !Input.IsActionJustPressed(GameInput.Restart))
            return;
        HandleDebugKeys();
        if (_fpsLog && (_fpsLogClock += delta) >= 2)
        {
            _fpsLogClock = 0;
            GD.Print($"[fps] {Engine.GetFramesPerSecond():0} tick {_world.Tick} process {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} ms");
        }

        // Snap near-60 Hz frame times to exactly one tick so vsync jitter never yields 0 or 2 steps in a frame.
        if (Math.Abs(delta - 1.0 / World.SimHz) < 0.002) delta = 1.0 / World.SimHz;
        // Catch up after slow frames (up to 15 ticks) so the game keeps real-time speed on slow machines.
        _accumulator += Math.Min(delta, 0.25);
        var input = _mode == RunMode.Live ? GameInput.Sample() : _lastInput;
        while (_accumulator >= 1.0 / World.SimHz - 1e-9)
        {
            _accumulator -= 1.0 / World.SimHz;
            if (_mode == RunMode.Live)
            {
                _recorder!.Record(input);
                _world.Step(input);
                _lastInput = input;
            }
            else if (!_player!.Finished)
            {
                _lastInput = _player.StepOne();
            }
            else
            {
                if (!_playbackDone) FinishPlayback();
                _accumulator = 0;
                break;
            }
            OnTick();
            if (_hud.Paused) { _accumulator = 0; break; }
        }

        UpdateCamera();
        PresentFrame();
    }

    private void PresentFrame()
    {
        _view.Camera = _camera;
        _view.Position = -_camera;
        _backdrop.Camera = _camera;
        _view.QueueRedraw();
        _backdrop.QueueRedraw();
        _hud.QueueRedraw();
        _hud.Input = _lastInput;
        _overlay.UpdateText(_world, _lastInput, StatusText(), _scale);
    }

    private void OnTick()
    {
        _sounds.OnTick(_world);
        if (_saveLive && _world.Tick % 120 == 0) Autosave();
        _view.OnTick();
        _hud.OnTick();
        var e = _world.Events;
        if ((e & SimEvents.RoomChanged) != 0 || _world.Room != _lastRoom)
        {
            if (_world.IsClimb && _lastRoom >= 0 && ((_world.Events & SimEvents.Respawned) != 0 ||
                _world.Level.Rooms[_lastRoom].X == _world.Level.Rooms[_world.Room].X))
                _cameraBlend = 0;
            else if (_lastRoom >= 0)
            {
                _cameraFrom = _camera;
                _cameraBlend = CameraBlendTicks;
            }
            _lastRoom = _world.Room;
        }
        else if (_cameraBlend > 0) _cameraBlend--;
        if ((e & SimEvents.BossAwake) != 0) _hud.Toast(_world.Boss!.Name.ToUpperInvariant(), 80);
        if ((e & SimEvents.PlayerDied) != 0) _hud.Toast("FELL IN BATTLE - RETURNING TO BELAY", 65);
        if ((e & SimEvents.PickupTaken) != 0 && _world.Player.DoubleJump && _world.Room is 3 or 7)
            _hud.Toast("DOUBLE JUMP - PRESS JUMP AGAIN");
        if ((e & SimEvents.BossDefeated) != 0) _hud.Toast(_world.IsClimb ? "RAMJAW DOWN - PLOW CHARGE UNLOCKED" : "BOSS DOWN", 140);
        if ((e & SimEvents.Belay) != 0 && _world.Tick > 2) _hud.Toast("BELAY SET", 60);
        if ((e & SimEvents.BelayLost) != 0) _hud.Toast("BELAY LOST", 50);
        if ((e & SimEvents.Respawned) != 0 && _world.IsClimb)
        {
            _hud.Toast(_world.Room == 7 ? "RETRY - MOVE LEFT TO ENGAGE" : "BACK AT " + _world.Level.Rooms[_world.Room].Name.ToUpperInvariant(), 105);
            if (_hud.Practice && _world.Room == 6) _hud.Paused = true;
        }
        if ((e & SimEvents.PlayerDied) != 0)
            GD.Print($"[event] t={_world.Tick / (double)World.SimHz:0.00}s died at x={_world.Player.X >> Fx.Shift} y={_world.Player.Y >> Fx.Shift}");
    }

    private Vector2I CameraTarget()
    {
        var p = _world.Player;
        int px = p.X >> Fx.Shift, py = (p.Y >> Fx.Shift) - 16;
        int room = _world.Room;
        var r = room >= 0 && room < _world.Level.Rooms.Count ? _world.Level.Rooms[room] : null;
        int x = px - ViewW / 2, y = py - ViewH / 2 - 20;
        if (r != null)
        {
            int rx = r.X * Fx.TilePx, ry = r.Y * Fx.TilePx, rw = r.W * Fx.TilePx, rh = r.H * Fx.TilePx;
            x = rw <= ViewW ? rx + (rw - ViewW) / 2 : Math.Clamp(x, rx, rx + rw - ViewW);
            y = rh <= ViewH ? ry + (rh - ViewH) / 2 : Math.Clamp(y, ry, ry + rh - ViewH);
            if (_world.IsClimb)
            {
                // Preview the next ledge before the feet cross a vertical seam.
                // Use the same blend on either side so a missed jump can't
                // restart a full-screen pan. Keep the combat floor in frame.
                int feet = p.Y >> Fx.Shift;
                const int above = 56, below = 112;
                int seam = feet - ry <= below ? ry : ry + rh;
                if (seam > 0 && seam < Climb.Height * Fx.TilePx &&
                    feet >= seam - above && feet <= seam + below)
                {
                    float t = (feet - seam + above) / (float)(above + below);
                    y = seam - ViewH + (int)Math.Round(ViewH * t * t * (3 - 2 * t));
                }
            }
        }
        return new Vector2I(x, y);
    }

    private void UpdateCamera()
    {
        var target = CameraTarget();
        if (_cameraBlend > 0)
        {
            float t = 1f - _cameraBlend / (float)CameraBlendTicks;
            t = t * t * (3 - 2 * t);
            target = new Vector2I(
                (int)Math.Round(Mathf.Lerp(_cameraFrom.X, target.X, t)),
                (int)Math.Round(Mathf.Lerp(_cameraFrom.Y, target.Y, t)));
        }
        if (_view.Shake > 0) target += new Vector2I(_view.Shake % 2 == 0 ? 2 : -2, _view.Shake % 4 < 2 ? 1 : -1);
        _camera = target;
    }

    private string StatusText()
    {
        if (_mode == RunMode.Live)
            return $"LIVE  REC {_world.Tick / (double)World.SimHz:0.0}s";
        string name = _playingPath != null ? Path.GetFileName(_playingPath) : "";
        return $"REPLAY {name}  {_world.Tick / (double)World.SimHz:0.0}/{_playingReplay!.TickCount / (double)World.SimHz:0.0}s";
    }

    private void FinishPlayback()
    {
        _playbackDone = true;
        var expected = _playingReplay!.Expectations;
        if (expected.Count > 0)
        {
            var actual = Replay.CaptureExpectations(_world);
            bool ok = expected.All(kv => actual.TryGetValue(kv.Key, out var v) && v == kv.Value);
            _overlay.ShowBanner(ok ? $"REPLAY VERIFIED  hash {actual["hash"]}" : "REPLAY MISMATCH (see log)",
                ok ? new Color(0.45f, 1f, 0.45f) : new Color(1f, 0.25f, 0.25f), 2.5);
            GD.Print($"[replay] finished: {(ok ? "final state matches expectations" : "MISMATCH")} hash={actual["hash"]}");
        }
        if (_playlistIndex + 1 < _playlist.Count || (_loopReplay && _playlist.Count > 0))
            GetTree().CreateTimer(1.0).Timeout += NextInPlaylist;
        else if (_quitAfterPlaylist)
            GetTree().CreateTimer(1.5).Timeout += () => GetTree().Quit();
        else if (_loopReplay && _playingPath != null)
            GetTree().CreateTimer(1.0).Timeout += () => { if (_playingPath != null && _mode == RunMode.Playback) StartPlayback(_playingPath); };
    }

    private void NextInPlaylist()
    {
        if (_mode != RunMode.Playback || _playlist.Count == 0) return;
        _playlistIndex = (_playlistIndex + 1) % _playlist.Count;
        StartPlayback(_playlist[_playlistIndex]);
    }

    // ------------------------------------------------------------------ debug keys and tuning

    private void HandleDebugKeys()
    {
        if (Input.IsActionJustPressed(GameInput.ToggleTuning)) _tuningPanel.Visible = !_tuningPanel.Visible;
        if (Input.IsActionJustPressed(GameInput.ToggleOverlay)) _overlay.ShowDetails = !_overlay.ShowDetails;
        if (Input.IsActionJustPressed(GameInput.ToggleHitboxes)) _view.ShowHitboxes = !_view.ShowHitboxes;
        if (Input.IsActionJustPressed(GameInput.Restart))
        {
            Autosave();
            _saveLive = false;
            _playlist.Clear();
            StartLive();
            _hud.Toast("PRACTICE - NO AUTOSAVE");
        }
        if (Input.IsActionJustPressed(GameInput.NextRoom))
        {
            _playlist.Clear();
            Autosave();
            _saveLive = false;
            _roomStart = (_roomStart + 1) % _roomStarts.Length;
            StartLive();
        }
        if (Input.IsActionJustPressed(GameInput.SaveReplay) && _mode == RunMode.Live) SaveReplay();
        if (Input.IsActionJustPressed(GameInput.PlayReplay))
        {
            var path = _lastSavedReplay ?? NewestReplay();
            _playlist.Clear();
            if (path != null) { Autosave(); StartPlayback(path); }
            else _overlay.ShowBanner("No saved replay yet (F6 saves)", new Color(1, 1, 1), 1.5);
        }
    }

    private void ApplyTuning(string key, int value)
    {
        if (_mode != RunMode.Live) return;
        if (_world.Tuning.Get(key) == value) return;
        _world.Tuning.Set(key, value);
        _baseTuning.Set(key, value);
        _recorder?.RecordTuningChange(_world.Tick, key, _world.Tuning.Get(key));
        _tuningPanel.Refresh(_world.Tuning);
    }

    private void SaveUserTuning()
    {
        var path = ProjectSettings.GlobalizePath(UserTuningPath);
        File.WriteAllLines(path, _world.Tuning.ToPairs().Select(kv => $"{kv.Key}={kv.Value}"));
        _tuningPanel.ShowStatus($"Saved to {path}");
        GD.Print($"[tuning] saved {path}");
    }

    private static void LoadTuningFile(string path, Tuning tuning)
    {
        foreach (var line in File.ReadAllLines(path))
        {
            var l = line.Trim();
            if (l.Length == 0 || l.StartsWith('#')) continue;
            var kv = l.Split('=', 2);
            if (kv.Length == 2 && Tuning.TryGetParam(kv[0].Trim(), out _))
                tuning.Set(kv[0].Trim(), Tuning.ParseValue(kv[1].Trim()));
        }
        GD.Print($"[tuning] loaded {path}");
    }

    private void SaveReplay()
    {
        var dir = ResolvePath(_replayDir);
        Directory.CreateDirectory(dir);
        var replay = _recorder!.Replay;
        replay.Expectations.Clear();
        foreach (var kv in Replay.CaptureExpectations(_world)) replay.Expectations[kv.Key] = kv.Value;
        var path = Path.Combine(dir, $"run-{DateTime.Now:yyyyMMdd-HHmmss}.rpl");
        replay.Save(path);
        _lastSavedReplay = path;
        _overlay.ShowBanner("replay saved (F7 plays it)", PixelArt.VisorGlint, 1.5);
        GD.Print($"[replay] saved {path} ({replay.TickCount} ticks, hash {replay.Expectations["hash"]})");
    }

    private string? NewestReplay()
    {
        var dir = ResolvePath(_replayDir);
        if (!Directory.Exists(dir)) return null;
        return new DirectoryInfo(dir).GetFiles("*.rpl").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
    }

    private static string ResolvePath(string path) =>
        path.StartsWith("res://") || path.StartsWith("user://") ? ProjectSettings.GlobalizePath(path) : Path.GetFullPath(path);

    private static string? ArgValue(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
