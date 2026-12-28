using Redline.Sim;
using Xunit;

namespace Redline.Sim.Tests;

/// <summary>
/// Headless regression tests: every recorded replay under /replays is re-simulated from its inputs and the final
/// state must match the recorded expectations bit for bit (state hash) and value for value.
/// After an intended physics change, rebake with: dotnet run --project tools/Redline.Cli -- rebake replays/*.rpl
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

        var bot = ReplayPlayer.Run(replay);
        var actual = Replay.CaptureExpectations(bot);

        foreach (var (key, expected) in replay.Expectations)
        {
            Assert.True(actual.ContainsKey(key), $"{file}: unknown expectation '{key}'");
            Assert.True(expected == actual[key], $"{file}: {key} expected {expected}, got {actual[key]}");
        }
    }

    [Fact]
    public void ThereIsAtLeastOneRecordedReplay()
    {
        Assert.NotEmpty(Directory.GetFiles(ReplaysDir, "*.rpl"));
    }

    [Fact]
    public void CleanReplayReachesTheSummitWithoutBailing()
    {
        var bot = ReplayPlayer.Run(Replay.Load(Path.Combine(ReplaysDir, "autopilot-clean-summit.rpl")));
        Assert.True(bot.Summited);
        Assert.Equal(0, bot.Bails);
        Assert.Equal(0, bot.Falls);
    }

    [Fact]
    public void MistakesReplayShowsAHeadHitAndAFallButStillSummits()
    {
        var bot = ReplayPlayer.Run(Replay.Load(Path.Combine(ReplaysDir, "autopilot-headhit-and-fall.rpl")));
        Assert.True(bot.Bails >= 1);
        Assert.True(bot.Falls >= 1);
        Assert.True(bot.TotalHeightLost > 8.0);
        Assert.True(bot.Summited);
    }
}
