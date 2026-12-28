using Redline.Sim;
using Xunit;
using static Redline.Sim.Tests.TestWorlds;

namespace Redline.Sim.Tests;

/// <summary>Piton's controller against the GDD feel specification (section 9.2).</summary>
public class MovementTests
{
    private static readonly Tuning T = new();

    [Fact]
    public void RunStartsAndStopsInstantly()
    {
        var w = Make();
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Right));
        Assert.Equal(T.RunSpeed, w.Player.X - x0);
        Hold(w, Buttons.Right, 29);
        Assert.Equal(30 * T.RunSpeed, w.Player.X - x0);
        int x1 = w.Player.X;
        w.Step(InputFrame.Idle);
        Assert.Equal(x1, w.Player.X);
        Assert.Equal(PlayerState.Idle, w.Player.State);
    }

    [Fact]
    public void RunSpeedIsAboutFiveAndAHalfTilesPerSecond()
    {
        double tilesPerSecond = T.RunSpeed * World.SimHz / (double)Fx.Tile;
        Assert.InRange(tilesPerSecond, 5.0, 6.0);
    }

    [Fact]
    public void FullJumpRisesAboutThreeTiles()
    {
        double h = JumpHeightPx(_ => Buttons.Jump);
        Assert.InRange(h, 48, 56);
    }

    [Fact]
    public void ReleasingJumpCutsTheJump()
    {
        double tap = JumpHeightPx(i => i == 0 ? Buttons.Jump : Buttons.None);
        double medium = JumpHeightPx(i => i < 8 ? Buttons.Jump : Buttons.None);
        double full = JumpHeightPx(_ => Buttons.Jump);
        Assert.True(tap < 12, $"tap {tap}");
        Assert.True(tap < medium && medium < full, $"tap {tap} medium {medium} full {full}");
    }

    [Fact]
    public void JumpActsOnTheTickItIsPressed()
    {
        var w = Make();
        int y0 = w.Player.Y;
        w.Step(new InputFrame(Buttons.Jump));
        Assert.True(w.Player.Y < y0);
        Assert.True(w.Events.HasFlag(SimEvents.Jumped));
    }

    [Fact]
    public void DashActsOnTheTickItIsPressed()
    {
        var w = Make();
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Dash));
        Assert.Equal(T.DashSpeed, w.Player.X - x0);
        Assert.Equal(PlayerState.Dash, w.Player.State);
    }

    [Fact]
    public void ShotLeavesOnTheTickItIsPressed()
    {
        var w = Make();
        w.Step(new InputFrame(Buttons.Shoot));
        Assert.Single(w.Projectiles);
        Assert.True(w.Events.HasFlag(SimEvents.Shot));
    }

    [Fact]
    public void HeldDashLastsDashFramesAtDashSpeed()
    {
        var w = Make();
        int x0 = w.Player.X;
        int ticks = Until(w, Buttons.Dash, x => x.Player.State != PlayerState.Dash);
        Assert.Equal(T.DashFrames + 1, ticks);
        Assert.Equal(T.DashFrames * T.DashSpeed, w.Player.X - x0);
        double tilesPerSecond = T.DashSpeed * World.SimHz / (double)Fx.Tile;
        Assert.InRange(tilesPerSecond, 12.0, 14.0);
    }

    [Fact]
    public void ReleasingDashEndsItEarly()
    {
        var w = Make();
        Hold(w, Buttons.Dash, 5);
        w.Step(InputFrame.Idle);
        Assert.NotEqual(PlayerState.Dash, w.Player.State);
    }

    [Fact]
    public void DashJumpKeepsDashSpeedInTheAir()
    {
        var w = Make();
        Hold(w, Buttons.Dash | Buttons.Right, 4);
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Dash | Buttons.Right | Buttons.Jump));
        int airTicks = Until(w, Buttons.Right | Buttons.Jump, x => x.Player.Grounded);
        int dashJumpDist = w.Player.X - x0;
        Assert.Equal((airTicks + 1) * T.DashSpeed, dashJumpDist);

        var r = Make();
        int r0 = r.Player.X;
        r.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        Until(r, Buttons.Right | Buttons.Jump, x => x.Player.Grounded);
        Assert.True(dashJumpDist > 2 * (r.Player.X - r0));
    }

    [Fact]
    public void DashJumpSpeedEndsOnLanding()
    {
        var w = Make();
        Hold(w, Buttons.Dash | Buttons.Right, 2);
        w.Step(new InputFrame(Buttons.Dash | Buttons.Right | Buttons.Jump));
        Until(w, Buttons.Right, x => x.Player.Grounded);
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Right));
        Assert.Equal(T.RunSpeed, w.Player.X - x0);
    }

    [Fact]
    public void AirControlIsFullAndInstant()
    {
        var w = Make();
        w.Step(new InputFrame(Buttons.Jump | Buttons.Right));
        Hold(w, Buttons.Jump | Buttons.Right, 5);
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Jump | Buttons.Left));
        Assert.Equal(-T.RunSpeed, w.Player.X - x0);
    }

    private static Level Ledge() => Flat(l => l.Fill(20, FloorRow, 58, 29, Tile.Empty));

    /// <summary>Walks off the ledge at tile 20 and presses jump <paramref name="lateBy"/> ticks after leaving it.</summary>
    private static bool CoyoteJump(int lateBy)
    {
        var w = Make(Ledge());
        Until(w, Buttons.Right, x => !x.Player.Grounded);
        Hold(w, Buttons.Right, lateBy - 1);
        w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        return w.Events.HasFlag(SimEvents.Jumped);
    }

    [Fact]
    public void CoyoteTimeIsFiveFrames()
    {
        for (int late = 1; late <= T.CoyoteFrames; late++) Assert.True(CoyoteJump(late), $"late by {late}");
        Assert.False(CoyoteJump(T.CoyoteFrames + 1));
    }

    /// <summary>
    /// Lands from a full jump and taps jump <paramref name="early"/> ticks before the first tick a grounded jump is
    /// possible. Returns true if Piton jumps again without another press.
    /// </summary>
    private static bool BufferedJump(int early)
    {
        var probe = Make();
        probe.Step(new InputFrame(Buttons.Jump));
        int landTick = 1 + Until(probe, Buttons.Jump, x => x.Player.Grounded);
        int pressTick = landTick + 1 - early;

        var w = Make();
        w.Step(new InputFrame(Buttons.Jump));
        Hold(w, Buttons.Jump, pressTick - 3);
        Hold(w, Buttons.None, 1);
        for (int i = 0; i < early + 2; i++)
        {
            w.Step(new InputFrame(Buttons.Jump));
            if (w.Events.HasFlag(SimEvents.Jumped)) return true;
        }
        return false;
    }

    [Fact]
    public void JumpBufferIsSixFrames()
    {
        for (int early = 0; early <= T.JumpBufferFrames; early++) Assert.True(BufferedJump(early), $"early by {early}");
        Assert.False(BufferedJump(T.JumpBufferFrames + 1));
    }

    private static Level Wall() => Flat(l => l.Fill(20, 5, 21, FloorRow - 1, Tile.Solid));

    /// <summary>Jumps up against the wall at tile 20 and holds toward it until the slide starts.</summary>
    private static World SlidingOnWall()
    {
        var w = Make(Wall());
        Until(w, Buttons.Right, x => TileCollision.WallWithin(x.Level, x.Player.Box, 1, 1));
        w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        Until(w, Buttons.Right | Buttons.Jump, x => x.Player.State == PlayerState.WallSlide);
        return w;
    }

    [Fact]
    public void WallSlideSticksThenSlidesAtAThirdOfFallSpeed()
    {
        var w = SlidingOnWall();
        int y = w.Player.Y;
        for (int i = 1; i < T.WallStickFrames; i++)
        {
            w.Step(new InputFrame(Buttons.Right));
            Assert.Equal(y, w.Player.Y);
        }
        w.Step(new InputFrame(Buttons.Right));
        w.Step(new InputFrame(Buttons.Right));
        Assert.Equal(T.WallSlideSpeed, w.Player.Vy);
        Assert.InRange(T.WallSlideSpeed * 3, T.MaxFallSpeed * 9 / 10, T.MaxFallSpeed * 11 / 10);
    }

    [Fact]
    public void LettingGoOfTheWallStopsTheSlide()
    {
        var w = SlidingOnWall();
        w.Step(InputFrame.Idle);
        Assert.Equal(PlayerState.Fall, w.Player.State);
    }

    [Fact]
    public void WallJumpKicksAwayWithLockedHorizontalMovement()
    {
        var w = SlidingOnWall();
        Hold(w, Buttons.Right, 6);
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        Assert.True(w.Events.HasFlag(SimEvents.WallJumped));
        Assert.Equal(-T.WallJumpSpeed + 0, w.Player.Vy);
        for (int i = 1; i < T.WallKickFrames; i++) w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        Assert.Equal(-T.WallKickFrames * T.RunSpeed, w.Player.X - x0);
        int x1 = w.Player.X;
        w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        Assert.Equal(T.RunSpeed, w.Player.X - x1);
    }

    [Fact]
    public void DashWallJumpKicksOffAtDashSpeed()
    {
        var w = SlidingOnWall();
        Hold(w, Buttons.Right, 6);
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Right | Buttons.Jump | Buttons.Dash));
        Assert.Equal(-T.DashSpeed, w.Player.X - x0);
    }

    [Fact]
    public void RepeatedWallJumpsClimbASingleWall()
    {
        var w = SlidingOnWall();
        Hold(w, Buttons.Right, 1);
        int startY = w.Player.Y;
        for (int kick = 0; kick < 6; kick++)
        {
            w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
            Assert.True(w.Events.HasFlag(SimEvents.WallJumped), $"kick {kick}");
            Until(w, Buttons.Right | Buttons.Jump, x => TileCollision.WallWithin(x.Level, x.Player.Box, 1, 1) && x.Player.KickTimer == 0, 60);
            Hold(w, Buttons.Right, 1);
        }
        Assert.True(startY - w.Player.Y > 6 * Fx.Tile, $"climbed {(startY - w.Player.Y) / 256} px");
    }

    [Fact]
    public void OneWayPlatformsCanBeJumpedThroughAndStoodOn()
    {
        var w = Make(Flat(l => l.Fill(8, FloorRow - 3, 12, FloorRow - 3, Tile.OneWay)));
        w.Step(new InputFrame(Buttons.Jump));
        Until(w, Buttons.Jump, x => x.Player.Grounded);
        Assert.Equal((FloorRow - 3) * Fx.Tile, w.Player.Y);
    }

    [Fact]
    public void SolidCeilingStopsTheJump()
    {
        var w = Make(Flat(l => l.Fill(5, FloorRow - 4, 15, FloorRow - 4, Tile.Solid)));
        int highest = int.MaxValue;
        for (int i = 0; i < 40; i++)
        {
            w.Step(new InputFrame(Buttons.Jump));
            highest = Math.Min(highest, w.Player.Box.Top);
        }
        Assert.Equal((FloorRow - 3) * Fx.Tile, highest);
    }

    [Fact]
    public void FallingAtTerminalSpeedNeverTunnelsThroughAOneWayPlatform()
    {
        var l = Flat(x => x.Fill(5, 20, 15, 20, Tile.OneWay));
        l.Start = FxVec.FromPx(10 * 16, 16);
        var w = new World(l, new Tuning());
        Until(w, Buttons.None, x => x.Player.Grounded, 300);
        Assert.Equal(20 * Fx.Tile, w.Player.Y);
    }
}
