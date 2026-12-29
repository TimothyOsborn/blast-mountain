using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Redline.Sim;

/// <summary>
/// Every feel dial. All values are integers: speeds in subpixels per tick (256 = 1 px per frame at 60 Hz),
/// accelerations in subpixels per tick per tick, durations in ticks. Values can be changed live; replays record
/// the starting values and every change, so they stay bit-exact.
/// </summary>
public sealed class Tuning
{
    // Run and jump
    public int RunSpeed = 384;
    public int Gravity = 64;
    public int JumpSpeed = 1248;
    public int JumpCutSpeed = 256;
    public int MaxFallSpeed = 1408;
    public int CoyoteFrames = 5;
    public int JumpBufferFrames = 6;

    // Dash
    public int DashSpeed = 888;
    public int DashFrames = 30;
    public int DashReleaseEnds = 1;
    public int DashBufferFrames = 4;

    // Wall
    public int WallStickFrames = 4;
    public int WallSlideSpeed = 469;
    public int WallJumpSpeed = 1248;
    public int WallKickFrames = 7;
    public int WallJumpReachPx = 3;

    // Damage
    public int MaxHp = 8;
    public int KnockbackSpeed = 307;
    public int KnockbackFrames = 20;
    public int InvulnFrames = 75;
    public int RespawnFrames = 50;

    // Blaster (Redline heat)
    public int ShotSpeed = 1536;
    public int ShotMaxOnScreen = 3;
    public int ShotCooldown = 4;
    public int ShotBufferFrames = 6;
    public int HeatMax = 256;
    public int HeatPerShot = 32;
    public int RedBandStart = 160;
    public int PerfectVentStart = 224;
    public int HeldVentWindow = 1;
    public int CoolDelay = 12;
    public int CoolPerTick = 2;
    public int OverheatFrames = 90;
    public int HeavyDamage = 2;
    public int HeavySpeed = 1280;
    public int RecoilPx = 8;
    public int RecoilHopSpeed = 384;
    public int VentBlastDamage = 4;
    public int VentBlastRangePx = 28;
    public int VentBlastFrames = 10;
    public int OverclockFrames = 600;
    public int StreakDamage = 1;
    public int StreakCoolBonus = 1;

    // Enemies and boss
    public int WalkerTelegraph = 24;
    public int TurretTelegraph = 30;
    public int FlyerTelegraph = 24;
    public int BossTelegraph = 36;
    public int BossHp = 32;
    public int BossRecover = 40;
    public int BossInvulnFrames = 12;

    public Tuning Clone() => (Tuning)MemberwiseClone();

    /// <summary>A live-tunable value. <paramref name="Scale"/> converts to the display unit (256 for px/f).</summary>
    public sealed record Param(
        string Key, string Group, string Description, int Min, int Max, int Scale, string Unit,
        Func<Tuning, int> Get, Action<Tuning, int> Set)
    {
        public string Format(int v) => Scale == 1 ? $"{v} {Unit}" : $"{v / (double)Scale:0.00} {Unit}";
    }

    private const int Px = Fx.One;

    /// <summary>Ordered parameter table: drives the tuning UI, serialisation and hashing.</summary>
    public static readonly IReadOnlyList<Param> Params = new List<Param>
    {
        new("RunSpeed", "Run and jump", "Run speed. Instant start and stop. GDD: about 1.5 px/f (5.5 tiles/s).", 128, 768, Px, "px/f", t => t.RunSpeed, (t, v) => t.RunSpeed = v),
        new("Gravity", "Run and jump", "Downward acceleration every tick.", 16, 160, Px, "px/f²", t => t.Gravity, (t, v) => t.Gravity = v),
        new("JumpSpeed", "Run and jump", "Take-off speed. With the default gravity a full jump rises 50 px (about 3 tiles).", 512, 2048, Px, "px/f", t => t.JumpSpeed, (t, v) => t.JumpSpeed = v),
        new("JumpCutSpeed", "Run and jump", "Releasing jump caps the upward speed to this (variable jump height).", 0, 1024, Px, "px/f", t => t.JumpCutSpeed, (t, v) => t.JumpCutSpeed = v),
        new("MaxFallSpeed", "Run and jump", "Terminal fall speed.", 512, 2560, Px, "px/f", t => t.MaxFallSpeed, (t, v) => t.MaxFallSpeed = v),
        new("CoyoteFrames", "Run and jump", "Ticks after walking off a ledge in which jump still works. GDD: 5.", 0, 12, 1, "f", t => t.CoyoteFrames, (t, v) => t.CoyoteFrames = v),
        new("JumpBufferFrames", "Run and jump", "Ticks a jump press is remembered before landing or reaching a wall. GDD: 6.", 0, 12, 1, "f", t => t.JumpBufferFrames, (t, v) => t.JumpBufferFrames = v),

        new("DashSpeed", "Dash", "Dash speed, also kept through a dash-jump. GDD: about 3.5 px/f (13 tiles/s).", 384, 1536, Px, "px/f", t => t.DashSpeed, (t, v) => t.DashSpeed = v),
        new("DashFrames", "Dash", "Longest dash in ticks. GDD: about 30.", 6, 60, 1, "f", t => t.DashFrames, (t, v) => t.DashFrames = v),
        new("DashReleaseEnds", "Dash", "1 = letting go of dash ends it early (tap for a short dash). 0 = always full length.", 0, 1, 1, "", t => t.DashReleaseEnds, (t, v) => t.DashReleaseEnds = v),
        new("DashBufferFrames", "Dash", "Ticks a dash press is remembered (for example just before landing).", 0, 12, 1, "f", t => t.DashBufferFrames, (t, v) => t.DashBufferFrames = v),

        new("WallStickFrames", "Wall", "Ticks Piton holds still on a wall before sliding. GDD: 4.", 0, 20, 1, "f", t => t.WallStickFrames, (t, v) => t.WallStickFrames = v),
        new("WallSlideSpeed", "Wall", "Slide speed down a wall. GDD: about a third of fall speed.", 64, 1408, Px, "px/f", t => t.WallSlideSpeed, (t, v) => t.WallSlideSpeed = v),
        new("WallJumpSpeed", "Wall", "Upward speed of a wall-jump.", 512, 2048, Px, "px/f", t => t.WallJumpSpeed, (t, v) => t.WallJumpSpeed = v),
        new("WallKickFrames", "Wall", "Ticks of locked horizontal movement away from the wall. GDD: about 7.", 0, 20, 1, "f", t => t.WallKickFrames, (t, v) => t.WallKickFrames = v),
        new("WallJumpReachPx", "Wall", "How close (px) to a wall a jump still counts as a wall-jump.", 0, 8, 1, "px", t => t.WallJumpReachPx, (t, v) => t.WallJumpReachPx = v),

        new("MaxHp", "Damage", "HP pips. GDD: 8 at the start.", 1, 16, 1, "HP", t => t.MaxHp, (t, v) => t.MaxHp = v),
        new("KnockbackSpeed", "Damage", "Push-back speed when hit. GDD: about 1.5 tiles over 20 frames.", 0, 1024, Px, "px/f", t => t.KnockbackSpeed, (t, v) => t.KnockbackSpeed = v),
        new("KnockbackFrames", "Damage", "Ticks of knockback with no control.", 0, 40, 1, "f", t => t.KnockbackFrames, (t, v) => t.KnockbackFrames = v),
        new("InvulnFrames", "Damage", "Invulnerability after the knockback ends. GDD: 75.", 0, 180, 1, "f", t => t.InvulnFrames, (t, v) => t.InvulnFrames = v),
        new("RespawnFrames", "Damage", "Ticks between death and respawning at the last belay.", 10, 180, 1, "f", t => t.RespawnFrames, (t, v) => t.RespawnFrames = v),

        new("ShotSpeed", "Blaster", "Cool pellet speed.", 256, 3072, Px, "px/f", t => t.ShotSpeed, (t, v) => t.ShotSpeed = v),
        new("ShotMaxOnScreen", "Blaster", "Most cool pellets alive at once. GDD: 3. Red-band shots are not counted.", 1, 8, 1, "", t => t.ShotMaxOnScreen, (t, v) => t.ShotMaxOnScreen = v),
        new("ShotCooldown", "Blaster", "Minimum ticks between shots.", 0, 30, 1, "f", t => t.ShotCooldown, (t, v) => t.ShotCooldown = v),
        new("ShotBufferFrames", "Blaster", "Ticks a shoot press waits for a free shot slot.", 0, 12, 1, "f", t => t.ShotBufferFrames, (t, v) => t.ShotBufferFrames = v),
        new("HeatMax", "Heat", "Gauge size. A shot that would pass this overheats the blaster.", 64, 512, 1, "", t => t.HeatMax, (t, v) => t.HeatMax = v),
        new("HeatPerShot", "Heat", "Heat added by each shot.", 4, 128, 1, "", t => t.HeatPerShot, (t, v) => t.HeatPerShot = v),
        new("RedBandStart", "Heat", "At or above this heat, shots are heavy, piercing and recoil.", 16, 500, 1, "", t => t.RedBandStart, (t, v) => t.RedBandStart = v),
        new("PerfectVentStart", "Heat", "Perfect-vent window: heat at or above this, and below HeatMax.", 16, 511, 1, "", t => t.PerfectVentStart, (t, v) => t.PerfectVentStart = v),
        new("HeldVentWindow", "Heat", "Climb: let held fire wait for the cooling delay before overheating. Fresh taps still fire immediately.", 0, 1, 1, "", t => t.HeldVentWindow, (t, v) => t.HeldVentWindow = v),
        new("CoolDelay", "Heat", "Ticks after the last shot before heat starts cooling.", 0, 60, 1, "f", t => t.CoolDelay, (t, v) => t.CoolDelay = v),
        new("CoolPerTick", "Heat", "Heat lost each tick once cooling starts.", 0, 16, 1, "", t => t.CoolPerTick, (t, v) => t.CoolPerTick = v),
        new("OverheatFrames", "Heat", "Lockout after overheating. No shooting and no recoil. GDD: about 90.", 10, 240, 1, "f", t => t.OverheatFrames, (t, v) => t.OverheatFrames = v),
        new("HeavyDamage", "Heat", "Damage of a red-band shot.", 1, 8, 1, "HP", t => t.HeavyDamage, (t, v) => t.HeavyDamage = v),
        new("HeavySpeed", "Heat", "Red-band shot speed.", 256, 3072, Px, "px/f", t => t.HeavySpeed, (t, v) => t.HeavySpeed = v),
        new("RecoilPx", "Heat", "Ground recoil of a red-band shot. GDD: about half a tile.", 0, 32, 1, "px", t => t.RecoilPx, (t, v) => t.RecoilPx = v),
        new("RecoilHopSpeed", "Heat", "Air recoil: upward speed of the short hop.", 0, 1024, Px, "px/f", t => t.RecoilHopSpeed, (t, v) => t.RecoilHopSpeed = v),
        new("VentBlastDamage", "Heat", "Damage of a perfect-vent blast.", 1, 12, 1, "HP", t => t.VentBlastDamage, (t, v) => t.VentBlastDamage = v),
        new("VentBlastRangePx", "Heat", "How far the perfect-vent blast reaches.", 8, 64, 1, "px", t => t.VentBlastRangePx, (t, v) => t.VentBlastRangePx = v),
        new("VentBlastFrames", "Heat", "How long the perfect-vent blast stays out.", 2, 30, 1, "f", t => t.VentBlastFrames, (t, v) => t.VentBlastFrames = v),
        new("OverclockFrames", "Heat", "Overclock duration. GDD: about 10 seconds.", 60, 1800, 1, "f", t => t.OverclockFrames, (t, v) => t.OverclockFrames = v),
        new("StreakDamage", "Heat", "Extra shot damage per Hot Streak level.", 0, 3, 1, "HP", t => t.StreakDamage, (t, v) => t.StreakDamage = v),
        new("StreakCoolBonus", "Heat", "Extra heat cooled per tick, per Hot Streak level.", 0, 4, 1, "", t => t.StreakCoolBonus, (t, v) => t.StreakCoolBonus = v),

        new("WalkerTelegraph", "Enemies", "Walker crouch-and-flash before its lunge. Fairness contract: at least 20.", 20, 90, 1, "f", t => t.WalkerTelegraph, (t, v) => t.WalkerTelegraph = v),
        new("TurretTelegraph", "Enemies", "Turret barrel glow before it fires. At least 20.", 20, 90, 1, "f", t => t.TurretTelegraph, (t, v) => t.TurretTelegraph = v),
        new("FlyerTelegraph", "Enemies", "Sine flyer hover-and-flash before it drops a bomb. At least 20.", 20, 90, 1, "f", t => t.FlyerTelegraph, (t, v) => t.FlyerTelegraph = v),
        new("BossTelegraph", "Boss", "Wind-up before each boss attack. Fairness contract: at least 30.", 30, 120, 1, "f", t => t.BossTelegraph, (t, v) => t.BossTelegraph = v),
        new("BossHp", "Boss", "Boss HP pips. GDD: 32.", 1, 64, 1, "HP", t => t.BossHp, (t, v) => t.BossHp = v),
        new("BossInvulnFrames", "Boss", "After each hit the boss flashes and absorbs shots for this long (caps damage per second).", 0, 60, 1, "f", t => t.BossInvulnFrames, (t, v) => t.BossInvulnFrames = v),
        new("BossRecover", "Boss", "Ticks the boss rests between attacks (shorter in later phases).", 10, 120, 1, "f", t => t.BossRecover, (t, v) => t.BossRecover = v),
    };

    private static readonly Dictionary<string, Param> ByKey = Params.ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);

    public static bool TryGetParam(string key, out Param param) => ByKey.TryGetValue(key, out param!);

    public int Get(string key) => ByKey[key].Get(this);

    public void Set(string key, int value)
    {
        var p = ByKey[key];
        p.Set(this, Fx.Clamp(value, p.Min, p.Max));
    }

    public IEnumerable<KeyValuePair<string, string>> ToPairs()
    {
        foreach (var p in Params)
            yield return new(p.Key, p.Get(this).ToString(CultureInfo.InvariantCulture));
    }

    public static int ParseValue(string s) => int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);

    public void AddTo(ref StateHasher h)
    {
        // Climb-only setting: hash in AddClimbState to preserve gym and legacy hashes.
        foreach (var p in Params)
            if (p.Key != nameof(HeldVentWindow)) h.Add(p.Get(this));
    }
}
