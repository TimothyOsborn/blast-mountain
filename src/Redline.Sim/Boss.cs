using System;

namespace Redline.Sim;

/// <summary>
/// Greybox test Warden ("Test Ram"): a low bulldozer with three attacks, each behind a wind-up of
/// <see cref="Tuning.BossTelegraph"/> ticks (at least 30) with its own pose:
/// <list type="bullet">
/// <item><b>Ram</b> (rears back): charges across the floor until it hits a wall, then is stunned. Jump over it.</item>
/// <item><b>Hop</b> (crouches): leaps at where Piton stood when it took off. From phase 2 its landing sends a
/// shockwave along the floor each way. Dash or run out from under it, jump the shockwaves.</item>
/// <item><b>Volley</b> (raises its cannon): fires scrap low, high, low (phase 3: five shots). Jump the low ones, stand
/// still under the high ones.</item>
/// </list>
/// Selection is deterministic, in cycles of three: it opens with a ram when Piton is more than seven tiles away (a hop
/// when closer), follows with the other one, and ends with a volley. Phase 2 at half HP (faster, shockwaves), phase 3 at a quarter (shorter rests, longer volley).
/// </summary>
public sealed class Boss : Enemy
{
    public const int Dormant = 0, Intro = 1, Ready = 2, RamWindup = 3, Ram = 4, Stunned = 5,
        HopWindup = 6, Hop = 7, VolleyWindup = 8, Volley = 9, Dying = 10, Defeated = 11;

    public static readonly string[] StateNames =
        { "Dormant", "Intro", "Ready", "RamWindup", "Ram", "Stunned", "HopWindup", "Hop", "VolleyWindup", "Volley", "Dying", "Defeated" };

    public const int WidthPx = 48, HeightPx = 32;
    public int Vx, Vy, Attacks, ShotsLeft, HopTargetX, LastMove, Invuln;
    private int _floorY;

    private readonly bool _ramjaw;
    public Boss(Spawn s, int room, bool ramjaw = false) : base(s, room) => _ramjaw = ramjaw;

    public override string Name => _ramjaw ? "Ramjaw" : "Test Ram";
    public override int MaxHp(Tuning t) => t.BossHp;
    public override int ContactDamage => 3;
    public override FxRect Hurtbox => FxRect.FromCenter(X, Y, WidthPx + 6, HeightPx + 6);
    public override FxRect Hitbox => FxRect.FromCenter(X, Y + Fx.Px(3), WidthPx - 10, HeightPx - 8);
    public override bool Telegraphing => State == RamWindup || State == HopWindup || State == VolleyWindup;
    public override bool Vulnerable => Alive && State != Dormant && State != Intro && State != Dying && State != Defeated;
    public bool Active => Alive && State != Dormant && State != Defeated;
    public FxRect Body => FxRect.FromCenter(X, Y, WidthPx, HeightPx);

    /// <summary>1 above half HP, 2 at half or below, 3 at a quarter or below.</summary>
    public int Phase(Tuning t) => Hp * 4 <= t.BossHp ? 3 : Hp * 2 <= t.BossHp ? 2 : 1;

    public override void Reset(Tuning t)
    {
        base.Reset(t);
        _floorY = Y;
        Y -= Fx.Px(HeightPx / 2);
        Vx = Vy = Attacks = ShotsLeft = HopTargetX = LastMove = Invuln = 0;
    }

    /// <summary>True while it is flashing from a hit and absorbs further shots.</summary>
    public bool HitInvulnerable => Invuln > 0;

    public override bool TakeHit(World w, int damage)
    {
        if (Invuln > 0)
        {
            w.Events |= SimEvents.ShotBlocked;
            return false;
        }
        Hp -= damage;
        HitFlash = 6;
        Invuln = w.Tuning.BossInvulnFrames;
        if (Hp > 0) return false;
        Hp = 0;
        State = Dying;
        Timer = 90;
        Vx = Vy = 0;
        return true;
    }

    protected override void Update(World w)
    {
        var t = w.Tuning;
        var p = w.Player;
        int phase = Phase(t);
        if (Invuln > 0) Invuln--;
        switch (State)
        {
            case Dormant:
                if (PlayerHere(w, this) && (_ramjaw ? p.X < 65 * Fx.Tile : p.X > (w.Level.Rooms[Room].X + 3) * Fx.Tile))
                {
                    State = Intro;
                    Timer = 60;
                    w.Events |= SimEvents.BossAwake;
                }
                break;
            case Intro:
                if (--Timer <= 0) { State = Ready; Timer = 30; }
                break;
            case Ready:
                Facing = FaceToward(X, p.X, Facing);
                if (--Timer > 0 || p.Dead) break;
                bool far = Math.Abs(p.X - X) > 7 * Fx.Tile;
                State = (Attacks % 3) switch
                {
                    0 => far ? RamWindup : HopWindup,
                    1 => LastMove == RamWindup ? HopWindup : RamWindup,
                    _ => VolleyWindup,
                };
                if (_ramjaw && State == VolleyWindup) HopTargetX = p.X;
                LastMove = State;
                Timer = t.BossTelegraph;
                Attacks++;
                w.Events |= SimEvents.BossTelegraph;
                break;

            case RamWindup:
                if (--Timer > 0) break;
                State = Ram;
                Vx = Facing * (phase == 1 ? Fx.One * 7 / 2 : Fx.One * 4);
                break;
            case Ram:
            {
                var body = Body;
                if (TileCollision.MoveX(w.Level, ref body, Vx) | KeepInArena(w, ref body))
                {
                    State = Stunned;
                    Timer = 36;
                    Vx = 0;
                    w.Events |= SimEvents.BossSlam;
                }
                X = body.CenterX;
                break;
            }
            case Stunned:
                if (--Timer <= 0) Rest(t, phase);
                break;

            case HopWindup:
                if (--Timer > 0) break;
                State = Hop;
                HopTargetX = p.X;
                Vy = -Fx.One * 6;
                Vx = Fx.Clamp((HopTargetX - X) / 64, -Fx.One * 3, Fx.One * 3);
                break;
            case Hop:
            {
                Vy += 48;
                var body = Body;
                TileCollision.MoveX(w.Level, ref body, Vx);
                KeepInArena(w, ref body);
                // The wreck is a foothold for Piton, not a new charge lane.
                bool landed = TileCollision.MoveY(w.Level, ref body, Vy, landOnOneWay: !_ramjaw) && Vy > 0;
                X = body.CenterX;
                Y = body.CenterY;
                if (landed)
                {
                    Vx = Vy = 0;
                    w.Events |= SimEvents.BossSlam;
                    if (phase >= 2)
                    {
                        Shockwave(w, -1);
                        Shockwave(w, 1);
                    }
                    Rest(t, phase);
                }
                break;
            }

            case VolleyWindup:
                if (--Timer > 0) break;
                State = Volley;
                if (_ramjaw)
                {
                    w.DropCar(HopTargetX);
                    Rest(t, phase);
                    break;
                }
                ShotsLeft = phase == 3 ? 5 : 3;
                Timer = 0;
                break;
            case Volley:
                if (--Timer > 0) break;
                int index = (phase == 3 ? 5 : 3) - ShotsLeft;
                bool high = index % 2 == 1;
                w.Projectiles.Add(new Projectile
                {
                    Kind = ProjectileKind.Scrap, Team = Team.Enemy, Source = -2,
                    X = X + Facing * Fx.Px(WidthPx / 2), Y = _floorY - Fx.Px(high ? 40 : 8),
                    Vx = Facing * (Fx.One * 5 / 2), WidthPx = 10, HeightPx = 10, Damage = 2, MaxAge = 400,
                });
                w.Events |= SimEvents.BossShot;
                if (--ShotsLeft <= 0) Rest(t, phase);
                else Timer = 22;
                break;

            case Dying:
                if (--Timer <= 0)
                {
                    State = Defeated;
                    Alive = false;
                    w.BossDefeats++;
                    if (_ramjaw) w.OpenSummit();
                    w.Events |= SimEvents.BossDefeated;
                }
                break;
        }
    }

    /// <summary>The door is tall enough for the boss, so the arena's inner walls bound it. Returns true if it was stopped.</summary>
    private bool KeepInArena(World w, ref FxRect body)
    {
        var room = w.Level.Rooms[Room];
        int min = (room.X + 2) * Fx.Tile, max = (room.X + room.W - 2) * Fx.Tile - body.W;
        if (body.X >= min && body.X <= max) return false;
        body = body with { X = Fx.Clamp(body.X, min, max) };
        return true;
    }

    private void Rest(Tuning t, int phase)
    {
        State = Ready;
        Timer = phase == 3 ? t.BossRecover / 2 : phase == 2 ? t.BossRecover * 2 / 3 : t.BossRecover;
    }

    private void Shockwave(World w, int dir)
    {
        w.Projectiles.Add(new Projectile
        {
            Kind = ProjectileKind.Shockwave, Team = Team.Enemy, Source = -2,
            X = X + dir * Fx.Px(WidthPx / 2), Y = _floorY - Fx.Px(5), Vx = dir * (Fx.One * 5 / 2),
            WidthPx = 12, HeightPx = 10, Damage = 2, MaxAge = 300,
        });
    }

    public override void AddTo(ref StateHasher h)
    {
        base.AddTo(ref h);
        h.Add(Vx); h.Add(Vy); h.Add(Attacks); h.Add(ShotsLeft); h.Add(HopTargetX); h.Add(LastMove); h.Add(Invuln); h.Add(_floorY);
    }
}
