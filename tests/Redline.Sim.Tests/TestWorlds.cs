using Redline.Sim;

namespace Redline.Sim.Tests;

/// <summary>Small hand-built levels and stepping helpers for behaviour tests.</summary>
internal static class TestWorlds
{
    public const int FloorRow = 25;
    public static int FloorY => FloorRow * Fx.Tile;

    /// <summary>60 x 30 tiles, walls at both ends, floor top at row 25, Piton standing at tile 10.</summary>
    public static Level Flat(Action<Level>? extra = null)
    {
        var l = new Level("test", 60, 30);
        l.Fill(0, FloorRow, 59, 29, Tile.Solid);
        l.Fill(0, 0, 0, 29, Tile.Solid);
        l.Fill(59, 0, 59, 29, Tile.Solid);
        l.Start = FxVec.FromPx(10 * 16, FloorRow * 16);
        extra?.Invoke(l);
        return l;
    }

    /// <summary>A world that has already settled onto the floor.</summary>
    public static World Make(Level? level = null, Tuning? tuning = null)
    {
        var w = new World(level ?? Flat(), tuning ?? new Tuning());
        Hold(w, Buttons.None, 3);
        return w;
    }

    public static void Hold(World w, Buttons b, int ticks)
    {
        for (int i = 0; i < ticks; i++) w.Step(new InputFrame(b));
    }

    /// <summary>Steps until the predicate holds; returns the ticks taken, or -1 after <paramref name="max"/>.</summary>
    public static int Until(World w, Buttons b, Func<World, bool> done, int max = 600)
    {
        for (int i = 1; i <= max; i++)
        {
            w.Step(new InputFrame(b));
            if (done(w)) return i;
        }
        return -1;
    }

    /// <summary>Highest climb of the feet above the starting floor (px) while the given input runs.</summary>
    public static double JumpHeightPx(Func<int, Buttons> inputAt, Tuning? t = null)
    {
        var w = Make(tuning: t);
        int startY = w.Player.Y, best = 0;
        for (int i = 0; i < 200; i++)
        {
            w.Step(new InputFrame(inputAt(i)));
            best = Math.Max(best, startY - w.Player.Y);
            if (i > 2 && w.Player.Grounded) break;
        }
        return best / (double)Fx.One;
    }
}
