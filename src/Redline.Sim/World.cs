using System;
using System.Collections.Generic;

namespace Redline.Sim;

[Flags]
public enum SimEvents : uint
{
    None = 0,
    Jumped = 1 << 0,
    WallJumped = 1 << 1,
    DashStarted = 1 << 2,
    Landed = 1 << 3,
    Shot = 1 << 4,
    PlayerHurt = 1 << 5,
    PlayerDied = 1 << 6,
    Respawned = 1 << 7,
    EnemyHit = 1 << 8,
    EnemyKilled = 1 << 9,
    BossAwake = 1 << 10,
    BossTelegraph = 1 << 11,
    BossShot = 1 << 12,
    BossSlam = 1 << 13,
    BossDefeated = 1 << 14,
    Belay = 1 << 15,
    BelayLost = 1 << 25,
    RoomChanged = 1 << 16,
    ShotBlocked = 1 << 17,
    Overheat = 1 << 18,
    Vent = 1 << 19,
    PerfectVent = 1 << 20,
    Recoil = 1 << 21,
    CoolantUsed = 1 << 22,
    PickupTaken = 1 << 23,
    UpgradeLost = 1 << 24,
}

/// <summary>
/// The whole deterministic simulation: one level, Piton, the arsenal, enemies and projectiles, stepped at a fixed
/// 60 Hz with integer maths only. Same level + tuning + inputs = the same state hash, on every machine.
/// </summary>
public sealed partial class World
{
    public const int SimHz = 60;

    public Level Level { get; }
    public Tuning Tuning { get; }
    public Player Player { get; } = new();
    public Arsenal Arsenal { get; }
    public List<Enemy> Enemies { get; } = new();
    public List<Projectile> Projectiles { get; } = new();
    public List<Spawn> Belays { get; } = new();
    public List<Pickup> Pickups { get; } = new();
    public Boss? Boss { get; }

    public long Tick { get; private set; }
    public SimEvents Events;
    public int Room { get; private set; } = -1;
    /// <summary>Bit i is set while belay i is lit. A belay lights on touch and goes dark if Piton falls below it.</summary>
    public int LitBelays { get; private set; }
    /// <summary>Index of the highest lit belay, or -1. Death respawns here.</summary>
    public int LitBelay { get; private set; } = -1;
    public FxVec RespawnPoint { get; private set; }

    public bool IsBelayLit(int i) => i >= 0 && i < Belays.Count && (LitBelays & (1 << i)) != 0;
    public int EnemiesKilled, BossDefeats, ShotsHit;

    public World(Level level, Tuning tuning, Arsenal? arsenal = null)
    {
        if (level.Id == Climb.LevelId) level = level.CopyForRun();
        Level = level;
        Tuning = tuning;
        Arsenal = arsenal ?? Arsenal.Default();
        foreach (var s in level.Spawns)
        {
            int room = level.RoomIndexAt(s.X * Fx.One, s.Y * Fx.One - 1);
            switch (s.Kind)
            {
                case SpawnKind.Walker: Enemies.Add(new Walker(s, room)); break;
                case SpawnKind.Turret: Enemies.Add(new Turret(s, room)); break;
                case SpawnKind.Flyer: Enemies.Add(new Flyer(s, room)); break;
                case SpawnKind.Boss: Boss = new Boss(s, room, IsClimb); Enemies.Add(Boss); break;
                case SpawnKind.Belay: Belays.Add(s); break;
                case SpawnKind.DoubleJump:
                case SpawnKind.Overclock:
                case SpawnKind.Coolant:
                    Pickups.Add(new Pickup { Kind = s.Kind, X = s.X * Fx.One, Y = s.Y * Fx.One });
                    break;
            }
        }
        if (level.Rooms.Count == 0) level.Rooms.Add(new Room("All", 0, 0, level.Width, level.Height));
        RespawnPoint = level.Start;
        Player.Spawn(RespawnPoint, tuning);
        foreach (var e in Enemies) e.Reset(tuning);
        Room = level.RoomIndexAt(Player.X, Player.Y - 1);
        CheckBelays();
        RefreshRespawn();
        ResetClimb();
    }

    public void Step(InputFrame input)
    {
        Events = SimEvents.None;
        Player.Step(this, input);
        Arsenal.Tick(this, Player, input);
        if (IsClimb) StepClimb();
        foreach (var e in Enemies)
            if (!IsClimb || e.Room == Room && (e.Room != 6 || WavesLocked)) e.Step(this);
        StepProjectiles();
        ResolveHits();
        TrackRoom();
        CheckBelays();
        CheckPickups();
        CheckUpgradeLoss();
        Tick++;
    }

    public int CountProjectiles(Team team, int source)
    {
        int n = 0;
        foreach (var p in Projectiles)
            if (p.Alive && p.Team == team && p.Source == source) n++;
        return n;
    }

    /// <summary>Cool pellets only. Red-band shots and vent blasts are not part of the 3-on-screen limit.</summary>
    public int CountPellets()
    {
        int n = 0;
        foreach (var p in Projectiles)
            if (p.Alive && p.Team == Team.Player && p.Kind == ProjectileKind.Pellet) n++;
        return n;
    }

    /// <summary>Hot Streak is lost on a hit. Overclock and Coolant stay until death or a fall past their belay.</summary>
    public void OnPlayerHit()
    {
        if (Arsenal.Heat.Streak == 0) return;
        Arsenal.Heat.Streak = 0;
        Arsenal.Heat.StreakBelayY = int.MinValue;
        Events |= SimEvents.UpgradeLost;
    }

    /// <summary>A kill without a hit raises Hot Streak, up to 3, and records the belay where it was gained.</summary>
    public void OnEnemyKilled()
    {
        var heat = Arsenal.Heat;
        if (heat.Streak >= 3) return;
        if (heat.Streak == 0) heat.StreakBelayY = BelayFeetY();
        heat.Streak++;
    }

    /// <summary>Feet Y of the belay a temporary upgrade is tied to, or the current respawn point.</summary>
    public int BelayFeetY()
    {
        if (LitBelay >= 0 && LitBelay < Belays.Count) return Belays[LitBelay].Y * Fx.One;
        return RespawnPoint.Y;
    }

    public void RespawnPlayer()
    {
        // Darken belays from the death position first, so a death below a belay cannot keep it.
        DarkenBelaysBelow(Player.Y);
        RefreshRespawn();
        Player.Spawn(RespawnPoint, Tuning);
        Arsenal.Reset();
        foreach (var pickup in Pickups)
            if (pickup.Kind != SpawnKind.DoubleJump) pickup.Taken = false;
        Projectiles.Clear();
        foreach (var e in Enemies) e.Reset(Tuning);
        Room = Level.RoomIndexAt(Player.X, Player.Y - 1);
        ResetClimb();
        Events |= SimEvents.Respawned;
    }

    private void StepProjectiles()
    {
        var view = Level.Rooms[Math.Max(Room, 0)].Bounds;
        foreach (var p in Projectiles)
        {
            if (!p.Alive) continue;
            p.Vy += p.Gravity;
            p.X += p.Vx;
            p.Y += p.Vy;
            p.Age++;
            bool gone = p.Age >= p.MaxAge || !p.Box.Overlaps(view);
            if (p.Team == Team.Player && Math.Abs(p.X - Player.X) > Fx.Px(336)) gone = true;
            if (p.HitsTiles && TileCollision.SolidAt(Level, p.X, p.Y)) gone = true;
            if (gone) p.Alive = false;
        }
    }

    private void ResolveHits()
    {
        foreach (var p in Projectiles)
        {
            if (!p.Alive) continue;
            var box = p.Box;
            if (p.Team == Team.Player)
            {
                foreach (var e in Enemies)
                {
                    if (IsClimb && (e.Room != Room || e.Room == 6 && !WavesLocked)) continue;
                    if (!e.Vulnerable || !e.Hurtbox.Overlaps(box)) continue;
                    ShotsHit++;
                    bool killed = e.TakeHit(this, p.Damage);
                    Events |= SimEvents.EnemyHit;
                    if (killed && e is not Sim.Boss) { EnemiesKilled++; Events |= SimEvents.EnemyKilled; OnEnemyKilled(); }
                    if (!p.Pierce) { p.Alive = false; break; }
                }
            }
            else if (!Player.Dead && Player.Hurtbox.Overlaps(box))
            {
                if (Player.Hurt(this, p.Damage, p.X - p.Vx)) p.Alive = false;
            }
        }
        Projectiles.RemoveAll(p => !p.Alive);

        if (Player.Dead) return;
        foreach (var e in Enemies)
        {
            if (!e.Alive || (e is Sim.Boss b && b.State == Sim.Boss.Dying)) continue;
            if (IsClimb && (e.Room != Room || e.Room == 6 && !WavesLocked)) continue;
            if (e.Hitbox.Overlaps(Player.Hurtbox)) Player.Hurt(this, e.ContactDamage, e.X);
        }
    }

    /// <summary>Entering a room resets its enemies, so a fall means fighting back up through them.</summary>
    private void TrackRoom()
    {
        if (Player.Dead) return;
        int room = Level.RoomIndexAt(Player.X, Player.Y - 1);
        if (room < 0 || room == Room) return;
        Room = room;
        foreach (var e in Enemies)
            if (e.Room == room && !(IsClimb && room == 6 && Player.Y < 40 * Fx.Tile)) e.Reset(Tuning);
        if (IsClimb && room is 6 or 7) ResetClimb();
        Projectiles.RemoveAll(p => p.Team == Team.Enemy);
        Events |= SimEvents.RoomChanged;
    }

    private void CheckBelays()
    {
        if (!Player.Dead)
        {
            for (int i = 0; i < Belays.Count; i++)
            {
                if (IsBelayLit(i) || Player.Y > Belays[i].Y * Fx.One + BelaySlack) continue;
                var area = FxRect.FromFoot(Belays[i].X * Fx.One, Belays[i].Y * Fx.One, 16, 40);
                if (!area.Overlaps(Player.Box)) continue;
                LitBelays |= 1 << i;
                Events |= SimEvents.Belay;
            }
        }
        DarkenBelaysBelow(Player.Y);
        RefreshRespawn();
    }

    private int BelaySlack => IsClimb ? 0 : Fx.Px(24);
    private void DarkenBelaysBelow(int feetY)
    {
        for (int i = 0; i < Belays.Count; i++)
        {
            if (!IsBelayLit(i)) continue;
            if (feetY <= Belays[i].Y * Fx.One + BelaySlack) continue;
            LitBelays &= ~(1 << i);
            Events |= SimEvents.BelayLost;
        }
    }

    /// <summary>Death returns to the highest lit belay. With none lit, the level start.</summary>
    private void RefreshRespawn()
    {
        int best = -1;
        int bestY = int.MaxValue;
        for (int i = 0; i < Belays.Count; i++)
        {
            if (!IsBelayLit(i)) continue;
            if (Belays[i].Y >= bestY) continue;
            best = i;
            bestY = Belays[i].Y;
        }
        LitBelay = best;
        RespawnPoint = best >= 0
            ? new FxVec(Belays[best].X * Fx.One, Belays[best].Y * Fx.One)
            : Level.Start;
    }

    private void CheckPickups()
    {
        if (Player.Dead) return;
        foreach (var p in Pickups)
        {
            if (p.Taken) continue;
            var area = FxRect.FromFoot(p.X, p.Y, 12, 16);
            if (!area.Overlaps(Player.Box)) continue;
            p.Taken = true;
            int belayY = BelayFeetY();
            if (p.Kind == SpawnKind.DoubleJump) Player.DoubleJump = true;
            else if (p.Kind == SpawnKind.Overclock)
            {
                Arsenal.Heat.Overclock = Tuning.OverclockFrames;
                Arsenal.Heat.OverclockBelayY = belayY;
            }
            else if (p.Kind == SpawnKind.Coolant && !Arsenal.Heat.CoolantStored)
            {
                // Stored, not used. One slot: a second canister is left behind.
                Arsenal.Heat.CoolantStored = true;
                Arsenal.Heat.CoolantBelayY = belayY;
            }
            else
            {
                p.Taken = false;
                continue;
            }
            Events |= SimEvents.PickupTaken;
        }
    }

    /// <summary>Lost when Piton falls below the belay where the upgrade was gained.</summary>
    private void CheckUpgradeLoss()
    {
        if (Player.Dead) return;
        var heat = Arsenal.Heat;
        if (heat.Streak > 0 && heat.StreakBelayY != int.MinValue && Player.Y > heat.StreakBelayY + BelaySlack)
        {
            heat.Streak = 0;
            heat.StreakBelayY = int.MinValue;
            Events |= SimEvents.UpgradeLost;
        }
        if (heat.Overclock > 0 && heat.OverclockBelayY != int.MinValue && Player.Y > heat.OverclockBelayY + BelaySlack)
        {
            heat.Overclock = 0;
            heat.OverclockBelayY = int.MinValue;
            Events |= SimEvents.UpgradeLost;
        }
        if (heat.CoolantStored && heat.CoolantBelayY != int.MinValue && Player.Y > heat.CoolantBelayY + BelaySlack)
        {
            heat.CoolantStored = false;
            heat.CoolantBelayY = int.MinValue;
            Events |= SimEvents.UpgradeLost;
        }
    }

    public ulong ComputeStateHash()
    {
        var h = new StateHasher();
        h.Add(Level.Id);
        Tuning.AddTo(ref h);
        h.Add(Tick); h.Add(Room); h.Add(LitBelays); h.Add(LitBelay); h.Add(RespawnPoint);
        h.Add(EnemiesKilled); h.Add(BossDefeats); h.Add(ShotsHit);
        Player.AddTo(ref h);
        Arsenal.AddTo(ref h);
        h.Add(Enemies.Count);
        foreach (var e in Enemies) e.AddTo(ref h);
        h.Add(Projectiles.Count);
        foreach (var p in Projectiles) p.AddTo(ref h);
        h.Add(Pickups.Count);
        foreach (var p in Pickups) p.AddTo(ref h);
        if (IsClimb) AddClimbState(ref h);
        return h.Value;
    }
}
