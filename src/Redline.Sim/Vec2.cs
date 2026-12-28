using System;

namespace Redline.Sim;

/// <summary>2D vector in simulation space: metres, +X right, +Y up.</summary>
public readonly struct Vec2 : IEquatable<Vec2>
{
    public readonly double X;
    public readonly double Y;

    public Vec2(double x, double y) { X = x; Y = y; }

    public static readonly Vec2 Zero = new(0, 0);

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(double s, Vec2 a) => new(a.X * s, a.Y * s);

    public double Dot(Vec2 b) => X * b.X + Y * b.Y;
    /// <summary>2D cross product (z component).</summary>
    public double Cross(Vec2 b) => X * b.Y - Y * b.X;
    public double LengthSquared => X * X + Y * Y;
    public double Length => Math.Sqrt(X * X + Y * Y);
    /// <summary>Perpendicular, rotated +90 degrees (counter-clockwise).</summary>
    public Vec2 Perp => new(-Y, X);

    /// <summary>Velocity of a point at offset r on a body spinning at angular velocity w (CCW positive).</summary>
    public static Vec2 CrossScalar(double w, Vec2 r) => new(-w * r.Y, w * r.X);

    public Vec2 Rotate(double cos, double sin) => new(X * cos - Y * sin, X * sin + Y * cos);

    public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
    public override bool Equals(object? obj) => obj is Vec2 v && Equals(v);
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X:0.###}, {Y:0.###})";
}
