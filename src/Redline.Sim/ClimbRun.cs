namespace Redline.Sim;

public sealed class PlowCharge : IWeapon
{
    public int Id => 2;
    public string Name => "Plow Charge";
    public int Meter => -1;
    public int Cooldown => _cooldown;
    private int _cooldown;
    public void Reset() => _cooldown = 0;
    public void AddTo(ref StateHasher h) { h.Add(Id); h.Add(_cooldown); }

    public void Tick(World world, Player player, Trigger trigger, bool canFire)
    {
        if (_cooldown > 0) _cooldown--;
        if (!canFire || !trigger.Pressed || _cooldown != 0) return;
        var heat = world.Arsenal.Heat;
        player.PlowDamage = 2 + 6 * heat.Heat / world.Tuning.HeatMax;
        heat.Dump();
        player.PlowTicks = 18;
        player.Dashing = player.DashMomentum = false;
        player.KickTimer = player.WallDir = 0;
        _cooldown = 40;
        world.Events |= SimEvents.DashStarted;
    }
}

public sealed partial class World
{
    public bool IsClimb => Level.Id == Climb.LevelId;
    public int Wave { get; private set; }
    public bool WavesLocked => Wave is 1 or 2;
    public bool ScrapBroken { get; private set; }
    public bool Finished { get; private set; }
    public int CarX { get; private set; }
    public int CarY { get; private set; }
    public int PileTile { get; private set; }
    private bool _descending;

    private void ResetClimb()
    {
        if (!IsClimb) return;
        ClearCar();
        if (BossDefeats > 0)
        {
            Boss!.Alive = false;
            Boss.State = Sim.Boss.Defeated;
            Boss.Hp = 0;
        }
        _descending = Room == 6 && Player.Y < 40 * Fx.Tile;
        if (Room == 6 && !_descending)
        {
            Wave = 0;
            Level.Fill(64, 23, 77, 23, Tile.Solid);
            Level.Fill(72, 42, 77, 42, Tile.Empty);
            foreach (var enemy in Enemies)
                if (enemy is Flyer) enemy.Alive = false;
        }
        else
        {
            Wave = Room is 6 or 7 ? 3 : 0;
            if (_descending)
                foreach (var enemy in Enemies)
                    if (enemy.Room == 6) enemy.Alive = false;
            Level.Fill(64, 23, 77, 23, Tile.Empty);
            Level.Fill(72, 42, 77, 42, Tile.Empty);
        }
        Level.Fill(72, 19, 76, 19, Tile.Empty);
    }

    private void StepClimb()
    {
        var p = Player;
        if (p.Dead) return;
        if (_descending && p.Y >= 40 * Fx.Tile)
        {
            foreach (var e in Enemies)
                if (e.Room == 6) e.Reset(Tuning);
            ResetClimb();
        }
        if (Room == 6 && (Wave == 0 || WavesLocked))
        {
            if (Wave == 0 && p.Y <= Climb.CombatFloor * Fx.Tile)
            {
                Wave = 1;
                Level.Fill(72, 42, 77, 42, Tile.Solid);
            }
            else if (WavesLocked && !Enemies.Exists(e => e.Room == 6 && e.Alive))
            {
                Wave++;
                if (Wave == 2)
                {
                    foreach (var e in Enemies)
                        if (e is Flyer)
                        {
                            e.Reset(Tuning);
                            // Spawn at the far patrol end, never on top of Piton.
                            e.X = (p.X < 54 * Fx.Tile ? 60 : 48) * Fx.Tile;
                        }
                }
                else
                {
                    Level.Fill(64, 23, 77, 23, Tile.Empty);
                    Level.Fill(72, 42, 77, 42, Tile.Empty);
                }
            }
        }
        if (Room == 7)
        {
            if (Boss!.Active) Level.Fill(72, 19, 76, 19, Tile.Solid);
            if (CarY > 0)
            {
                CarY += Fx.Px(6);
                if (FxRect.FromCenter(CarX, CarY, 42, 16).Overlaps(p.Hurtbox)) p.Hurt(this, 3, CarX);
                if (CarY >= Fx.Px(294))
                {
                    CarY = 0;
                    PileTile = Fx.Clamp(CarX / Fx.Tile, 43, 76);
                    Level.Fill(PileTile - 1, 17, PileTile + 1, 17, Tile.OneWay);
                    Events |= SimEvents.BossSlam;
                }
            }
            if (ScrapBroken && p.Grounded && p.Y == 14 * Fx.Tile && p.X < 48 * Fx.Tile)
                Finished = true;
        }
        if (p.PlowTicks == 0) return;
        var nose = FxRect.FromCenter(p.X + p.Facing * Fx.Px(10), p.Y - Fx.Px(12), 20, 24);
        if (BossDefeats > 0 && !ScrapBroken && nose.Overlaps(FxRect.FromFoot(Fx.Px(808), 14 * Fx.Tile, 16, 64)))
        {
            ScrapBroken = true;
            Level.Fill(50, 10, 50, 13, Tile.Empty);
            Events |= SimEvents.BossSlam;
        }
        if (p.PlowDamage == 0) return;
        foreach (var e in Enemies)
        {
            if (e.Room != Room || !e.Vulnerable || !nose.Overlaps(e.Hurtbox)) continue;
            if (e.TakeHit(this, p.PlowDamage))
            {
                EnemiesKilled++;
                OnEnemyKilled();
                Events |= SimEvents.EnemyKilled;
            }
            Events |= SimEvents.EnemyHit;
            p.PlowDamage = 0;
            break;
        }
    }

    internal void OpenSummit()
    {
        ClearCar();
        Level.Fill(72, 19, 76, 19, Tile.Empty);
        Level.Fill(44, 14, 61, 14, Tile.OneWay);
        Level.Fill(50, 10, 50, 13, Tile.Solid);
        Arsenal.Weapons.Add(new PlowCharge());
        if (!Player.DoubleJump)
            Pickups.Add(new Pickup { Kind = SpawnKind.DoubleJump, X = 59 * Fx.Tile, Y = 19 * Fx.Tile });
    }

    internal void DropCar(int x)
    {
        ClearCar();
        CarX = x;
        CarY = Fx.Px(52);
    }

    private void ClearCar()
    {
        if (PileTile != 0) Level.Fill(PileTile - 1, 17, PileTile + 1, 17, Tile.Empty);
        CarX = CarY = PileTile = 0;
    }

    private void AddClimbState(ref StateHasher h)
    {
        if (Tuning.HeldVentWindow != 0) h.Add(Tuning.HeldVentWindow);
        h.Add(Wave); h.Add(_descending); h.Add(ScrapBroken); h.Add(Finished);
        h.Add(CarX); h.Add(CarY); h.Add(PileTile);
        h.Add(Player.DoubleJump); h.Add(Player.AirJumpUsed);
        h.Add(Player.PlowTicks); h.Add(Player.PlowDamage);
        h.Add((int)Level.At(72, 19));
        h.Add((int)Level.At(72, 42));
        h.Add((int)Level.At(72, 23));
    }
}
