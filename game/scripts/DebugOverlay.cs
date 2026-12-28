using System;
using System.Text;
using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Top-left debug readout (F2) plus a centred event banner for bails, falls and the summit.</summary>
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

        var panel = new PanelContainer { Position = new Vector2(10, 10), MouseFilter = MouseFilterEnum.Ignore };
        var style = new StyleBoxFlat { BgColor = new Color(0.03f, 0.05f, 0.07f, 0.72f) };
        style.SetContentMarginAll(8);
        panel.AddThemeStyleboxOverride("panel", style);
        AddChild(panel);

        _text = new Label { MouseFilter = MouseFilterEnum.Ignore };
        var mono = new SystemFont { FontNames = new[] { "DejaVu Sans Mono", "Consolas", "Menlo", "monospace" } };
        _text.AddThemeFontOverride("font", mono);
        _text.AddThemeFontSizeOverride("font_size", 15);
        panel.AddChild(_text);

        _banner = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _banner.AddThemeFontSizeOverride("font_size", 46);
        _banner.AddThemeColorOverride("font_outline_color", Colors.Black);
        _banner.AddThemeConstantOverride("outline_size", 10);
        AddChild(_banner);
        _banner.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        _banner.AnchorLeft = 0;
        _banner.AnchorRight = 1;
        _banner.OffsetLeft = 0;
        _banner.OffsetRight = 0;
        _banner.OffsetTop = 230;
        _banner.OffsetBottom = 300;

        _help = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Text = "W/RT drive  S/LT brake  A D/stick lean  F/B turn  |  Tab lean model  F1 tuning  F2 overlay  F3 colliders  F5 restart (debug)  F6 save replay  F7 play replay",
        };
        _help.AddThemeFontSizeOverride("font_size", 14);
        _help.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.75f));
        _help.AddThemeColorOverride("font_outline_color", Colors.Black);
        _help.AddThemeConstantOverride("outline_size", 4);
        AddChild(_help);
        _help.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _help.OffsetLeft = 12;
        _help.OffsetTop = -30;
        _help.OffsetBottom = -8;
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

    public void UpdateText(WheelBot bot, InputFrame input, string status)
    {
        _text.GetParent<Control>().Visible = ShowDetails;
        if (!ShowDetails) return;
        var t = bot.Tuning;
        double tiltDeg = bot.TiltRadians * 180 / Math.PI;
        double susp = (bot.TorsoPos - bot.WheelPos).Length - (-WheelBotGeometry.AnchorLocal.Y);
        var sb = new StringBuilder();
        sb.AppendLine($"REDLINE APEX  M0 prototype    {status}");
        sb.AppendLine($"FPS {Engine.GetFramesPerSecond(),3:0}   sim {WheelBot.SimHz} Hz fixed   tick {bot.Tick}   t {bot.Tick / (double)WheelBot.SimHz,7:0.00}s");
        sb.AppendLine($"Speed  {bot.Speed,5:0.00} m/s ({bot.Speed * 3.6,4:0} km/h)   wheel {bot.WheelAngVel,6:0.0} rad/s");
        sb.AppendLine($"Tilt   {tiltDeg,6:0.0} deg   torso spin {bot.TorsoAngVel,5:0.00} rad/s   susp {susp,6:0.000} m");
        sb.AppendLine($"Mode   {bot.Mode,-9}  facing {(bot.Facing > 0 ? "->" : "<-")}  {(bot.WheelGrounded ? "GROUNDED" : "AIRBORNE")}  lean model {(t.LeanMode == LeanModel.Volt ? "VOLT" : "ANALOG")}");
        sb.AppendLine($"Height {bot.WheelPos.Y,6:0.0} m  best {bot.MaxHeight,5:0.0} m   pos x {bot.WheelPos.X,6:0.0} m");
        sb.AppendLine($"Falls  {bot.Falls}  (last {bot.LastFallHeight:0.0} m, total lost {bot.TotalHeightLost:0.0} m)   Bails {bot.Bails}" +
                      (bot.Summited ? $"   SUMMIT {bot.SummitTick / (double)WheelBot.SimHz:0.00}s" : ""));
        sb.AppendLine($"Input  drive {Bar(input.ThrottleAmount)}  brake {Bar(input.BrakeAmount)}  lean {LeanBar(input.LeanAmount)}  {(input.Turn ? "TURN" : "    ")}");
        sb.AppendLine($"Tune   motor {t.MotorTorque:0}Nm  react {t.MotorReactionScale:0.00}  brake {t.BrakeTorque:0}Nm  lean {t.LeanTorque:0}Nm  volt {t.VoltImpulse:0.0}");
        sb.Append($"       gyro k{t.GyroStiffness:0} d{t.GyroDamping:0} max{t.GyroMaxTorque:0}Nm  grip {t.WheelFriction:0.00}  g {t.Gravity:0.0}  susp k{t.SuspensionStiffness:0}");
        _text.Text = sb.ToString();
    }

    private static string Bar(double v)
    {
        int n = (int)Math.Round(v * 8);
        return "[" + new string('#', n) + new string('.', 8 - n) + "]";
    }

    private static string LeanBar(double v)
    {
        int n = (int)Math.Round(Math.Abs(v) * 4);
        var left = v < 0 ? new string('.', 4 - n) + new string('<', n) : "....";
        var right = v > 0 ? new string('>', n) + new string('.', 4 - n) : "....";
        return "[" + left + "|" + right + "]";
    }
}
