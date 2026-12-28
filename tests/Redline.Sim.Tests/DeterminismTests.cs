using System.Reflection;
using Redline.Sim;
using Xunit;

namespace Redline.Sim.Tests;

/// <summary>Bit-exact determinism: same inputs and tuning give the same state hash, tick by tick.</summary>
public class DeterminismTests
{
    /// <summary>A long, busy pseudo-random input stream (fixed seed): mashing every button around the gym.</summary>
    public static List<InputFrame> Mash(int ticks, uint seed)
    {
        var frames = new List<InputFrame>(ticks);
        uint s = seed;
        var held = Buttons.Right;
        for (int i = 0; i < ticks; i++)
        {
            s = s * 1664525u + 1013904223u;
            if ((s >> 28) < 3) held ^= (Buttons)(1 << (int)((s >> 20) % 7));
            frames.Add(new InputFrame(held));
        }
        return frames;
    }

    private static List<ulong> HashTrace(IReadOnlyList<InputFrame> frames, Tuning tuning)
    {
        var w = new World(Gym.Build(), tuning.Clone());
        var hashes = new List<ulong>();
        foreach (var f in frames)
        {
            w.Step(f);
            if (w.Tick % 60 == 0) hashes.Add(w.ComputeStateHash());
        }
        return hashes;
    }

    [Fact]
    public void SameInputsGiveTheSameHashEverySecond()
    {
        var frames = Mash(6000, 12345);
        Assert.Equal(HashTrace(frames, new Tuning()), HashTrace(frames, new Tuning()));
    }

    [Fact]
    public void OneDifferentInputChangesTheHash()
    {
        var a = Mash(600, 7);
        var b = a.ToList();
        b[100] = new InputFrame(b[100].Buttons ^ Buttons.Shoot);
        var ta = HashTrace(a, new Tuning());
        var tb = HashTrace(b, new Tuning());
        Assert.Equal(ta[0], tb[0]);
        Assert.NotEqual(ta[1], tb[1]);
    }

    [Fact]
    public void RecordedReplaySurvivesTextRoundTripWithTuningChanges()
    {
        var frames = Mash(1800, 99);
        var w = new World(Gym.Build(), new Tuning());
        var rec = new ReplayRecorder(Gym.LevelId, w.Tuning);
        for (int i = 0; i < frames.Count; i++)
        {
            if (i == 600)
            {
                w.Tuning.Set("RunSpeed", 420);
                rec.RecordTuningChange(w.Tick, "RunSpeed", 420);
            }
            if (i == 900)
            {
                w.Tuning.Set("JumpSpeed", 1100);
                rec.RecordTuningChange(w.Tick, "JumpSpeed", 1100);
            }
            rec.Record(frames[i]);
            w.Step(frames[i]);
        }
        foreach (var kv in Replay.CaptureExpectations(w)) rec.Replay.Expectations[kv.Key] = kv.Value;

        var reloaded = Replay.Parse(rec.Replay.Serialize());
        var replayed = ReplayPlayer.Run(reloaded);
        Assert.Equal(w.ComputeStateHash(), replayed.ComputeStateHash());
        Assert.Equal(rec.Replay.Expectations, Replay.CaptureExpectations(replayed));

        var withoutEvents = Replay.Parse(rec.Replay.Serialize());
        withoutEvents.TuningEvents.Clear();
        Assert.NotEqual(w.ComputeStateHash(), ReplayPlayer.Run(withoutEvents).ComputeStateHash());
    }

    [Fact]
    public void InputScriptsCompileToTheExpectedFrames()
    {
        var frames = InputScript.Compile("0 -\n10 R\n+5 RJ   # jump\nend +3");
        Assert.Equal(18, frames.Count);
        Assert.Equal(Buttons.None, frames[9].Buttons);
        Assert.Equal(Buttons.Right, frames[10].Buttons);
        Assert.Equal(Buttons.Right | Buttons.Jump, frames[15].Buttons);
        Assert.Equal(Buttons.Right | Buttons.Jump, frames[17].Buttons);
    }

    [Fact]
    public void TheSimulationHasNoFloatingPointState()
    {
        var floaty = typeof(World).Assembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.FieldType == typeof(float) || f.FieldType == typeof(double) || f.FieldType == typeof(decimal))
                .Select(f => $"{t.Name}.{f.Name}"))
            .ToList();
        Assert.Empty(floaty);
    }
}
