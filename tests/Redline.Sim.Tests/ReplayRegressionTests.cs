using Redline.Sim;
using Xunit;

namespace Redline.Sim.Tests;

/// <summary>
/// Headless regression tests: every recorded replay under /replays is re-simulated from its inputs and the final
/// state must match the recorded expectations bit for bit (state hash) and value for value.
/// After an intended simulation change, rebake with: dotnet run --project tools/Redline.Cli -- rebake replays/*.rpl
/// </summary>
public class ReplayRegressionTests
{
    public static string ReplaysDir
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "replays"))) dir = dir.Parent;
            if (dir == null) throw new DirectoryNotFoundException("Could not find the repository 'replays' directory.");
            return Path.Combine(dir.FullName, "replays");
        }
    }

    public static TheoryData<string> ReplayFiles()
    {
        var data = new TheoryData<string>();
        foreach (var f in Directory.GetFiles(ReplaysDir, "*.rpl").OrderBy(f => f, StringComparer.Ordinal))
            data.Add(Path.GetFileName(f));
        return data;
    }

    [Theory]
    [MemberData(nameof(ReplayFiles))]
    public void ReplayReachesRecordedFinalState(string file)
    {
        var replay = Replay.Load(Path.Combine(ReplaysDir, file));
        Assert.NotEmpty(replay.Expectations);

        var actual = Replay.CaptureExpectations(ReplayPlayer.Run(replay));

        foreach (var (key, expected) in replay.Expectations)
        {
            Assert.True(actual.ContainsKey(key), $"{file}: unknown expectation '{key}'");
            Assert.True(expected == actual[key], $"{file}: {key} expected {expected}, got {actual[key]}");
        }
    }

    [Theory]
    [MemberData(nameof(ReplayFiles))]
    public void ReplayMatchesItsInputScript(string file)
    {
        var script = Path.Combine(ReplaysDir, "scripts", Path.ChangeExtension(file, ".txt"));
        if (!File.Exists(script)) return;
        var fromScript = InputScript.ToReplay(File.ReadAllText(script));
        var recorded = Replay.Load(Path.Combine(ReplaysDir, file));
        Assert.Equal(fromScript.Frames, recorded.Frames);
    }

    [Fact]
    public void ThereIsAtLeastOneRecordedReplay()
    {
        Assert.NotEmpty(Directory.GetFiles(ReplaysDir, "*.rpl"));
    }

    private static World Run(string name) => ReplayPlayer.Run(Replay.Load(Path.Combine(ReplaysDir, name)));

    [Fact]
    public void MovementTourClimbsTheShaftWithoutDying()
    {
        var w = Run("movement-tour.rpl");
        Assert.Equal(0, w.Player.Deaths);
        Assert.Equal(0, w.Player.HitsTaken);
        Assert.Equal(2, w.Room);
    }

    [Fact]
    public void CombatRunClearsTheCombatRoom()
    {
        var w = Run("combat-run.rpl");
        Assert.Equal(3, w.EnemiesKilled);
        Assert.Equal(0, w.Player.Deaths);
    }

    [Fact]
    public void BossFightBeatsTheTestBoss()
    {
        var w = Run("boss-fight.rpl");
        Assert.Equal(1, w.BossDefeats);
        Assert.Equal(0, w.Player.Deaths);
    }

    [Fact]
    public void SpikeAndFallReplayDiesAndRespawns()
    {
        var w = Run("spike-death.rpl");
        Assert.True(w.Player.Deaths >= 1);
        Assert.False(w.Player.Dead);
    }
}
