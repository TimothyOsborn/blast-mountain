using System;
using System.Collections.Generic;
using System.Globalization;

namespace Redline.Sim;

/// <summary>
/// Human-writable input timeline, compiled to per-tick frames. Each line is "&lt;frame&gt; &lt;buttons&gt;" and the buttons
/// stay held until the next line; "end &lt;frame&gt;" stops. Frames are 60 Hz ticks; a "s" suffix gives seconds instead
/// ("1.5s"). Buttons are the codes from <see cref="InputFrame.Codes"/> (R = right, J = jump, X = dash, S = shoot...)
/// written together, "-" for nothing. "+N" as the frame means N ticks after the previous line.
/// An optional "start &lt;x&gt; &lt;y&gt;" line (pixels, feet) starts Piton somewhere other than the level start.
/// <code>
/// 0    -
/// 30   R        # run right
/// +20  RJ       # 20 ticks later: jump while running
/// +12  R        # release jump after 12 ticks (cuts the jump)
/// end  +60
/// </code>
/// </summary>
public static class InputScript
{
    public static List<InputFrame> Compile(string text) => Compile(text, out _);

    public static List<InputFrame> Compile(string text, out FxVec? start)
    {
        var keyframes = new List<(long tick, Buttons buttons)>();
        long? end = null;
        long last = 0;
        start = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash].Trim();
            if (line.Length == 0) continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts[0] == "level") continue;
            if (parts[0] == "start")
            {
                start = FxVec.FromPx(int.Parse(parts[1], CultureInfo.InvariantCulture), int.Parse(parts[2], CultureInfo.InvariantCulture));
                continue;
            }
            if (parts[0] == "end")
            {
                end = ParseTick(parts[1], last);
                continue;
            }
            long tick = ParseTick(parts[0], last);
            if (tick < last) throw new FormatException($"Input script goes back in time at '{line}'.");
            var buttons = Buttons.None;
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i] == "-") continue;
                foreach (char c in parts[i]) buttons |= InputFrame.ParseCode(c);
            }
            keyframes.Add((tick, buttons));
            last = tick;
        }
        var frames = new List<InputFrame>();
        if (keyframes.Count == 0) return frames;
        long total = end ?? last + 60;
        int k = -1;
        for (long tick = 0; tick < total; tick++)
        {
            while (k + 1 < keyframes.Count && keyframes[k + 1].tick <= tick) k++;
            frames.Add(k < 0 ? InputFrame.Idle : new InputFrame(keyframes[k].buttons));
        }
        return frames;
    }

    private static long ParseTick(string s, long previous)
    {
        bool relative = s.StartsWith('+');
        if (relative) s = s[1..];
        long value = s.EndsWith('s')
            ? (long)Math.Round(double.Parse(s[..^1], CultureInfo.InvariantCulture) * World.SimHz)
            : long.Parse(s, CultureInfo.InvariantCulture);
        return relative ? previous + value : value;
    }

    public static Replay ToReplay(string text, Tuning? tuning = null, string? levelId = null)
    {
        var replay = new Replay { LevelId = levelId ?? LevelIdIn(text), InitialTuning = (tuning ?? new Tuning()).Clone() };
        replay.Frames.AddRange(Compile(text, out var start));
        replay.Start = start;
        return replay;
    }

    /// <summary>Optional "level &lt;id&gt;" line. Scripts without one still play on the gym, so old scripts stay valid.</summary>
    public static string LevelIdIn(string text)
    {
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash].Trim();
            if (line.StartsWith("level ", StringComparison.Ordinal))
                return line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[1];
        }
        return Gym.LevelId;
    }
}
