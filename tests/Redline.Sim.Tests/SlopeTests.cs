using Redline.Sim;
using Xunit;
using static Redline.Sim.Tests.TestWorlds;

namespace Redline.Sim.Tests;

/// <summary>45 and 22.5 degree slope tiles: the feet follow the surface without bumps, stops or airborne ticks.</summary>
public class SlopeTests
{
    private static readonly Tuning T = new();

    /// <summary>
    /// Floor top at row 25. A 45 degree hill (x 14-21, plateau x 16-19 two tiles up), a 22.5 degree hill
    /// (x 30-35, plateau x 32-33 one tile up) and a 45 degree V valley one tile deep (x 40-41).
    /// </summary>
    private static Level Hills() => Flat(l =>
    {
        l.Set(14, 24, Tile.SlopeUp);
        l.Set(15, 23, Tile.SlopeUp);
        l.Fill(15, 24, 20, 24, Tile.Solid);
        l.Fill(16, 23, 19, 23, Tile.Solid);
        l.Set(20, 23, Tile.SlopeDown);
        l.Set(21, 24, Tile.SlopeDown);

        l.Set(30, 24, Tile.GentleUpLow);
        l.Set(31, 24, Tile.GentleUpHigh);
        l.Fill(32, 24, 33, 24, Tile.Solid);
        l.Set(34, 24, Tile.GentleDownHigh);
        l.Set(35, 24, Tile.GentleDownLow);

        l.Set(40, 25, Tile.SlopeDown);
        l.Set(41, 25, Tile.SlopeUp);
    });

    private static int Px(int px) => Fx.Px(px);

    /// <summary>Runs right from tile 10 to tile 46, checking every tick.</summary>
    [Fact]
    public void RunningOverEveryHillNeverStopsOrLeavesTheGround()
    {
        var w = Make(Hills());
        int highest = w.Player.Y, lowest = w.Player.Y;
        for (int i = 0; i < 400 && w.Player.X < 46 * Fx.Tile; i++)
        {
            int x0 = w.Player.X;
            w.Step(new InputFrame(Buttons.Right));
            Assert.True(w.Player.Grounded, $"airborne at tick {i}, x {w.Player.X / Fx.One}");
            Assert.Equal(T.RunSpeed, w.Player.X - x0);
            highest = Math.Min(highest, w.Player.Y);
            lowest = Math.Max(lowest, w.Player.Y);
        }
        Assert.True(w.Player.X >= 46 * Fx.Tile, "did not get past the valley");
        Assert.Equal(23 * Fx.Tile, highest);
        Assert.InRange(lowest, 26 * Fx.Tile - T.RunSpeed, 26 * Fx.Tile);
        Assert.Equal(FloorY, w.Player.Y);
    }

    [Fact]
    public void RunningLeftOverEveryHillNeverStopsOrLeavesTheGround()
    {
        var level = Hills();
        level.Start = FxVec.FromPx(46 * 16, FloorRow * 16);
        var w = Make(level);
        for (int i = 0; i < 400 && w.Player.X > 10 * Fx.Tile; i++)
        {
            int x0 = w.Player.X;
            w.Step(new InputFrame(Buttons.Left));
            Assert.True(w.Player.Grounded, $"airborne at tick {i}, x {w.Player.X / Fx.One}");
            Assert.Equal(-T.RunSpeed, w.Player.X - x0);
        }
        Assert.True(w.Player.X <= 10 * Fx.Tile);
    }

    [Theory]
    [InlineData(14 * 16 + 4)]
    [InlineData(14 * 16 + 12)]
    [InlineData(15 * 16 + 8)]
    [InlineData(30 * 16 + 8)]
    [InlineData(35 * 16 + 3)]
    [InlineData(40 * 16 + 8)]
    public void FeetStandOnTheSurface(int xPx)
    {
        var level = Hills();
        var w = Make(level);
        w.Player.X = Px(xPx);
        w.Player.Y = 20 * Fx.Tile;
        Assert.True(Until(w, Buttons.None, x => x.Player.Grounded) > 0);
        Hold(w, Buttons.None, 10);
        Assert.Equal(SurfaceAt(level, Px(xPx)), w.Player.Y);
        Assert.True(w.Player.OnSlope);
        Assert.Equal(Px(xPx), w.Player.X);
        Assert.Equal(PlayerState.Idle, w.Player.State);
    }

    [Fact]
    public void DashingUpTheHillStaysGroundedAndKeepsDashSpeed()
    {
        var w = Make(Hills());
        w.Player.X = Px(12 * 16);
        w.Step(new InputFrame(Buttons.Right | Buttons.Dash));
        for (int i = 0; i < 25; i++)
        {
            w.Step(new InputFrame(Buttons.Right | Buttons.Dash));
            Assert.True(w.Player.Grounded, $"airborne at dash tick {i}");
            Assert.True(w.Player.Dashing, $"dash stopped at tick {i}");
            Assert.Equal(T.DashSpeed, w.Player.Vx);
        }
        Assert.True(w.Player.X > 16 * Fx.Tile);
        Assert.Equal(23 * Fx.Tile, w.Player.Y);
    }

    [Fact]
    public void JumpingFromASlopeWorksAndLandsBackOnIt()
    {
        var level = Hills();
        var w = Make(level);
        w.Player.X = Px(14 * 16 + 8);
        Hold(w, Buttons.None, 5);
        int y0 = w.Player.Y;
        w.Step(new InputFrame(Buttons.Jump));
        Assert.True(w.Player.Y < y0);
        Assert.False(w.Player.Grounded);
        Assert.True(Until(w, Buttons.Jump, x => x.Player.Grounded) > 0);
        Assert.Equal(y0, w.Player.Y);
    }

    [Fact]
    public void ShotsStopAtTheSlopeSurface()
    {
        var level = Hills();
        int x = Px(14 * 16 + 4);
        int surface = SurfaceAt(level, x);
        Assert.False(TileCollision.SolidAt(level, x, surface - 1));
        Assert.True(TileCollision.SolidAt(level, x, surface));
    }

    [Fact]
    public void SlopePiecesMeetWithoutSteps()
    {
        Assert.Equal(Fx.Tile, Tiles.SlopeDepth(Tile.GentleUpLow, 0));
        Assert.Equal(Fx.Tile / 2, Tiles.SlopeDepth(Tile.GentleUpHigh, 0));
        Assert.Equal(Fx.Tile / 2, Tiles.SlopeDepth(Tile.GentleDownLow, 0));
        Assert.Equal(0, Tiles.SlopeDepth(Tile.GentleDownHigh, 0));
        Assert.Equal(Fx.Tile - 1, Tiles.SlopeDepth(Tile.SlopeDown, Fx.Tile - 1));
        Assert.Equal(1, Tiles.SlopeDepth(Tile.SlopeUp, Fx.Tile - 1));
    }

    [Fact]
    public void FlatGroundIsUnchanged()
    {
        var w = Make();
        Hold(w, Buttons.Right, 60);
        Assert.True(w.Player.Grounded);
        Assert.False(w.Player.OnSlope);
        Assert.Equal(FloorY, w.Player.Y);
    }

    private static int SurfaceAt(Level level, int x)
    {
        int cx = x >> 12;
        for (int r = 0; r < level.Height; r++)
        {
            var t = level.At(cx, r);
            if (Tiles.IsSlope(t)) return r * Fx.Tile + Tiles.SlopeDepth(t, x & (Fx.Tile - 1));
        }
        throw new InvalidOperationException("no slope in that column");
    }
}
