using System;

namespace Redline.Sim;

/// <summary>
/// Fixed-point units. Positions and speeds are integers in subpixels: 1/256 of a pixel. One tile is 16 px.
/// The simulation never touches floating point, so it is bit-exact on every platform and runtime.
/// </summary>
public static class Fx
{
    public const int Shift = 8;
    public const int One = 1 << Shift;          // one pixel in subpixels
    public const int TilePx = 16;
    public const int Tile = TilePx * One;        // one tile in subpixels

    public static int Px(int pixels) => pixels * One;
    /// <summary>Whole pixel containing a subpixel coordinate (floor, also for negatives).</summary>
    public static int ToPx(int sub) => sub >> Shift;
    public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
    public static int Sign(int v) => v > 0 ? 1 : (v < 0 ? -1 : 0);
    public static int MoveToward(int v, int target, int step) =>
        v < target ? Math.Min(v + step, target) : Math.Max(v - step, target);

    /// <summary>Quarter-wave sine table, 64 steps, scaled to 4096. Lookup only, so it is identical everywhere.</summary>
    private static readonly short[] QuarterSine =
    {
        0, 101, 201, 301, 401, 501, 601, 700, 799, 897, 995, 1092, 1189, 1285, 1380, 1474,
        1567, 1660, 1751, 1842, 1931, 2019, 2106, 2191, 2276, 2359, 2440, 2520, 2598, 2675, 2751, 2824,
        2896, 2967, 3035, 3102, 3166, 3229, 3290, 3349, 3406, 3461, 3513, 3564, 3612, 3659, 3703, 3745,
        3784, 3822, 3857, 3889, 3920, 3948, 3973, 3996, 4017, 4036, 4052, 4065, 4076, 4085, 4091, 4095, 4096,
    };

    /// <summary>Sine of an angle in 1/256 turns, scaled to 4096.</summary>
    public static int Sin256(int angle)
    {
        int a = angle & 255;
        int quadrant = a >> 6;
        int i = a & 63;
        return quadrant switch
        {
            0 => QuarterSine[i],
            1 => QuarterSine[64 - i],
            2 => -QuarterSine[i],
            _ => -QuarterSine[64 - i],
        };
    }
}

/// <summary>A 2D vector in subpixels. Y points down, like the screen.</summary>
public readonly record struct FxVec(int X, int Y)
{
    public static FxVec operator +(FxVec a, FxVec b) => new(a.X + b.X, a.Y + b.Y);
    public static FxVec operator -(FxVec a, FxVec b) => new(a.X - b.X, a.Y - b.Y);
    public static FxVec FromPx(int x, int y) => new(x * Fx.One, y * Fx.One);
    public override string ToString() => $"({X / (double)Fx.One:0.00}, {Y / (double)Fx.One:0.00})px";
}

/// <summary>An axis-aligned box in subpixels: (X, Y) is the top-left corner. Right and Bottom are exclusive.</summary>
public readonly record struct FxRect(int X, int Y, int W, int H)
{
    public int Left => X;
    public int Top => Y;
    public int Right => X + W;
    public int Bottom => Y + H;
    public int CenterX => X + W / 2;
    public int CenterY => Y + H / 2;

    public bool Overlaps(in FxRect o) => X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
    public FxRect Offset(int dx, int dy) => new(X + dx, Y + dy, W, H);

    public static FxRect FromPx(int x, int y, int w, int h) => new(x * Fx.One, y * Fx.One, w * Fx.One, h * Fx.One);
    /// <summary>A box of the given pixel size whose bottom-centre sits at (footX, footY).</summary>
    public static FxRect FromFoot(int footX, int footY, int wPx, int hPx) =>
        new(footX - wPx * Fx.One / 2, footY - hPx * Fx.One, wPx * Fx.One, hPx * Fx.One);
    /// <summary>A box of the given pixel size centred on (cx, cy).</summary>
    public static FxRect FromCenter(int cx, int cy, int wPx, int hPx) =>
        new(cx - wPx * Fx.One / 2, cy - hPx * Fx.One / 2, wPx * Fx.One, hPx * Fx.One);
}
