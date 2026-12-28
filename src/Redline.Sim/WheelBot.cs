using System;
using System.Collections.Generic;

namespace Redline.Sim;

public enum BotMode
{
    /// <summary>Normal control.</summary>
    Riding = 0,
    /// <summary>Head strike: ragdoll tumble, no control, until the robot comes to rest.</summary>
    Bailed = 1,
    /// <summary>At rest after a bail: a servo stands the robot up where it lies. No control.</summary>
    Rebooting = 2,
}

[Flags]
public enum BotEvents
{
    None = 0,
    Turned = 1 << 0,
    Volt = 1 << 1,
    Bail = 1 << 2,
    Rebooted = 1 << 3,
    Fell = 1 << 4,
    Summit = 1 << 5,
    Landed = 1 << 6,
}

/// <summary>Fixed body geometry of the wheel-bot (not live-tunable: it defines the character).</summary>
public static class WheelBotGeometry
{
    public const double WheelRadius = 0.45;
    /// <summary>Torso local frame has its origin at the torso centre of mass; +Y points up the spine.</summary>
    public static readonly Vec2 AnchorLocal = new(0, -0.55);
    public static readonly Vec2 HeadLocal = new(0.05, 0.52);
    public const double HeadRadius = 0.17;
    public static readonly Vec2 HipLocal = new(0, -0.24);
    public const double HipRadius = 0.2;
    public static readonly Vec2 ChestLocal = new(0, 0.12);
    public const double ChestRadius = 0.23;
    /// <summary>Torso moment of inertia per kg of torso mass (kg*m^2/kg).</summary>
    public const double TorsoInertiaPerKg = 0.09;
    /// <summary>Wheel moment of inertia as a fraction of m*r^2 (between a disc and a hoop).</summary>
    public const double WheelInertiaFactor = 0.6;
}

/// <summary>Interpolatable rendering pose.</summary>
public readonly record struct BotPose(Vec2 WheelPos, double WheelAngle, Vec2 TorsoPos, double TorsoAngle, int Facing, BotMode Mode);

/// <summary>
/// Deterministic wheel-bot simulation. Everything here is plain C# doubles with no engine calls,
/// no randomness and no wall-clock time: the same tuning, level and input sequence always produce
/// bit-identical states.
/// </summary>
public sealed class WheelBot
{
    public const int SimHz = 240;
    public const double Dt = 1.0 / SimHz;
    private const int VelocityIterations = 6;
    private const double PenetrationSlop = 0.002;
    private const double PositionCorrection = 0.8;

    public Level Level { get; }
    public Tuning Tuning { get; }

    // --- State (everything below is part of the deterministic state and the hash) ---
    public long Tick;
    public Vec2 WheelPos, WheelVel;
    public double WheelAngle, WheelAngVel;
    public Vec2 TorsoPos, TorsoVel;
    public double TorsoAngle, TorsoAngVel;
    public int Facing = 1;
    public BotMode Mode;
    public double ModeTimer;
    public double RestTimer;
    public double GraceTimer;
    public double TurnCooldownTimer;
    public double VoltCooldownTimer;
    public InputFrame PrevInput;
    public bool WheelGrounded;
    public bool AnyContact;
    public double AirPeakY;
    public double BailStartY;

    // Stats
    public int Bails;
    public int Falls;
    public double LastFallHeight;
    public double TotalHeightLost;
    public double MaxHeight;
    public long SummitTick = -1;

    /// <summary>Events raised during the last Step (not hashed; derived from state changes).</summary>
    public BotEvents Events { get; private set; }
    /// <summary>Head contact speed that caused the last bail (m/s), for the overlay.</summary>
    public double LastHeadHitSpeed { get; private set; }

    private readonly List<TerrainContact> _scratch = new();
    private readonly List<Contact> _contacts = new();

    private enum BodyId { Wheel, Torso }

    private struct Contact
    {
        public BodyId Body;
        public bool IsHead;
        public Vec2 LocalOffset;    // circle centre in torso local space (unused for wheel)
        public double Radius;
        public Vec2 R;              // contact point relative to body centre of mass
        public Vec2 Normal;
        public double Penetration;
        public int Segment;
        public double Friction;
        public double Bias;
        public double NormalImpulse;
        public double TangentImpulse;
    }

    public WheelBot(Level level, Tuning tuning)
    {
        Level = level;
        Tuning = tuning;
        Reset();
    }

    public double WheelInertia => Tuning.WheelMass * WheelBotGeometry.WheelRadius * WheelBotGeometry.WheelRadius * WheelBotGeometry.WheelInertiaFactor;
    public double TorsoInertia => Tuning.TorsoMass * WheelBotGeometry.TorsoInertiaPerKg;
    public double TiltRadians => DetMath.WrapAngle(TorsoAngle);
    public double Speed => WheelVel.Length;
    public bool Summited => SummitTick >= 0;

    public BotPose Pose => new(WheelPos, WheelAngle, TorsoPos, TorsoAngle, Facing, Mode);

    public void Reset()
    {
        Tick = 0;
        WheelPos = Level.Start;
        WheelVel = Vec2.Zero;
        WheelAngle = 0;
        WheelAngVel = 0;
        TorsoPos = Level.Start - WheelBotGeometry.AnchorLocal;
        TorsoVel = Vec2.Zero;
        TorsoAngle = 0;
        TorsoAngVel = 0;
        Facing = 1;
        Mode = BotMode.Riding;
        ModeTimer = RestTimer = GraceTimer = TurnCooldownTimer = VoltCooldownTimer = 0;
        PrevInput = InputFrame.Idle;
        WheelGrounded = false;
        AnyContact = false;
        AirPeakY = WheelPos.Y;
        BailStartY = WheelPos.Y;
        Bails = Falls = 0;
        LastFallHeight = TotalHeightLost = 0;
        MaxHeight = WheelPos.Y;
        SummitTick = -1;
        Events = BotEvents.None;
    }

    public Vec2 TorsoToWorld(Vec2 local)
    {
        double c = DetMath.Cos(TorsoAngle), s = DetMath.Sin(TorsoAngle);
        return TorsoPos + Mirror(local).Rotate(c, s);
    }

    private Vec2 Mirror(Vec2 local) => new(local.X * Facing, local.Y);

    public Vec2 HeadWorld => TorsoToWorld(WheelBotGeometry.HeadLocal);

    public void Step(in InputFrame input)
    {
        var t = Tuning;
        const double dt = Dt;
        Events = BotEvents.None;

        TurnCooldownTimer = Math.Max(0, TurnCooldownTimer - dt);
        VoltCooldownTimer = Math.Max(0, VoltCooldownTimer - dt);
        GraceTimer = Math.Max(0, GraceTimer - dt);

        bool riding = Mode == BotMode.Riding;

        if (riding && input.Turn && !PrevInput.Turn && TurnCooldownTimer <= 0)
        {
            Facing = -Facing;
            TurnCooldownTimer = t.TurnCooldown;
            Events |= BotEvents.Turned;
        }

        double mw = t.WheelMass, mt = t.TorsoMass;
        double iw = WheelInertia, it = TorsoInertia;
        double r = WheelBotGeometry.WheelRadius;

        // --- Sprung pivot between wheel hub and torso ---
        double c = DetMath.Cos(TorsoAngle), s = DetMath.Sin(TorsoAngle);
        var up = new Vec2(-s, c);
        var right = new Vec2(c, s);
        var rAnchor = WheelBotGeometry.AnchorLocal.Rotate(c, s);
        var anchorW = TorsoPos + rAnchor;
        var d = WheelPos - anchorW;
        var dv = WheelVel - (TorsoVel + Vec2.CrossScalar(TorsoAngVel, rAnchor));
        double along = d.Dot(up), lat = d.Dot(right);
        double fAlong = -(t.SuspensionStiffness * along + t.SuspensionDamping * dv.Dot(up));
        double over = Math.Abs(along) - t.SuspensionTravel;
        if (over > 0) fAlong -= Math.Sign(along) * t.JointStiffness * over;
        double fLat = -(t.JointStiffness * lat + t.JointDamping * dv.Dot(right));
        var jointForce = up * fAlong + right * fLat; // acts on the wheel; opposite on the torso anchor

        var wheelForce = jointForce + new Vec2(0, -t.Gravity * mw) - WheelVel * (t.AirDrag * mw);
        var torsoForce = -jointForce + new Vec2(0, -t.Gravity * mt) - TorsoVel * (t.AirDrag * mt);
        double torsoTorque = rAnchor.Cross(-jointForce);
        double wheelTorque = -t.RollingResistance * WheelAngVel;

        // --- Hub motor and brake (torque between wheel and torso) ---
        if (riding)
        {
            double wRel = WheelAngVel - TorsoAngVel;
            double rimForward = -Facing * wRel * r;
            double throttle = input.ThrottleAmount;
            double brake = input.BrakeAmount;

            if (throttle > 0)
            {
                double fade = DetMath.Clamp(1.0 - Math.Max(rimForward, 0) / t.MotorMaxSpeed, 0, 1);
                double drive = -Facing * throttle * t.MotorTorque * fade;
                wheelTorque += drive;
                torsoTorque -= drive * t.MotorReactionScale;
            }

            if (brake > 0)
            {
                if (rimForward > 0.25)
                {
                    double effI = 1.0 / (1.0 / iw + 1.0 / it);
                    double maxStop = Math.Abs(wRel) * effI / dt;
                    double tb = -Math.Sign(wRel) * Math.Min(brake * t.BrakeTorque, maxStop);
                    wheelTorque += tb;
                    torsoTorque -= tb * t.MotorReactionScale;
                }
                else
                {
                    double fade = DetMath.Clamp(1.0 - Math.Max(-rimForward, 0) / t.ReverseMaxSpeed, 0, 1);
                    double rev = Facing * brake * t.ReverseTorque * fade;
                    wheelTorque += rev;
                    torsoTorque -= rev * t.MotorReactionScale;
                }
            }

            // --- Lean ---
            double lean = input.LeanAmount;
            double airScale = WheelGrounded ? 1.0 : t.AirLeanScale;
            if (t.LeanMode == LeanModel.Analog)
            {
                torsoTorque += -lean * t.LeanTorque * airScale;
            }
            else
            {
                double prev = PrevInput.LeanAmount;
                bool pressed = Math.Abs(lean) >= 0.5 && (Math.Abs(prev) < 0.5 || Math.Sign(prev) != Math.Sign(lean));
                if (pressed && VoltCooldownTimer <= 0)
                {
                    TorsoAngVel += -Math.Sign(lean) * t.VoltImpulse * airScale / it;
                    VoltCooldownTimer = t.VoltCooldown;
                    Events |= BotEvents.Volt;
                }
            }

            // --- Ground gyro: fixed self-righting torque, wheel on the ground only ---
            if (WheelGrounded)
            {
                double g = -t.GyroStiffness * TiltRadians - t.GyroDamping * TorsoAngVel;
                torsoTorque += DetMath.Clamp(g, -t.GyroMaxTorque, t.GyroMaxTorque);
            }
        }
        else if (Mode == BotMode.Rebooting)
        {
            double k = t.RebootTorque;
            double g = -k * 2.0 * TiltRadians - k * 0.25 * TorsoAngVel;
            torsoTorque += DetMath.Clamp(g, -k, k);
        }

        // --- Integrate velocities (semi-implicit Euler) ---
        WheelVel += wheelForce * (dt / mw);
        WheelAngVel += wheelTorque * (dt / iw);
        TorsoVel += torsoForce * (dt / mt);
        TorsoAngVel += torsoTorque * (dt / it);

        // --- Contacts ---
        GatherContacts(c, s);
        bool headHit = false;
        double headSpeed = 0;
        int wheelContacts = 0;
        for (int i = 0; i < _contacts.Count; i++)
        {
            var ct = _contacts[i];
            var vp = PointVelocity(ct.Body, ct.R);
            double vn = vp.Dot(ct.Normal);
            ct.Bias = vn < -0.5 ? -t.Restitution * vn : 0;
            _contacts[i] = ct;
            if (ct.Body == BodyId.Wheel) wheelContacts++;
            if (ct.IsHead && riding && GraceTimer <= 0)
            {
                double approach = Math.Max(0, -vn);
                if (approach >= t.HeadHitSpeed)
                {
                    headHit = true;
                    headSpeed = Math.Max(headSpeed, approach);
                }
            }
        }

        for (int iter = 0; iter < VelocityIterations; iter++)
        {
            for (int i = 0; i < _contacts.Count; i++)
            {
                var ct = _contacts[i];
                SolveContact(ref ct, ct.Body == BodyId.Wheel ? mw : mt, ct.Body == BodyId.Wheel ? iw : it);
                _contacts[i] = ct;
            }
        }

        // --- Integrate positions ---
        WheelPos += WheelVel * dt;
        WheelAngle += WheelAngVel * dt;
        TorsoPos += TorsoVel * dt;
        TorsoAngle += TorsoAngVel * dt;

        CorrectPositions();

        bool wasAir = !AnyContact;
        WheelGrounded = wheelContacts > 0;
        AnyContact = _contacts.Count > 0;

        // --- Failure model ---
        if (headHit)
        {
            Mode = BotMode.Bailed;
            ModeTimer = 0;
            RestTimer = 0;
            Bails++;
            BailStartY = WheelPos.Y;
            LastHeadHitSpeed = headSpeed;
            Events |= BotEvents.Bail;
        }
        else if (Mode == BotMode.Bailed)
        {
            ModeTimer += dt;
            bool still = WheelVel.Length < t.BailRestSpeed && TorsoVel.Length < t.BailRestSpeed && Math.Abs(TorsoAngVel) < 1.0;
            RestTimer = still ? RestTimer + dt : 0;
            if (RestTimer >= t.BailRestTime)
            {
                Mode = BotMode.Rebooting;
                ModeTimer = 0;
            }
        }
        else if (Mode == BotMode.Rebooting)
        {
            ModeTimer += dt;
            if (Math.Abs(TiltRadians) < 0.12 && Math.Abs(TorsoAngVel) < 0.8)
            {
                FinishReboot();
            }
            else if (ModeTimer >= t.RebootTimeout)
            {
                // Wedged: stand up in place rather than loop forever.
                TorsoAngle = 0;
                TorsoAngVel = 0;
                TorsoPos = WheelPos - WheelBotGeometry.AnchorLocal;
                TorsoVel = WheelVel;
                FinishReboot();
            }
        }

        // --- Falls and height stats ---
        if (!AnyContact)
        {
            AirPeakY = Math.Max(AirPeakY, WheelPos.Y);
        }
        else
        {
            if (wasAir)
            {
                Events |= BotEvents.Landed;
                double drop = AirPeakY - WheelPos.Y;
                if (drop >= t.FallReportHeight)
                {
                    Falls++;
                    LastFallHeight = drop;
                    TotalHeightLost += drop;
                    Events |= BotEvents.Fell;
                }
            }
            AirPeakY = WheelPos.Y;
        }

        MaxHeight = Math.Max(MaxHeight, WheelPos.Y);
        if (SummitTick < 0 && WheelPos.X >= Level.SummitX && WheelPos.Y >= Level.SummitY)
        {
            SummitTick = Tick + 1;
            Events |= BotEvents.Summit;
        }

        PrevInput = input;
        Tick++;
    }

    private void FinishReboot()
    {
        Mode = BotMode.Riding;
        ModeTimer = 0;
        RestTimer = 0;
        GraceTimer = Tuning.HeadGraceTime;
        Events |= BotEvents.Rebooted;
    }

    private Vec2 PointVelocity(BodyId body, Vec2 rel) => body == BodyId.Wheel
        ? WheelVel + Vec2.CrossScalar(WheelAngVel, rel)
        : TorsoVel + Vec2.CrossScalar(TorsoAngVel, rel);

    private void GatherContacts(double c, double s)
    {
        _contacts.Clear();
        var t = Tuning;

        _scratch.Clear();
        Level.Terrain.QueryCircle(WheelPos, WheelBotGeometry.WheelRadius, _scratch);
        foreach (var tc in _scratch)
        {
            _contacts.Add(new Contact
            {
                Body = BodyId.Wheel,
                Radius = WheelBotGeometry.WheelRadius,
                R = tc.Normal * -WheelBotGeometry.WheelRadius,
                Normal = tc.Normal,
                Penetration = tc.Penetration,
                Segment = tc.Segment,
                Friction = t.WheelFriction,
            });
        }

        AddTorsoCircle(WheelBotGeometry.HipLocal, WheelBotGeometry.HipRadius, false, c, s);
        AddTorsoCircle(WheelBotGeometry.ChestLocal, WheelBotGeometry.ChestRadius, false, c, s);
        AddTorsoCircle(WheelBotGeometry.HeadLocal, WheelBotGeometry.HeadRadius, true, c, s);
    }

    private void AddTorsoCircle(Vec2 local, double radius, bool isHead, double c, double s)
    {
        var offset = Mirror(local).Rotate(c, s);
        var centre = TorsoPos + offset;
        _scratch.Clear();
        Level.Terrain.QueryCircle(centre, radius, _scratch);
        foreach (var tc in _scratch)
        {
            _contacts.Add(new Contact
            {
                Body = BodyId.Torso,
                IsHead = isHead,
                LocalOffset = local,
                Radius = radius,
                R = offset + tc.Normal * -radius,
                Normal = tc.Normal,
                Penetration = tc.Penetration,
                Segment = tc.Segment,
                Friction = Tuning.BodyFriction,
            });
        }
    }

    private void SolveContact(ref Contact ct, double mass, double inertia)
    {
        double invM = 1.0 / mass, invI = 1.0 / inertia;
        var n = ct.Normal;
        var tan = n.Perp;

        var vp = PointVelocity(ct.Body, ct.R);
        double vn = vp.Dot(n);
        double rn = ct.R.Cross(n);
        double kn = invM + invI * rn * rn;
        double jn = (-vn + ct.Bias) / kn;
        double oldN = ct.NormalImpulse;
        ct.NormalImpulse = Math.Max(0, oldN + jn);
        jn = ct.NormalImpulse - oldN;
        ApplyImpulse(ct.Body, ct.R, n * jn, invM, invI);

        vp = PointVelocity(ct.Body, ct.R);
        double vt = vp.Dot(tan);
        double rt = ct.R.Cross(tan);
        double kt = invM + invI * rt * rt;
        double jt = -vt / kt;
        double maxF = ct.Friction * ct.NormalImpulse;
        double oldT = ct.TangentImpulse;
        ct.TangentImpulse = DetMath.Clamp(oldT + jt, -maxF, maxF);
        jt = ct.TangentImpulse - oldT;
        ApplyImpulse(ct.Body, ct.R, tan * jt, invM, invI);
    }

    private void ApplyImpulse(BodyId body, Vec2 rel, Vec2 impulse, double invM, double invI)
    {
        if (body == BodyId.Wheel)
        {
            WheelVel += impulse * invM;
            WheelAngVel += rel.Cross(impulse) * invI;
        }
        else
        {
            TorsoVel += impulse * invM;
            TorsoAngVel += rel.Cross(impulse) * invI;
        }
    }

    private void CorrectPositions()
    {
        double c = DetMath.Cos(TorsoAngle), s = DetMath.Sin(TorsoAngle);
        for (int i = 0; i < _contacts.Count; i++)
        {
            var ct = _contacts[i];
            Vec2 centre = ct.Body == BodyId.Wheel ? WheelPos : TorsoPos + Mirror(ct.LocalOffset).Rotate(c, s);
            if (!Level.Terrain.Refresh(ct.Segment, centre, ct.Radius, out var fresh)) continue;
            double depth = fresh.Penetration - PenetrationSlop;
            if (depth <= 0) continue;
            var push = fresh.Normal * (depth * PositionCorrection);
            if (ct.Body == BodyId.Wheel) WheelPos += push;
            else TorsoPos += push;
        }
    }

    public ulong ComputeStateHash()
    {
        var h = new StateHasher();
        h.Add(Tick);
        h.Add(WheelPos); h.Add(WheelVel); h.Add(WheelAngle); h.Add(WheelAngVel);
        h.Add(TorsoPos); h.Add(TorsoVel); h.Add(TorsoAngle); h.Add(TorsoAngVel);
        h.Add(Facing); h.Add((int)Mode); h.Add(ModeTimer); h.Add(RestTimer); h.Add(GraceTimer);
        h.Add(TurnCooldownTimer); h.Add(VoltCooldownTimer);
        h.Add(PrevInput.Throttle); h.Add(PrevInput.Brake); h.Add(PrevInput.Lean); h.Add((int)PrevInput.Buttons);
        h.Add(WheelGrounded); h.Add(AnyContact); h.Add(AirPeakY); h.Add(BailStartY);
        h.Add(Bails); h.Add(Falls); h.Add(LastFallHeight); h.Add(TotalHeightLost); h.Add(MaxHeight); h.Add(SummitTick);
        return h.Value;
    }
}
