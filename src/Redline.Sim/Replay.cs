using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Redline.Sim;

public readonly record struct TuningEvent(long Tick, string Key, int Value);

/// <summary>
/// A deterministic replay: the level, the tuning at tick 0, every tuning change, and the button bitmask of
/// every tick. Optional expectations describe the final state for regression tests.
/// Text format (diff-friendly, see README):
/// <code>
/// redline-replay 2
/// level gym
/// start 409600 77824   (optional: Piton's start in subpixels, instead of the level's own)
/// sim_hz 60
/// tuning RunSpeed 384
/// event 1200 DashSpeed 900
/// input 480 2      (run-length: count, then the button bitmask; 2 = Right)
/// expect hash 0123456789abcdef
/// </code>
/// </summary>
public sealed class Replay
{
    public const int FormatVersion = 2;

    public string LevelId { get; set; } = Gym.LevelId;
    public int SimHz { get; set; } = World.SimHz;
    /// <summary>Optional start position (feet, subpixels) overriding the level's start, for focused replays.</summary>
    public FxVec? Start { get; set; }
    public Tuning InitialTuning { get; set; } = new();
    public bool LegacyVentTiming { get; private set; }
    public List<TuningEvent> TuningEvents { get; } = new();
    public List<InputFrame> Frames { get; } = new();
    public List<string> Comments { get; } = new();
    /// <summary>Expected final values: hash, tick, x, y, hp, state, deaths, room, kills, boss_hp, boss_defeats.</summary>
    public SortedDictionary<string, string> Expectations { get; } = new(StringComparer.Ordinal);

    public long TickCount => Frames.Count;

    public void Save(string path) => File.WriteAllText(path, Serialize());

    public static Replay Load(string path) => Parse(File.ReadAllText(path));

    public string Serialize()
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("redline-replay ").Append(FormatVersion).Append('\n');
        foreach (var c in Comments) sb.Append("# ").Append(c).Append('\n');
        sb.Append("level ").Append(LevelId).Append('\n');
        if (Start is { } start)
            sb.Append("start ").Append(start.X.ToString(inv)).Append(' ').Append(start.Y.ToString(inv)).Append('\n');
        sb.Append("sim_hz ").Append(SimHz.ToString(inv)).Append('\n');
        foreach (var kv in InitialTuning.ToPairs())
            sb.Append("tuning ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
        foreach (var e in TuningEvents)
            sb.Append("event ").Append(e.Tick.ToString(inv)).Append(' ').Append(e.Key).Append(' ')
              .Append(e.Value.ToString(inv)).Append('\n');

        int i = 0;
        while (i < Frames.Count)
        {
            var f = Frames[i];
            int run = 1;
            while (i + run < Frames.Count && Frames[i + run].Equals(f)) run++;
            sb.Append("input ").Append(run.ToString(inv)).Append(' ')
              .Append(((int)f.Buttons).ToString(inv)).Append('\n');
            i += run;
        }

        foreach (var kv in Expectations)
            sb.Append("expect ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
        return sb.ToString();
    }

    public static Replay Parse(string text)
    {
        var inv = CultureInfo.InvariantCulture;
        var replay = new Replay { LegacyVentTiming = true };
        // Older replays and autosaves predate the longer held-fire warning.
        var tuning = new Tuning { HeldVentWindow = 0 };
        bool sawHeader = false;
        int lineNo = 0;
        foreach (var raw in text.Split('\n'))
        {
            lineNo++;
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('#'))
            {
                replay.Comments.Add(line.TrimStart('#').Trim());
                continue;
            }
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            try
            {
                switch (parts[0])
                {
                    case "redline-replay":
                        int v = int.Parse(parts[1], inv);
                        if (v != FormatVersion) throw new FormatException($"Unsupported replay version {v}.");
                        sawHeader = true;
                        break;
                    case "level":
                        replay.LevelId = parts[1];
                        break;
                    case "start":
                        replay.Start = new FxVec(int.Parse(parts[1], inv), int.Parse(parts[2], inv));
                        break;
                    case "sim_hz":
                        replay.SimHz = int.Parse(parts[1], inv);
                        break;
                    case "tuning":
                        if (parts[1] == nameof(Tuning.HeldVentWindow)) replay.LegacyVentTiming = false;
                        if (Tuning.TryGetParam(parts[1], out _)) tuning.Set(parts[1], Tuning.ParseValue(parts[2]));
                        break;
                    case "event":
                        replay.TuningEvents.Add(new TuningEvent(long.Parse(parts[1], inv), parts[2], Tuning.ParseValue(parts[3])));
                        break;
                    case "input":
                        int count = int.Parse(parts[1], inv);
                        var frame = new InputFrame((Buttons)ushort.Parse(parts[2], inv));
                        for (int k = 0; k < count; k++) replay.Frames.Add(frame);
                        break;
                    case "expect":
                        replay.Expectations[parts[1]] = parts[2];
                        break;
                    default:
                        throw new FormatException($"Unknown directive '{parts[0]}'.");
                }
            }
            catch (Exception e) when (e is not FormatException)
            {
                throw new FormatException($"Replay line {lineNo}: '{line}': {e.Message}", e);
            }
        }
        if (!sawHeader) throw new FormatException("Missing 'redline-replay' header.");
        replay.InitialTuning = tuning;
        return replay;
    }

    /// <summary>Values that the regression test checks, from a finished simulation.</summary>
    public static SortedDictionary<string, string> CaptureExpectations(World w)
    {
        var inv = CultureInfo.InvariantCulture;
        var p = w.Player;
        return new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["hash"] = w.ComputeStateHash().ToString("x16", inv),
            ["tick"] = w.Tick.ToString(inv),
            ["x"] = p.X.ToString(inv),
            ["y"] = p.Y.ToString(inv),
            ["hp"] = p.Hp.ToString(inv),
            ["state"] = p.State.ToString(),
            ["deaths"] = p.Deaths.ToString(inv),
            ["hits_taken"] = p.HitsTaken.ToString(inv),
            ["room"] = w.Room.ToString(inv),
            ["kills"] = w.EnemiesKilled.ToString(inv),
            ["boss_hp"] = (w.Boss?.Hp ?? 0).ToString(inv),
            ["boss_defeats"] = w.BossDefeats.ToString(inv),
        };
    }
}

/// <summary>Runs a replay through a fresh simulation, tick by tick or to the end.</summary>
public sealed class ReplayPlayer
{
    private readonly Replay _replay;
    private int _nextEvent;

    public World World { get; }
    public long Tick => World.Tick;
    public bool Finished => World.Tick >= _replay.Frames.Count;

    public ReplayPlayer(Replay replay)
    {
        if (replay.SimHz != World.SimHz)
            throw new InvalidOperationException($"Replay recorded at {replay.SimHz} Hz; simulation runs at {World.SimHz} Hz.");
        _replay = replay;
        var level = Level.ById(replay.LevelId);
        if (replay.Start is { } start) level.Start = start;
        World = new World(level, replay.InitialTuning.Clone());
    }

    /// <summary>Advances one tick. Returns the input that was applied.</summary>
    public InputFrame StepOne()
    {
        long tick = World.Tick;
        while (_nextEvent < _replay.TuningEvents.Count && _replay.TuningEvents[_nextEvent].Tick <= tick)
        {
            var e = _replay.TuningEvents[_nextEvent++];
            if (Tuning.TryGetParam(e.Key, out _)) World.Tuning.Set(e.Key, e.Value);
        }
        var input = _replay.Frames[(int)tick];
        World.Step(input);
        return input;
    }

    public World RunToEnd()
    {
        while (!Finished) StepOne();
        return World;
    }

    public static World Run(Replay replay) => new ReplayPlayer(replay).RunToEnd();
}

/// <summary>Records a live session as a replay. Call <see cref="Record"/> once per tick before stepping.</summary>
public sealed class ReplayRecorder
{
    public Replay Replay { get; }

    public ReplayRecorder(string levelId, Tuning initialTuning, FxVec? start = null)
    {
        Replay = new Replay { LevelId = levelId, InitialTuning = initialTuning.Clone(), Start = start };
    }

    private ReplayRecorder(Replay replay) => Replay = replay;

    // Use the same input history for resume and F6 exports. No partial snapshot of
    // cooldowns, moving enemies, destructible terrain or midair velocity to drift.
    public void SaveClimb(string path, World world)
    {
        if (!world.IsClimb || Replay.Start != null || Replay.TickCount != world.Tick)
            throw new InvalidOperationException("Only complete live climbs may be saved.");
        // A change at TickCount hasn't driven a step yet. Don't replace a
        // verified slot with a state the player can't reproduce until next tick.
        if (Replay.TuningEvents.Count > 0 && Replay.TuningEvents[^1].Tick >= world.Tick) return;
        Replay.Expectations["hash"] = world.ComputeStateHash().ToString("x16");
        Replay.Save(path + ".tmp");
        File.Move(path + ".tmp", path, true);
    }

    public static (World, ReplayRecorder) ResumeClimb(string path)
    {
        var replay = Replay.Load(path);
        if (replay.LevelId != Climb.LevelId || replay.Start != null)
            throw new InvalidDataException("Not a climb save.");
        var world = ReplayPlayer.Run(replay);
        if (!replay.Expectations.TryGetValue("hash", out var hash) || hash != world.ComputeStateHash().ToString("x16"))
            throw new InvalidDataException("Climb save is damaged or incompatible.");
        replay.Expectations.Clear();
        return (world, new ReplayRecorder(replay));
    }

    public void RecordTuningChange(long tick, string key, int value) =>
        Replay.TuningEvents.Add(new TuningEvent(tick, key, value));

    public void Record(InputFrame input) => Replay.Frames.Add(input);
}
