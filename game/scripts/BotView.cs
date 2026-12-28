using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Placeholder shape rendering of the wheel-bot from an interpolated pose. Visual only: reads, never writes, the sim.</summary>
public partial class BotView : Node2D
{
    public BotPose Pose { get; set; }
    public bool ShowColliders { get; set; }
    public double Throttle { get; set; }
    /// <summary>Seconds since the scene started, for purely cosmetic wobble.</summary>
    public double Clock { get; set; }

    private static readonly Color Tyre = new(0.12f, 0.12f, 0.13f);
    private static readonly Color Rim = new(0.55f, 0.57f, 0.60f);
    private static readonly Color Body = new(0.16f, 0.60f, 0.58f);        // teal
    private static readonly Color BodyDark = new(0.10f, 0.40f, 0.40f);
    private static readonly Color Rust = new(0.72f, 0.33f, 0.18f);
    private static readonly Color Snow = new(0.94f, 0.93f, 0.89f);
    private static readonly Color Visor = new(1f, 0.62f, 0.18f);         // sodium orange
    private static readonly Color Danger = new(0.95f, 0.18f, 0.22f);

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        var p = Pose;
        float ppm = Space.PixelsPerMetre;
        float r = (float)WheelBotGeometry.WheelRadius * ppm;
        var wheel = Space.ToCanvas(p.WheelPos);
        float wheelRot = Space.ToCanvasAngle(p.WheelAngle);

        // Torso local -> canvas transform.
        var torsoXform = new Transform2D(Space.ToCanvasAngle(p.TorsoAngle), Space.ToCanvas(p.TorsoPos));
        Vector2 T(double lx, double ly) => torsoXform * new Vector2((float)lx * p.Facing * ppm, -(float)ly * ppm);

        // Suspension spring from hub to the torso pivot.
        var anchor = T(WheelBotGeometry.AnchorLocal.X, WheelBotGeometry.AnchorLocal.Y);
        DrawSpring(wheel, anchor, 0.09f * ppm, Rim);

        // Wheel.
        DrawCircle(wheel, r, Tyre);
        DrawArc(wheel, r - 3, 0, Mathf.Tau, 48, new Color(0.25f, 0.25f, 0.27f), 4, true);
        DrawCircle(wheel, r * 0.55f, Rim);
        for (int i = 0; i < 5; i++)
        {
            float a = wheelRot + i * Mathf.Tau / 5;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            DrawLine(wheel + dir * r * 0.18f, wheel + dir * r * 0.82f, Tyre, 4, true);
        }
        DrawCircle(wheel, r * 0.18f, Rust);

        bool bailed = p.Mode == BotMode.Bailed;
        float flail = bailed ? Mathf.Sin((float)Clock * 22f) : 0f;

        // Back arm (behind torso).
        DrawArm(T, -0.10, 0.22, bailed ? -2.6 + flail : -0.5, BodyDark);

        // Torso drawn exactly over its two colliders (hip and chest circles) so what you see is what collides.
        float ppmF = ppm;
        var hip = T(WheelBotGeometry.HipLocal.X, WheelBotGeometry.HipLocal.Y);
        var chest = T(WheelBotGeometry.ChestLocal.X, WheelBotGeometry.ChestLocal.Y);
        DrawLine(hip, chest, Body, 2f * (float)WheelBotGeometry.HipRadius * ppmF, true);
        DrawCircle(hip, (float)WheelBotGeometry.HipRadius * ppmF, Body);
        DrawCircle(chest, (float)WheelBotGeometry.ChestRadius * ppmF, Body);
        DrawLine(T(0.07, -0.30), T(0.07, 0.20), BodyDark, 0.07f * ppmF, true); // chest plate seam
        DrawCircle(T(-0.09, -0.02), 0.06f * ppmF, Rust);                          // power cell
        // Neck.
        DrawLine(T(0.02, 0.30), T(0.04, 0.40), Rim, 0.08f * ppmF, true);

        // Head: the only weak point.
        var head = T(WheelBotGeometry.HeadLocal.X, WheelBotGeometry.HeadLocal.Y);
        float hr = (float)WheelBotGeometry.HeadRadius * ppm;
        DrawCircle(head, hr, bailed ? Danger : Snow);
        DrawArc(head, hr, 0, Mathf.Tau, 32, bailed ? Danger.Darkened(0.3f) : Rim, 3, true);
        // Sensor visor on the facing side, with an antenna.
        var visor = T(WheelBotGeometry.HeadLocal.X + 0.09, WheelBotGeometry.HeadLocal.Y + 0.02);
        DrawCircle(visor, hr * 0.45f, p.Mode == BotMode.Riding ? Visor : Rim);
        DrawLine(T(-0.02, 0.66), T(-0.08, 0.80), Rim, 3, true);
        DrawCircle(T(-0.08, 0.80), 4, p.Mode == BotMode.Rebooting ? Visor : Danger);

        // Front arm (in front of torso), reaching forward a little with throttle.
        DrawArm(T, 0.10, 0.22, bailed ? 2.2 - flail : 0.8 + 0.6 * Throttle, Body.Lightened(0.15f));

        if (ShowColliders) DrawColliders(T, wheel, r);
    }

    private void DrawArm(System.Func<double, double, Vector2> t, double sx, double sy, double angle, Color color)
    {
        // Two-segment arm in torso space; angle measured from straight down, positive = forward.
        double upper = 0.26, fore = 0.24;
        double ax = sx + upper * System.Math.Sin(angle), ay = sy - upper * System.Math.Cos(angle);
        double a2 = angle + 0.7;
        double hx = ax + fore * System.Math.Sin(a2), hy = ay - fore * System.Math.Cos(a2);
        float w = 0.07f * Space.PixelsPerMetre;
        DrawLine(t(sx, sy), t(ax, ay), color, w, true);
        DrawLine(t(ax, ay), t(hx, hy), color, w * 0.85f, true);
        DrawCircle(t(hx, hy), w * 0.7f, Rust);
    }

    private void DrawSpring(Vector2 a, Vector2 b, float width, Color color)
    {
        const int coils = 6;
        var axis = b - a;
        var n = new Vector2(-axis.Y, axis.X).Normalized() * width;
        var pts = new Vector2[coils * 2 + 2];
        pts[0] = a;
        for (int i = 1; i <= coils * 2; i++)
            pts[i] = a + axis * (i / (float)(coils * 2 + 1)) + (i % 2 == 0 ? n : -n);
        pts[^1] = b;
        DrawPolyline(pts, color, 3, true);
    }

    private void DrawColliders(System.Func<double, double, Vector2> t, Vector2 wheel, float r)
    {
        var c = new Color(0.2f, 1f, 0.3f, 0.9f);
        float ppm = Space.PixelsPerMetre;
        DrawArc(wheel, r, 0, Mathf.Tau, 48, c, 2);
        DrawArc(t(WheelBotGeometry.HipLocal.X, WheelBotGeometry.HipLocal.Y), (float)WheelBotGeometry.HipRadius * ppm, 0, Mathf.Tau, 32, c, 2);
        DrawArc(t(WheelBotGeometry.ChestLocal.X, WheelBotGeometry.ChestLocal.Y), (float)WheelBotGeometry.ChestRadius * ppm, 0, Mathf.Tau, 32, c, 2);
        DrawArc(t(WheelBotGeometry.HeadLocal.X, WheelBotGeometry.HeadLocal.Y), (float)WheelBotGeometry.HeadRadius * ppm, 0, Mathf.Tau, 32, Danger, 3);
        DrawCircle(t(WheelBotGeometry.AnchorLocal.X, WheelBotGeometry.AnchorLocal.Y), 4, c);
    }
}
