using System;
using System.Collections.Generic;
using System.Globalization;

namespace Redline.Sim;

/// <summary>
/// Human-writable input timeline, compiled to per-tick frames. Each line is "&lt;seconds&gt; &lt;keys&gt;" and holds
/// until the next line; "end &lt;seconds&gt;" stops. Keys: W (drive), S (brake), A / D (lean), F (turn, pressed
/// for the first tick of the line only), "-" for nothing. Analog amounts: W=0.6, S=0.3, L=-0.5 (lean).
/// <code>
/// 0.0  -
/// 0.5  W
/// 2.0  W D
/// 3.1  F
/// end 6
/// </code>
/// </summary>
public static class InputScript
{
    public static List<InputFrame> Compile(string text)
    {
        var keyframes = new List<(double time, double thr, double brk, double lean, bool turn)>();
        double? end = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash].Trim();
            if (line.Length == 0) continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts[0] == "end")
            {
                end = double.Parse(parts[1], CultureInfo.InvariantCulture);
                continue;
            }
            double time = double.Parse(parts[0], CultureInfo.InvariantCulture);
            double thr = 0, brk = 0, lean = 0;
            bool turn = false;
            for (int i = 1; i < parts.Length; i++)
            {
                var tok = parts[i];
                var kv = tok.Split('=');
                string key = kv[0].ToUpperInvariant();
                double amount = kv.Length > 1 ? double.Parse(kv[1], CultureInfo.InvariantCulture) : 1.0;
                switch (key)
                {
                    case "-": break;
                    case "W": thr = amount; break;
                    case "S": brk = amount; break;
                    case "A": lean = -amount; break;
                    case "D": lean = amount; break;
                    case "L": lean = amount; break;
                    case "F": turn = true; break;
                    default: throw new FormatException($"Unknown key '{tok}' in input script line '{line}'.");
                }
            }
            keyframes.Add((time, thr, brk, lean, turn));
        }
        if (keyframes.Count == 0) return new List<InputFrame>();
        keyframes.Sort((a, b) => a.time.CompareTo(b.time));
        double endTime = end ?? keyframes[^1].time + 1.0;
        long totalTicks = (long)Math.Round(endTime * WheelBot.SimHz);

        var frames = new List<InputFrame>((int)totalTicks);
        int k = -1;
        long lineStartTick = -1;
        for (long tick = 0; tick < totalTicks; tick++)
        {
            while (k + 1 < keyframes.Count && (long)Math.Round(keyframes[k + 1].time * WheelBot.SimHz) <= tick)
            {
                k++;
                lineStartTick = tick;
            }
            if (k < 0) { frames.Add(InputFrame.Idle); continue; }
            var kf = keyframes[k];
            frames.Add(InputFrame.FromAnalog(kf.thr, kf.brk, kf.lean, kf.turn && tick == lineStartTick));
        }
        return frames;
    }

    public static Replay ToReplay(string text, Tuning? tuning = null, string levelId = TestClimb.LevelId)
    {
        var replay = new Replay { LevelId = levelId, InitialTuning = (tuning ?? new Tuning()).Clone() };
        replay.Frames.AddRange(Compile(text));
        return replay;
    }
}
