using System;
using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>
/// Draws the simulation at native 640 x 360 inside the game SubViewport. Positions are whole pixels taken straight
/// from the fixed-point state (no interpolation: the sim runs at the display rate). The node is moved by minus the
/// camera position, so everything stays on the pixel grid. Particles are render-only and never feed back.
/// </summary>
public partial class WorldView : Node2D
{
    public World World = null!;
    public bool ShowHitboxes;
    public Vector2I Camera;

    private struct Particle
    {
        public float X, Y, Vx, Vy, Gravity;
        public int Age, Life, Size;
        public Color Color;
    }

    private struct Ghost
    {
        public PixelArt.Pose Pose;
        public int Facing, X, Y, Age;
    }

    private readonly List<Particle> _particles = new();
    private readonly List<Ghost> _ghosts = new();
    private readonly Dictionary<Enemy, bool> _wasAlive = new();
    private readonly Random _rng = new(7);
    private int _muzzleFlash;

    /// <summary>Called once per simulation tick, after the step, to spawn and age effects.</summary>
    public void OnTick()
    {
        var w = World;
        var p = w.Player;
        var e = w.Events;
        int px = p.X >> Fx.Shift, py = p.Y >> Fx.Shift;

        if ((e & SimEvents.Jumped) != 0 || (e & SimEvents.Landed) != 0) Dust(px, py, 3);
        if ((e & SimEvents.WallJumped) != 0) Burst(px - p.KickDir * 7, py - 10, 5, PixelArt.OrangeLight, 1.2f);
        if ((e & SimEvents.DashStarted) != 0) Dust(px - p.Facing * 8, py, 5);
        if (p.State == PlayerState.Dash && w.Tick % 3 == 0)
            _ghosts.Add(new Ghost { Pose = PixelArt.Pose.Dash, Facing = p.Facing, X = px, Y = py });
        if (p.State == PlayerState.WallSlide && w.Tick % 5 == 0)
            Spark(px + p.WallDir * 7, py - 4, PixelArt.PlayerShot);
        if ((e & SimEvents.Shot) != 0) _muzzleFlash = 3;
        if ((e & SimEvents.Overheat) != 0 || (w.Arsenal.Heat.Locked && w.Tick % 4 == 0))
            Burst(px + p.Facing * 8, py - 18, 3, new Color("c8d0d8"), 0.6f);
        if ((e & SimEvents.PerfectVent) != 0) Burst(px + p.AimDir * 16, py - 16, 10, PixelArt.OrangeLight, 1.8f);
        if ((e & SimEvents.Recoil) != 0) Dust(px - p.AimDir * 6, py, 4);
        if ((e & SimEvents.PickupTaken) != 0) Burst(px, py - 12, 6, PixelArt.VisorGlint, 1.1f);
        if ((e & SimEvents.PlayerHurt) != 0) Burst(px, py - 14, 8, PixelArt.HitFlash, 1.6f);
        if ((e & SimEvents.PlayerDied) != 0)
        {
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6;
                _particles.Add(new Particle { X = px, Y = py - 14, Vx = (float)Math.Cos(a) * 1.6f, Vy = (float)Math.Sin(a) * 1.6f, Life = 50, Size = 4, Color = PixelArt.Orange });
            }
        }
        if ((e & SimEvents.Respawned) != 0) Burst(px, py - 14, 10, PixelArt.VisorGlint, 1.2f);
        if ((e & SimEvents.Belay) != 0 && w.LitBelay >= 0)
        {
            var b = w.Belays[w.LitBelay];
            Burst(b.X, b.Y - 30, 10, PixelArt.Eye, 1.0f);
        }

        foreach (var en in w.Enemies)
        {
            int ex = en.X >> Fx.Shift, ey = en.Y >> Fx.Shift;
            if (en.Alive && en.HitFlash == 6) Burst(ex, ey, 4, PixelArt.PlayerShot, 1.4f);
            if (_wasAlive.TryGetValue(en, out bool was) && was && !en.Alive)
                Explosion(ex, ey, en is Sim.Boss ? 3 : 1);
            _wasAlive[en] = en.Alive;
        }
        if (w.Boss is { } boss)
        {
            int bx = boss.X >> Fx.Shift, by = boss.Y >> Fx.Shift;
            if ((e & SimEvents.BossSlam) != 0)
            {
                Shake = 10;
                Dust(bx - 20, by + 16, 6);
                Dust(bx + 20, by + 16, 6);
            }
            if (boss.State == Sim.Boss.Ram && w.Tick % 4 == 0) Dust(bx - boss.Facing * 22, by + 16, 2);
            if (boss.State == Sim.Boss.Dying && w.Tick % 8 == 0)
                Explosion(bx + _rng.Next(-24, 25), by + _rng.Next(-16, 17), 1);
            if ((e & SimEvents.ShotBlocked) != 0) Spark(bx - boss.Facing * 0, by - 4, PixelArt.SteelLight);
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var q = _particles[i];
            q.X += q.Vx;
            q.Y += q.Vy;
            q.Vy += q.Gravity;
            q.Age++;
            if (q.Age >= q.Life) _particles.RemoveAt(i);
            else _particles[i] = q;
        }
        for (int i = _ghosts.Count - 1; i >= 0; i--)
        {
            var g = _ghosts[i];
            g.Age++;
            if (g.Age > 10) _ghosts.RemoveAt(i);
            else _ghosts[i] = g;
        }
        if (_muzzleFlash > 0) _muzzleFlash--;
        if (Shake > 0) Shake--;
    }

    /// <summary>Screen shake ticks left (the camera adds a small whole-pixel offset).</summary>
    public int Shake;

    public void ClearEffects()
    {
        _particles.Clear();
        _ghosts.Clear();
        _wasAlive.Clear();
        Shake = 0;
    }

    private void Dust(int x, int y, int n)
    {
        for (int i = 0; i < n; i++)
            _particles.Add(new Particle { X = x + _rng.Next(-4, 5), Y = y - 1, Vx = (float)(_rng.NextDouble() - 0.5) * 1.2f, Vy = -(float)_rng.NextDouble() * 0.6f, Life = 14 + _rng.Next(8), Size = 2, Color = new Color("6b6f7a") });
    }

    private void Spark(int x, int y, Color c) =>
        _particles.Add(new Particle { X = x, Y = y, Vx = (float)(_rng.NextDouble() - 0.5), Vy = -0.8f, Gravity = 0.1f, Life = 10, Size = 1, Color = c });

    private void Burst(int x, int y, int n, Color c, float speed)
    {
        for (int i = 0; i < n; i++)
        {
            double a = _rng.NextDouble() * Math.PI * 2;
            _particles.Add(new Particle { X = x, Y = y, Vx = (float)Math.Cos(a) * speed, Vy = (float)Math.Sin(a) * speed, Life = 12 + _rng.Next(8), Size = 1 + _rng.Next(2), Color = c });
        }
    }

    private void Explosion(int x, int y, int size)
    {
        Burst(x, y, 10 * size, PixelArt.OrangeLight, 1.5f + size * 0.3f);
        Burst(x, y, 6 * size, PixelArt.PlayerShotCore, 1.0f);
        for (int i = 0; i < 4 * size; i++)
            _particles.Add(new Particle { X = x + _rng.Next(-6, 7), Y = y + _rng.Next(-6, 7), Vx = 0, Vy = -0.3f, Life = 24, Size = 4 + size, Color = new Color("3a3d45") });
    }

    // ------------------------------------------------------------------ drawing

    public override void _Draw()
    {
        if (World == null) return;
        var w = World;
        long tick = w.Tick;
        DrawTiles();
        if (w.IsClimb) DrawClimb();
        DrawSigns();
        DrawBelays();
        DrawPickups();

        foreach (var g in _ghosts)
        {
            var spr = PixelArt.Piton[(g.Pose, false)];
            DrawTexture(spr.Get(g.Facing), new Vector2(g.X - 12, g.Y - 32), new Color(1f, 0.6f, 0.3f, 0.45f * (1f - g.Age / 11f)));
        }

        foreach (var en in w.Enemies)
            if (en.Alive) DrawEnemy(en, tick);

        DrawPlayer(w.Player, tick);

        foreach (var pr in w.Projectiles)
            if (pr.Alive) DrawProjectile(pr);

        foreach (var q in _particles)
        {
            float fade = q.Age > q.Life * 2 / 3 ? 0.6f : 1f;
            var c = q.Color;
            c.A = fade;
            DrawRect(new Rect2(Mathf.Floor(q.X), Mathf.Floor(q.Y), q.Size, q.Size), c);
        }

        if (ShowHitboxes) DrawHitboxes();
    }

    private ImageTexture? _tiles;
    private Level? _bakedLevel;

    private void DrawTiles()
    {
        if (_bakedLevel != World.Level)
        {
            // Live gates, piles and breakable scrap are drawn separately, including on resume.
            _tiles = PixelArt.BakeLevel(World.IsClimb ? Climb.Build() : World.Level);
            _bakedLevel = World.Level;
        }
        var src = new Rect2(Camera.X, Camera.Y, 640, 360);
        DrawTextureRectRegion(_tiles!, src, src);
    }

    private void DrawSigns()
    {
        foreach (var (x, y, text) in World.Level.Signs)
        {
            if (World.IsClimb && y < Climb.BossFloor * 16 && World.Boss?.State != Sim.Boss.Dormant) continue;
            if (World.Player.DoubleJump && text == "DOUBLE JUMP") continue;
            int scale = World.IsClimb ? 2 : 1;
            int width = PixelArt.TextWidth(text, scale);
            if (x > Camera.X + 640 || x + width < Camera.X || y < Camera.Y || y > Camera.Y + 360) continue;
            int sx = World.IsClimb ? Math.Min(x, (x / 640 + 1) * 640 - width - 8) : x;
            int height = 5 * scale + 6;
            DrawRect(new Rect2(sx - 4, y - 3, width + 7, height), PixelArt.Outline);
            DrawRect(new Rect2(sx - 4, y - 2, 2, height - 2), PixelArt.Orange);
            PixelArt.DrawText(this, text, new Vector2I(sx, y), new Color("fff3d6"), scale);
        }
    }

    private void DrawPickups()
    {
        foreach (var p in World.Pickups)
        {
            if (p.Taken) continue;
            if (p.Kind == SpawnKind.DoubleJump)
            {
                int x = p.X >> Fx.Shift, y = p.Y >> Fx.Shift;
                DrawRect(new Rect2(x - 8, y - 19, 16, 18), PixelArt.Outline);
                for (int i = -5; i <= 5; i++)
                    for (int row = 0; row < 2; row++)
                        DrawRect(new Rect2(x + i, y - 17 + Math.Abs(i) + row * 7, 1, 3), PixelArt.VisorGlint);
                continue;
            }
            var tex = p.Kind == SpawnKind.Overclock ? PixelArt.Overclock : PixelArt.CoolantCan;
            DrawTexture(tex, new Vector2((p.X >> Fx.Shift) - 5, (p.Y >> Fx.Shift) - 12));
        }
    }

    private void DrawBelays()
    {
        for (int i = 0; i < World.Belays.Count; i++)
        {
            var b = World.Belays[i];
            var tex = World.IsBelayLit(i) ? PixelArt.BelayOn : PixelArt.BelayOff;
            DrawTexture(tex, new Vector2(b.X - tex.GetWidth() / 2, b.Y - tex.GetHeight()));
        }
    }

    private void DrawPlayer(Player p, long tick)
    {
        if (p.Dead) return;
        bool blinking = p.Invuln > 0 && p.KnockTimer == 0 && tick / 2 % 2 == 0;
        if (blinking) return;
        var pose = PixelArt.PoseFor(p, tick);
        int facing = p.State == PlayerState.WallSlide ? -p.WallDir : p.Facing;
        var spr = PixelArt.Piton[(pose, p.ShootPose > 0)];
        bool hit = p.State == PlayerState.Hurt && tick / 2 % 2 == 0;
        int x = (p.X >> Fx.Shift) - 12, y = (p.Y >> Fx.Shift) - 32;
        DrawTexture(spr.Get(facing, hit: hit), new Vector2(x, y));

        if (p.Hp <= 2 && !hit)
        {
            var v = PixelArt.VisorOffset(pose);
            int cx = facing > 0 ? v.X : 24 - v.X - 6;
            DrawTexture(PixelArt.VisorCrack.Get(facing), new Vector2(x + cx, y + v.Y));
        }

        // Barrel glow by palette, no extra frames: cool, red band, perfect window, overheat.
        var heat = World.Arsenal.Heat;
        var glow = heat.Locked ? PixelArt.SpikeRed
            : heat.InPerfectWindow(World.Tuning) && tick / 4 % 2 == 0 ? PixelArt.Hazard
            : heat.InRed(World.Tuning) ? PixelArt.Orange
            : PixelArt.SteelLight;
        var barrel = p.ShootPose > 0
            ? new Vector2I(21, p.State == PlayerState.Dash ? 19 : 14)
            : PixelArt.VisorOffset(pose) + new Vector2I(3, 14);
        DrawRect(new Rect2(x + (facing > 0 ? barrel.X : 22 - barrel.X), y + barrel.Y, 2, 1), glow);

        if (_muzzleFlash > 0)
        {
            var m = p.Muzzle;
            int mx = m.X >> Fx.Shift, my = m.Y >> Fx.Shift;
            DrawRect(new Rect2(mx - 2 + p.AimDir * 2, my - 2, 4, 4), PixelArt.PlayerShotCore);
            DrawRect(new Rect2(mx - 1 + p.AimDir * 4, my - 3, 2, 6), glow);
        }
    }

    private void DrawEnemy(Enemy en, long tick)
    {
        // A telegraph always wins over the hit flash: "about to attack" is the information that must never be hidden.
        bool flash = en.Telegraphing && tick / 4 % 2 == 0;
        bool hit = !flash && en.HitFlash > 3;
        int ex = en.X >> Fx.Shift, ey = en.Y >> Fx.Shift;
        PixelArt.Sprite spr;
        Vector2 pos;
        switch (en)
        {
            case Walker wk:
                spr = PixelArt.Walker[wk.State switch { Walker.Windup => 2, Walker.Lunge => 3, _ => (int)(tick / 8 % 2) }];
                pos = new Vector2(ex - 12, ey - 10);
                break;
            case Turret tu:
                spr = PixelArt.Turret[tu.State == Turret.Windup ? 1 : 0];
                pos = new Vector2(ex - 10, ey - 9);
                break;
            case Flyer:
                spr = PixelArt.Flyer[(int)(tick / 3 % 2)];
                pos = new Vector2(ex - 11, ey - 8);
                break;
            case Sim.Boss b:
                if (b.State == Sim.Boss.Defeated) return;
                if (b.State == Sim.Boss.Dying && tick / 2 % 2 == 0) return;
                spr = PixelArt.Boss[b.State switch
                {
                    Sim.Boss.RamWindup => 1,
                    Sim.Boss.HopWindup => 2,
                    Sim.Boss.VolleyWindup => 3,
                    Sim.Boss.Stunned => 4,
                    _ => 0,
                }];
                pos = new Vector2(ex - 28, ey - 22);
                if (b.State == Sim.Boss.Dormant) flash = false;
                break;
            default:
                return;
        }
        DrawTexture(spr.Get(en.Facing, flash, hit), pos);
        if (en.Telegraphing)
            PixelArt.DrawText(this, "!", new Vector2I(ex - 1, (int)pos.Y - 8), PixelArt.TelegraphFlash);
    }

    private void DrawProjectile(Projectile pr)
    {
        int x = pr.X >> Fx.Shift, y = pr.Y >> Fx.Shift;
        int facing = pr.Vx < 0 ? -1 : 1;
        var spr = pr.Kind switch
        {
            ProjectileKind.Pellet => PixelArt.Pellet,
            ProjectileKind.Heavy => PixelArt.Heavy,
            ProjectileKind.VentBlast => PixelArt.VentBlast,
            ProjectileKind.EnemyBullet => PixelArt.Bullet,
            ProjectileKind.Bomb => PixelArt.Bomb,
            ProjectileKind.Scrap => PixelArt.Scrap,
            ProjectileKind.Shockwave => PixelArt.Shockwave,
            _ => PixelArt.Bullet,
        };
        DrawTexture(spr.Get(facing), new Vector2(x - spr.W / 2, y - spr.H / 2));
    }

    private void DrawBox(FxRect r, Color c)
    {
        var rect = new Rect2(r.X >> Fx.Shift, r.Y >> Fx.Shift, r.W >> Fx.Shift, r.H >> Fx.Shift);
        DrawRect(rect, c, false, 1f);
    }

    private void DrawHitboxes()
    {
        var p = World.Player;
        if (!p.Dead)
        {
            DrawBox(p.Box, new Color(0.3f, 0.6f, 1f, 0.9f));
            DrawBox(p.Hurtbox, new Color(0.2f, 1f, 0.4f, 0.9f));
            var m = p.Muzzle;
            DrawRect(new Rect2((m.X >> Fx.Shift) - 1, (m.Y >> Fx.Shift) - 1, 2, 2), Colors.White);
        }
        foreach (var en in World.Enemies)
        {
            if (!en.Alive) continue;
            DrawBox(en.Hurtbox, new Color(1f, 0.85f, 0.2f, 0.8f));
            DrawBox(en.Hitbox, new Color(1f, 0.2f, 0.3f, 0.9f));
        }
        foreach (var pr in World.Projectiles)
            if (pr.Alive) DrawBox(pr.Box, pr.Team == Team.Player ? new Color(0.4f, 1f, 1f) : new Color(1f, 0.3f, 0.8f));
        // Spike hazard boxes are the lower 10 px of each spike tile.
        var level = World.Level;
        int x0 = Math.Max(0, Camera.X / 16), x1 = Math.Min(level.Width - 1, (Camera.X + 640) / 16);
        int y0 = Math.Max(0, Camera.Y / 16), y1 = Math.Min(level.Height - 1, (Camera.Y + 360) / 16);
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
                if (level.At(tx, ty) == Tile.Spike)
                    DrawRect(new Rect2(tx * 16, ty * 16 + 6, 16, 10), new Color(1f, 0.2f, 0.3f, 0.9f), false, 1f);
    }
}

/// <summary>Screen-space backdrop: banded sky and two ridge layers with slow parallax.</summary>
public partial class BackdropView : Node2D
{
    public Vector2I Camera;

    public override void _Draw()
    {
        DrawTextureRect(PixelArt.Backdrop, new Rect2(0, 0, 640, 360), false);
        DrawLayer(PixelArt.FarRidge, 0.12f, 78, 0.018f);
        DrawLayer(PixelArt.NearRidge, 0.25f, 96, 0.035f);
    }

    private void DrawLayer(Texture2D tex, float factor, int baseY, float yFactor)
    {
        int w = tex.GetWidth();
        int off = (int)(Camera.X * factor) % w;
        int y = Math.Max(360 - tex.GetHeight(), baseY - (int)(Camera.Y * yFactor));
        DrawTexture(tex, new Vector2(-off, y));
        DrawTexture(tex, new Vector2(w - off, y));
    }
}
