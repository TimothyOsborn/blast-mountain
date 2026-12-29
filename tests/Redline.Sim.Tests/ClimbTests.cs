using Redline.Sim;
using Xunit;
using static Redline.Sim.Tests.TestWorlds;

namespace Redline.Sim.Tests;

/// <summary>The playable climb greybox and the belay failure rules it depends on.</summary>
public class ClimbTests
{
    [Fact]
    public void ClimbHasCampSpineJunctionSpurAndBossGate()
    {
        var level = Climb.Build();
        Assert.Equal(Climb.LevelId, level.Id);
        Assert.Equal(
            new[] { "Base Camp", "Spine low", "Spine high", "Junction", "Spur mouth", "Precision", "Combat", "Boss gate", "Spur shaft", "Catch" },
            level.Rooms.Select(r => r.Name));
        Assert.Equal(3, level.Spawns.Count(s => s.Kind == SpawnKind.Belay));
        Assert.Contains(level.Spawns, s => s.Kind == SpawnKind.Walker);
        Assert.Contains(level.Spawns, s => s.Kind == SpawnKind.Turret);
        Assert.Contains(level.Spawns, s => s.Kind == SpawnKind.Flyer);
        Assert.Contains(level.Spawns, s => s.Kind == SpawnKind.Boss);
        Assert.DoesNotContain(level.ToAscii(), c => c == '^');
    }

    [Fact]
    public void CampBelayLightsAtTheStart()
    {
        var w = new World(Climb.Build(), new Tuning());
        Assert.True(w.IsBelayLit(0));
        Assert.False(w.IsBelayLit(1));
        Assert.Equal(0, w.LitBelay);
    }

    [Fact]
    public void JunctionBelayLightsOnTouchAndGoesDarkWhenYouFallBelowIt()
    {
        var w = new World(Climb.Build(), new Tuning());
        w.Player.X = 8 * Fx.Tile;
        w.Player.Y = Climb.JunctionFloor * Fx.Tile;
        w.Step(InputFrame.Idle);
        Assert.True(w.IsBelayLit(1));
        Assert.Equal(1, w.LitBelay);

        w.Player.Y = Climb.JunctionFloor * Fx.Tile + Fx.Px(25);
        w.Step(InputFrame.Idle);
        Assert.False(w.IsBelayLit(1));
        Assert.True(w.IsBelayLit(0));
        Assert.Equal(0, w.LitBelay);
        Assert.True(w.Events.HasFlag(SimEvents.BelayLost));
    }

    [Fact]
    public void DeathRespawnsAtTheHighestLitBelayWithFullHpAndResetsEnemies()
    {
        var w = new World(Climb.Build(), new Tuning());
        w.Player.X = 8 * Fx.Tile;
        w.Player.Y = Climb.JunctionFloor * Fx.Tile;
        w.Step(InputFrame.Idle);
        var walker = w.Enemies.OfType<Walker>().Single();
        walker.TakeHit(w, 99);
        Assert.False(walker.Alive);

        w.Player.Hurt(w, 8, 0);
        Assert.True(w.Player.Dead);
        Until(w, Buttons.None, x => !x.Player.Dead);
        Assert.Equal(8 * Fx.Tile, w.Player.X);
        Assert.Equal(Climb.JunctionFloor * Fx.Tile, w.Player.Y);
        Assert.Equal(w.Tuning.MaxHp, w.Player.Hp);
        Assert.True(walker.Alive);
        Assert.True(w.IsBelayLit(1));
    }

    [Fact]
    public void AFallDealsNoDamage()
    {
        var w = new World(Climb.Build(), new Tuning());
        int hp = w.Player.Hp;
        w.Player.X = 34 * Fx.Tile;
        w.Player.Y = 120 * Fx.Tile;
        w.Player.Grounded = false;
        Until(w, Buttons.None, x => x.Player.Grounded, 240);
        Assert.Equal(hp, w.Player.Hp);
        Assert.Equal(0, w.Player.Deaths);
        Assert.Equal(Climb.CampFloor * Fx.Tile, w.Player.Y);
    }

    [Fact]
    public void ClimbAscentReplayReachesTheBossAndBeatsIt()
    {
        var path = Path.Combine(ReplayRegressionTests.ReplaysDir, "climb-ascent.rpl");
        var w = ReplayPlayer.Run(Replay.Load(path));
        Assert.Equal(Climb.LevelId, w.Level.Id);
        Assert.Equal(1, w.BossDefeats);
        Assert.Equal(0, w.Player.Deaths);
        Assert.Equal(0, w.Player.HitsTaken);
        Assert.Equal(3, w.EnemiesKilled);
        Assert.True(w.Player.DoubleJump);
        Assert.True(w.ScrapBroken && w.Finished);
        Assert.IsType<PlowCharge>(w.Arsenal.Current);
        Assert.True(w.IsBelayLit(2));
    }

    private static World At(int x, int y)
    {
        var l = Climb.Build();
        l.Start = FxVec.FromPx(x * 16, y * 16);
        return Make(l);
    }

    [Theory]
    [InlineData(Buttons.Left)]
    [InlineData(Buttons.Right)]
    public void BothShelfEndsHaveAShortCatch(Buttons direction)
    {
        var w = At(11, 131);
        Assert.True(Until(w, direction, world => !world.Player.Grounded) > 0);
        Assert.True(Until(w, direction, world => world.Player.Grounded) > 0);
        Assert.Equal(134 * Fx.Tile, w.Player.Y);
    }

    [Fact]
    public void WalkingThroughTheJunctionHoleDarkensItOnTheFirstStepBelow()
    {
        var w = At(8, 91);
        Assert.True(w.IsBelayLit(1));
        Hold(w, Buttons.Right, 58);
        Assert.Equal(92 * Fx.Tile, w.Player.Y);
        Assert.False(w.IsBelayLit(1));
    }

    [Fact]
    public void DoubleJumpIsOncePerAirtimeAndPermanentButSuppliesRefill()
    {
        var w = At(21, 91);
        Assert.True(w.Player.DoubleJump);
        Hold(w, Buttons.Jump, 18);
        Hold(w, Buttons.None, 1);
        Hold(w, Buttons.Jump, 1);
        Assert.True(w.Player.AirJumpUsed);
        Assert.Equal(-w.Tuning.JumpSpeed, w.Player.Vy);
        Hold(w, Buttons.None, 1);
        Hold(w, Buttons.Jump, 1);
        Assert.False(w.Events.HasFlag(SimEvents.Jumped));
        foreach (var pickup in w.Pickups) pickup.Taken = true;
        w.RespawnPlayer();
        Assert.True(w.Player.DoubleJump);
        Assert.False(w.Player.AirJumpUsed);
        Assert.All(w.Pickups, p => Assert.Equal(p.Kind == SpawnKind.DoubleJump, p.Taken));
    }

    [Fact]
    public void SafeGateWaitsForCommitThenDropsTelegraphedWreck()
    {
        var w = At(68, 19);
        Hold(w, Buttons.None, 600);
        Assert.Equal(0, w.Player.HitsTaken);
        Assert.Equal(Boss.Dormant, w.Boss!.State);
        Hold(w, Buttons.Left, 35);
        Assert.True(w.Boss.Active);
        Assert.Equal(Tile.Solid, w.Level.At(72, 19));
        w.Boss.State = Boss.Ready;
        w.Boss.Attacks = 2;
        w.Boss.Timer = 1;
        Hold(w, Buttons.None, 1);
        Assert.Equal(Boss.VolleyWindup, w.Boss.State);
        int target = w.Player.X;
        Hold(w, Buttons.Right, w.Tuning.BossTelegraph);
        Assert.Equal(target, w.CarX);
        Assert.True(Until(w, Buttons.None, x => x.PileTile > 0) > 0);
        Assert.Equal(Tile.OneWay, w.Level.At(w.PileTile, 17));
        Assert.Equal(0, w.Player.HitsTaken);
    }

    [Fact]
    public void BothWavesMustClearBeforeGateOpens()
    {
        var w = At(68, 42);
        Assert.Equal(1, w.Wave);
        Assert.Equal(Tile.Solid, w.Level.At(73, 42));
        Assert.Equal(Tile.Solid, w.Level.At(73, 23));
        var flyer = w.Enemies.OfType<Flyer>().Single();
        Assert.False(flyer.Alive);
        foreach (var e in w.Enemies.Where(e => e.Room == 6 && e.Alive)) e.TakeHit(w, 99);
        Hold(w, Buttons.None, 1);
        Assert.Equal(2, w.Wave);
        Assert.True(flyer.Alive);
        Assert.Equal(Tile.Solid, w.Level.At(73, 23));
        flyer.TakeHit(w, 99);
        Hold(w, Buttons.None, 1);
        Assert.Equal(Tile.Empty, w.Level.At(73, 23));
    }

    [Fact]
    public void PlowSpendsSharedHeatAndArmoursTheCharge()
    {
        var w = At(63, 42);
        w.Arsenal.Weapons.Add(new PlowCharge());
        w.Arsenal.Heat.Heat = 192;
        Hold(w, Buttons.WeaponNext | Buttons.Left | Buttons.Shoot, 1);
        Assert.Equal(0, w.Arsenal.Heat.Heat);
        Assert.False(w.Player.Hurt(w, 2, 0));
        Hold(w, Buttons.None, 16);
        Assert.False(w.Enemies.OfType<Turret>().Single().Alive);
        Assert.True(w.Player.X < 60 * Fx.Tile);
    }

    [Fact]
    public void HeldFireRepeatsButHonoursCooldownAndLock()
    {
        var w = At(6, 158);
        Hold(w, Buttons.Shoot, w.Tuning.ShotCooldown);
        Assert.Single(w.Projectiles);
        Hold(w, Buttons.Shoot, 1);
        Assert.Equal(2, w.Projectiles.Count);
        w.Arsenal.Heat.OverheatAt(w.Tuning);
        Hold(w, Buttons.Shoot, 20);
        Assert.True(w.Arsenal.Heat.Locked);
        Assert.Equal(2, w.Projectiles.Count);
    }

    [Fact]
    public void HeldFireAllowsLastTickVentWithoutRefiring()
    {
        var w = At(3, 158);
        Hold(w, Buttons.Left | Buttons.Shoot, 25);
        Assert.Equal(w.Tuning.PerfectVentStart, w.Arsenal.Heat.Heat);
        Hold(w, Buttons.Shoot, 11);
        Assert.True(w.Arsenal.Heat.InPerfectWindow(w.Tuning));
        Hold(w, Buttons.Shoot | Buttons.Vent, 1);
        Assert.True(w.Events.HasFlag(SimEvents.PerfectVent));
        Assert.False(w.Events.HasFlag(SimEvents.Shot));
        Assert.Equal(0, w.Arsenal.Heat.Heat);
        Hold(w, Buttons.Shoot, 1);
        Assert.True(w.Events.HasFlag(SimEvents.Shot));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 12)]
    public void HeldWarningStillEndsInLockout(int timing, int frames)
    {
        var w = At(3, 158);
        w.Tuning.HeldVentWindow = timing;
        Hold(w, Buttons.Left | Buttons.Shoot, 25);
        Assert.Equal(frames, Until(w, Buttons.Shoot, x => x.Arsenal.Heat.Locked));
    }

    [Fact]
    public void LegacyClimbVerifiesBeforeChangingTimingOnResume()
    {
        var replay = Replay.Load(Path.Combine(ReplayRegressionTests.ReplaysDir, "climb-ascent.rpl"));
        string old = replay.Serialize().Replace("tuning HeldVentWindow 1\n", "");
        var previous = Replay.Parse(old);
        Assert.True(previous.LegacyVentTiming);
        Assert.Equal("14e75aa827316baf", ReplayPlayer.Run(previous).ComputeStateHash().ToString("x16"));
    }

    [Fact]
    public void UnsteppedTuningChangeCannotCorruptAnExistingSlot()
    {
        var path = Path.GetTempFileName();
        try
        {
            var w = new World(Climb.Build(), new Tuning());
            var recorder = new ReplayRecorder(Climb.LevelId, w.Tuning);
            recorder.Record(InputFrame.Idle);
            w.Step(InputFrame.Idle);
            recorder.SaveClimb(path, w);
            w.Tuning.HeldVentWindow = 0;
            recorder.RecordTuningChange(w.Tick, "HeldVentWindow", 0);
            recorder.SaveClimb(path, w);
            Assert.Equal(1, ReplayRecorder.ResumeClimb(path).Item1.Tuning.HeldVentWindow);
            recorder.Record(InputFrame.Idle);
            w.Step(InputFrame.Idle);
            recorder.SaveClimb(path, w);
            Assert.Equal(w.ComputeStateHash(), ReplayRecorder.ResumeClimb(path).Item1.ComputeStateHash());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ResumeAndContinueSameSlotThroughWavesAndReward()
    {
        var path = Path.GetTempFileName();
        try
        {
            var replay = Replay.Load(Path.Combine(ReplayRegressionTests.ReplaysDir, "climb-ascent.rpl"));
            var w = new World(Climb.Build(), new Tuning());
            var recorder = new ReplayRecorder(Climb.LevelId, w.Tuning);
            foreach (var input in replay.Frames)
            {
                recorder.Record(input);
                w.Step(input);
                if (w.Tick % 500 != 0 && !w.Finished) continue;
                recorder.SaveClimb(path, w);
                (w, recorder) = ReplayRecorder.ResumeClimb(path);
            }
            Assert.True(w.Finished);
            Assert.Equal(replay.Expectations["hash"], w.ComputeStateHash().ToString("x16"));
            w.RespawnPlayer();
            Assert.True(w.Finished && w.Player.DoubleJump);
            Assert.False(w.Boss!.Alive);
            Assert.Contains(w.Arsenal.Weapons, weapon => weapon is PlowCharge);
        }
        finally { File.Delete(path); }
    }
}
