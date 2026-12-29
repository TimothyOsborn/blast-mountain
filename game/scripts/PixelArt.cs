using System;
using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Native-resolution sprite sheets, derived hit/telegraph frames, tile baking and pixel text.
/// </summary>
public static class PixelArt
{
    public static readonly Color Outline = new("10101e");
    public static readonly Color Graphite = new("3a3d45");
    public static readonly Color GraphiteLight = new("5b606b");
    public static readonly Color Orange = new("ff7a1a");
    public static readonly Color OrangeDark = new("c4520e");
    public static readonly Color OrangeLight = new("ffb05c");
    public static readonly Color VisorGlass = new("1d2b2a");
    public static readonly Color VisorGlint = new("6fe3cf");
    public static readonly Color Rust = new("9c4a2f");
    public static readonly Color RustLight = new("c06a43");
    public static readonly Color Steel = new("6d7680");
    public static readonly Color SteelLight = new("9aa3ad");
    public static readonly Color Moss = new("3f8f6f");
    public static readonly Color MossLight = new("67b88f");
    public static readonly Color Hazard = new("d9a21b");
    public static readonly Color HazardDark = new("8a6410");
    public static readonly Color Eye = new("e0e04a");
    // Reserved: never used in backgrounds or tiles.
    public static readonly Color PlayerShot = new("fff2a8");
    public static readonly Color PlayerShotCore = new("ffffff");
    public static readonly Color EnemyShot = new("ff3d7f");
    public static readonly Color EnemyShotDark = new("a3134a");
    public static readonly Color SpikeRed = new("e8344a");
    public static readonly Color SpikeTip = new("ffe8ea");
    public static readonly Color TelegraphFlash = new("ffd23a");
    public static readonly Color HitFlash = new("ffffff");

    public enum Pose { Idle0, Idle1, Run0, Run1, Run2, Run3, Jump, Fall, Dash, WallSlide, WallKick, Hurt }

    public sealed class Sprite
    {
        public ImageTexture Right = null!, Left = null!, FlashRight = null!, FlashLeft = null!, HitRight = null!, HitLeft = null!;
        public int W, H;
        public ImageTexture Get(int facing, bool flash = false, bool hit = false) =>
            hit ? (facing < 0 ? HitLeft : HitRight) : flash ? (facing < 0 ? FlashLeft : FlashRight) : (facing < 0 ? Left : Right);
    }

    public static readonly Dictionary<(Pose, bool arm), Sprite> Piton = new();
    public static Sprite VisorCrack = null!;
    public static Sprite[] Walker = null!;      // walk0, walk1, windup, lunge
    public static Sprite[] Turret = null!;      // idle, windup
    public static Sprite[] Flyer = null!;       // drift0, drift1
    public static Sprite[] Boss = null!;        // idle, ram windup, hop windup, volley windup, stunned
    public static Sprite Pellet = null!, Heavy = null!, VentBlast = null!, Bullet = null!, Bomb = null!, Scrap = null!, Shockwave = null!;
    public static ImageTexture Overclock = null!, CoolantCan = null!;
    private static Image _basalt = null!, _tiles = null!;
    private static readonly Dictionary<Tile, Image> _slopes = new();
    public static ImageTexture BelayOff = null!, BelayOn = null!;
    public static ImageTexture Backdrop = null!, FarRidge = null!, NearRidge = null!;
    private static bool _built;

    public static void Build()
    {
        if (_built) return;
        _built = true;
        var piton = Sheet("piton");
        foreach (Pose pose in Enum.GetValues<Pose>())
            for (int row = 0; row < 2; row++)
                Piton[(pose, row == 1)] = MakeSprite(piton.GetRegion(new Rect2I((int)pose * 24, row * 32, 24, 32)));
        VisorCrack = MakeSprite(DrawCrack(), outline: false);
        Walker = Strip("walker", 4);
        Turret = Strip("turret", 2);
        Flyer = Strip("flyer", 2);
        Boss = Strip("ramjaw", 5);
        Pellet = MakeSprite(DrawPellet());
        Heavy = MakeSprite(DrawHeavy());
        VentBlast = MakeSprite(DrawVentBlast());
        Overclock = Tex(DrawOverclock());
        CoolantCan = Tex(DrawCoolant());
        Bullet = MakeSprite(DrawBullet());
        Bomb = MakeSprite(DrawBomb());
        Scrap = MakeSprite(DrawScrap());
        Shockwave = MakeSprite(DrawShockwave());
        _basalt = Sheet("basalt");
        _tiles = Sheet("tiles");
        for (var t = Tile.SlopeUp; t <= Tile.GentleDownLow; t++) _slopes[t] = DrawSlope(t);
        var lamp = Sheet("belay");
        BelayOff = Tex(lamp.GetRegion(new Rect2I(0, 0, 16, 42)));
        BelayOn = Tex(lamp.GetRegion(new Rect2I(16, 0, 16, 42)));
        Backdrop = Tex(Sheet("sky"));
        FarRidge = Tex(Sheet("peaks"));
        NearRidge = Tex(Sheet("foundry"));
    }

    private static Image Sheet(string name)
    {
        string path = $"res://art/{name}.png";
        // A fresh CLI checkout may not have run the editor import yet.
        // Exported builds contain imported textures instead of source PNGs.
        var image = FileAccess.FileExists(path) ? Image.LoadFromFile(path) : GD.Load<Texture2D>(path).GetImage();
        image.Convert(Image.Format.Rgba8);
        return image;
    }

    private static Sprite[] Strip(string name, int count)
    {
        var image = Sheet(name);
        int w = image.GetWidth() / count;
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
            frames[i] = MakeSprite(image.GetRegion(new Rect2I(i * w, 0, w, image.GetHeight())));
        return frames;
    }

    // ------------------------------------------------------------------ helpers

    private static Image New(int w, int h) => Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

    private static void Rect(Image img, int x, int y, int w, int h, Color c)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if (i >= 0 && j >= 0 && i < img.GetWidth() && j < img.GetHeight()) img.SetPixel(i, j, c);
    }

    private static void Px(Image img, int x, int y, Color c) => Rect(img, x, y, 1, 1, c);

    private static void Disc(Image img, int cx, int cy, int r, Color c)
    {
        for (int j = -r; j <= r; j++)
            for (int i = -r; i <= r; i++)
                if (i * i + j * j <= r * r + r) Px(img, cx + i, cy + j, c);
    }

    /// <summary>1 px dark outline around every opaque pixel (4-neighbourhood).</summary>
    private static void AddOutline(Image img)
    {
        int w = img.GetWidth(), h = img.GetHeight();
        var solid = new bool[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                solid[x, y] = img.GetPixel(x, y).A > 0.5f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (solid[x, y]) continue;
                bool edge = (x > 0 && solid[x - 1, y]) || (x < w - 1 && solid[x + 1, y]) ||
                            (y > 0 && solid[x, y - 1]) || (y < h - 1 && solid[x, y + 1]);
                if (edge) img.SetPixel(x, y, Outline);
            }
    }

    private static Image Recolor(Image src, Color c)
    {
        var img = (Image)src.Duplicate();
        for (int y = 0; y < img.GetHeight(); y++)
            for (int x = 0; x < img.GetWidth(); x++)
            {
                var p = img.GetPixel(x, y);
                if (p.A > 0.5f && p != Outline) img.SetPixel(x, y, c);
            }
        return img;
    }

    /// <summary>Blends every body pixel toward a colour, keeping the shading (telegraphs read as "lit up", not as a hit).</summary>
    private static Image Tint(Image src, Color c, float amount)
    {
        var img = (Image)src.Duplicate();
        for (int y = 0; y < img.GetHeight(); y++)
            for (int x = 0; x < img.GetWidth(); x++)
            {
                var p = img.GetPixel(x, y);
                if (p.A > 0.5f && p != Outline) img.SetPixel(x, y, p.Lerp(c, amount));
            }
        return img;
    }

    private static ImageTexture Tex(Image img) => ImageTexture.CreateFromImage(img);

    private static Image Mirror(Image src)
    {
        var img = (Image)src.Duplicate();
        img.FlipX();
        return img;
    }

    private static Sprite MakeSprite(Image img, bool outline = true)
    {
        if (outline) AddOutline(img);
        var flash = Tint(img, TelegraphFlash, 0.6f);
        var hit = Recolor(img, HitFlash);
        return new Sprite
        {
            W = img.GetWidth(), H = img.GetHeight(),
            Right = Tex(img), Left = Tex(Mirror(img)),
            FlashRight = Tex(flash), FlashLeft = Tex(Mirror(flash)),
            HitRight = Tex(hit), HitLeft = Tex(Mirror(hit)),
        };
    }

    // ------------------------------------------------------------------ Piton (24 x 32, facing right)

    public static Vector2I VisorOffset(Pose pose) => pose switch
    {
        Pose.Idle1 or Pose.Run1 or Pose.Run3 => new(14, 9),
        Pose.Run0 or Pose.Run2 => new(15, 8),
        Pose.Dash => new(15, 13),
        Pose.Jump or Pose.WallKick => new(14, 7),
        Pose.WallSlide => new(13, 8),
        Pose.Hurt => new(12, 9),
        _ => new(14, 8),
    };

    private static Image DrawCrack()
    {
        var img = New(6, 5);
        Color c = PlayerShotCore;
        Px(img, 1, 0, c); Px(img, 2, 1, c); Px(img, 2, 2, c); Px(img, 3, 3, c); Px(img, 4, 2, c); Px(img, 1, 3, c);
        return img;
    }

    // ------------------------------------------------------------------ projectiles

    private static Image DrawPellet()
    {
        var img = New(8, 6);
        Rect(img, 1, 1, 6, 4, PlayerShot);
        Rect(img, 3, 2, 3, 2, PlayerShotCore);
        return img;
    }

    private static Image DrawHeavy()
    {
        var img = New(12, 8);
        Rect(img, 1, 1, 10, 6, Orange);
        Rect(img, 3, 2, 6, 4, OrangeLight);
        Rect(img, 5, 3, 3, 2, PlayerShotCore);
        return img;
    }

    private static Image DrawVentBlast()
    {
        var img = New(28, 20);
        Rect(img, 2, 4, 24, 12, new Color("ff6a2a"));
        Rect(img, 6, 6, 16, 8, OrangeLight);
        Rect(img, 10, 8, 8, 4, PlayerShotCore);
        return img;
    }

    private static Image DrawOverclock()
    {
        var img = New(10, 12);
        Rect(img, 2, 1, 6, 10, Hazard);
        Rect(img, 3, 2, 4, 3, PlayerShotCore);
        Rect(img, 4, 6, 2, 4, Orange);
        return img;
    }

    private static Image DrawCoolant()
    {
        var img = New(10, 12);
        Rect(img, 2, 2, 6, 9, new Color("3a7ca5"));
        Rect(img, 3, 3, 4, 6, new Color("7ec8ff"));
        Rect(img, 4, 0, 2, 2, SteelLight);
        return img;
    }

    private static Image DrawBullet()
    {
        var img = New(6, 6);
        Disc(img, 3, 3, 2, EnemyShot);
        Px(img, 2, 2, SpikeTip);
        return img;
    }

    private static Image DrawBomb()
    {
        var img = New(8, 8);
        Disc(img, 4, 4, 3, EnemyShotDark);
        Rect(img, 3, 0, 2, 2, EnemyShot);
        return img;
    }

    private static Image DrawScrap()
    {
        var img = New(10, 10);
        Rect(img, 1, 2, 8, 6, EnemyShot);
        Rect(img, 2, 1, 5, 8, EnemyShot);
        Rect(img, 3, 3, 4, 3, EnemyShotDark);
        return img;
    }

    private static Image DrawShockwave()
    {
        var img = New(12, 10);
        for (int i = 0; i < 6; i++) Rect(img, 1 + i, 9 - i - 1, 10 - 2 * i, 1, i % 2 == 0 ? EnemyShot : SpikeTip);
        return img;
    }

    // ------------------------------------------------------------------ tiles and props

    private static Image DrawSlope(Tile t)
    {
        var img = New(16, 16);
        for (int x = 0; x < 16; x++)
        {
            int surface = Tiles.SlopeDepth(t, x * Fx.One + Fx.One / 2) / Fx.One;
            for (int y = surface; y < 16; y++)
            {
                var lip = _tiles.GetPixel(80 + x, y - surface);
                img.SetPixel(x, y, lip.A > 0 ? lip : _basalt.GetPixel(x, y));
            }
        }
        return img;
    }

    /// <summary>Bake the static level once. Walkable steel caps follow collision edges.</summary>
    public static ImageTexture BakeLevel(Level level)
    {
        const int tp = Fx.TilePx;
        var img = New(level.Width * tp, level.Height * tp);
        var cell = new Rect2I(0, 0, tp, tp);
        for (int ty = 0; ty < level.Height; ty++)
            for (int tx = 0; tx < level.Width; tx++)
            {
                int x = tx * tp, y = ty * tp;
                var dest = new Vector2I(x, y);
                int variant = (tx * 17 + ty * 7) % 3;
                void Blend(int frame) => img.BlendRect(_tiles, new Rect2I(frame * tp, 0, tp, tp), dest);
                switch (level.At(tx, ty))
                {
                    case Tile.Solid:
                        img.BlitRect(_basalt, new Rect2I(x % _basalt.GetWidth(), y % _basalt.GetHeight(), tp, tp), dest);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            if (level.At(tx + side, ty) == Tile.Solid) continue;
                            int edge = x + (side == 1 ? 15 : 0);
                            img.FillRect(new Rect2I(edge, y, 1, tp), SteelLight);
                            img.FillRect(new Rect2I(edge - side, y, 1, tp), GraphiteLight);
                            img.FillRect(new Rect2I(edge - side * 2, y, 1, tp), Outline);
                        }
                        var above = level.At(tx, ty - 1);
                        if (ty > 0 && above != Tile.Solid && !Tiles.IsSlope(above)) Blend(5 + variant);
                        break;
                    case Tile.OneWay:
                        Blend(tx % 6 == 0 ? 1 : 2 + variant);
                        break;
                    case Tile.Spike:
                        Blend(0);
                        break;
                    case var t when Tiles.IsSlope(t):
                        img.BlitRect(_slopes[t], cell, dest);
                        break;
                }
            }
        return Tex(img);
    }

    // ------------------------------------------------------------------ 3 x 5 pixel font

    /// <summary>3 x 5 glyphs, rows separated by '|'.</summary>
    private static readonly Dictionary<char, string> Glyphs = new()
    {
        ['A'] = "###|#.#|###|#.#|#.#", ['B'] = "##.|#.#|##.|#.#|##.", ['C'] = "###|#..|#..|#..|###", ['D'] = "##.|#.#|#.#|#.#|##.",
        ['E'] = "###|#..|##.|#..|###", ['F'] = "###|#..|##.|#..|#..", ['G'] = "###|#..|#.#|#.#|###", ['H'] = "#.#|#.#|###|#.#|#.#",
        ['I'] = "###|.#.|.#.|.#.|###", ['J'] = "..#|..#|..#|#.#|###", ['K'] = "#.#|#.#|##.|#.#|#.#", ['L'] = "#..|#..|#..|#..|###",
        ['M'] = "#.#|###|###|#.#|#.#", ['N'] = "##.|#.#|#.#|#.#|#.#", ['O'] = "###|#.#|#.#|#.#|###", ['P'] = "###|#.#|###|#..|#..",
        ['Q'] = "###|#.#|#.#|###|..#", ['R'] = "##.|#.#|##.|#.#|#.#", ['S'] = "###|#..|###|..#|###", ['T'] = "###|.#.|.#.|.#.|.#.",
        ['U'] = "#.#|#.#|#.#|#.#|###", ['V'] = "#.#|#.#|#.#|#.#|.#.", ['W'] = "#.#|#.#|###|###|#.#", ['X'] = "#.#|#.#|.#.|#.#|#.#",
        ['Y'] = "#.#|#.#|.#.|.#.|.#.", ['Z'] = "###|..#|.#.|#..|###", ['0'] = "###|#.#|#.#|#.#|###", ['1'] = ".#.|##.|.#.|.#.|###",
        ['2'] = "###|..#|###|#..|###", ['3'] = "###|..#|.##|..#|###", ['4'] = "#.#|#.#|###|..#|..#", ['5'] = "###|#..|###|..#|###",
        ['6'] = "###|#..|###|#.#|###", ['7'] = "###|..#|..#|.#.|.#.", ['8'] = "###|#.#|###|#.#|###", ['9'] = "###|#.#|###|..#|###",
        [':'] = "...|.#.|...|.#.|...", ['-'] = "...|...|###|...|...", ['.'] = "...|...|...|...|.#.", ['('] = "..#|.#.|.#.|.#.|..#",
        [')'] = "#..|.#.|.#.|.#.|#..", ['='] = "...|###|...|###|...", ['/'] = "..#|..#|.#.|#..|#..", ['<'] = "..#|.#.|#..|.#.|..#",
        ['>'] = "#..|.#.|..#|.#.|#..", ['!'] = ".#.|.#.|.#.|...|.#.", ['?'] = "###|..#|.##|...|.#.", ['+'] = "...|.#.|###|.#.|...",
        ['\''] = ".#.|.#.|...|...|...", [','] = "...|...|...|.#.|#..", ['^'] = ".#.|#.#|...|...|...", ['%'] = "#.#|..#|.#.|#..|#.#",
    };

    private static readonly Dictionary<Color, ImageTexture> FontCache = new();

    /// <summary>A 3 x 5 glyph atlas texture in the given colour (one glyph per 4 px cell, in <see cref="FontOrder"/> order).</summary>
    public static ImageTexture Font(Color c)
    {
        if (FontCache.TryGetValue(c, out var tex)) return tex;
        var img = New(FontOrder.Length * 4, 5);
        for (int i = 0; i < FontOrder.Length; i++)
        {
            if (!Glyphs.TryGetValue(FontOrder[i], out var g)) continue;
            g = g.Replace("|", "");
            for (int k = 0; k < 15 && k < g.Length; k++)
                if (g[k] == '#') Px(img, i * 4 + k % 3, k / 3, c);
        }
        tex = Tex(img);
        FontCache[c] = tex;
        return tex;
    }

    public const string FontOrder = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789:-.()=/<>!?+',%^ ";

    /// <summary>Draws text with the pixel font at a whole-pixel position. Returns the width in pixels.</summary>
    public static int DrawText(CanvasItem ci, string text, Vector2I pos, Color color, int scale = 1)
    {
        var tex = Font(color);
        int x = pos.X;
        foreach (char raw in text.ToUpperInvariant())
        {
            int i = FontOrder.IndexOf(raw);
            if (i >= 0 && raw != ' ')
                ci.DrawTextureRectRegion(tex, new Rect2(x, pos.Y, 3 * scale, 5 * scale), new Rect2(i * 4, 0, 3, 5));
            x += 4 * scale;
        }
        return x - pos.X;
    }

    public static int TextWidth(string text, int scale = 1) => text.Length * 4 * scale - scale;

    public static Pose PoseFor(Player p, long tick)
    {
        return p.State switch
        {
            PlayerState.Run => (Pose)((int)Pose.Run0 + (int)(p.StateTicks / 6 % 4)),
            PlayerState.Jump => Pose.Jump,
            PlayerState.Fall => Pose.Fall,
            PlayerState.Dash => Pose.Dash,
            PlayerState.WallSlide => Pose.WallSlide,
            PlayerState.WallKick => Pose.WallKick,
            PlayerState.Hurt => Pose.Hurt,
            _ => tick / 30 % 2 == 0 ? Pose.Idle0 : Pose.Idle1,
        };
    }
}
