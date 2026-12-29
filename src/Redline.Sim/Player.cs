using System;

namespace Redline.Sim;

public enum PlayerState { Idle, Run, Jump, Fall, Dash, WallSlide, WallKick, Hurt, Dead }

/// <summary>
/// Piton's kinematic controller. Positions are the bottom-centre of the collision box ("feet") in subpixels.
/// Each tick reads one <see cref="InputFrame"/> and acts on it in that same tick: one frame of input latency.
/// </summary>
public sealed class Player
{
    public const int WidthPx = 14, HeightPx = 28;
    public const int HurtWidthPx = 12, HurtHeightPx = 24;
    /// <summary>
    /// On a slope the box's uphill corner dips into the ground beside the feet: half the box width on 45 degrees, plus
    /// one tick of dash speed because the side sweep runs before the feet are lifted. Side collisions ignore this strip
    /// at the bottom of the box while on a slope.
    /// </summary>
    public const int SlopeSideIgnorePx = 12;

    public int X, Y, Vx, Vy;
    public int Facing = 1;
    public bool Grounded;
    /// <summary>Standing on a slope tile (the feet, not the box, carry Piton).</summary>
    public bool OnSlope;
    public int Coyote, JumpBuffer, DashBuffer;
    public bool Dashing, DashMomentum, JumpRising;
    public int DashTimer;
    public int WallDir, WallStick;
    public int KickTimer, KickDir;
    public int Hp, KnockTimer, KnockDir, Invuln;
    public bool Dead;
    public int RespawnTimer;
    public Buttons Prev;
    public PlayerState State;
    public int StateTicks;
    public int Deaths, HitsTaken;
    /// <summary>Ticks left of the shooting arm pose; set by weapons when they fire.</summary>
    public int ShootPose;
    public bool DoubleJump, AirJumpUsed;
    public int PlowTicks, PlowDamage;

    public FxRect Box => FxRect.FromFoot(X, Y, WidthPx, HeightPx);
    /// <summary>Smaller than the 24 x 32 sprite and the collision box: hits favour the player.</summary>
    public FxRect Hurtbox => FxRect.FromFoot(X, Y, HurtWidthPx, HurtHeightPx);
    /// <summary>Shots leave away from the wall while wall-sliding, otherwise in the facing direction.</summary>
    public int AimDir => WallDir != 0 ? -WallDir : Facing;
    public FxVec Muzzle => new(X + AimDir * Fx.Px(11), Y - Fx.Px(State == PlayerState.Dash ? 13 : 18));

    public void Spawn(FxVec feet, Tuning t)
    {
        AirJumpUsed = false;
        PlowTicks = PlowDamage = 0;
        X = feet.X; Y = feet.Y; Vx = Vy = 0;
        Facing = 1; Grounded = OnSlope = false;
        Coyote = JumpBuffer = DashBuffer = 0;
        Dashing = DashMomentum = JumpRising = false;
        DashTimer = WallDir = WallStick = KickTimer = KickDir = 0;
        Hp = t.MaxHp; KnockTimer = KnockDir = Invuln = 0;
        Dead = false; RespawnTimer = 0; ShootPose = 0;
        State = PlayerState.Idle; StateTicks = 0;
    }

    public void Step(World w, InputFrame input)
    {
        var t = w.Tuning;
        var level = w.Level;
        var buttons = input.Buttons;
        var pressed = buttons & ~Prev;
        Prev = buttons;
        if (ShootPose > 0) ShootPose--;

        if (Dead)
        {
            if (--RespawnTimer <= 0) w.RespawnPlayer();
            else UpdateState();
            return;
        }

        if (JumpBuffer > 0) JumpBuffer--;
        if (DashBuffer > 0) DashBuffer--;
        if (Coyote > 0) Coyote--;
        if (Invuln > 0) Invuln--;
        if ((pressed & Buttons.Jump) != 0) JumpBuffer = t.JumpBufferFrames + 1;
        if ((pressed & Buttons.Dash) != 0) DashBuffer = t.DashBufferFrames + 1;

        var box = Box;
        bool wasGrounded = Grounded;
        bool jumped = false;

        if (PlowTicks > 0)
        {
            PlowTicks--;
            Vx = Facing * Fx.Px(5);
            Vy = Math.Min(Vy + t.Gravity, t.MaxFallSpeed);
            JumpBuffer = DashBuffer = 0;
        }
        else if (KnockTimer > 0)
        {
            KnockTimer--;
            Vx = KnockDir * t.KnockbackSpeed;
            if (!Grounded) Vy = Math.Min(Vy + t.Gravity, t.MaxFallSpeed);
        }
        else
        {
            int move = input.MoveX;
            bool jumpHeld = input.Has(Buttons.Jump), dashHeld = input.Has(Buttons.Dash);

            // Ground dash. (The air dash is a later Boots upgrade.)
            if (DashBuffer > 0 && Grounded && !Dashing)
            {
                Dashing = true;
                DashTimer = t.DashFrames;
                DashBuffer = 0;
                if (move != 0) Facing = move;
                w.Events |= SimEvents.DashStarted;
            }
            if (Dashing)
            {
                bool end = DashTimer <= 0 || (t.DashReleaseEnds != 0 && !dashHeld) || (move != 0 && move != Facing);
                if (end) Dashing = false;
                else DashTimer--;
            }

            if (JumpBuffer > 0)
            {
                if (Grounded || Coyote > 0)
                {
                    // Dash-jump: jumping out of a dash (or off a ledge mid-dash) keeps dash speed for the whole airtime.
                    DashMomentum = Dashing || (!Grounded && DashMomentum);
                    Vy = -t.JumpSpeed;
                    Dashing = false;
                    Grounded = false;
                    Coyote = 0;
                    JumpBuffer = 0;
                    JumpRising = true;
                    jumped = true;
                    w.Events |= SimEvents.Jumped;
                }
                else
                {
                    int reach = t.WallJumpReachPx * Fx.One;
                    int side = 0;
                    if (WallDir != 0 && TileCollision.WallWithin(level, box, WallDir, reach)) side = WallDir;
                    else if (move != 0 && TileCollision.WallWithin(level, box, move, reach)) side = move;
                    if (side != 0)
                    {
                        // Dash-wall-jump: holding dash kicks off at dash speed.
                        DashMomentum = dashHeld;
                        Vy = -t.WallJumpSpeed;
                        KickTimer = t.WallKickFrames;
                        KickDir = -side;
                        Facing = -side;
                        WallDir = 0;
                        WallStick = 0;
                        JumpBuffer = 0;
                        JumpRising = true;
                        jumped = true;
                        w.Events |= SimEvents.WallJumped;
                    }
                    else if (DoubleJump && !AirJumpUsed)
                    {
                        AirJumpUsed = true;
                        Vy = -t.JumpSpeed;
                        JumpBuffer = 0;
                        JumpRising = jumped = true;
                        w.Events |= SimEvents.Jumped;
                    }
                }
            }

            if (KickTimer > 0)
            {
                KickTimer--;
                Vx = KickDir * (DashMomentum ? t.DashSpeed : t.RunSpeed);
            }
            else if (Dashing)
            {
                Vx = Facing * t.DashSpeed;
            }
            else
            {
                Vx = move * (!Grounded && DashMomentum ? t.DashSpeed : t.RunSpeed);
                if (move != 0) Facing = move;
            }

            if (!jumped)
            {
                // Variable jump height: letting go of jump while rising caps the upward speed once.
                if (JumpRising && !jumpHeld)
                {
                    if (Vy < -t.JumpCutSpeed) Vy = -t.JumpCutSpeed;
                    JumpRising = false;
                }
                if (Vy >= 0) JumpRising = false;
                if (!Grounded) Vy = Math.Min(Vy + t.Gravity, t.MaxFallSpeed);
            }

            // Wall-slide: falling while holding toward a wall. A short stick, then a slow constant slide.
            if (!Grounded && !jumped && KickTimer == 0 && Vy > 0 && move != 0 &&
                TileCollision.WallWithin(level, box, move, 1))
            {
                if (WallDir != move)
                {
                    WallDir = move;
                    WallStick = t.WallStickFrames;
                    DashMomentum = false;
                }
                if (WallStick > 0) { WallStick--; Vy = 0; }
                else Vy = t.WallSlideSpeed;
            }
            else
            {
                WallDir = 0;
            }
        }

        bool wasOnSlope = Grounded && OnSlope;
        bool wallHit;
        if (wasOnSlope)
        {
            int ignore = Fx.Px(SlopeSideIgnorePx);
            var upper = box with { H = box.H - ignore };
            wallHit = TileCollision.MoveX(level, ref upper, Vx);
            box = box with { X = upper.X };
        }
        else
        {
            wallHit = TileCollision.MoveX(level, ref box, Vx);
        }
        if (wallHit)
        {
            Vx = 0;
            Dashing = false;
        }
        if (TileCollision.MoveY(level, ref box, Vy))
        {
            if (Vy < 0) JumpRising = false;
            Vy = 0;
        }
        X = box.X + box.W / 2;
        Y = box.Bottom;

        // Slopes: the feet stand on the surface; walking keeps them on it going down and steps onto the flat at the top.
        OnSlope = false;
        bool footed = false;
        if (Vy >= 0)
        {
            int reach = wasGrounded ? Math.Abs(Vx) + Fx.Px(1) : 0;
            if (TileCollision.FeetFloor(level, X, Y, reach, wasOnSlope, out int floorY, out bool slope))
            {
                Y = floorY;
                box = Box;
                Vy = 0;
                OnSlope = slope;
                footed = true;
            }
        }
        Grounded = Vy >= 0 && (footed || TileCollision.OnGround(level, box));

        if (Grounded) AirJumpUsed = false;
        if (Grounded && !wasGrounded)
        {
            Vy = 0;
            DashMomentum = false;
            KickTimer = 0;
            WallDir = 0;
            w.Events |= SimEvents.Landed;
        }
        else if (!Grounded && wasGrounded && !jumped)
        {
            Coyote = t.CoyoteFrames + 1;
            if (Dashing) { Dashing = false; DashMomentum = true; }
        }

        if (TileCollision.TouchesSpike(level, Hurtbox) || Y > level.PixelBounds.Bottom + Fx.Px(64))
        {
            Die(w);
            return;
        }
        UpdateState();
    }

    /// <summary>Applies a hit from a source at <paramref name="sourceX"/>. Returns false while invulnerable.</summary>
    public bool Hurt(World w, int damage, int sourceX)
    {
        if (Dead || Invuln > 0 || PlowTicks > 0) return false;
        var t = w.Tuning;
        Hp -= damage;
        HitsTaken++;
        w.Events |= SimEvents.PlayerHurt;
        w.OnPlayerHit();
        if (Hp <= 0)
        {
            Hp = 0;
            Die(w);
            return true;
        }
        KnockDir = X > sourceX ? 1 : X < sourceX ? -1 : -Facing;
        Facing = -KnockDir;
        KnockTimer = t.KnockbackFrames;
        Invuln = t.KnockbackFrames + t.InvulnFrames;
        Dashing = DashMomentum = JumpRising = false;
        KickTimer = WallDir = WallStick = 0;
        if (Vy < 0) Vy = 0;
        UpdateState();
        return true;
    }

    /// <summary>
    /// Red-band recoil: a fixed displacement of <see cref="Tuning.RecoilPx"/> opposite the shot.
    /// On the ground that is the whole effect. In the air it also starts a short hop.
    /// </summary>
    public void ApplyRecoil(World w)
    {
        var t = w.Tuning;
        int dist = Fx.Px(t.RecoilPx);
        if (dist <= 0 && t.RecoilHopSpeed <= 0) return;
        var box = Box;
        if (dist > 0) TileCollision.MoveX(w.Level, ref box, -AimDir * dist);
        X = box.X + box.W / 2;
        if (!Grounded && t.RecoilHopSpeed > 0)
        {
            Vy = -t.RecoilHopSpeed;
            JumpRising = false;
            Grounded = false;
        }
    }

    public void Die(World w)
    {
        if (Dead) return;
        Dead = true;
        RespawnTimer = w.Tuning.RespawnFrames;
        Deaths++;
        Vx = Vy = 0;
        KnockTimer = 0;
        w.Events |= SimEvents.PlayerDied;
        UpdateState();
    }

    private void UpdateState()
    {
        var s = Dead ? PlayerState.Dead
            : KnockTimer > 0 ? PlayerState.Hurt
            : WallDir != 0 ? PlayerState.WallSlide
            : KickTimer > 0 ? PlayerState.WallKick
            : Dashing || PlowTicks > 0 ? PlayerState.Dash
            : !Grounded ? (Vy < 0 ? PlayerState.Jump : PlayerState.Fall)
            : Vx != 0 ? PlayerState.Run
            : PlayerState.Idle;
        if (s != State) { State = s; StateTicks = 0; }
        else StateTicks++;
    }

    public void AddTo(ref StateHasher h)
    {
        h.Add(X); h.Add(Y); h.Add(Vx); h.Add(Vy); h.Add(Facing); h.Add(Grounded); h.Add(OnSlope);
        h.Add(Coyote); h.Add(JumpBuffer); h.Add(DashBuffer);
        h.Add(Dashing); h.Add(DashMomentum); h.Add(JumpRising); h.Add(DashTimer);
        h.Add(WallDir); h.Add(WallStick); h.Add(KickTimer); h.Add(KickDir);
        h.Add(Hp); h.Add(KnockTimer); h.Add(KnockDir); h.Add(Invuln);
        h.Add(Dead); h.Add(RespawnTimer); h.Add((int)Prev); h.Add((int)State); h.Add(StateTicks);
        h.Add(Deaths); h.Add(HitsTaken); h.Add(ShootPose);
    }
}
