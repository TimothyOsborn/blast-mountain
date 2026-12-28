using System;
using System.IO;
using System.Linq;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Runs the replay regression check inside the Godot runtime (godot --headless ... -- --verify-replays DIR),
/// proving the engine build simulates exactly like the plain .NET test run.
/// </summary>
public static class HeadlessVerifier
{
    public static int VerifyDirectory(string dir)
    {
        if (!Directory.Exists(dir))
        {
            GD.PrintErr($"[verify] directory not found: {dir}");
            return 2;
        }
        var files = Directory.GetFiles(dir, "*.rpl").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        if (files.Length == 0)
        {
            GD.PrintErr($"[verify] no replays in {dir}");
            return 2;
        }
        int failures = 0;
        foreach (var file in files)
        {
            try
            {
                var replay = Replay.Load(file);
                var actual = Replay.CaptureExpectations(ReplayPlayer.Run(replay));
                var diffs = replay.Expectations
                    .Where(kv => !actual.TryGetValue(kv.Key, out var v) || v != kv.Value)
                    .Select(kv => $"{kv.Key}: expected {kv.Value}, got {(actual.TryGetValue(kv.Key, out var v) ? v : "<missing>")}")
                    .ToList();
                if (replay.Expectations.Count == 0) diffs.Add("no expectations recorded");
                if (diffs.Count == 0)
                {
                    GD.Print($"[verify] PASS {Path.GetFileName(file)} ({replay.TickCount} ticks, hash {actual["hash"]})");
                }
                else
                {
                    failures++;
                    GD.PrintErr($"[verify] FAIL {Path.GetFileName(file)}: {string.Join("; ", diffs)}");
                }
            }
            catch (Exception e)
            {
                failures++;
                GD.PrintErr($"[verify] FAIL {Path.GetFileName(file)}: {e.Message}");
            }
        }
        GD.Print($"[verify] {files.Length - failures}/{files.Length} replays match");
        return failures == 0 ? 0 : 1;
    }
}
