using Godot;
using Redline.Sim;

namespace Redline.Game;

/// <summary>Greybox rendering of the level: terrain polygons, a metre grid, height lines and signposts.</summary>
public partial class WorldView : Node2D
{
    public Level? Level { get; set; }

    private static readonly Color GroundFill = new(0.36f, 0.30f, 0.27f);
    private static readonly Color OverhangFill = new(0.30f, 0.25f, 0.24f);
    private static readonly Color ShelfFill = new(0.40f, 0.34f, 0.30f);
    private static readonly Color Edge = new(0.93f, 0.91f, 0.86f);       // snow
    private static readonly Color Grid = new(1f, 1f, 1f, 0.035f);
    private static readonly Color HeightLine = new(0.18f, 0.62f, 0.60f, 0.35f); // teal
    private static readonly Color Sign = new(1f, 0.62f, 0.18f);           // sodium orange

    public override void _Draw()
    {
        if (Level == null) return;
        var font = ThemeDB.FallbackFont;
        var min = Level.BoundsMin;
        var max = Level.BoundsMax;

        for (int x = (int)min.X; x <= (int)max.X; x++)
            DrawLine(Space.ToCanvas(new Vec2(x, min.Y)), Space.ToCanvas(new Vec2(x, max.Y)), Grid, 1);
        for (int y = (int)min.Y; y <= (int)max.Y; y++)
            DrawLine(Space.ToCanvas(new Vec2(min.X, y)), Space.ToCanvas(new Vec2(max.X, y)), Grid, 1);

        for (int y = 0; y <= (int)max.Y; y += 5)
        {
            DrawDashedLine(Space.ToCanvas(new Vec2(min.X, y)), Space.ToCanvas(new Vec2(max.X, y)), HeightLine, 2, 18);
            for (double lx = min.X + 6; lx < max.X; lx += 40)
                DrawString(font, Space.ToCanvas(new Vec2(lx, y)) + new Vector2(4, -6), $"{y} m", HorizontalAlignment.Left, -1, 22, HeightLine);
        }

        foreach (var poly in Level.Terrain.Polygons)
        {
            var pts = new Vector2[poly.Points.Count];
            for (int i = 0; i < pts.Length; i++) pts[i] = Space.ToCanvas(poly.Points[i]);
            var fill = poly.Kind switch
            {
                TerrainKind.Overhang => OverhangFill,
                TerrainKind.Shelf => ShelfFill,
                _ => GroundFill,
            };
            var tris = Geometry2D.TriangulatePolygon(pts);
            if (tris.Length > 0)
            {
                var colors = new Color[] { fill };
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector2 a = pts[tris[i]], b = pts[tris[i + 1]], c = pts[tris[i + 2]];
                    if (Mathf.Abs((b - a).Cross(c - a)) < 0.5f) continue; // collinear sliver
                    DrawPolygon(new[] { a, b, c }, colors);
                }
            }
            var closed = new Vector2[pts.Length + 1];
            pts.CopyTo(closed, 0);
            closed[^1] = pts[0];
            DrawPolyline(closed, Edge, 3, true);
        }

        foreach (var m in Level.Markers)
        {
            var p = Space.ToCanvas(m.Position);
            DrawString(font, p, m.Text, HorizontalAlignment.Center, 600, 26, Sign);
        }

        // Summit flag.
        var flagBase = Space.ToCanvas(new Vec2(149.5, 22.2));
        var flagTop = flagBase + new Vector2(0, -3.2f * Space.PixelsPerMetre);
        DrawLine(flagBase, flagTop, Edge, 5);
        DrawColoredPolygon(new[] { flagTop, flagTop + new Vector2(80, 22), flagTop + new Vector2(0, 44) }, Sign);
    }
}

/// <summary>Far mountain silhouettes for a sense of height; lives inside a Parallax2D.</summary>
public partial class BackdropView : Node2D
{
    public override void _Draw()
    {
        var far = new Color(0.16f, 0.22f, 0.27f);
        var near = new Color(0.20f, 0.27f, 0.31f);
        DrawRange(far, -2000, 16000, 1400, 900, 7);
        DrawRange(near, -2500, 16000, 700, 520, 13);
    }

    private void DrawRange(Color color, float x0, float x1, float baseY, float amplitude, int seed)
    {
        var pts = new System.Collections.Generic.List<Vector2> { new(x0, baseY + 3000) };
        float step = 420f;
        int i = 0;
        for (float x = x0; x <= x1; x += step, i++)
        {
            float h = amplitude * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(i * 1.7f + seed) * Mathf.Cos(i * 0.6f + seed * 0.3f)));
            pts.Add(new Vector2(x, baseY - h));
        }
        pts.Add(new Vector2(x1, baseY + 3000));
        DrawColoredPolygon(pts.ToArray(), color);
    }
}
