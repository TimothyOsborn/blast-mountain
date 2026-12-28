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
    RoomChanged = 1 << 16,
    ShotBlocked = 1 << 17,
}

/// <summary>
/// The whole deterministic simulation: one level, Piton, the arsenal, enemies and projectiles, stepped at a fixed
/// 60 Hz with integer maths only. Same level + tuning + inputs = the same state hash, on every machine.
/// </summary>
public sealed class World
{
    public const int SimHz = 60;

    public Level Level { get; }
    public Tuning Tuning { get; }
    public Player Player { get; } = new();
    public Arsenal Arsenal { get; }
    public List<Enemy> Enemies { get; } = new();
    public List<Projectile> Projectiles { get; } = new();
    public List<Spawn> Belays { get; } = new();
    public Boss? Boss { get; }

    public long Tick { get; private set; }
    public SimEvents Events;
    public int Room { get; private set; } = -1;
    public int LitBelay { get; private set; } = -1;
    public FxVec RespawnPoint { get; private set; }
    public int EnemiesKilled, BossDefeats, ShotsHit;

    public World(Level level, Tuning tuning, Arsenal? arsenal = null)
    {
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
                case SpawnKind.Boss: Boss = new Boss(s, room); Enemies.Add(Boss); break;
                case SpawnKind.Belay: Belays.Add(s); break;
            }
        }
        if (level.Rooms.Count == 0) level.Rooms.Add(new Room("All", 0, 0, level.Width, level.Height));
        RespawnPoint = level.Start;
        Player.Spawn(RespawnPoint, tuning);
        foreach (var e in Enemies) e.Reset(tuning);
        Room = level.RoomIndexAt(Player.X, Player.Y - 1);
        CheckBelays();
    }

    public void Step(InputFrame input)
    {
        Events = SimEvents.None;
        Player.Step(this, input);
        Arsenal.Tick(this, Player, input);
        foreach (var e in Enemies) e.Step(this);
        StepProjectiles();
        ResolveHits();
        TrackRoom();
        CheckBelays();
        Tick++;
    }

    public int CountProjectiles(Team team, int source)
    {
        int n = 0;
        foreach (var p in Projectiles)
            if (p.Alive && p.Team == team && p.Source == source) n++;
        return n;
    }

    public void RespawnPlayer()
    {
        Player.Spawn(RespawnPoint, Tuning);
        Arsenal.Reset();
        Projectiles.Clear();
        foreach (var e in Enemies) e.Reset(Tuning);
        Room = Level.RoomIndexAt(Player.X, Player.Y - 1);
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
                    if (!e.Vulnerable || !e.Hurtbox.Overlaps(box)) continue;
                    ShotsHit++;
                    bool killed = e.TakeHit(this, p.Damage);
                    Events |= SimEvents.EnemyHit;
                    if (killed && e is not Sim.Boss) { EnemiesKilled++; Events |= SimEvents.EnemyKilled; }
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
            if (e.Room == room) e.Reset(Tuning);
        Projectiles.RemoveAll(p => p.Team == Team.Enemy);
        Events |= SimEvents.RoomChanged;
    }

    private void CheckBelays()
    {
        if (Player.Dead) return;
        for (int i = 0; i < Belays.Count; i++)
        {
            if (i == LitBelay) continue;
            var area = FxRect.FromFoot(Belays[i].X * Fx.One, Belays[i].Y * Fx.One, 16, 40);
            if (!area.Overlaps(Player.Box)) continue;
            LitBelay = i;
            RespawnPoint = new FxVec(Belays[i].X * Fx.One, Belays[i].Y * Fx.One);
            Events |= SimEvents.Belay;
        }
    }

    public ulong ComputeStateHash()
    {
        var h = new StateHasher();
        h.Add(Level.Id);
        Tuning.AddTo(ref h);
        h.Add(Tick); h.Add(Room); h.Add(LitBelay); h.Add(RespawnPoint);
        h.Add(EnemiesKilled); h.Add(BossDefeats); h.Add(ShotsHit);
        Player.AddTo(ref h);
        Arsenal.AddTo(ref h);
        h.Add(Enemies.Count);
        foreach (var e in Enemies) e.AddTo(ref h);
        h.Add(Projectiles.Count);
        foreach (var p in Projectiles) p.AddTo(ref h);
        return h.Value;
    }
}
