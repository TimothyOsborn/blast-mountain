using System.Text;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Native-resolution debug readout (F2), a centred event banner, and the controls line.</summary>
public partial class DebugOverlay : Control
{
    private Label _text = null!;
    private Label _banner = null!;
    private Label _help = null!;
    private double _bannerTime;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var style = new StyleBoxFlat { BgColor = new Color(0.03f, 0.04f, 0.06f, 0.82f) };
        style.SetContentMarginAll(6);
        panel.AddThemeStyleboxOverride("panel", style);
        AddChild(panel);
        // Right of the HUD's HP column, over the ceiling where it hides the least play.
        panel.Position = new Vector2(96, 6);

        _text = new Label { MouseFilter = MouseFilterEnum.Ignore };
        var mono = new SystemFont { FontNames = new[] { "DejaVu Sans Mono", "Consolas", "Menlo", "monospace" } };
        _text.AddThemeFontOverride("font", mono);
        _text.AddThemeFontSizeOverride("font_size", 12);
        panel.AddChild(_text);

        _banner = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _banner.AddThemeFontSizeOverride("font_size", 34);
        _banner.AddThemeColorOverride("font_outline_color", Colors.Black);
        _banner.AddThemeConstantOverride("outline_size", 8);
        AddChild(_banner);
        _banner.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        _banner.OffsetTop = 150;
        _banner.OffsetBottom = 200;

        _help = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Text = "Arrows/WASD move  Space/K jump  Shift/L dash  J shoot  U vent  C coolant  Q/E weapon  |  F1 tuning  F2 overlay  F3 hitboxes  F5 restart  F9 next room  F6 save replay  F7 play replay",
        };
        _help.AddThemeFontSizeOverride("font_size", 13);
        _help.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.7f));
        _help.AddThemeColorOverride("font_outline_color", Colors.Black);
        _help.AddThemeConstantOverride("outline_size", 4);
        AddChild(_help);
        _help.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _help.OffsetLeft = 10;
        _help.OffsetTop = -26;
        _help.OffsetBottom = -6;
    }

    public bool ShowDetails { get; set; } = true;

    public void ShowBanner(string text, Color color, double seconds = 1.8)
    {
        _banner.Text = text;
        _banner.AddThemeColorOverride("font_color", color);
        _bannerTime = seconds;
        _banner.Visible = true;
    }

    public override void _Process(double delta)
    {
        if (_bannerTime > 0)
        {
            _bannerTime -= delta;
            if (_bannerTime <= 0) _banner.Visible = false;
        }
    }

    public void UpdateText(World w, InputFrame input, string status, int scale)
    {
        _text.GetParent<Control>().Visible = ShowDetails;
        _help.Visible = ShowDetails;
        if (!ShowDetails) return;
        var p = w.Player;
        var room = w.Room >= 0 && w.Room < w.Level.Rooms.Count ? w.Level.Rooms[w.Room].Name : "-";
        var sb = new StringBuilder();
        sb.AppendLine($"REDLINE APEX  {w.Level.Id} greybox   {status}");
        sb.AppendLine($"FPS {Engine.GetFramesPerSecond(),3:0}  sim {World.SimHz} Hz  tick {w.Tick}  view 640x360 x{scale}");
        sb.AppendLine($"State {p.State,-9} {(p.Grounded ? p.OnSlope ? "SLOPE " : "GROUND" : "AIR   ")}  facing {(p.Facing > 0 ? "->" : "<-")}  wall {p.WallDir,2}");
        sb.AppendLine($"Pos {p.X / (double)Fx.One,7:0.00},{p.Y / (double)Fx.One,7:0.00} px  vel {p.Vx / (double)Fx.One,5:0.00},{p.Vy / (double)Fx.One,5:0.00} px/f");
        sb.AppendLine($"HP {p.Hp}/{w.Tuning.MaxHp}  deaths {p.Deaths}  hits {p.HitsTaken}  kills {w.EnemiesKilled}  invuln {p.Invuln}");
        var heat = w.Arsenal.Heat;
        sb.AppendLine($"Room {w.Room} {room}  weapon {w.Arsenal.Current.Name}");
        sb.AppendLine($"Heat {heat.Heat}/{w.Tuning.HeatMax}  {(heat.Locked ? "OVERHEAT" : heat.InPerfectWindow(w.Tuning) ? "VENT WINDOW" : heat.InRed(w.Tuning) ? "RED" : "cool")}  streak {heat.Streak}  overclock {heat.Overclock}  coolant {(heat.CoolantStored ? "yes" : "no")}");
        if (w.Boss is { } b)
            sb.AppendLine($"Boss {b.Name} hp {b.Hp}  state {b.State}  {(b.Telegraphing ? "TELEGRAPH" : "")}");
        sb.Append($"Input {Pad(input)}");
        _text.Text = sb.ToString();
    }

    private static string Pad(InputFrame f)
    {
        string B(Buttons b, string on) => f.Has(b) ? on : new string('.', on.Length);
        return $"{B(Buttons.Left, "<")}{B(Buttons.Up, "^")}{B(Buttons.Down, "v")}{B(Buttons.Right, ">")} " +
               $"{B(Buttons.Jump, "JUMP")} {B(Buttons.Dash, "DASH")} {B(Buttons.Shoot, "SHOOT")} {B(Buttons.Vent, "VENT")} {B(Buttons.Coolant, "COOL")} {B(Buttons.WeaponPrev, "Q")}{B(Buttons.WeaponNext, "E")}";
    }
}
