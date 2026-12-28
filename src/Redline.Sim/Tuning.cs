using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Redline.Sim;

public enum LeanModel
{
    /// <summary>Holding lean applies a continuous torso torque proportional to the stick.</summary>
    Analog = 0,
    /// <summary>Elasto Mania style: each lean press applies a fixed angular impulse, then a cooldown.</summary>
    Volt = 1,
}

/// <summary>
/// Every physics dial of the wheel-bot. All values are SI units (metres, kilograms, seconds, newton-metres).
/// Values can be changed live; replays record the starting values and every change, so they stay deterministic.
/// </summary>
public sealed class Tuning
{
    // World
    public double Gravity = 7.5;

    // Body
    public double WheelMass = 6.0;
    public double TorsoMass = 12.0;

    // Drive
    public double MotorTorque = 48.0;
    public double MotorMaxSpeed = 12.0;
    public double MotorReactionScale = 0.3;
    public double BrakeTorque = 30.0;
    public double ReverseTorque = 14.0;
    public double ReverseMaxSpeed = 1.6;
    public double RollingResistance = 0.35;
    public double AirDrag = 0.03;

    // Lean
    public LeanModel LeanMode = LeanModel.Analog;
    public double LeanTorque = 44.0;
    public double AirLeanScale = 1.0;
    public double VoltImpulse = 2.4;
    public double VoltCooldown = 0.35;

    // Gyro (ground only, identical for every player)
    public double GyroStiffness = 120.0;
    public double GyroDamping = 20.0;
    public double GyroMaxTorque = 60.0;

    // Contact
    public double WheelFriction = 1.6;
    public double BodyFriction = 0.5;
    public double Restitution = 0.05;

    // Suspension (sprung torso pivot)
    public double SuspensionStiffness = 2200.0;
    public double SuspensionDamping = 110.0;
    public double SuspensionTravel = 0.14;
    public double JointStiffness = 24000.0;
    public double JointDamping = 380.0;

    // Failure
    public double HeadHitSpeed = 0.0;
    public double BailRestSpeed = 0.4;
    public double BailRestTime = 0.8;
    public double RebootTorque = 140.0;
    public double RebootTimeout = 2.5;
    public double HeadGraceTime = 0.6;
    public double FallReportHeight = 3.0;

    // Turn
    public double TurnCooldown = 0.25;

    public Tuning Clone() => (Tuning)MemberwiseClone();

    public sealed record Param(
        string Key, string Group, string Description, double Min, double Max, double Step,
        Func<Tuning, double> Get, Action<Tuning, double> Set);

    /// <summary>Ordered parameter table: drives the tuning UI, serialisation and hashing.</summary>
    public static readonly IReadOnlyList<Param> Params = new List<Param>
    {
        new("Gravity", "World", "Downward acceleration (m/s^2). GDD: slightly low.", 2, 15, 0.1, t => t.Gravity, (t, v) => t.Gravity = v),

        new("WheelMass", "Body", "Wheel mass (kg).", 1, 30, 0.5, t => t.WheelMass, (t, v) => t.WheelMass = v),
        new("TorsoMass", "Body", "Torso + head mass (kg).", 1, 40, 0.5, t => t.TorsoMass, (t, v) => t.TorsoMass = v),

        new("MotorTorque", "Drive", "Peak hub torque at full throttle (N*m).", 0, 150, 1, t => t.MotorTorque, (t, v) => t.MotorTorque = v),
        new("MotorMaxSpeed", "Drive", "Wheel rim speed where torque fades to zero (m/s).", 1, 40, 0.5, t => t.MotorMaxSpeed, (t, v) => t.MotorMaxSpeed = v),
        new("MotorReactionScale", "Drive", "Share of hub drive/brake torque fed back into the torso (0 = none, 1 = physical). Drive whips it back, braking pitches it forward.", 0, 1, 0.01, t => t.MotorReactionScale, (t, v) => t.MotorReactionScale = v),
        new("BrakeTorque", "Drive", "Peak brake torque (N*m). Reaction pitches the head forward.", 0, 200, 1, t => t.BrakeTorque, (t, v) => t.BrakeTorque = v),
        new("ReverseTorque", "Drive", "Creep-backwards torque when braking at a standstill (N*m).", 0, 60, 0.5, t => t.ReverseTorque, (t, v) => t.ReverseTorque = v),
        new("ReverseMaxSpeed", "Drive", "Top creep-backwards speed (m/s).", 0, 6, 0.1, t => t.ReverseMaxSpeed, (t, v) => t.ReverseMaxSpeed = v),
        new("RollingResistance", "Drive", "Wheel spin drag (N*m per rad/s).", 0, 3, 0.01, t => t.RollingResistance, (t, v) => t.RollingResistance = v),
        new("AirDrag", "Drive", "Linear air drag on both bodies (N per m/s per kg).", 0, 1, 0.005, t => t.AirDrag, (t, v) => t.AirDrag = v),

        new("LeanMode", "Lean", "0 = analog torque, 1 = Elasto Mania volts (impulse per press).", 0, 1, 1, t => (double)t.LeanMode, (t, v) => t.LeanMode = v >= 0.5 ? LeanModel.Volt : LeanModel.Analog),
        new("LeanTorque", "Lean", "Analog lean torque at full stick (N*m).", 0, 150, 1, t => t.LeanTorque, (t, v) => t.LeanTorque = v),
        new("AirLeanScale", "Lean", "Lean torque multiplier while airborne.", 0, 3, 0.05, t => t.AirLeanScale, (t, v) => t.AirLeanScale = v),
        new("VoltImpulse", "Lean", "Angular impulse per volt (N*m*s).", 0, 8, 0.05, t => t.VoltImpulse, (t, v) => t.VoltImpulse = v),
        new("VoltCooldown", "Lean", "Minimum time between volts (s).", 0, 1.5, 0.01, t => t.VoltCooldown, (t, v) => t.VoltCooldown = v),

        new("GyroStiffness", "Gyro", "Self-righting torque per radian of tilt, ground only (N*m/rad).", 0, 400, 1, t => t.GyroStiffness, (t, v) => t.GyroStiffness = v),
        new("GyroDamping", "Gyro", "Self-righting damping (N*m per rad/s).", 0, 80, 0.5, t => t.GyroDamping, (t, v) => t.GyroDamping = v),
        new("GyroMaxTorque", "Gyro", "Cap on gyro torque (N*m). The main 'hard but fair' dial.", 0, 200, 1, t => t.GyroMaxTorque, (t, v) => t.GyroMaxTorque = v),

        new("WheelFriction", "Contact", "Wheel grip coefficient (exaggerated).", 0, 4, 0.05, t => t.WheelFriction, (t, v) => t.WheelFriction = v),
        new("BodyFriction", "Contact", "Torso / head scrape friction.", 0, 2, 0.05, t => t.BodyFriction, (t, v) => t.BodyFriction = v),
        new("Restitution", "Contact", "Bounciness of impacts.", 0, 0.9, 0.01, t => t.Restitution, (t, v) => t.Restitution = v),

        new("SuspensionStiffness", "Suspension", "Torso pivot spring along the torso axis (N/m).", 200, 10000, 50, t => t.SuspensionStiffness, (t, v) => t.SuspensionStiffness = v),
        new("SuspensionDamping", "Suspension", "Torso pivot damping along the axis (N per m/s).", 0, 600, 5, t => t.SuspensionDamping, (t, v) => t.SuspensionDamping = v),
        new("SuspensionTravel", "Suspension", "Free travel before the bump stop (m).", 0.02, 0.4, 0.01, t => t.SuspensionTravel, (t, v) => t.SuspensionTravel = v),
        new("JointStiffness", "Suspension", "Sideways stiffness of the pivot (N/m).", 2000, 60000, 500, t => t.JointStiffness, (t, v) => t.JointStiffness = v),
        new("JointDamping", "Suspension", "Sideways damping of the pivot (N per m/s).", 0, 900, 10, t => t.JointDamping, (t, v) => t.JointDamping = v),

        new("HeadHitSpeed", "Failure", "Head impact speed that bails (m/s). 0 = any touch bails (GDD default).", 0, 6, 0.1, t => t.HeadHitSpeed, (t, v) => t.HeadHitSpeed = v),
        new("BailRestSpeed", "Failure", "Below this speed a bailed robot counts as at rest (m/s).", 0.05, 2, 0.05, t => t.BailRestSpeed, (t, v) => t.BailRestSpeed = v),
        new("BailRestTime", "Failure", "Time at rest before rebooting (s).", 0.1, 3, 0.05, t => t.BailRestTime, (t, v) => t.BailRestTime = v),
        new("RebootTorque", "Failure", "Servo torque that stands the robot back up after a bail (N*m).", 20, 400, 5, t => t.RebootTorque, (t, v) => t.RebootTorque = v),
        new("RebootTimeout", "Failure", "If still not upright after this long, snap upright in place (s).", 0.5, 6, 0.1, t => t.RebootTimeout, (t, v) => t.RebootTimeout = v),
        new("HeadGraceTime", "Failure", "Head-hit immunity after a reboot (s).", 0, 2, 0.05, t => t.HeadGraceTime, (t, v) => t.HeadGraceTime = v),
        new("FallReportHeight", "Failure", "Airborne drop that counts as a fall (m).", 0.5, 20, 0.5, t => t.FallReportHeight, (t, v) => t.FallReportHeight = v),

        new("TurnCooldown", "Turn", "Minimum time between turns (s).", 0, 1, 0.01, t => t.TurnCooldown, (t, v) => t.TurnCooldown = v),
    };

    private static readonly Dictionary<string, Param> ByKey = Params.ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);

    public static bool TryGetParam(string key, out Param param) => ByKey.TryGetValue(key, out param!);

    public double Get(string key) => ByKey[key].Get(this);

    public void Set(string key, double value)
    {
        var p = ByKey[key];
        p.Set(this, DetMath.Clamp(value, p.Min, p.Max));
    }

    /// <summary>"Key=Value" lines using round-trip formatting, so values survive text serialisation exactly.</summary>
    public IEnumerable<KeyValuePair<string, string>> ToPairs()
    {
        foreach (var p in Params)
            yield return new(p.Key, FormatValue(p.Get(this)));
    }

    public static string FormatValue(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    public static double ParseValue(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

    public ulong ComputeHash()
    {
        var h = new StateHasher();
        foreach (var p in Params) h.Add(p.Get(this));
        return h.Value;
    }
}
