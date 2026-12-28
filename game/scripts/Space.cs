using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Conversions between simulation space (metres, +Y up, doubles) and Godot canvas space (pixels, +Y down).</summary>
public static class Space
{
    public const float PixelsPerMetre = 64f;

    public static Vector2 ToCanvas(Vec2 v) => new((float)v.X * PixelsPerMetre, -(float)v.Y * PixelsPerMetre);
    public static Vec2 ToSim(Vector2 v) => new(v.X / PixelsPerMetre, -v.Y / PixelsPerMetre);

    /// <summary>Sim angles are counter-clockwise with +Y up; canvas rotation is clockwise with +Y down.</summary>
    public static float ToCanvasAngle(double simAngle) => -(float)simAngle;

    public static Vec2 Lerp(Vec2 a, Vec2 b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    public static BotPose Lerp(in BotPose a, in BotPose b, double t) => new(
        Lerp(a.WheelPos, b.WheelPos, t),
        a.WheelAngle + (b.WheelAngle - a.WheelAngle) * t,
        Lerp(a.TorsoPos, b.TorsoPos, t),
        a.TorsoAngle + (b.TorsoAngle - a.TorsoAngle) * t,
        b.Facing,
        b.Mode);
}
