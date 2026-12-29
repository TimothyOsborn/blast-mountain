using System;
using System.Collections.Generic;
using System.Text;

namespace Redline.Sim;

public enum Tile : byte
{
    Empty = 0,
    Solid = 1,
    /// <summary>Solid only from above: you can jump up through it and land on it.</summary>
    OneWay = 2,
    /// <summary>Instant-kill hazard. Not solid; its hazard box is the lower 10 px of the tile.</summary>
    Spike = 3,

    // Slopes are floors only: the collision box passes through them and Piton's feet stand on the surface.
    // Back them with solid tiles. "Up" means the floor rises to the right.
    /// <summary>45 degrees, rising to the right: one tile across, one tile up.</summary>
    SlopeUp = 4,
    /// <summary>45 degrees, rising to the left.</summary>
    SlopeDown = 5,
    /// <summary>Lower half of a 22.5 degree slope rising to the right (two tiles across, one up).</summary>
    GentleUpLow = 6,
    /// <summary>Upper half of a 22.5 degree slope rising to the right.</summary>
    GentleUpHigh = 7,
    /// <summary>Upper half of a 22.5 degree slope rising to the left.</summary>
    GentleDownHigh = 8,
    /// <summary>Lower half of a 22.5 degree slope rising to the left.</summary>
    GentleDownLow = 9,
}

public static class Tiles
{
    public static bool IsSlope(Tile t) => t >= Tile.SlopeUp && t <= Tile.GentleDownLow;

    /// <summary>
    /// Depth of a slope's surface below the tile's top edge, in subpixels, at <paramref name="localX"/> subpixels
    /// from the tile's left edge (0 to <see cref="Fx.Tile"/> - 1). Adjacent slope tiles meet exactly.
    /// </summary>
    public static int SlopeDepth(Tile t, int localX)
    {
        const int T = Fx.Tile, H = Fx.Tile / 2;
        var (from, to) = t switch
        {
            Tile.SlopeUp => (T, 0),
            Tile.SlopeDown => (0, T),
            Tile.GentleUpLow => (T, H),
            Tile.GentleUpHigh => (H, 0),
            Tile.GentleDownHigh => (0, H),
            Tile.GentleDownLow => (H, T),
            _ => (0, 0),
        };
        return from + (to - from) * localX / T;
    }
}

/// <summary>A camera room in tile coordinates. The camera locks to the room the player stands in.</summary>
public sealed record Room(string Name, int X, int Y, int W, int H)
{
    public bool ContainsTile(int tx, int ty) => tx >= X && tx < X + W && ty >= Y && ty < Y + H;
    public FxRect Bounds => new(X * Fx.Tile, Y * Fx.Tile, W * Fx.Tile, H * Fx.Tile);
}

public enum SpawnKind { Walker, Turret, Flyer, Boss, Belay, Overclock, Coolant, DoubleJump }

/// <summary>An entity placed in the level. (X, Y) is the bottom-centre in pixels; A and B are kind-specific.</summary>
public sealed record Spawn(SpawnKind Kind, int X, int Y, int Facing = -1, int A = 0, int B = 0);

/// <summary>A tile map with camera rooms and entity spawns. Tile (0, 0) is the top-left; Y grows downward.</summary>
public sealed class Level
{
    public string Id { get; }
    public int Width { get; }
    public int Height { get; }
    private readonly Tile[] _tiles;
    public List<Room> Rooms { get; } = new();
    public List<Spawn> Spawns { get; } = new();
    public List<(int X, int Y, string Text)> Signs { get; } = new();
    /// <summary>Where Piton starts (feet, subpixels) until a belay is lit.</summary>
    public FxVec Start { get; set; }

    public Level(string id, int width, int height)
    {
        Id = id;
        Width = width;
        Height = height;
        _tiles = new Tile[width * height];
    }

    /// <summary>Outside the map: the sides are solid, above and below are empty.</summary>
    public Tile At(int tx, int ty)
    {
        if (tx < 0 || tx >= Width) return Tile.Solid;
        if (ty < 0 || ty >= Height) return Tile.Empty;
        return _tiles[ty * Width + tx];
    }

    internal Level CopyForRun()
    {
        var copy = new Level(Id, Width, Height) { Start = Start };
        _tiles.CopyTo(copy._tiles, 0);
        copy.Rooms.AddRange(Rooms);
        copy.Spawns.AddRange(Spawns);
        copy.Signs.AddRange(Signs);
        return copy;
    }

    public void Set(int tx, int ty, Tile t)
    {
        if (tx >= 0 && tx < Width && ty >= 0 && ty < Height) _tiles[ty * Width + tx] = t;
    }

    /// <summary>Fills an inclusive tile rectangle.</summary>
    public void Fill(int x0, int y0, int x1, int y1, Tile t)
    {
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                Set(x, y, t);
    }

    public int RoomIndexAt(int subX, int subY)
    {
        int tx = subX >> 12, ty = subY >> 12;
        for (int i = 0; i < Rooms.Count; i++)
            if (Rooms[i].ContainsTile(tx, ty)) return i;
        return -1;
    }

    public FxRect PixelBounds => new(0, 0, Width * Fx.Tile, Height * Fx.Tile);

    public const string DefaultId = Climb.LevelId;

    public static Level ById(string id) => id switch
    {
        Climb.LevelId => Climb.Build(),
        Gym.LevelId => Gym.Build(),
        _ => throw new ArgumentException($"Unknown level '{id}'."),
    };

    /// <summary>ASCII dump for the CLI: # solid, = one-way, ^ spike, / and \ steep slopes, ' and ` gentle slopes.</summary>
    public string ToAscii()
    {
        var sb = new StringBuilder();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
                sb.Append(At(x, y) switch
                {
                    Tile.Solid => '#', Tile.OneWay => '=', Tile.Spike => '^',
                    Tile.SlopeUp => '/', Tile.SlopeDown => '\\',
                    Tile.GentleUpLow or Tile.GentleUpHigh => '\'', Tile.GentleDownHigh or Tile.GentleDownLow => '`',
                    _ => '.',
                });
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
