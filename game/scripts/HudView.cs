using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Pixel HUD in the 640 x 360 view: Piton's HP pips, weapon, boss HP bar and short toasts.</summary>
public partial class HudView : Node2D
{
    public World World = null!;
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
        int redTop = gy + gh - t.RedBandStart * gh / t.HeatMax;
        int perfectTop = gy + gh - t.PerfectVentStart * gh / t.HeatMax;
        DrawRect(new Rect2(gx, redTop, gw, gy + gh - redTop), new Color("5a1810"));
        bool perfect = heat.InPerfectWindow(t);
        if (perfect && w.Tick / 4 % 2 == 0)
            DrawRect(new Rect2(gx - 1, perfectTop, gw + 2, gy + gh - perfectTop), PixelArt.Hazard);
        int fill = t.HeatMax <= 0 ? 0 : heat.Heat * gh / t.HeatMax;
        var fillColor = heat.Locked ? PixelArt.SpikeRed : heat.InRed(t) ? PixelArt.Orange : PixelArt.PlayerShot;
        DrawRect(new Rect2(gx, gy + gh - fill, gw, fill), fillColor);
        int needle = gy + gh - fill;
        DrawRect(new Rect2(gx - 3, needle, gw + 6, 1), PixelArt.PlayerShotCore);
        if (heat.Locked)
            PixelArt.DrawText(this, "LOCK", new Vector2I(gx + 12, gy + 18), PixelArt.SpikeRed);
        else if (perfect)
            PixelArt.DrawText(this, "VENT", new Vector2I(gx + 12, gy + 4), PixelArt.Hazard);
        if (heat.Streak > 0)
            PixelArt.DrawText(this, $"STREAK {heat.Streak}", new Vector2I(gx + 12, gy + 30), PixelArt.OrangeLight);
        if (heat.Overclock > 0)
            PixelArt.DrawText(this, "OVERCLOCK", new Vector2I(gx + 12, gy + 40), PixelArt.VisorGlint);
        if (heat.CoolantStored)
            PixelArt.DrawText(this, "COOLANT", new Vector2I(gx + 12, gy + 50), new Color("7ec8ff"));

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
    }
}
