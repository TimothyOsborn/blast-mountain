using System;
using System.Collections.Generic;

namespace Redline.Sim;

public enum TerrainKind
{
    Ground,
    Overhang,
    Shelf,
}

/// <summary>A closed, solid polygon of static terrain (like an Elasto Mania polygon).</summary>
public sealed class TerrainPolygon
{
    public TerrainKind Kind { get; }
    /// <summary>Vertices in counter-clockwise order (solid interior on the left of each edge).</summary>
    public IReadOnlyList<Vec2> Points { get; }

    public TerrainPolygon(TerrainKind kind, IReadOnlyList<Vec2> points)
    {
        if (points.Count < 3) throw new ArgumentException("A polygon needs at least 3 points.");
        Kind = kind;
        var list = new List<Vec2>(points);
        if (SignedArea(list) < 0) list.Reverse();
        Points = list;
    }

    public static double SignedArea(IReadOnlyList<Vec2> pts)
    {
        double a = 0;
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            var q = pts[(i + 1) % pts.Count];
            a += p.X * q.Y - q.X * p.Y;
        }
        return 0.5 * a;
    }
}

public struct TerrainContact
{
    public Vec2 Point;
    /// <summary>Unit normal pointing out of the terrain, towards the circle.</summary>
    public Vec2 Normal;
    public double Penetration;
    public int Segment;
}

/// <summary>Static collision world: edge segments of all polygons plus circle queries.</summary>
public sealed class Terrain
{
    private readonly struct Segment
    {
        public readonly Vec2 A, B, Dir, Outward;
        public readonly double Length;
        public readonly double MinX, MaxX, MinY, MaxY;

        public Segment(Vec2 a, Vec2 b)
        {
            A = a; B = b;
            var d = b - a;
            Length = d.Length;
            Dir = d * (1.0 / Length);
            // CCW polygon: the solid is on the left, so outward is the right-hand normal.
            Outward = new Vec2(Dir.Y, -Dir.X);
            MinX = Math.Min(a.X, b.X); MaxX = Math.Max(a.X, b.X);
            MinY = Math.Min(a.Y, b.Y); MaxY = Math.Max(a.Y, b.Y);
        }
    }

    private readonly List<Segment> _segments = new();
    public IReadOnlyList<TerrainPolygon> Polygons { get; }

    public Terrain(IReadOnlyList<TerrainPolygon> polygons)
    {
        Polygons = polygons;
        foreach (var poly in polygons)
        {
            for (int i = 0; i < poly.Points.Count; i++)
            {
                var a = poly.Points[i];
                var b = poly.Points[(i + 1) % poly.Points.Count];
                if ((b - a).LengthSquared > 1e-12) _segments.Add(new Segment(a, b));
            }
        }
    }

    public int SegmentCount => _segments.Count;

    /// <summary>Appends every terrain contact of a circle to <paramref name="results"/>.</summary>
    public void QueryCircle(Vec2 c, double r, List<TerrainContact> results)
    {
        for (int i = 0; i < _segments.Count; i++)
        {
            var s = _segments[i];
            if (c.X + r < s.MinX || c.X - r > s.MaxX || c.Y + r < s.MinY || c.Y - r > s.MaxY) continue;
            if (TryContact(in s, c, r, out var contact))
            {
                contact.Segment = i;
                results.Add(contact);
            }
        }
    }

    /// <summary>Recomputes one contact for the given segment at a new circle position.</summary>
    public bool Refresh(int segment, Vec2 c, double r, out TerrainContact contact)
    {
        var ok = TryContact(_segments[segment], c, r, out contact);
        contact.Segment = segment;
        return ok;
    }

    private static bool TryContact(in Segment s, Vec2 c, double r, out TerrainContact contact)
    {
        contact = default;
        var ac = c - s.A;
        double t = DetMath.Clamp(ac.Dot(s.Dir), 0, s.Length);
        var q = s.A + s.Dir * t;
        var d = c - q;
        double distSq = d.LengthSquared;
        if (distSq >= r * r) return false;

        double side = ac.Dot(s.Outward);
        if (side < 0)
        {
            // Centre is behind the edge (inside the solid). Only trust the face normal for the face region,
            // otherwise a neighbouring edge owns this contact.
            if (t <= 0 || t >= s.Length) return false;
            contact.Normal = s.Outward;
            contact.Penetration = r - side;
            contact.Point = q;
            return true;
        }

        double dist = Math.Sqrt(distSq);
        contact.Normal = dist > 1e-9 ? d * (1.0 / dist) : s.Outward;
        contact.Penetration = r - dist;
        contact.Point = q;
        return true;
    }
}
