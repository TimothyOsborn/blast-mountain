namespace Redline.Sim;

public enum Team { Player, Enemy }

/// <summary>What a projectile looks like; the view picks a sprite from this. Behaviour lives in the fields.</summary>
public enum ProjectileKind { Pellet, EnemyBullet, Bomb, Scrap, Shockwave, Heavy, VentBlast }

/// <summary>A moving hitbox. (X, Y) is the centre in subpixels.</summary>
public sealed class Projectile
{
    public ProjectileKind Kind;
    public Team Team;
    /// <summary>Which weapon (player shots) or enemy fired it, so weapons can count their own shots.</summary>
    public int Source;
    public int X, Y, Vx, Vy, Gravity;
    public int WidthPx, HeightPx;
    public int Damage = 1;
    public int Age, MaxAge = 600;
    public bool Pierce, HitsTiles = true, Alive = true;

    public FxRect Box => FxRect.FromCenter(X, Y, WidthPx, HeightPx);

    public void AddTo(ref StateHasher h)
    {
        h.Add((int)Kind); h.Add((int)Team); h.Add(Source);
        h.Add(X); h.Add(Y); h.Add(Vx); h.Add(Vy); h.Add(Gravity);
        h.Add(WidthPx); h.Add(HeightPx); h.Add(Damage); h.Add(Age); h.Add(MaxAge);
        h.Add(Pierce); h.Add(HitsTiles); h.Add(Alive);
    }
}
