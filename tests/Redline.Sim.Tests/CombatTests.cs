using Redline.Sim;
using Xunit;
using static Redline.Sim.Tests.TestWorlds;

namespace Redline.Sim.Tests;

/// <summary>HP, knockback, hazards, the weapon interface, enemies and the test boss.</summary>
public class CombatTests
{
    private static readonly Tuning T = new();

    [Fact]
    public void PitonStartsWithEightHp()
    {
        Assert.Equal(8, Make().Player.Hp);
    }

    [Fact]
    public void HitKnocksBackAboutOneAndAHalfTilesWithNoControl()
    {
        var w = Make();
        int x0 = w.Player.X;
        Assert.True(w.Player.Hurt(w, 1, x0 - Fx.Px(8)));
        Hold(w, Buttons.Left | Buttons.Jump, T.KnockbackFrames);
        int pushed = w.Player.X - x0;
        Assert.Equal(T.KnockbackFrames * T.KnockbackSpeed, pushed);
        Assert.InRange(pushed / (double)Fx.Tile, 1.3, 1.7);
        Assert.Equal(7, w.Player.Hp);
        int x1 = w.Player.X;
        w.Step(new InputFrame(Buttons.Left));
        Assert.Equal(-T.RunSpeed, w.Player.X - x1);
    }

    [Fact]
    public void InvulnerabilityLastsSeventyFiveFramesAfterTheKnockback()
    {
        var w = Make();
        w.Player.Hurt(w, 1, 0);
        Hold(w, Buttons.None, T.KnockbackFrames + T.InvulnFrames - 1);
        Assert.False(w.Player.Hurt(w, 1, 0));
        w.Step(InputFrame.Idle);
        Assert.True(w.Player.Hurt(w, 1, 0));
        Assert.Equal(6, w.Player.Hp);
    }

    [Fact]
    public void ZeroHpKillsAndRespawnsAtTheBelayWithFullHp()
    {
        var w = Make();
        int startX = w.Player.X;
        Hold(w, Buttons.Right, 20);
        w.Player.Hurt(w, 8, 0);
        Assert.True(w.Player.Dead);
        Assert.Equal(1, w.Player.Deaths);
        int ticks = Until(w, Buttons.None, x => !x.Player.Dead);
        Assert.Equal(T.RespawnFrames, ticks);
        Assert.Equal(startX, w.Player.X);
        Assert.Equal(T.MaxHp, w.Player.Hp);
    }

    [Fact]
    public void SpikesKillInstantlyEvenWithFullHp()
    {
        var w = Make(Flat(l =>
        {
            l.Fill(14, FloorRow, 16, FloorRow + 1, Tile.Empty);
            l.Fill(14, FloorRow + 2, 16, FloorRow + 2, Tile.Spike);
        }));
        Assert.True(Until(w, Buttons.Right, x => x.Player.Dead, 200) > 0);
        Assert.True(w.Events.HasFlag(SimEvents.PlayerDied));
    }

    [Fact]
    public void AtMostThreeBasicShotsAreOnScreen()
    {
        var w = Make();
        int most = 0;
        for (int i = 0; i < 60; i++)
        {
            w.Step(new InputFrame(i % 2 == 0 ? Buttons.Shoot : Buttons.None));
            most = Math.Max(most, w.Projectiles.Count);
        }
        Assert.Equal(T.ShotMaxOnScreen, most);
    }

    [Fact]
    public void ShootPressIsBufferedUntilASlotFrees()
    {
        var w = Make(tuning: new Tuning { ShotMaxOnScreen = 1, ShotCooldown = 0 });
        w.Step(new InputFrame(Buttons.Shoot));
        Until(w, Buttons.None, x => Math.Abs(x.Projectiles[0].X - x.Player.X) > Fx.Px(320));
        w.Step(new InputFrame(Buttons.Shoot));
        Assert.Single(w.Projectiles);
        int ticks = Until(w, Buttons.None, x => x.Events.HasFlag(SimEvents.Shot), T.ShotBufferFrames + 1);
        Assert.True(ticks > 0);
    }

    [Fact]
    public void WallSlidingShotsGoAwayFromTheWall()
    {
        var w = Make(Flat(l => l.Fill(20, 5, 21, FloorRow - 1, Tile.Solid)));
        Until(w, Buttons.Right, x => TileCollision.WallWithin(x.Level, x.Player.Box, 1, 1));
        w.Step(new InputFrame(Buttons.Right | Buttons.Jump));
        Until(w, Buttons.Right | Buttons.Jump, x => x.Player.State == PlayerState.WallSlide);
        w.Step(new InputFrame(Buttons.Right | Buttons.Shoot));
        Assert.True(w.Projectiles[^1].Vx < 0);
    }

    /// <summary>A stand-in for a future blaster mechanic: fires one big piercing shot on release after a hold.</summary>
    private sealed class ReleaseShot : IWeapon
    {
        public int Id => 99;
        public string Name => "Test release shot";
        public int Meter => Math.Min(256, _held * 8);
        private int _held;
        public void Reset() => _held = 0;

        public void Tick(World world, Player player, Trigger trigger, bool canFire)
        {
            if (trigger.Held) _held = trigger.HeldTicks;
            if (!trigger.Released || !canFire) return;
            if (_held >= 30)
                world.Projectiles.Add(new Projectile
                {
                    Kind = ProjectileKind.Pellet, Team = Team.Player, Source = Id, X = player.Muzzle.X, Y = player.Muzzle.Y,
                    Vx = player.AimDir * Fx.Px(5), WidthPx = 16, HeightPx = 16, Damage = 3, Pierce = true,
                });
            _held = 0;
        }

        public void AddTo(ref StateHasher h) { h.Add(Id); h.Add(_held); }
    }

    [Fact]
    public void ANewWeaponPlugsInThroughTheInterface()
    {
        var w = new World(Flat(), new Tuning(), new Arsenal(new BasicShot(), new ReleaseShot()));
        Hold(w, Buttons.None, 3);
        w.Step(new InputFrame(Buttons.WeaponNext));
        Assert.Equal(99, w.Arsenal.Current.Id);
        Hold(w, Buttons.Shoot, 40);
        Assert.Empty(w.Projectiles);
        Assert.Equal(256, w.Arsenal.Current.Meter);
        w.Step(InputFrame.Idle);
        var shot = Assert.Single(w.Projectiles);
        Assert.Equal(99, shot.Source);
        Assert.True(shot.Pierce);

        w.Step(new InputFrame(Buttons.WeaponPrev | Buttons.WeaponNext));
        Assert.Equal(1, w.Arsenal.Current.Id);
    }

    [Fact]
    public void TelegraphTuningCannotGoBelowTheFairnessContract()
    {
        foreach (var key in new[] { "WalkerTelegraph", "TurretTelegraph", "FlyerTelegraph" })
        {
            Assert.True(Tuning.TryGetParam(key, out var p));
            Assert.True(p.Min >= 20, key);
        }
        Assert.True(Tuning.TryGetParam("BossTelegraph", out var boss));
        Assert.True(boss.Min >= 30);
        var t = new Tuning();
        t.Set("BossTelegraph", 5);
        Assert.Equal(30, t.BossTelegraph);
    }

    /// <summary>Lengths (ticks) of every run of telegraphing ticks for an enemy, and what followed each.</summary>
    private static List<int> TelegraphRuns(World w, Enemy e, int ticks, Action<World>? each = null)
    {
        var runs = new List<int>();
        int run = 0;
        for (int i = 0; i < ticks; i++)
        {
            each?.Invoke(w);
            w.Step(InputFrame.Idle);
            if (e.Telegraphing) run++;
            else if (run > 0) { runs.Add(run); run = 0; }
        }
        return runs;
    }

    [Fact]
    public void EveryEnemyAttackIsTelegraphedForAtLeastTwentyFrames()
    {
        var w = new World(Gym.Build(), new Tuning());
        var walker = w.Enemies.OfType<Walker>().Single();
        var turret = w.Enemies.OfType<Turret>().Single();
        var flyer = w.Enemies.OfType<Flyer>().Single();

        void Pin(World x, int px, int py) { x.Player.X = px; x.Player.Y = py; x.Player.Invuln = 1000; x.Player.Hp = 8; }

        // Stand on the combat floor ahead of the walker, then under the flyer's path, and in the turret's line.
        var runs = TelegraphRuns(w, walker, 400, x => Pin(x, walker.X - Fx.Px(40), 19 * Fx.Tile));
        Assert.NotEmpty(runs);
        Assert.All(runs, r => Assert.True(r >= 20, $"walker {r}"));

        runs = TelegraphRuns(w, turret, 400, x => Pin(x, turret.X - Fx.Px(120), 19 * Fx.Tile));
        Assert.NotEmpty(runs);
        Assert.All(runs, r => Assert.True(r >= 20, $"turret {r}"));
        Assert.Contains(w.Projectiles, p => p.Kind == ProjectileKind.EnemyBullet);

        runs = TelegraphRuns(w, flyer, 600, x => Pin(x, flyer.X, 19 * Fx.Tile));
        Assert.NotEmpty(runs);
        Assert.All(runs, r => Assert.True(r >= 20, $"flyer {r}"));
    }

    [Fact]
    public void EnemiesNeverAttackFromAnotherRoom()
    {
        var w = new World(Gym.Build(), new Tuning());
        Hold(w, Buttons.None, 600);
        Assert.DoesNotContain(w.Enemies, e => e.Telegraphing);
        Assert.Empty(w.Projectiles);
    }

    [Fact]
    public void ReenteringARoomResetsItsEnemies()
    {
        var w = new World(Gym.Build(), new Tuning());
        var walker = w.Enemies.OfType<Walker>().Single();
        void Teleport(int tx, int ty) { w.Player.X = tx * Fx.Tile; w.Player.Y = ty * Fx.Tile; w.Step(InputFrame.Idle); }

        Teleport(102, 19);
        Assert.Equal(walker.Room, w.Room);
        walker.TakeHit(w, 99);
        Assert.False(walker.Alive);
        Teleport(98, 19);
        Assert.NotEqual(walker.Room, w.Room);
        Assert.False(walker.Alive);
        Teleport(102, 19);
        Assert.True(walker.Alive);
    }

    [Fact]
    public void BossUsesAllThreeAttacksEachTelegraphedForAtLeastThirtyFrames()
    {
        var w = new World(Gym.Build(), new Tuning());
        var boss = w.Boss!;
        var seen = new HashSet<int>();
        var runs = TelegraphRuns(w, boss, 1500, x =>
        {
            x.Player.X = 179 * Fx.Tile; x.Player.Y = 19 * Fx.Tile; x.Player.Invuln = 1000; x.Player.Hp = 8;
            if (boss.Telegraphing) seen.Add(boss.State);
        });
        Assert.True(runs.Count >= 3);
        Assert.All(runs, r => Assert.True(r >= 30, $"boss {r}"));
        Assert.Equal(new HashSet<int> { Boss.RamWindup, Boss.HopWindup, Boss.VolleyWindup }, seen);
    }

    [Fact]
    public void BossPhasesFollowItsHp()
    {
        var w = new World(Gym.Build(), new Tuning());
        var boss = w.Boss!;
        Assert.Equal(1, boss.Phase(w.Tuning));
        boss.Hp = 16;
        Assert.Equal(2, boss.Phase(w.Tuning));
        boss.Hp = 8;
        Assert.Equal(3, boss.Phase(w.Tuning));
    }

    [Fact]
    public void BasicShotsDamageTheBossOnlyOnceItIsAwake()
    {
        var w = new World(Gym.Build(), new Tuning());
        var boss = w.Boss!;
        Assert.False(boss.Vulnerable);
        w.Player.X = 170 * Fx.Tile; w.Player.Y = 19 * Fx.Tile;
        Hold(w, Buttons.None, 100);
        Assert.True(boss.Vulnerable);
        int hp = boss.Hp;
        w.Player.Invuln = 1000;
        Until(w, Buttons.Right, x => x.Player.X > 176 * Fx.Tile, 200);
        for (int i = 0; i < 40; i++) w.Step(new InputFrame(i % 2 == 0 ? Buttons.Shoot : Buttons.None));
        Assert.True(boss.Hp < hp);
    }
}
