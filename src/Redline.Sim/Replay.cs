using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Redline.Sim;

public readonly record struct TuningEvent(long Tick, string Key, double Value);

/// <summary>
/// A deterministic replay: the level, the tuning at tick 0, every tuning change, and the quantised input of
/// every tick. Optional expectations describe the final state for regression tests.
/// Text format (diff-friendly, see README):
/// <code>
/// redline-replay 1
/// level test_climb
/// sim_hz 240
/// tuning Gravity 7.5
/// event 1200 LeanMode 1
/// input 480 255 0 0 0      (run-length: count throttle brake lean buttons)
/// expect hash 0123456789abcdef
/// </code>
/// </summary>
public sealed class Replay
{
    public const int FormatVersion = 1;

    public string LevelId { get; set; } = TestClimb.LevelId;
    public int SimHz { get; set; } = WheelBot.SimHz;
    public Tuning InitialTuning { get; set; } = new();
    public List<TuningEvent> TuningEvents { get; } = new();
    public List<InputFrame> Frames { get; } = new();
    public List<string> Comments { get; } = new();
    /// <summary>Expected final values: hash, tick, wheel_x, wheel_y, tilt, mode, bails, falls, summit_tick.</summary>
    public SortedDictionary<string, string> Expectations { get; } = new(StringComparer.Ordinal);

    public long TickCount => Frames.Count;

    public void Save(string path) => File.WriteAllText(path, Serialize());

    public static Replay Load(string path) => Parse(File.ReadAllText(path));

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.Append("redline-replay ").Append(FormatVersion).Append('\n');
        foreach (var c in Comments) sb.Append("# ").Append(c).Append('\n');
        sb.Append("level ").Append(LevelId).Append('\n');
        sb.Append("sim_hz ").Append(SimHz.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var kv in InitialTuning.ToPairs())
            sb.Append("tuning ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
        foreach (var e in TuningEvents)
            sb.Append("event ").Append(e.Tick.ToString(CultureInfo.InvariantCulture)).Append(' ')
              .Append(e.Key).Append(' ').Append(Tuning.FormatValue(e.Value)).Append('\n');

        int i = 0;
        while (i < Frames.Count)
        {
            var f = Frames[i];
            int run = 1;
            while (i + run < Frames.Count && Frames[i + run].Equals(f)) run++;
            sb.Append("input ").Append(run.ToString(CultureInfo.InvariantCulture)).Append(' ')
              .Append(f.Throttle.ToString(CultureInfo.InvariantCulture)).Append(' ')
              .Append(f.Brake.ToString(CultureInfo.InvariantCulture)).Append(' ')
              .Append(f.Lean.ToString(CultureInfo.InvariantCulture)).Append(' ')
              .Append(((int)f.Buttons).ToString(CultureInfo.InvariantCulture)).Append('\n');
            i += run;
        }

        foreach (var kv in Expectations)
            sb.Append("expect ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
        return sb.ToString();
    }

    public static Replay Parse(string text)
    {
        var replay = new Replay();
        var tuning = new Tuning();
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
                        int v = int.Parse(parts[1], CultureInfo.InvariantCulture);
                        if (v != FormatVersion) throw new FormatException($"Unsupported replay version {v}.");
                        sawHeader = true;
                        break;
                    case "level":
                        replay.LevelId = parts[1];
                        break;
                    case "sim_hz":
                        replay.SimHz = int.Parse(parts[1], CultureInfo.InvariantCulture);
                        break;
                    case "tuning":
                        if (Tuning.TryGetParam(parts[1], out var p)) p.Set(tuning, Tuning.ParseValue(parts[2]));
                        break;
                    case "event":
                        replay.TuningEvents.Add(new TuningEvent(
                            long.Parse(parts[1], CultureInfo.InvariantCulture), parts[2], Tuning.ParseValue(parts[3])));
                        break;
                    case "input":
                        int count = int.Parse(parts[1], CultureInfo.InvariantCulture);
                        var frame = new InputFrame(
                            byte.Parse(parts[2], CultureInfo.InvariantCulture),
                            byte.Parse(parts[3], CultureInfo.InvariantCulture),
                            sbyte.Parse(parts[4], CultureInfo.InvariantCulture),
                            (InputButtons)byte.Parse(parts[5], CultureInfo.InvariantCulture));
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
    public static SortedDictionary<string, string> CaptureExpectations(WheelBot bot)
    {
        var inv = CultureInfo.InvariantCulture;
        return new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["hash"] = bot.ComputeStateHash().ToString("x16", inv),
            ["tick"] = bot.Tick.ToString(inv),
            ["wheel_x"] = bot.WheelPos.X.ToString("0.000000", inv),
            ["wheel_y"] = bot.WheelPos.Y.ToString("0.000000", inv),
            ["tilt_deg"] = (bot.TiltRadians * 180.0 / DetMath.Pi).ToString("0.0000", inv),
            ["mode"] = bot.Mode.ToString(),
            ["bails"] = bot.Bails.ToString(inv),
            ["falls"] = bot.Falls.ToString(inv),
            ["summit_tick"] = bot.SummitTick.ToString(inv),
        };
    }
}

/// <summary>Runs a replay through a fresh simulation, tick by tick or to the end.</summary>
public sealed class ReplayPlayer
{
    private readonly Replay _replay;
    private int _nextEvent;

    public WheelBot Bot { get; }
    public long Tick => Bot.Tick;
    public bool Finished => Bot.Tick >= _replay.Frames.Count;

    public ReplayPlayer(Replay replay)
    {
        if (replay.SimHz != WheelBot.SimHz)
            throw new InvalidOperationException($"Replay recorded at {replay.SimHz} Hz; simulation runs at {WheelBot.SimHz} Hz.");
        _replay = replay;
        Bot = new WheelBot(Level.ById(replay.LevelId), replay.InitialTuning.Clone());
    }

    /// <summary>Advances one tick. Returns the input that was applied.</summary>
    public InputFrame StepOne()
    {
        long tick = Bot.Tick;
        while (_nextEvent < _replay.TuningEvents.Count && _replay.TuningEvents[_nextEvent].Tick <= tick)
        {
            var e = _replay.TuningEvents[_nextEvent++];
            if (Tuning.TryGetParam(e.Key, out var p)) p.Set(Bot.Tuning, e.Value);
        }
        var input = _replay.Frames[(int)tick];
        Bot.Step(input);
        return input;
    }

    public WheelBot RunToEnd()
    {
        while (!Finished) StepOne();
        return Bot;
    }

    public static WheelBot Run(Replay replay) => new ReplayPlayer(replay).RunToEnd();
}

/// <summary>Records a live session as a replay. Call <see cref="Record"/> once per tick before stepping.</summary>
public sealed class ReplayRecorder
{
    public Replay Replay { get; }

    public ReplayRecorder(string levelId, Tuning initialTuning)
    {
        Replay = new Replay { LevelId = levelId, InitialTuning = initialTuning.Clone() };
    }

    public void RecordTuningChange(long tick, string key, double value) =>
        Replay.TuningEvents.Add(new TuningEvent(tick, key, value));

    public void Record(InputFrame input) => Replay.Frames.Add(input);
}
