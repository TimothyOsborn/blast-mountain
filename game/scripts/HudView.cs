using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Pixel HUD in the 640 x 360 view: Piton's HP pips, weapon, boss HP bar and short toasts.</summary>
public partial class HudView : Node2D
{
    public World World = null!;
    public bool Paused;
    public bool Practice;
    public string Tag = "";
    public InputFrame Input;
    private string _toast = "";
    private int _toastTicks;

    public void Toast(string text, int ticks = 120)
    {
        _toast = text;
        _toastTicks = ticks;
    }

    /// <summary>Replay input display, bottom-left: lit labels for held buttons.</summary>
    private void DrawInputStrip()
    {
        int x = 8;
        void Key(Buttons b, string label)
        {
            bool on = Input.Has(b);
            int tw = PixelArt.TextWidth(label);
            DrawRect(new Rect2(x - 2, 346, tw + 4, 9), on ? PixelArt.Orange : new Color(0.08f, 0.09f, 0.11f, 0.8f));
            PixelArt.DrawText(this, label, new Vector2I(x, 348), on ? PixelArt.Outline : new Color("5b606b"));
            x += tw + 6;
        }
        Key(Buttons.Left, "<");
        Key(Buttons.Right, ">");
        Key(Buttons.Up, "^");
        Key(Buttons.Down, "V");
        Key(Buttons.Jump, "JUMP");
        Key(Buttons.Dash, "DASH");
        Key(Buttons.Shoot, "SHOOT");
        Key(Buttons.Vent, "VENT");
        Key(Buttons.Coolant, "COOL");
    }

    public void OnTick()
    {
        if (_toastTicks > 0) _toastTicks--;
    }

    public override void _Draw()
    {
        if (World == null) return;
        var w = World;
        var p = w.Player;

        // HP: vertical pip column, top-left.
        int max = w.Tuning.MaxHp;
        int x = 10, bottom = 30 + max * 5;
        DrawRect(new Rect2(x - 2, 26, 12, max * 5 + 6), PixelArt.Outline);
        for (int i = 0; i < max; i++)
        {
            var c = i < p.Hp ? (p.Hp <= 2 ? PixelArt.SpikeTip : PixelArt.Orange) : new Color("2a2c33");
            DrawRect(new Rect2(x, bottom - (i + 1) * 5 + 1, 8, 4), c);
        }
        PixelArt.DrawText(this, "HP", new Vector2I(x + 1, 18), PixelArt.OrangeLight);

        var heat = w.Arsenal.Heat;
        var t = w.Tuning;
        PixelArt.DrawText(this, "HEAT", new Vector2I(x - 2, bottom + 8), PixelArt.OrangeLight);
        int gw = 8, gh = 48, gx = x, gy = bottom + 18;
        DrawRect(new Rect2(gx - 2, gy - 2, gw + 4, gh + 4), PixelArt.Outline);
        int redTop = gy + gh - Mathf.Clamp(t.RedBandStart * gh / t.HeatMax, 0, gh);
        int perfectTop = gy + gh - Mathf.Clamp(t.PerfectVentStart * gh / t.HeatMax, 0, gh);
        DrawRect(new Rect2(gx, gy, gw, redTop - gy), new Color("5a1810"));
        bool perfect = heat.InPerfectWindow(t);
        DrawRect(new Rect2(gx - 1, gy, gw + 2, perfectTop - gy), perfect ? PixelArt.Hazard : new Color("935422"));
        int fill = t.HeatMax <= 0 ? 0 : heat.Heat * gh / t.HeatMax;
        var fillColor = heat.Locked ? PixelArt.SpikeRed : heat.InRed(t) ? PixelArt.Orange : PixelArt.PlayerShot;
        DrawRect(new Rect2(gx, gy + gh - fill, gw, fill), fillColor);
        int needle = gy + gh - fill;
        DrawRect(new Rect2(gx - 3, needle, gw + 6, 1), PixelArt.PlayerShotCore);
        if (heat.Locked || perfect || heat.InRed(t) && heat.Overclock == 0)
        {
            int tenths = (heat.Overheat + 5) / 6;
            string warning = heat.Locked ? $"LOCK {tenths / 10}.{tenths % 10}"
                : perfect ? "VENT NOW" : "HOT";
            DrawRect(new Rect2(gx + 10, gy, PixelArt.TextWidth(warning, 2) + 8, 16), PixelArt.Outline);
            PixelArt.DrawText(this, warning, new Vector2I(gx + 14, gy + 3),
                perfect ? PixelArt.Hazard : PixelArt.OrangeLight, 2);
        }
        string status = w.Arsenal.Current.Name.ToUpperInvariant();
        if (p.DoubleJump) status += p.AirJumpUsed ? "  AIR USED" : "  AIR READY";
        if (heat.Streak > 0) status += $"  STREAK {heat.Streak}";
        if (heat.Overclock > 0) status += $"  OC {(heat.Overclock + 59) / 60}";
        if (heat.CoolantStored) status += "  COOLANT";
        string room = w.Level.Rooms[w.Room].Name.ToUpperInvariant();
        if (w.WavesLocked) room = $"WAVE {w.Wave} OF 2";
        string height = w.IsClimb ? $"{Climb.CampFloor - p.Y / Fx.Tile}M  " : "";
        DrawRect(new Rect2(0, 0, 640, 16), PixelArt.Outline);
        string progress = $"{room}  {height}DEATHS {p.Deaths}";
        if (PixelArt.TextWidth(status + progress, 2) > 614)
            status = status.Replace("REDLINE BLASTER", "BLASTER").Replace("STREAK ", "S").Replace("COOLANT", "C");
        PixelArt.DrawText(this, status, new Vector2I(8, 3), PixelArt.VisorGlint, 2);
        PixelArt.DrawText(this, progress, new Vector2I(632 - PixelArt.TextWidth(progress, 2), 3), PixelArt.OrangeLight, 2);
        if (Practice) PixelArt.DrawText(this, "PRACTICE", new Vector2I(30, 20), PixelArt.Hazard);
        if (w.IsClimb && w.Room == 7 && w.BossDefeats > 0)
            Centre(RewardHint(w), 70);

        // Boss HP column, top-right, while the fight is on.
        if (w.Boss is { } b && (b.Active || b.State == Sim.Boss.Dying))
        {
            int bmax = w.Tuning.BossHp;
            int pip = bmax <= 32 ? 3 : 2;
            int bx = 622, bbottom = 30 + bmax * pip;
            DrawRect(new Rect2(bx - 2, 26, 12, bmax * pip + 6), PixelArt.Outline);
            for (int i = 0; i < bmax; i++)
            {
                var c = i < b.Hp ? PixelArt.Hazard : new Color("2a2c33");
                DrawRect(new Rect2(bx, bbottom - (i + 1) * pip + 1, 8, pip - 1), c);
            }
            string name = b.Name.ToUpperInvariant();
            PixelArt.DrawText(this, name, new Vector2I(bx + 8 - PixelArt.TextWidth(name), 18), PixelArt.Hazard);
        }

        if (Tag.Length > 0)
        {
            PixelArt.DrawText(this, Tag, new Vector2I(640 - 8 - PixelArt.TextWidth(Tag), 350), PixelArt.VisorGlint);
            DrawInputStrip();
        }

        if (_toastTicks > 0 && (_toastTicks > 20 || _toastTicks / 3 % 2 == 0))
        {
            int tw = PixelArt.TextWidth(_toast, 2);
            var pos = new Vector2I(320 - tw / 2, 40);
            DrawRect(new Rect2(pos.X - 6, pos.Y - 5, tw + 12, 20), new Color(0.04f, 0.05f, 0.07f, 0.85f));
            PixelArt.DrawText(this, _toast, pos, PixelArt.OrangeLight, 2);
        }
        if (Paused)
        {
            DrawRect(new Rect2(0, 0, 640, 360), new Color(0, 0, 0, 0.7f));
            Centre(Practice ? "PRACTICE - NO AUTOSAVE" : "PAUSED", 115);
            Centre("MOVE WASD   JUMP SPACE   DASH SHIFT   FIRE J", 153);
            Centre("VENT U   COOLANT C   WEAPON Q/E   BLASTER R", 177);
            Centre("PAD A JUMP   B DASH   X FIRE   Y VENT   LB/RB WEAPON", 197);
            Centre("ESC OR START TO RESUME", 221);
        }
    }

    private static string RewardHint(World w)
    {
        var p = w.Player;
        if (w.Finished) return "BEACON LIT - CLIMB COMPLETE";
        if (!p.DoubleJump) return "COLLECT THE TWIN ARROWS ON THE FLOOR";
        if (p.Y > 14 * Fx.Tile) return "DOUBLE JUMP ONTO THE TEAL DECK";
        if (w.ScrapBroken) return "< REACH THE BEACON";
        if (w.Arsenal.Current is not PlowCharge plow) return "SELECT PLOW - Q/E OR LB/RB";
        if (w.Arsenal.Heat.Locked) return "PLOW LOCKED - LET HEAT CLEAR";
        if (p.PlowTicks > 0) return "PLOW CHARGE";
        if (plow.Cooldown > 0) return "PLOW RECHARGING";
        if (p.X > 57 * Fx.Tile) return "< MOVE CLOSER TO THE SCRAP";
        return p.X < 50 * Fx.Tile ? "FACE RIGHT AND TAP J OR X" : "FACE LEFT AND TAP J OR X";
    }

    private void Centre(string text, int y)
    {
        int width = PixelArt.TextWidth(text, 2);
        DrawRect(new Rect2(314 - width / 2, y - 4, width + 12, 18), PixelArt.Outline);
        PixelArt.DrawText(this, text, new Vector2I(320 - width / 2, y), PixelArt.VisorGlint, 2);
    }
}
