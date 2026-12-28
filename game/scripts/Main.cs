using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// M0 game shell. The simulation runs at a fixed 240 Hz from an accumulator; rendering interpolates between the
/// last two simulation states. Every live run is recorded as a replay (inputs plus tuning changes).
/// Command line (after "--"):
///   --verify-replays DIR   headless: re-simulate every *.rpl in DIR, compare with its expectations, exit 0/1
///   --input-selftest       headless: check keyboard and gamepad bindings with synthetic events, exit 0/1
///   --play-replay FILE     start by playing back a replay
///   --replay-dir DIR       where F6 saves replays (default user://replays)
///   --tuning FILE          load tuning overrides (Key=Value lines)
///   --default-tuning       ignore saved user tuning
///   --loop-replay          restart playback when it ends
/// </summary>
public partial class Main : Node2D
{
    private enum RunMode { Live, Playback }

    private Level _level = null!;
    private Tuning _baseTuning = new();
    private WheelBot _bot = null!;
    private ReplayRecorder? _recorder;
    private ReplayPlayer? _player;
    private Replay? _playingReplay;
    private string? _playingPath;
    private RunMode _mode;
    private bool _playbackDone;
    private bool _loopReplay;

    private double _accumulator;
    private BotPose _prevPose, _currPose;
    private InputFrame _lastInput;
    private double _clock;
    private double _liveStartClock;

    private WorldView _world = null!;
    private BotView _botView = null!;
    private Camera2D _camera = null!;
    private DebugOverlay _overlay = null!;
    private TuningPanel _tuningPanel = null!;
    private string _replayDir = "user://replays";
    private string? _lastSavedReplay;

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
        _level = TestClimb.Build();
        _replayDir = ArgValue(args, "--replay-dir") ?? _replayDir;
        _loopReplay = args.Contains("--loop-replay");

        if (!args.Contains("--default-tuning") && Godot.FileAccess.FileExists(UserTuningPath))
            LoadTuningFile(ProjectSettings.GlobalizePath(UserTuningPath), _baseTuning);
        string? tuningFile = ArgValue(args, "--tuning");
        if (tuningFile != null) LoadTuningFile(ResolvePath(tuningFile), _baseTuning);

        BuildScene();
        StartLive();

        string? playPath = ArgValue(args, "--play-replay");
        if (playPath != null) StartPlayback(ResolvePath(playPath));
    }

    private void BuildScene()
    {
        var parallax = new Parallax2D { ScrollScale = new Vector2(0.25f, 0.25f) };
        parallax.AddChild(new BackdropView());
        AddChild(parallax);

        _world = new WorldView { Level = _level };
        AddChild(_world);
        _botView = new BotView();
        AddChild(_botView);

        _camera = new Camera2D { PositionSmoothingEnabled = false, Zoom = new Vector2(1.15f, 1.15f) };
        AddChild(_camera);
        _camera.MakeCurrent();

        var hud = new CanvasLayer { Layer = 10 };
        AddChild(hud);
        _overlay = new DebugOverlay();
        hud.AddChild(_overlay);
        _tuningPanel = new TuningPanel { Visible = false };
        hud.AddChild(_tuningPanel);
        _tuningPanel.ValueChanged += OnTuningSlider;
        _tuningPanel.ResetRequested += () =>
        {
            foreach (var p in Tuning.Params) ApplyTuning(p.Key, p.Get(new Tuning()));
            _tuningPanel.ShowStatus("Reset to built-in defaults.");
        };
        _tuningPanel.SaveRequested += SaveUserTuning;
    }

    // ------------------------------------------------------------------ run control

    private void StartLive()
    {
        _mode = RunMode.Live;
        _player = null;
        _playingReplay = null;
        _bot = new WheelBot(_level, _baseTuning.Clone());
        _recorder = new ReplayRecorder(_level.Id, _bot.Tuning);
        _recorder.Replay.Comments.Add($"Recorded live in Redline Apex M0 on {DateTime.Now:yyyy-MM-dd HH:mm}");
        ResetInterpolation();
        _liveStartClock = _clock;
        _tuningPanel?.Refresh(_bot.Tuning);
        _tuningPanel?.SetEditable(true);
    }

    private void StartPlayback(string path)
    {
        try
        {
            var replay = Replay.Load(path);
            _player = new ReplayPlayer(replay);
            _playingReplay = replay;
            _playingPath = path;
            _bot = _player.Bot;
            _mode = RunMode.Playback;
            _playbackDone = false;
            _recorder = null;
            ResetInterpolation();
            _tuningPanel.Refresh(_bot.Tuning);
            _tuningPanel.SetEditable(false);
            _overlay.ShowBanner("REPLAY", new Color(0.3f, 0.8f, 0.78f), 1.2);
            GD.Print($"[replay] playing {path} ({replay.TickCount} ticks)");
        }
        catch (Exception e)
        {
            _overlay.ShowBanner("Could not load replay", new Color(1, 0.3f, 0.3f));
            GD.PrintErr($"[replay] failed to load {path}: {e.Message}");
        }
    }

    private void ResetInterpolation()
    {
        _accumulator = 0;
        _prevPose = _currPose = _bot.Pose;
        if (_camera != null) _camera.Position = Space.ToCanvas(_bot.WheelPos);
    }

    // ------------------------------------------------------------------ frame loop

    public override void _Process(double delta)
    {
        _clock += delta;
        HandleDebugKeys();

        _accumulator += Math.Min(delta, 0.25);
        var input = _mode == RunMode.Live ? GameInput.Sample() : _lastInput;
        while (_accumulator >= WheelBot.Dt)
        {
            _accumulator -= WheelBot.Dt;
            _prevPose = _bot.Pose;
            if (_mode == RunMode.Live)
            {
                _recorder!.Record(input);
                _bot.Step(input);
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
            _currPose = _bot.Pose;
            ShowEvents(_bot.Events);
        }

        double alpha = _accumulator / WheelBot.Dt;
        var pose = Space.Lerp(_prevPose, _currPose, alpha);
        _botView.Pose = pose;
        _botView.Clock = _clock;
        _botView.Throttle = _lastInput.ThrottleAmount;
        UpdateCamera(pose, delta);
        _overlay.UpdateText(_bot, _lastInput, StatusText());
    }

    private string StatusText()
    {
        if (_mode == RunMode.Live)
            return $"LIVE  REC {(_bot.Tick / (double)WheelBot.SimHz):0.0}s";
        string name = _playingPath != null ? Path.GetFileName(_playingPath) : "";
        return $"REPLAY {name}  {_bot.Tick / (double)WheelBot.SimHz:0.0}/{_playingReplay!.TickCount / (double)WheelBot.SimHz:0.0}s";
    }

    private void ShowEvents(BotEvents e)
    {
        if (e == BotEvents.None) return;
        if (e.HasFlag(BotEvents.Bail)) _overlay.ShowBanner("BAIL - head strike!", new Color(1f, 0.25f, 0.25f), 2.0);
        else if (e.HasFlag(BotEvents.Fell)) _overlay.ShowBanner($"FELL {_bot.LastFallHeight:0.0} m", new Color(1f, 0.62f, 0.18f), 2.0);
        if (e.HasFlag(BotEvents.Rebooted)) _overlay.ShowBanner("rebooted", new Color(0.3f, 0.8f, 0.78f), 0.8);
        if (e.HasFlag(BotEvents.Summit)) _overlay.ShowBanner($"SUMMIT  {_bot.SummitTick / (double)WheelBot.SimHz:0.00} s", new Color(0.45f, 1f, 0.45f), 4.0);
        if (e.HasFlag(BotEvents.Bail) || e.HasFlag(BotEvents.Fell) || e.HasFlag(BotEvents.Summit))
            GD.Print($"[event] t={_bot.Tick / (double)WheelBot.SimHz:0.00}s {e} x={_bot.WheelPos.X:0.0} y={_bot.WheelPos.Y:0.0}");
    }

    private void FinishPlayback()
    {
        _playbackDone = true;
        var expected = _playingReplay!.Expectations;
        if (expected.Count > 0)
        {
            var actual = Replay.CaptureExpectations(_bot);
            bool ok = expected.All(kv => actual.TryGetValue(kv.Key, out var v) && v == kv.Value);
            _overlay.ShowBanner(ok ? $"REPLAY VERIFIED  hash {actual["hash"]}" : "REPLAY MISMATCH (see log)",
                ok ? new Color(0.45f, 1f, 0.45f) : new Color(1f, 0.25f, 0.25f), 4.0);
            GD.Print($"[replay] finished: {(ok ? "final state matches expectations" : "MISMATCH")} hash={actual["hash"]}");
        }
        if (_loopReplay && _playingPath != null) CallDeferred(nameof(RestartPlayback));
    }

    private void RestartPlayback()
    {
        if (_playingPath != null) StartPlayback(_playingPath);
    }

    private void UpdateCamera(in BotPose pose, double delta)
    {
        // Looks ahead in the direction of travel, zooms out with speed, never rotates.
        var vel = _bot.WheelVel;
        double speed = vel.Length;
        var lookAhead = new Vec2(DetMath.Clamp(vel.X * 0.45, -4.5, 4.5) + pose.Facing * 1.2, DetMath.Clamp(vel.Y * 0.25, -2.5, 2.5) + 1.2);
        var target = Space.ToCanvas(pose.WheelPos + lookAhead);
        float follow = 1f - Mathf.Exp(-(float)delta * 5f);
        _camera.Position = _camera.Position.Lerp(target, follow);

        float targetZoom = 1.15f / (1f + (float)speed / 9f);
        targetZoom = Mathf.Clamp(targetZoom, 0.6f, 1.15f);
        float zoom = Mathf.Lerp(_camera.Zoom.X, targetZoom, 1f - Mathf.Exp(-(float)delta * 1.5f));
        _camera.Zoom = new Vector2(zoom, zoom);
    }

    // ------------------------------------------------------------------ debug keys and tuning

    private void HandleDebugKeys()
    {
        if (Input.IsActionJustPressed(GameInput.ToggleTuning)) _tuningPanel.Visible = !_tuningPanel.Visible;
        if (Input.IsActionJustPressed(GameInput.ToggleOverlay)) _overlay.ShowDetails = !_overlay.ShowDetails;
        if (Input.IsActionJustPressed(GameInput.ToggleColliders)) _botView.ShowColliders = !_botView.ShowColliders;
        if (Input.IsActionJustPressed(GameInput.Restart))
        {
            StartLive();
            _overlay.ShowBanner("restart (debug)", new Color(1, 1, 1), 0.8);
        }
        if (Input.IsActionJustPressed(GameInput.SaveReplay) && _mode == RunMode.Live) SaveReplay();
        if (Input.IsActionJustPressed(GameInput.PlayReplay))
        {
            var path = _lastSavedReplay ?? NewestReplay();
            if (path != null) StartPlayback(path);
            else _overlay.ShowBanner("No saved replay yet (F6 saves)", new Color(1, 1, 1), 1.5);
        }
        if (Input.IsActionJustPressed(GameInput.ToggleLeanMode) && _mode == RunMode.Live)
        {
            double next = _bot.Tuning.LeanMode == LeanModel.Volt ? 0 : 1;
            ApplyTuning("LeanMode", next);
            _overlay.ShowBanner(next >= 0.5 ? "LEAN MODEL: VOLT (impulse per press)" : "LEAN MODEL: ANALOG", new Color(0.3f, 0.8f, 0.78f), 1.5);
        }
    }

    private void OnTuningSlider(string key, double value)
    {
        if (_mode != RunMode.Live) return;
        ApplyTuning(key, value);
    }

    private void ApplyTuning(string key, double value)
    {
        if (_mode != RunMode.Live) return;
        if (_bot.Tuning.Get(key) == value) return;
        _bot.Tuning.Set(key, value);
        _baseTuning.Set(key, value);
        _recorder?.RecordTuningChange(_bot.Tick, key, _bot.Tuning.Get(key));
        _tuningPanel.Refresh(_bot.Tuning);
    }

    private void SaveUserTuning()
    {
        var path = ProjectSettings.GlobalizePath(UserTuningPath);
        File.WriteAllLines(path, _bot.Tuning.ToPairs().Select(kv => $"{kv.Key}={kv.Value}"));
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
        foreach (var kv in Replay.CaptureExpectations(_bot)) replay.Expectations[kv.Key] = kv.Value;
        var path = Path.Combine(dir, $"run-{DateTime.Now:yyyyMMdd-HHmmss}.rpl");
        replay.Save(path);
        _lastSavedReplay = path;
        _overlay.ShowBanner("replay saved (F7 plays it)", new Color(0.3f, 0.8f, 0.78f), 1.5);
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
