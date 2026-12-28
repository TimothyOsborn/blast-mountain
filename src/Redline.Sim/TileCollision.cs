namespace Redline.Sim;

/// <summary>
/// Swept AABB-versus-tile collision in subpixels, one axis at a time. A move stops flush against the first blocking
/// tile edge along the sweep, so nothing tunnels at any speed. One-way tiles block only downward moves that start
/// at or above their top edge.
/// </summary>
public static class TileCollision
{
    private const int TileShift = 12; // log2(Fx.Tile)

    public static bool BlocksSides(Tile t) => t == Tile.Solid;

    /// <summary>Moves the box horizontally. Returns true if a wall stopped it.</summary>
    public static bool MoveX(Level level, ref FxRect box, int dx)
    {
        if (dx == 0) return false;
        int top = box.Top >> TileShift, bottom = (box.Bottom - 1) >> TileShift;
        if (dx > 0)
        {
            int from = box.Right >> TileShift, to = (box.Right + dx - 1) >> TileShift;
            for (int c = from; c <= to; c++)
                if (c * Fx.Tile >= box.Right && ColumnBlocked(level, c, top, bottom))
                {
                    box = box with { X = c * Fx.Tile - box.W };
                    return true;
                }
        }
        else
        {
            int from = (box.Left - 1) >> TileShift, to = (box.Left + dx) >> TileShift;
            for (int c = from; c >= to; c--)
                if ((c + 1) * Fx.Tile <= box.Left && ColumnBlocked(level, c, top, bottom))
                {
                    box = box with { X = (c + 1) * Fx.Tile };
                    return true;
                }
        }
        box = box with { X = box.X + dx };
        return false;
    }

    /// <summary>Moves the box vertically. Returns true if the floor or ceiling stopped it.</summary>
    public static bool MoveY(Level level, ref FxRect box, int dy, bool landOnOneWay = true)
    {
        if (dy == 0) return false;
        int left = box.Left >> TileShift, right = (box.Right - 1) >> TileShift;
        if (dy > 0)
        {
            int from = box.Bottom >> TileShift, to = (box.Bottom + dy - 1) >> TileShift;
            for (int r = from; r <= to; r++)
                if (r * Fx.Tile >= box.Bottom && RowBlocksFall(level, r, left, right, landOnOneWay))
                {
                    box = box with { Y = r * Fx.Tile - box.H };
                    return true;
                }
        }
        else
        {
            int from = (box.Top - 1) >> TileShift, to = (box.Top + dy) >> TileShift;
            for (int r = from; r >= to; r--)
                if ((r + 1) * Fx.Tile <= box.Top && RowBlocksRise(level, r, left, right))
                {
                    box = box with { Y = (r + 1) * Fx.Tile };
                    return true;
                }
        }
        box = box with { Y = box.Y + dy };
        return false;
    }

    /// <summary>True if the box rests exactly on a solid or one-way tile top.</summary>
    public static bool OnGround(Level level, in FxRect box)
    {
        if ((box.Bottom & (Fx.Tile - 1)) != 0) return false;
        int r = box.Bottom >> TileShift;
        return RowBlocksFall(level, r, box.Left >> TileShift, (box.Right - 1) >> TileShift, true);
    }

    /// <summary>True if a solid wall lies within <paramref name="reach"/> subpixels on side <paramref name="dir"/> (±1).</summary>
    public static bool WallWithin(Level level, in FxRect box, int dir, int reach)
    {
        if (reach < 1) reach = 1;
        int top = box.Top >> TileShift, bottom = (box.Bottom - 1) >> TileShift;
        int edge = dir > 0 ? box.Right : box.Left - 1;
        int far = dir > 0 ? box.Right + reach - 1 : box.Left - reach;
        int c0 = edge >> TileShift, c1 = far >> TileShift;
        int step = dir > 0 ? 1 : -1;
        for (int c = c0; ; c += step)
        {
            if (ColumnBlocked(level, c, top, bottom)) return true;
            if (c == c1) return false;
        }
    }

    /// <summary>True if the box overlaps a spike's hazard area (the lower 10 px of the tile).</summary>
    public static bool TouchesSpike(Level level, in FxRect box)
    {
        int left = box.Left >> TileShift, right = (box.Right - 1) >> TileShift;
        int top = box.Top >> TileShift, bottom = (box.Bottom - 1) >> TileShift;
        for (int r = top; r <= bottom; r++)
            for (int c = left; c <= right; c++)
                if (level.At(c, r) == Tile.Spike)
                {
                    var hazard = new FxRect(c * Fx.Tile + Fx.Px(1), r * Fx.Tile + Fx.Px(6), Fx.Px(14), Fx.Px(10));
                    if (hazard.Overlaps(box)) return true;
                }
        return false;
    }

    public static bool SolidAt(Level level, int subX, int subY) => level.At(subX >> TileShift, subY >> TileShift) == Tile.Solid;

    private static bool ColumnBlocked(Level level, int c, int top, int bottom)
    {
        for (int r = top; r <= bottom; r++)
            if (BlocksSides(level.At(c, r))) return true;
        return false;
    }

    private static bool RowBlocksRise(Level level, int r, int left, int right)
    {
        for (int c = left; c <= right; c++)
            if (level.At(c, r) == Tile.Solid) return true;
        return false;
    }

    private static bool RowBlocksFall(Level level, int r, int left, int right, bool oneWay)
    {
        for (int c = left; c <= right; c++)
        {
            var t = level.At(c, r);
            if (t == Tile.Solid || (oneWay && t == Tile.OneWay)) return true;
        }
        return false;
    }
}
