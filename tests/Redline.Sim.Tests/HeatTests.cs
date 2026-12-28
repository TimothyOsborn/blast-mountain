using Redline.Sim;
using Xunit;
using static Redline.Sim.Tests.TestWorlds;

namespace Redline.Sim.Tests;

/// <summary>Redline heat blaster: gauge, red band, overheat, vent timing, recoil and temporary-upgrade loss.</summary>
public class HeatTests
{
    private static readonly Tuning T = new();

    /// <summary>Fires one shot and releases, waiting out the cooldown.</summary>
    private static void Fire(World w)
    {
        w.Step(new InputFrame(Buttons.Shoot));
        Hold(w, Buttons.None, T.ShotCooldown);
    }

    private static void HeatTo(World w, int heat)
    {
        while (w.Arsenal.Heat.Heat < heat && !w.Arsenal.Heat.Locked)
            Fire(w);
    }

    [Fact]
    public void EachShotAddsHeatAndHeatCoolsAfterTheDelay()
    {
        var w = Make();
        w.Step(new InputFrame(Buttons.Shoot));
        Assert.Equal(T.HeatPerShot, w.Arsenal.Heat.Heat);
        Hold(w, Buttons.None, T.CoolDelay);
        Assert.Equal(T.HeatPerShot, w.Arsenal.Heat.Heat);
        Hold(w, Buttons.None, 10);
        Assert.Equal(T.HeatPerShot - 10 * T.CoolPerTick, w.Arsenal.Heat.Heat);
    }

    [Fact]
    public void CoolPelletsHaveNoRecoilAndStopAtThreeOnScreen()
    {
        var w = Make();
        int x0 = w.Player.X;
        int most = 0;
        for (int i = 0; i < 40 && w.Arsenal.Heat.Heat < T.RedBandStart; i++)
        {
            w.Step(new InputFrame(i % (T.ShotCooldown + 1) == 0 ? Buttons.Shoot : Buttons.None));
            most = Math.Max(most, w.CountPellets());
            Assert.Equal(x0, w.Player.X);
        }
        Assert.Equal(T.ShotMaxOnScreen, most);
        Assert.All(w.Projectiles.Where(p => p.Kind == ProjectileKind.Pellet), p => Assert.False(p.Pierce));
    }

    [Fact]
    public void RedBandShotsAreHeavyPiercingAndRecoilHalfATile()
    {
        var w = Make();
        HeatTo(w, T.RedBandStart);
        Assert.True(w.Arsenal.Heat.InRed(T));
        int x0 = w.Player.X;
        w.Step(new InputFrame(Buttons.Shoot));
        var shot = Assert.Single(w.Projectiles, p => p.Kind == ProjectileKind.Heavy);
        Assert.True(shot.Pierce);
        Assert.Equal(T.HeavyDamage, shot.Damage);
        Assert.Equal(x0 - Fx.Px(T.RecoilPx), w.Player.X);
        Assert.True(w.Player.Grounded);
    }

    [Fact]
    public void AirRecoilHopsAndPushesBack()
    {
        var w = Make();
        HeatTo(w, T.RedBandStart);
        w.Step(new InputFrame(Buttons.Jump));
        Hold(w, Buttons.Jump, 4);
        Assert.False(w.Player.Grounded);
        int x0 = w.Player.X, y0 = w.Player.Y;
        w.Step(new InputFrame(Buttons.Jump | Buttons.Shoot));
        Assert.Equal(x0 - Fx.Px(T.RecoilPx), w.Player.X);
        Assert.True(w.Player.Y < y0, "air recoil should hop");
        Assert.Equal(-T.RecoilHopSpeed, w.Player.Vy);
    }

    [Fact]
    public void OverheatLocksTheBlasterForAboutNinetyFramesWithNoShotAndNoRecoil()
    {
        var w = Make();
        while (!w.Arsenal.Heat.Locked)
        {
            w.Step(new InputFrame(Buttons.Shoot));
            if (!w.Arsenal.Heat.Locked) Hold(w, Buttons.None, T.ShotCooldown);
        }
        Assert.InRange(T.OverheatFrames, 85, 95);
        Assert.Equal(T.OverheatFrames, w.Arsenal.Heat.Overheat);
        int x0 = w.Player.X;
        int shots = w.Projectiles.Count;
        w.Step(new InputFrame(Buttons.Shoot));
        Assert.Equal(shots, w.Projectiles.Count);
        Assert.Equal(x0, w.Player.X);
        Assert.True(w.Arsenal.Heat.Locked);
        int ticks = Until(w, Buttons.None, x => !x.Arsenal.Heat.Locked, T.OverheatFrames + 2);
        Assert.Equal(T.OverheatFrames - 1, ticks);
        Assert.Equal(0, w.Arsenal.Heat.Heat);
    }

    [Fact]
    public void VentOutsideThePerfectWindowDumpsHeatWithNoBlast()
    {
        var w = Make();
        Fire(w);
        Fire(w);
        Assert.True(w.Arsenal.Heat.Heat > 0);
        Assert.False(w.Arsenal.Heat.InPerfectWindow(T));
        w.Step(new InputFrame(Buttons.Vent));
        Assert.Equal(0, w.Arsenal.Heat.Heat);
        Assert.DoesNotContain(w.Projectiles, p => p.Kind == ProjectileKind.VentBlast);
        Assert.True(w.Events.HasFlag(SimEvents.Vent));
        Assert.False(w.Events.HasFlag(SimEvents.PerfectVent));
    }

    [Fact]
    public void PerfectVentFiresAShortRangeBlast()
    {
        var w = Make();
        HeatTo(w, T.PerfectVentStart);
        Assert.True(w.Arsenal.Heat.InPerfectWindow(T));
        w.Step(new InputFrame(Buttons.Vent));
        var blast = Assert.Single(w.Projectiles, p => p.Kind == ProjectileKind.VentBlast);
        Assert.Equal(T.VentBlastDamage, blast.Damage);
        Assert.True(blast.Pierce);
        Assert.Equal(0, w.Arsenal.Heat.Heat);
        Assert.True(w.Events.HasFlag(SimEvents.PerfectVent));
    }

    [Fact]
    public void VentDuringOverheatDoesNothing()
    {
        var w = Make();
        while (!w.Arsenal.Heat.Locked)
        {
            w.Step(new InputFrame(Buttons.Shoot));
            if (!w.Arsenal.Heat.Locked) Hold(w, Buttons.None, T.ShotCooldown);
        }
        int left = w.Arsenal.Heat.Overheat;
        w.Step(new InputFrame(Buttons.Vent));
        Assert.True(w.Arsenal.Heat.Locked);
        Assert.Equal(left - 1, w.Arsenal.Heat.Overheat);
        Assert.DoesNotContain(w.Projectiles, p => p.Kind == ProjectileKind.VentBlast);
    }

    [Fact]
    public void CoolantIsStoredOnPickupAndUsedOnlyWithTheCoolantButton()
    {
        var level = Flat(l => l.Spawns.Add(new Spawn(SpawnKind.Coolant, 12 * 16, FloorRow * 16)));
        var w = Make(level);
        w.Step(new InputFrame(Buttons.Shoot));
        int heat = w.Arsenal.Heat.Heat;
        Assert.True(Until(w, Buttons.Right, x => x.Arsenal.Heat.CoolantStored, 40) > 0);
        Assert.True(w.Arsenal.Heat.Heat > 0 && w.Arsenal.Heat.Heat <= heat);
        w.Step(new InputFrame(Buttons.Coolant));
        Assert.False(w.Arsenal.Heat.CoolantStored);
        Assert.Equal(0, w.Arsenal.Heat.Heat);
        Assert.True(w.Events.HasFlag(SimEvents.CoolantUsed));
    }

    [Fact]
    public void OverclockGivesRedBandShotsAndBlocksOverheat()
    {
        var level = Flat(l => l.Spawns.Add(new Spawn(SpawnKind.Overclock, 12 * 16, FloorRow * 16)));
        var w = Make(level);
        Hold(w, Buttons.Right, 40);
        Assert.True(w.Arsenal.Heat.Overclock > 0);
        Assert.InRange(T.OverclockFrames, 540, 660);
        w.Step(new InputFrame(Buttons.Shoot));
        var shot = Assert.Single(w.Projectiles);
        Assert.Equal(ProjectileKind.Heavy, shot.Kind);
        for (int i = 0; i < 20; i++) Fire(w);
        Assert.False(w.Arsenal.Heat.Locked);
    }

    [Fact]
    public void HotStreakBuildsOnKillsAndIsLostOnAHit()
    {
        var level = Flat(l => l.Spawns.Add(new Spawn(SpawnKind.Walker, 16 * 16, FloorRow * 16, -1, 14 * 16, 20 * 16)));
        var w = Make(level);
        var walker = w.Enemies.OfType<Walker>().Single();
        walker.TakeHit(w, 99);
        w.OnEnemyKilled();
        Assert.Equal(1, w.Arsenal.Heat.Streak);
        w.Player.Hurt(w, 1, w.Player.X - Fx.Px(8));
        Assert.Equal(0, w.Arsenal.Heat.Streak);
    }

    [Fact]
    public void TemporaryUpgradesAreLostOnDeathAndWhenFallingBelowTheirBelay()
    {
        var level = Flat(l =>
        {
            l.Spawns.Add(new Spawn(SpawnKind.Belay, 10 * 16, FloorRow * 16));
            l.Spawns.Add(new Spawn(SpawnKind.Overclock, 12 * 16, FloorRow * 16));
            l.Spawns.Add(new Spawn(SpawnKind.Coolant, 14 * 16, FloorRow * 16));
            l.Fill(20, FloorRow, 22, FloorRow + 1, Tile.Empty);
        });
        var w = new World(level, new Tuning());
        Hold(w, Buttons.None, 2);
        Hold(w, Buttons.Right, 50);
        Assert.True(w.Arsenal.Heat.Overclock > 0);
        Assert.True(w.Arsenal.Heat.CoolantStored);

        // Drop into the pit: feet fall below the belay the pickups were tied to.
        Hold(w, Buttons.Right, 80);
        Assert.True(w.Player.Y > FloorY + Fx.Px(24));
        Assert.Equal(0, w.Arsenal.Heat.Overclock);
        Assert.False(w.Arsenal.Heat.CoolantStored);

        var again = new World(level, new Tuning());
        Hold(again, Buttons.None, 2);
        Hold(again, Buttons.Right, 50);
        Assert.True(again.Arsenal.Heat.CoolantStored);
        again.Player.Die(again);
        Until(again, Buttons.None, x => !x.Player.Dead);
        Assert.False(again.Arsenal.Heat.CoolantStored);
        Assert.Equal(0, again.Arsenal.Heat.Overclock);
        Assert.Equal(0, again.Arsenal.Heat.Streak);
    }

    [Fact]
    public void HeatStateIsPartOfTheReplayHash()
    {
        var a = Make();
        var b = Make();
        a.Step(new InputFrame(Buttons.Shoot));
        b.Step(InputFrame.Idle);
        Assert.NotEqual(a.ComputeStateHash(), b.ComputeStateHash());
    }
}
