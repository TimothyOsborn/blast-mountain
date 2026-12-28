using System;

namespace Redline.Sim;

/// <summary>
/// A deterministic enemy: a timer-driven state machine that reads only its own state, the tuning and the player.
/// (X, Y) is the centre in subpixels. Hurtboxes (where shots land) are generous; hitboxes (contact damage) are small.
/// Every attack is preceded by a telegraph state of at least 20 ticks (pose plus palette flash in the view).
/// </summary>
public abstract class Enemy
{
    public Spawn Spawn { get; }
    public int Room { get; }
    public int X, Y, Facing, Hp, State, Timer, Cooldown, HitFlash;
    public bool Alive;

    protected Enemy(Spawn spawn, int room)
    {
        Spawn = spawn;
        Room = room;
    }

    public abstract string Name { get; }
    public abstract int MaxHp(Tuning t);
    public abstract int ContactDamage { get; }
    public abstract FxRect Hurtbox { get; }
    public abstract FxRect Hitbox { get; }
    public abstract bool Telegraphing { get; }
    /// <summary>Invulnerable states (boss intro and death) ignore shots.</summary>
    public virtual bool Vulnerable => Alive;

    public virtual void Reset(Tuning t)
    {
        X = Spawn.X * Fx.One;
        Y = Spawn.Y * Fx.One;
        Facing = Spawn.Facing;
        Hp = MaxHp(t);
        State = Timer = Cooldown = HitFlash = 0;
        Alive = true;
    }

    public void Step(World w)
    {
        if (HitFlash > 0) HitFlash--;
        if (Alive) Update(w);
    }

    protected abstract void Update(World w);

    /// <summary>Applies shot damage. Returns true if it killed.</summary>
    public virtual bool TakeHit(World w, int damage)
    {
        Hp -= damage;
        HitFlash = 6;
        if (Hp > 0) return false;
        Hp = 0;
        Alive = false;
        return true;
    }

    /// <summary>True when the live player is in this enemy's room (enemies never attack off-screen).</summary>
    protected static bool PlayerHere(World w, Enemy e) => !w.Player.Dead && w.Room == e.Room;

    protected static int FaceToward(int fromX, int toX, int current) => toX > fromX ? 1 : toX < fromX ? -1 : current;

    public virtual void AddTo(ref StateHasher h)
    {
        h.Add(Name); h.Add(X); h.Add(Y); h.Add(Facing); h.Add(Hp); h.Add(State); h.Add(Timer);
        h.Add(Cooldown); h.Add(HitFlash); h.Add(Alive);
    }
}

/// <summary>
/// Walker: patrols its platform. When Piton is ahead on its level it stops, crouches and flashes
/// (<see cref="Tuning.WalkerTelegraph"/>), then lunges forward, then rests.
/// </summary>
public sealed class Walker : Enemy
{
    public const int Patrol = 0, Windup = 1, Lunge = 2, Rest = 3;
    private const int HalfW = 10, HalfH = 9;

    public Walker(Spawn s, int room) : base(s, room) { }

    public override string Name => "Walker";
    public override int MaxHp(Tuning t) => 3;
    public override int ContactDamage => 2;
    public override FxRect Hurtbox => FxRect.FromCenter(X, Y, 24, 22);
    public override FxRect Hitbox => FxRect.FromCenter(X, Y + Fx.Px(1), 16, 14);
    public override bool Telegraphing => State == Windup;

    public override void Reset(Tuning t)
    {
        base.Reset(t);
        Y -= Fx.Px(HalfH);
    }

    protected override void Update(World w)
    {
        var p = w.Player;
        switch (State)
        {
            case Patrol:
                if (Cooldown > 0) Cooldown--;
                if (!Advance(w, Fx.One / 2)) Facing = -Facing;
                int dx = p.X - X, dy = p.Y - (Y + Fx.Px(HalfH));
                if (Cooldown == 0 && PlayerHere(w, this) && Math.Abs(dy) < Fx.Px(24) &&
                    Math.Abs(dx) < Fx.Px(96) && Math.Sign(dx) == Facing)
                {
                    State = Windup;
                    Timer = w.Tuning.WalkerTelegraph;
                }
                break;
            case Windup:
                if (--Timer <= 0) { State = Lunge; Timer = 24; }
                break;
            case Lunge:
                Advance(w, Fx.One * 5 / 2);
                if (--Timer <= 0) { State = Rest; Timer = 40; }
                break;
            case Rest:
                if (--Timer <= 0) { State = Patrol; Cooldown = 60; }
                break;
        }
    }

    /// <summary>Steps forward unless that leaves the patrol range, walks into a wall or off a ledge.</summary>
    private bool Advance(World w, int speed)
    {
        int nx = X + Facing * speed;
        int front = nx + Facing * Fx.Px(HalfW);
        int feet = Y + Fx.Px(HalfH);
        if (front < Spawn.A * Fx.One || front > Spawn.B * Fx.One) return false;
        if (TileCollision.SolidAt(w.Level, front, feet - Fx.Px(4))) return false;
        var below = w.Level.At(front >> 12, feet >> 12);
        if (below != Tile.Solid && below != Tile.OneWay) return false;
        X = nx;
        return true;
    }
}

/// <summary>
/// Turret: sits on a plinth and turns to face Piton while idle. Then it locks its facing, its barrel glows
/// (<see cref="Tuning.TurretTelegraph"/>), and it fires one slow horizontal bullet at standing height.
/// </summary>
public sealed class Turret : Enemy
{
    public const int Idle = 0, Windup = 1, Rest = 2;

    public Turret(Spawn s, int room) : base(s, room) { }

    public override string Name => "Turret";
    public override int MaxHp(Tuning t) => 4;
    public override int ContactDamage => 1;
    public override FxRect Hurtbox => FxRect.FromCenter(X, Y, 20, 20);
    public override FxRect Hitbox => FxRect.FromCenter(X, Y, 14, 14);
    public override bool Telegraphing => State == Windup;

    public override void Reset(Tuning t)
    {
        base.Reset(t);
        Y -= Fx.Px(8);
        Timer = 50;
    }

    protected override void Update(World w)
    {
        var p = w.Player;
        switch (State)
        {
            case Idle:
                if (PlayerHere(w, this)) Facing = FaceToward(X, p.X, Facing);
                if (Timer > 0) Timer--;
                if (Timer == 0 && PlayerHere(w, this) && Math.Abs(p.X - X) < Fx.Px(320))
                {
                    State = Windup;
                    Timer = w.Tuning.TurretTelegraph;
                }
                break;
            case Windup:
                if (--Timer <= 0)
                {
                    w.Projectiles.Add(new Projectile
                    {
                        Kind = ProjectileKind.EnemyBullet, Team = Team.Enemy, Source = -1,
                        X = X + Facing * Fx.Px(10), Y = Y + Fx.Px(1), Vx = Facing * (Fx.One * 7 / 4),
                        WidthPx = 6, HeightPx = 6, Damage = 2, MaxAge = 400,
                    });
                    State = Rest;
                    Timer = 20;
                }
                break;
            case Rest:
                if (--Timer <= 0) { State = Idle; Timer = 70; }
                break;
        }
    }
}

/// <summary>
/// Sine flyer: drifts back and forth along a sine wave. When Piton is right below it, it stops and flashes
/// (<see cref="Tuning.FlyerTelegraph"/>) and then drops a bomb straight down.
/// </summary>
public sealed class Flyer : Enemy
{
    public const int Drift = 0, Windup = 1, Rest = 2;
    private int _phase, _baseY;

    public Flyer(Spawn s, int room) : base(s, room) { }

    public override string Name => "Flyer";
    public override int MaxHp(Tuning t) => 2;
    public override int ContactDamage => 2;
    public override FxRect Hurtbox => FxRect.FromCenter(X, Y, 22, 18);
    public override FxRect Hitbox => FxRect.FromCenter(X, Y, 12, 10);
    public override bool Telegraphing => State == Windup;

    public override void Reset(Tuning t)
    {
        base.Reset(t);
        _baseY = Y;
        _phase = 0;
        Cooldown = 30;
    }

    protected override void Update(World w)
    {
        var p = w.Player;
        switch (State)
        {
            case Drift:
                if (Cooldown > 0) Cooldown--;
                X += Facing * (Fx.One * 3 / 4);
                if (X <= Spawn.A * Fx.One) { X = Spawn.A * Fx.One; Facing = 1; }
                if (X >= Spawn.B * Fx.One) { X = Spawn.B * Fx.One; Facing = -1; }
                _phase = (_phase + 3) & 255;
                Y = _baseY + ((Fx.Sin256(_phase) * Fx.Px(12)) >> 12);
                if (Cooldown == 0 && PlayerHere(w, this) && p.Y > Y && Math.Abs(p.X - X) < Fx.Px(20))
                {
                    State = Windup;
                    Timer = w.Tuning.FlyerTelegraph;
                }
                break;
            case Windup:
                if (--Timer <= 0)
                {
                    w.Projectiles.Add(new Projectile
                    {
                        Kind = ProjectileKind.Bomb, Team = Team.Enemy, Source = -1,
                        X = X, Y = Y + Fx.Px(8), Vy = Fx.One / 2, Gravity = 24,
                        WidthPx = 8, HeightPx = 8, Damage = 2, MaxAge = 240,
                    });
                    State = Rest;
                    Timer = 20;
                }
                break;
            case Rest:
                if (--Timer <= 0) { State = Drift; Cooldown = 90; }
                break;
        }
    }

    public override void AddTo(ref StateHasher h)
    {
        base.AddTo(ref h);
        h.Add(_phase); h.Add(_baseY);
    }
}
