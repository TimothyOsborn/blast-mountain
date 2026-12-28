using System.Collections.Generic;

namespace Redline.Sim;

/// <summary>
/// The shoot button as a weapon sees it this tick. <see cref="HeldTicks"/> counts how long it has been held
/// (0 when up), so hold-and-release mechanics need no extra plumbing.
/// </summary>
public readonly record struct Trigger(bool Held, bool Pressed, bool Released, int HeldTicks);

/// <summary>
/// A swappable weapon. The arsenal calls <see cref="Tick"/> once per simulation tick, after Piton has moved.
/// A weapon owns all of its state (cooldowns, buffers, charge, energy) and must hash all of it, so replays stay exact.
/// To add a mechanic, implement this interface and add it to <see cref="Arsenal"/>; nothing else needs to change.
/// </summary>
public interface IWeapon
{
    /// <summary>Unique id; projectiles carry it in <see cref="Projectile.Source"/>.</summary>
    int Id { get; }
    string Name { get; }
    /// <summary>0..256 for a HUD meter (charge, heat, energy). Weapons without one return -1.</summary>
    int Meter { get; }
    void Reset();
    /// <param name="canFire">False while Piton is dead or in knockback; buffers and timers still tick.</param>
    void Tick(World world, Player player, Trigger trigger, bool canFire);
    void AddTo(ref StateHasher h);
}

/// <summary>
/// The survey blaster's placeholder: a plain horizontal shot, a few on screen at once, with a short press buffer.
/// The final blaster mechanic is still being designed and will replace or extend this.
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
            Kind = ProjectileKind.Pellet,
            Team = Team.Player,
            Source = Id,
            X = muzzle.X,
            Y = muzzle.Y,
            Vx = player.AimDir * t.ShotSpeed,
            WidthPx = 8,
            HeightPx = 6,
            Damage = 1,
            MaxAge = 120,
        });
        _buffer = 0;
        _cooldown = t.ShotCooldown;
        player.ShootPose = 14;
        world.Events |= SimEvents.Shot;
    }

    public void AddTo(ref StateHasher h) { h.Add(Id); h.Add(_cooldown); h.Add(_buffer); }
}

/// <summary>The weapons Piton carries, the selected one, and the shoot-button edge tracking.</summary>
public sealed class Arsenal
{
    public List<IWeapon> Weapons { get; } = new();
    public int Selected { get; private set; }
    public IWeapon Current => Weapons[Selected];

    private bool _prevShoot, _prevPrev, _prevNext;
    private int _heldTicks;

    public Arsenal(params IWeapon[] weapons) => Weapons.AddRange(weapons);

    public static Arsenal Default() => new(new BasicShot());

    public void Reset()
    {
        foreach (var w in Weapons) w.Reset();
        _heldTicks = 0;
    }

    public void Tick(World world, Player player, InputFrame input)
    {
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

        bool canFire = !player.Dead && player.KnockTimer == 0;
        for (int i = 0; i < Weapons.Count; i++)
            Weapons[i].Tick(world, player, i == Selected ? trigger : default, canFire && i == Selected);
    }

    public void AddTo(ref StateHasher h)
    {
        h.Add(Selected); h.Add(_prevShoot); h.Add(_prevPrev); h.Add(_prevNext); h.Add(_heldTicks);
        foreach (var w in Weapons) w.AddTo(ref h);
    }
}
