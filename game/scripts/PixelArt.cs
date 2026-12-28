using System;
using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Placeholder pixel art, generated in code at start-up: Piton, the test enemies, the test boss, projectiles, tiles,
/// the belay, a backdrop and a 3x5 pixel font. Every sprite gets the 1 px dark outline from the style guide.
/// Telegraph and hit flashes are pre-built palette swaps (all body pixels to one reserved colour).
/// To be replaced by the Aseprite pipeline in M1.
/// </summary>
public static class PixelArt
{
    // Master palette (placeholder). Hi-vis orange and graphite for Piton; reserved colours for shots, hazards, flashes.
    public static readonly Color Outline = new("14121a");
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

    /// <summary>Per pose: body offset (dx, dy), boot A, boot B, extras.</summary>
    private static readonly Dictionary<Pose, (int dx, int dy, Vector2I a, Vector2I b)> PoseData = new()
    {
        [Pose.Idle0] = (0, 0, new(6, 27), new(13, 27)),
        [Pose.Idle1] = (0, 1, new(6, 27), new(13, 27)),
        [Pose.Run0] = (0, 0, new(3, 25), new(14, 27)),
        [Pose.Run1] = (0, 1, new(7, 27), new(11, 26)),
        [Pose.Run2] = (0, 0, new(14, 27), new(3, 25)),
        [Pose.Run3] = (0, 1, new(11, 26), new(7, 27)),
        [Pose.Jump] = (0, -1, new(6, 23), new(13, 24)),
        [Pose.Fall] = (0, 0, new(5, 27), new(14, 27)),
        [Pose.Dash] = (2, 3, new(1, 27), new(14, 27)),
        [Pose.WallSlide] = (1, 0, new(2, 25), new(12, 27)),
        [Pose.WallKick] = (0, -1, new(1, 22), new(11, 25)),
        [Pose.Hurt] = (-1, 1, new(5, 27), new(13, 26)),
    };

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
    private static Image _rock = null!, _rockTop = null!, _girder = null!, _spike = null!;
    private static readonly Dictionary<Tile, Image> _slopes = new();
    public static ImageTexture BelayOff = null!, BelayOn = null!;
    public static ImageTexture Backdrop = null!, FarRidge = null!, NearRidge = null!;
    private static bool _built;

    public static void Build()
    {
        if (_built) return;
        _built = true;
        foreach (Pose pose in Enum.GetValues<Pose>())
        {
            Piton[(pose, false)] = MakeSprite(DrawPiton(pose, false));
            Piton[(pose, true)] = MakeSprite(DrawPiton(pose, true));
        }
        VisorCrack = MakeSprite(DrawCrack(), outline: false);
        Walker = new[] { MakeSprite(DrawWalker(0)), MakeSprite(DrawWalker(1)), MakeSprite(DrawWalker(2)), MakeSprite(DrawWalker(3)) };
        Turret = new[] { MakeSprite(DrawTurret(false)), MakeSprite(DrawTurret(true)) };
        Flyer = new[] { MakeSprite(DrawFlyer(0)), MakeSprite(DrawFlyer(1)) };
        Boss = new[] { MakeSprite(DrawBoss(0)), MakeSprite(DrawBoss(1)), MakeSprite(DrawBoss(2)), MakeSprite(DrawBoss(3)), MakeSprite(DrawBoss(4)) };
        Pellet = MakeSprite(DrawPellet());
        Heavy = MakeSprite(DrawHeavy());
        VentBlast = MakeSprite(DrawVentBlast());
        Overclock = Tex(DrawOverclock());
        CoolantCan = Tex(DrawCoolant());
        Bullet = MakeSprite(DrawBullet());
        Bomb = MakeSprite(DrawBomb());
        Scrap = MakeSprite(DrawScrap());
        Shockwave = MakeSprite(DrawShockwave());
        _rock = DrawRock(false);
        _rockTop = DrawRock(true);
        _girder = DrawGirder();
        _spike = DrawSpike();
        for (var t = Tile.SlopeUp; t <= Tile.GentleDownLow; t++) _slopes[t] = DrawSlope(t);
        BelayOff = Tex(DrawBelay(false));
        BelayOn = Tex(DrawBelay(true));
        Backdrop = Tex(DrawBackdrop());
        FarRidge = Tex(DrawRidge(1280, 160, new Color("1c222c"), new Color("2a323e"), 11, 120));
        NearRidge = Tex(DrawRidge(1280, 120, new Color("232a35"), new Color("323b48"), 29, 80));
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

    private static void Ellipse(Image img, int cx, int cy, int rx, int ry, Color c)
    {
        for (int j = -ry; j <= ry; j++)
            for (int i = -rx; i <= rx; i++)
                if (i * i * ry * ry + j * j * rx * rx <= rx * rx * ry * ry + rx * ry) Px(img, cx + i, cy + j, c);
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

    public static Vector2I VisorOffset(Pose pose) => new(PoseData[pose].dx + 14, PoseData[pose].dy + 6);

    private static Image DrawPiton(Pose pose, bool arm)
    {
        var img = New(24, 32);
        var (dx, dy, a, b) = PoseData[pose];

        void Boot(Vector2I p)
        {
            Rect(img, p.X, p.Y, 6, 3, OrangeDark);
            Rect(img, p.X + 1, p.Y, 4, 1, Orange);
            Rect(img, p.X, p.Y + 3, 6, 1, Graphite);
        }
        void Leg(Vector2I boot, int hipX)
        {
            int hipY = 23 + dy;
            int top = Math.Min(hipY, boot.Y);
            int x = (hipX + boot.X + 2) / 2;
            Rect(img, x, top, 2, Math.Max(1, boot.Y - top), Graphite);
        }

        Leg(a, 8 + dx);
        Leg(b, 13 + dx);
        Boot(a);
        Boot(b);

        // Thruster pack on the back, flame while dashing.
        Rect(img, 3 + dx, 15 + dy, 4, 8, GraphiteLight);
        Rect(img, 3 + dx, 23 + dy, 3, 1, OrangeDark);
        if (pose == Pose.Dash)
        {
            Rect(img, 0, 18 + dy, 3, 3, Orange);
            Rect(img, 0, 19 + dy, 2, 1, PlayerShot);
        }
        if (pose == Pose.WallSlide)
        {
            Px(img, 1, 29, PlayerShot);
            Px(img, 0, 27, OrangeLight);
        }

        // Torso with a hi-vis chest stripe.
        Rect(img, 7 + dx, 16 + dy, 8, 8, Graphite);
        Rect(img, 7 + dx, 19 + dy, 8, 2, Orange);

        // Big round visor head.
        Disc(img, 12 + dx, 9 + dy, 7, Orange);
        Rect(img, 7 + dx, 12 + dy, 10, 2, OrangeDark);
        Rect(img, 13 + dx, 6 + dy, 6, 5, VisorGlass);
        Rect(img, 14 + dx, 7 + dy, 2, 1, VisorGlint);
        Px(img, 17 + dx, 9 + dy, VisorGlint);
        Rect(img, 9 + dx, 2 + dy, 3, 1, OrangeLight);

        // Arm: hanging, or forward with the hand-held survey blaster (an overlay, not an arm cannon).
        if (arm)
        {
            Rect(img, 13 + dx, 19 + dy, 5, 2, GraphiteLight);
            Rect(img, 17 + dx, 17 + dy, 6, 3, Graphite);
            Rect(img, 17 + dx, 17 + dy, 6, 1, SteelLight);
            Px(img, 22 + dx, 18 + dy, PlayerShot);
            Rect(img, 18 + dx, 20 + dy, 2, 2, Graphite);
        }
        else
        {
            Rect(img, 12 + dx, 18 + dy, 3, 5, GraphiteLight);
            Rect(img, 12 + dx, 23 + dy, 3, 1, Graphite);
        }
        return img;
    }

    private static Image DrawCrack()
    {
        var img = New(6, 5);
        Color c = PlayerShotCore;
        Px(img, 1, 0, c); Px(img, 2, 1, c); Px(img, 2, 2, c); Px(img, 3, 3, c); Px(img, 4, 2, c); Px(img, 1, 3, c);
        return img;
    }

    // ------------------------------------------------------------------ enemies

    private static Image DrawWalker(int frame)
    {
        var img = New(24, 20);
        int dy = frame == 2 ? 2 : 0;
        int lean = frame == 3 ? 1 : 0;
        Rect(img, 3 + lean, 4 + dy, 18, 10, Rust);
        Rect(img, 3 + lean, 4 + dy, 18, 2, RustLight);
        Rect(img, 14 + lean, 7 + dy, 6, 3, frame == 2 ? SpikeRed : Eye);
        Rect(img, 5 + lean, 10 + dy, 6, 2, HazardDark);
        int s = frame == 1 ? 1 : 0;
        Rect(img, 4 + s, 14, 3, 5 - (frame == 2 ? 0 : 0), Graphite);
        Rect(img, 9 - s, 14, 3, 5, Graphite);
        Rect(img, 13 + s, 14, 3, 5, Graphite);
        Rect(img, 18 - s, 14, 3, 5, Graphite);
        return img;
    }

    private static Image DrawTurret(bool windup)
    {
        var img = New(20, 18);
        Rect(img, 3, 12, 14, 6, Graphite);
        Rect(img, 4, 12, 12, 1, GraphiteLight);
        Disc(img, 9, 9, 5, Steel);
        Rect(img, 6, 6, 4, 2, SteelLight);
        Rect(img, 13, 8, 6, 3, Graphite);
        Rect(img, 9, 8, 3, 3, windup ? SpikeRed : Eye);
        if (windup) Rect(img, 18, 8, 2, 3, EnemyShot);
        return img;
    }

    private static Image DrawFlyer(int frame)
    {
        var img = New(22, 16);
        Ellipse(img, 11, 10, 8, 4, Moss);
        Rect(img, 5, 8, 12, 1, MossLight);
        Rect(img, 14, 9, 4, 2, Eye);
        Rect(img, 10, 3, 2, 3, Graphite);
        if (frame == 0) Rect(img, 3, 2, 16, 1, SteelLight);
        else Rect(img, 7, 2, 8, 1, SteelLight);
        Rect(img, 9, 14, 4, 1, Graphite);
        return img;
    }

    /// <summary>Test Ram, 56 x 40, facing right. 0 idle, 1 ram wind-up, 2 hop wind-up, 3 volley wind-up, 4 stunned.</summary>
    private static Image DrawBoss(int pose)
    {
        var img = New(56, 40);
        int dy = pose == 2 ? 3 : 0;
        int back = pose == 1 ? -3 : 0;
        // Treads.
        Rect(img, 4, 30, 44, 8, Graphite);
        for (int x = 6; x < 46; x += 5) Rect(img, x, 32, 2, 4, GraphiteLight);
        // Body with hazard stripes.
        Rect(img, 6 + back, 12 + dy, 36, 18 - dy, Hazard);
        for (int x = 8; x < 40; x += 8) Rect(img, x + back, 24 + dy, 4, 4, HazardDark);
        Rect(img, 6 + back, 12 + dy, 36, 2, Eye);
        // Cab with a dark window and eye.
        Rect(img, 22 + back, 4 + dy, 14, 9, Hazard);
        Rect(img, 26 + back, 6 + dy, 9, 4, VisorGlass);
        Rect(img, 31 + back, 7 + dy, 3, 2, pose is 1 or 2 or 3 ? SpikeRed : Eye);
        // Scrap cannon on the roof.
        int cannonUp = pose == 3 ? -4 : 0;
        Rect(img, 10 + back, 6 + dy + cannonUp, 10, 6, Steel);
        Rect(img, 18 + back, 7 + dy + cannonUp, 8, 3, Graphite);
        if (pose == 3) Rect(img, 25 + back, 7 + dy + cannonUp, 2, 3, EnemyShot);
        // Plow blade.
        int blade = pose == 1 ? -4 : 0;
        Rect(img, 44, 14 + blade + dy, 6, 22 - dy, Steel);
        Rect(img, 48, 14 + blade + dy, 3, 22 - dy, SteelLight);
        Rect(img, 42 + back, 20 + dy, 3, 6, Graphite);
        if (pose == 4)
        {
            Px(img, 28, 1, PlayerShot); Px(img, 33, 0, PlayerShot); Px(img, 38, 2, PlayerShot);
        }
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

    private static Image DrawRock(bool top)
    {
        var img = New(16, 16);
        Rect(img, 0, 0, 16, 16, new Color("2c2f38"));
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int n = (x * 7 + y * 13 + x * y) % 23;
                if (n == 0) Px(img, x, y, new Color("383c47"));
                else if (n == 5) Px(img, x, y, new Color("24262e"));
            }
        Rect(img, 0, 15, 16, 1, new Color("25272f"));
        if (top)
        {
            Rect(img, 0, 0, 16, 2, new Color("6b5a4a"));
            Rect(img, 0, 2, 16, 1, new Color("4a4038"));
            Px(img, 3, 2, new Color("6b5a4a")); Px(img, 11, 2, new Color("6b5a4a"));
        }
        return img;
    }

    /// <summary>Rock below the slope's surface line, with the same top band as a flat ledge; clear above it.</summary>
    private static Image DrawSlope(Tile t)
    {
        var img = New(16, 16);
        for (int x = 0; x < 16; x++)
        {
            int surface = Tiles.SlopeDepth(t, x * Fx.One + Fx.One / 2) / Fx.One;
            for (int y = surface; y < 16; y++)
            {
                int d = y - surface;
                img.SetPixel(x, y, d < 2 ? new Color("6b5a4a") : d == 2 ? new Color("4a4038") : _rock.GetPixel(x, y));
            }
        }
        return img;
    }

    private static Image DrawGirder()
    {
        var img = New(16, 16);
        Rect(img, 0, 0, 16, 4, new Color("8a4a26"));
        Rect(img, 0, 0, 16, 1, new Color("b0683a"));
        Px(img, 3, 2, new Color("5a2f18")); Px(img, 12, 2, new Color("5a2f18"));
        for (int i = 0; i < 4; i++) { Px(img, i * 2 + 4, 4 + i, new Color("5a2f18")); Px(img, 11 - i * 2, 4 + i, new Color("5a2f18")); }
        return img;
    }

    private static Image DrawSpike()
    {
        var img = New(16, 16);
        for (int s = 0; s < 4; s++)
            for (int row = 0; row < 9; row++)
            {
                int half = row / 2;
                Rect(img, s * 4 + 2 - half, 7 + row, half * 2 + (row % 2 == 0 ? 0 : 1), 1, SpikeRed);
            }
        for (int s = 0; s < 4; s++) Rect(img, s * 4 + 1, 6, 2, 2, SpikeTip);
        Rect(img, 0, 15, 16, 1, new Color("6a1020"));
        return img;
    }

    private static Image DrawBelay(bool lit)
    {
        var img = New(10, 34);
        Rect(img, 4, 8, 2, 26, Graphite);
        Rect(img, 2, 32, 6, 2, GraphiteLight);
        Rect(img, 1, 2, 8, 6, Graphite);
        Rect(img, 2, 3, 6, 4, lit ? Eye : new Color("4a4d55"));
        if (lit) Rect(img, 3, 4, 4, 2, PlayerShotCore);
        Rect(img, 0, 0, 10, 2, GraphiteLight);
        return img;
    }

    private static Image DrawBackdrop()
    {
        var img = New(4, 360);
        var top = new Color("0d1016");
        var bottom = new Color("1b212b");
        for (int y = 0; y < 360; y++)
        {
            float t = y / 359f;
            int band = (int)(t * 12);
            var c = top.Lerp(bottom, band / 11f);
            Rect(img, 0, y, 4, 1, c);
        }
        return img;
    }

    /// <summary>Tileable mountain silhouette: overlapping peaks with 1:1 and 1:2 slopes and a lit left face.</summary>
    private static Image DrawRidge(int w, int h, Color c, Color lit, int seed, int maxHeight)
    {
        var img = New(w, h);
        var height = new int[w];
        var rng = new Random(seed);
        for (int peak = 0; peak < 9; peak++)
        {
            int px = rng.Next(w), ph = maxHeight / 3 + rng.Next(maxHeight * 2 / 3);
            int left = 1 + rng.Next(2), right = 1 + rng.Next(2);
            for (int dx = -w / 2; dx < w / 2; dx++)
            {
                int x = ((px + dx) % w + w) % w;
                int v = ph - (dx < 0 ? -dx * left : dx * right) / 2;
                if (v > height[x]) height[x] = v;
            }
        }
        for (int x = 0; x < w; x++)
        {
            int top = Math.Clamp(h - height[x], 0, h - 1);
            Rect(img, x, top, 1, h - top, c);
            bool risingLeft = x + 1 < w && height[(x + 1) % w] > height[x];
            if (risingLeft) Rect(img, x, top, 1, Math.Min(6, h - top), lit);
        }
        return img;
    }

    /// <summary>Bakes the static tile map into one image (the gym never changes at run time).</summary>
    public static ImageTexture BakeLevel(Level level)
    {
        int tp = Fx.TilePx;
        var img = New(level.Width * tp, level.Height * tp);
        var rect = new Rect2I(0, 0, tp, tp);
        for (int ty = 0; ty < level.Height; ty++)
            for (int tx = 0; tx < level.Width; tx++)
            {
                var src = level.At(tx, ty) switch
                {
                    Tile.Solid => ty > 0 && level.At(tx, ty - 1) is var above && above != Tile.Solid && !Tiles.IsSlope(above)
                        ? _rockTop : _rock,
                    Tile.OneWay => _girder,
                    Tile.Spike => _spike,
                    var t when Tiles.IsSlope(t) => _slopes[t],
                    _ => null,
                };
                if (src != null) img.BlendRect(src, rect, new Vector2I(tx * tp, ty * tp));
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
