using System.Collections.Generic;

namespace Redline.Sim;

/// <summary>
/// The shoot button as a weapon sees it this tick. <see cref="HeldTicks"/> counts how long it has been held
/// (0 when up), so hold-and-release mechanics need no extra plumbing.
/// </summary>
public readonly record struct Trigger(bool Held, bool Pressed, bool Released, int HeldTicks);

/// <summary>
/// A swappable weapon. The arsenal calls <see cref="Tick"/> once per simulation tick, after Piton has moved.
/// A weapon owns its cooldowns and buffers and must hash them. Heat lives on the arsenal, shared by every weapon.
/// </summary>
public interface IWeapon
{
    /// <summary>Unique id; projectiles carry it in <see cref="Projectile.Source"/>.</summary>
    int Id { get; }
    string Name { get; }
    /// <summary>0..256 for a HUD meter, or -1. The heat blaster returns the shared gauge.</summary>
    int Meter { get; }
    void Reset();
    /// <param name="canFire">False while Piton is dead or in knockback; buffers and timers still tick.</param>
    void Tick(World world, Player player, Trigger trigger, bool canFire);
    void AddTo(ref StateHasher h);
}

/// <summary>
/// The one heat gauge shared by every weapon (GDD 10.1 and 10.2). Also holds the temporary upgrades that the
/// gauge cares about: Hot Streak, Overclock and the stored Coolant canister.
/// </summary>
public sealed class HeatGauge
{
    public int Heat;
    public int CoolWait;
    public int Overheat;
    public int Streak;
    public int StreakBelayY = int.MinValue;
    public int Overclock;
    public int OverclockBelayY = int.MinValue;
    public bool CoolantStored;
    public int CoolantBelayY = int.MinValue;
    public bool Fired;

    public bool Locked => Overheat > 0;
    public bool InRed(Tuning t) => Overclock > 0 || Heat >= t.RedBandStart;
    public bool InPerfectWindow(Tuning t) => !Locked && Heat >= t.PerfectVentStart && Heat < t.HeatMax;

    public void Reset()
    {
        Heat = CoolWait = Overheat = Streak = Overclock = 0;
        StreakBelayY = OverclockBelayY = CoolantBelayY = int.MinValue;
        CoolantStored = false;
        Fired = false;
    }

    /// <summary>Cooling and the lockout timer. Call once per tick, before any weapon fires.</summary>
    public void BeginTick(Tuning t)
    {
        Fired = false;
        if (Overheat > 0)
        {
            Overheat--;
            Heat = t.HeatMax * Overheat / t.OverheatFrames;
            return;
        }
        if (Overclock > 0) Overclock--;
        if (CoolWait > 0) { CoolWait--; return; }
        if (Heat <= 0) return;
        int cool = t.CoolPerTick + Streak * t.StreakCoolBonus;
        Heat -= cool;
        if (Heat < 0) Heat = 0;
    }

    public void NoteShot(Tuning t)
    {
        Fired = true;
        CoolWait = t.CoolDelay;
        if (Overclock > 0) return;
        Heat += t.HeatPerShot;
        if (Heat >= t.HeatMax) OverheatAt(t);
    }

    /// <summary>True if the next shot would push past the gauge and lock the blaster.</summary>
    public bool WouldOverheat(Tuning t) => Overclock == 0 && Heat + t.HeatPerShot >= t.HeatMax;

    public void OverheatAt(Tuning t)
    {
        Heat = t.HeatMax;
        Overheat = t.OverheatFrames;
        CoolWait = 0;
    }

    public void Dump()
    {
        Heat = 0;
        CoolWait = 0;
        Overheat = 0;
    }

    public void AddTo(ref StateHasher h)
    {
        h.Add(Heat); h.Add(CoolWait); h.Add(Overheat);
        h.Add(Streak); h.Add(StreakBelayY);
        h.Add(Overclock); h.Add(OverclockBelayY);
        h.Add(CoolantStored); h.Add(CoolantBelayY); h.Add(Fired);
    }
}

/// <summary>A placed upgrade. Temporary supplies refill on respawn.</summary>
public sealed class Pickup
{
    public SpawnKind Kind;
    public int X, Y;
    public bool Taken;

    public void AddTo(ref StateHasher h)
    {
        h.Add((int)Kind); h.Add(X); h.Add(Y); h.Add(Taken);
    }
}

/// <summary>
/// Placeholder kept so a second weapon can still be plugged in through <see cref="IWeapon"/>.
/// The default arsenal uses <see cref="HeatBlaster"/>.
/// </summary>
public sealed class BasicShot : IWeapon
{
    public int Id => 1;
    public string Name => "Survey Blaster (basic shot)";
    public int Meter => -1;

    private int _cooldown;
    private int _buffer;

    public void Reset() { _cooldown = 0; _buffer = 0; }

    public void Tick(World world, Player player, Trigger trigger, bool canFire)
    {
        var t = world.Tuning;
        if (_cooldown > 0) _cooldown--;
        if (_buffer > 0) _buffer--;
        if (trigger.Pressed) _buffer = t.ShotBufferFrames + 1;
        if (!canFire || _buffer == 0 || _cooldown > 0) return;
        if (world.CountProjectiles(Team.Player, Id) >= t.ShotMaxOnScreen) return;

        var muzzle = player.Muzzle;
        world.Projectiles.Add(new Projectile
        {
            Kind = ProjectileKind.Pellet, Team = Team.Player, Source = Id,
            X = muzzle.X, Y = muzzle.Y, Vx = player.AimDir * t.ShotSpeed,
            WidthPx = 8, HeightPx = 6, Damage = 1, MaxAge = 120,
        });
        _buffer = 0;
        _cooldown = t.ShotCooldown;
        player.ShootPose = 14;
        world.Events |= SimEvents.Shot;
    }

    public void AddTo(ref StateHasher h) { h.Add(Id); h.Add(_cooldown); h.Add(_buffer); }
}

/// <summary>
/// Redline heat blaster. No hold-to-charge. Below the red band, shots are cool pellets (no recoil, up to 3 on screen).
/// In the red band, or during Overclock, shots are heavy and piercing and recoil. A shot that would pass the gauge
/// overheats instead of firing.
/// </summary>
public sealed class HeatBlaster : IWeapon
{
    public int Id => 1;
    public string Name => "Redline Blaster";
    public int Meter => _gauge.Heat;

    private readonly HeatGauge _gauge;
    private int _cooldown;
    private int _buffer;

    public HeatBlaster(HeatGauge gauge) => _gauge = gauge;

    public void Reset() { _cooldown = 0; _buffer = 0; }

    public void Tick(World world, Player player, Trigger trigger, bool canFire)
    {
        var t = world.Tuning;
        if (_cooldown > 0) _cooldown--;
        if (_buffer > 0) _buffer--;
        if (trigger.Pressed) _buffer = t.ShotBufferFrames + 1;
        if (!canFire || (!trigger.Held && _buffer == 0) || _cooldown > 0 || _gauge.Locked) return;

        // Keep deliberate taps responsive. Auto-repeat gives the player the full
        // cooling delay to react to the final hot shot, including a last-tick vent.
        if (world.IsClimb && t.HeldVentWindow != 0 && _buffer == 0)
        {
            if ((world.Events & SimEvents.Vent) != 0) return;
            if (_gauge.CoolWait > 0 && _gauge.InPerfectWindow(t) && _gauge.WouldOverheat(t)) return;
        }
        if (_gauge.WouldOverheat(t))
        {
            _gauge.OverheatAt(t);
            _buffer = 0;
            _cooldown = t.ShotCooldown;
            world.Events |= SimEvents.Overheat;
            return;
        }

        bool red = _gauge.InRed(t);
        if (!red && world.CountPellets() >= t.ShotMaxOnScreen) return;

        var muzzle = player.Muzzle;
        int bonus = _gauge.Streak * t.StreakDamage;
        world.Projectiles.Add(new Projectile
        {
            Kind = red ? ProjectileKind.Heavy : ProjectileKind.Pellet,
            Team = Team.Player,
            Source = Id,
            X = muzzle.X,
            Y = muzzle.Y,
            Vx = player.AimDir * (red ? t.HeavySpeed : t.ShotSpeed),
            WidthPx = red ? 12 : 8,
            HeightPx = red ? 8 : 6,
            Damage = (red ? t.HeavyDamage : 1) + bonus,
            Pierce = red,
            MaxAge = 120,
        });
        _buffer = 0;
        _cooldown = t.ShotCooldown;
        player.ShootPose = 14;
        _gauge.NoteShot(t);
        world.Events |= SimEvents.Shot;
        if (red)
        {
            player.ApplyRecoil(world);
            world.Events |= SimEvents.Recoil;
        }
    }

    public void AddTo(ref StateHasher h) { h.Add(Id); h.Add(_cooldown); h.Add(_buffer); }
}

/// <summary>The weapons Piton carries, the selected one, the shared heat gauge, and button edge tracking.</summary>
public sealed class Arsenal
{
    public List<IWeapon> Weapons { get; } = new();
    public int Selected { get; private set; }
    public IWeapon Current => Weapons[Selected];
    public HeatGauge Heat { get; } = new();

    private bool _prevShoot, _prevPrev, _prevNext, _prevVent, _prevCoolant;
    private int _heldTicks;

    public Arsenal(params IWeapon[] weapons) => Weapons.AddRange(weapons);

    public static Arsenal Default()
    {
        var arsenal = new Arsenal();
        arsenal.Weapons.Add(new HeatBlaster(arsenal.Heat));
        return arsenal;
    }

    public void Reset()
    {
        foreach (var w in Weapons) w.Reset();
        Heat.Reset();
        _heldTicks = 0;
        _prevShoot = _prevPrev = _prevNext = _prevVent = _prevCoolant = false;
    }

    public void Tick(World world, Player player, InputFrame input)
    {
        var gauge = Heat;
        gauge.BeginTick(world.Tuning);

        bool vent = input.Has(Buttons.Vent), coolant = input.Has(Buttons.Coolant);
        if (vent && !_prevVent) TryVent(world, player, gauge);
        if (coolant && !_prevCoolant) TryCoolant(world, gauge);
        _prevVent = vent;
        _prevCoolant = coolant;

        bool prevBtn = input.Has(Buttons.WeaponPrev), nextBtn = input.Has(Buttons.WeaponNext);
        if (prevBtn && nextBtn && !(_prevPrev && _prevNext)) Selected = 0;
        else if (prevBtn && !_prevPrev) Selected = (Selected + Weapons.Count - 1) % Weapons.Count;
        else if (nextBtn && !_prevNext) Selected = (Selected + 1) % Weapons.Count;
        _prevPrev = prevBtn;
        _prevNext = nextBtn;

        bool held = input.Has(Buttons.Shoot);
        _heldTicks = held ? _heldTicks + 1 : 0;
        var trigger = new Trigger(held, held && !_prevShoot, !held && _prevShoot, _heldTicks);
        _prevShoot = held;

        bool canFire = !player.Dead && player.KnockTimer == 0 && player.PlowTicks == 0 && !gauge.Locked;
        for (int i = 0; i < Weapons.Count; i++)
            Weapons[i].Tick(world, player, i == Selected ? trigger : default, canFire && i == Selected);
    }

    /// <summary>
    /// GDD 10.1: outside the perfect window, Vent dumps heat with no blast. Inside the short window just before
    /// overheating, Vent dumps the heat as a short-range vent blast. Vent does nothing during the overheat lockout.
    /// </summary>
    private static void TryVent(World world, Player player, HeatGauge gauge)
    {
        var t = world.Tuning;
        if (gauge.Locked || gauge.Heat <= 0 || player.Dead) return;
        bool perfect = gauge.InPerfectWindow(t);
        gauge.Dump();
        world.Events |= SimEvents.Vent;
        if (!perfect) return;

        var muzzle = player.Muzzle;
        int range = t.VentBlastRangePx;
        world.Projectiles.Add(new Projectile
        {
            Kind = ProjectileKind.VentBlast,
            Team = Team.Player,
            Source = 1,
            X = muzzle.X + player.AimDir * Fx.Px(range / 2),
            Y = muzzle.Y,
            Vx = 0,
            WidthPx = range,
            HeightPx = 20,
            Damage = t.VentBlastDamage + gauge.Streak * t.StreakDamage,
            Pierce = true,
            HitsTiles = false,
            MaxAge = t.VentBlastFrames,
        });
        world.Events |= SimEvents.PerfectVent;
    }

    /// <summary>Use coolant: instant full vent of a stored canister. Pickup only stores it.</summary>
    private static void TryCoolant(World world, HeatGauge gauge)
    {
        if (!gauge.CoolantStored) return;
        if (gauge.Heat <= 0 && !gauge.Locked) return;
        gauge.Dump();
        gauge.CoolantStored = false;
        gauge.CoolantBelayY = int.MinValue;
        world.Events |= SimEvents.CoolantUsed;
    }

    public void AddTo(ref StateHasher h)
    {
        h.Add(Selected); h.Add(_prevShoot); h.Add(_prevPrev); h.Add(_prevNext); h.Add(_heldTicks);
        h.Add(_prevVent); h.Add(_prevCoolant);
        Heat.AddTo(ref h);
        foreach (var w in Weapons) w.AddTo(ref h);
    }
}
