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
        Assert.True(w.IsBelayLit(2));
    }
}
