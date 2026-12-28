using System.Collections.Generic;

namespace Redline.Sim;

/// <summary>
/// M0 greybox test climb. Left to right: start flat, gentle slope, small steps, rolling bumps, a low overhang
/// (head hazard), a 31 degree slope, a ravine jump (missing it drops you ~9 m into the valley), the valley exit
/// ramp, and a two-pitch final climb to the summit. Coordinates are metres, +Y up.
/// </summary>
public static class TestClimb
{
    public const string LevelId = "test_climb";

    public static Level Build()
    {
        var ground = new List<Vec2>
        {
            new(-14, -12),
            new(-14, 26),
            new(-8, 26),          // top of the left wall
            new(-8, 0),
            new(10, 0),           // start flat
            new(24, 3),           // gentle slope (~12 deg)
            new(25.6, 3),
        };

        // Five 0.17 m steps.
        double x = 25.6, y = 3;
        for (int i = 0; i < 5; i++)
        {
            y += 0.17;
            ground.Add(new Vec2(x, y));
            x += 1.68;
            ground.Add(new Vec2(x, y));
        }
        y = 3.85;
        ground.Add(new Vec2(34, y));

        // Rolling bumps between x = 34 and 42.
        AddBumps(ground, 34, 42, 3.85, new[] { 0.3, 0.45, 0.3 });

        // Overhang zone floor rises gently from (42, 3.85) to (56, 5).
        ground.Add(new Vec2(49, 4.42));
        ground.Add(new Vec2(56, 5.0));

        // 31 degree slope, then the take-off ledge with a small lip.
        ground.Add(new Vec2(66, 11.0));
        ground.Add(new Vec2(74, 11.0));
        ground.Add(new Vec2(75.2, 11.35));

        // Ravine left wall down to the valley floor.
        ground.Add(new Vec2(75.2, 2.0));
        ground.Add(new Vec2(82, 2.0));
        // Valley rocks.
        ground.Add(new Vec2(84, 2.6));
        ground.Add(new Vec2(86, 2.0));
        ground.Add(new Vec2(92, 2.0));
        ground.Add(new Vec2(92, 2.3));
        ground.Add(new Vec2(94, 2.3));
        ground.Add(new Vec2(94, 2.0));
        ground.Add(new Vec2(102, 2.0));
        // Valley exit ramp up to the upper route, eased at both ends.
        ground.Add(new Vec2(105, 2.6));
        ground.Add(new Vec2(113, 9.0));
        ground.Add(new Vec2(119, 12.4));
        ground.Add(new Vec2(122, 13.0));
        ground.Add(new Vec2(130, 13.0));
        // Final pitch: 31 then 37 degrees.
        ground.Add(new Vec2(140, 19.0));
        ground.Add(new Vec2(144, 22.0));
        ground.Add(new Vec2(145, 22.2));
        ground.Add(new Vec2(154, 22.2));  // summit plateau
        ground.Add(new Vec2(154, 34));
        ground.Add(new Vec2(160, 34));
        ground.Add(new Vec2(160, -12));

        // Low ceiling over x = 42..56: ~2.05 m clearance with a dip to ~1.83 m in the middle.
        var overhang = new List<Vec2>
        {
            new(42.5, 6.0),
            new(46.0, 6.23),
            new(47.5, 6.13),   // the dip
            new(49.0, 6.27),
            new(52.5, 6.71),
            new(55.5, 7.11),
            new(56.5, 8.2),
            new(56.0, 9.6),
            new(48.0, 10.2),
            new(42.0, 9.4),
            new(41.2, 7.6),
        };

        // Landing shelf across the ravine. Starts lower than the lip so a committed jump clears the gap;
        // its right end drops onto the valley exit ramp.
        var shelf = new List<Vec2>
        {
            new(80.5, 9.2),
            new(83.0, 8.7),
            new(90.0, 8.9),
            new(100.0, 9.5),
            new(109.5, 9.4),
            new(110.0, 8.9),
            new(108.0, 8.5),
            new(96.0, 8.0),
            new(84.0, 7.7),
            new(81.0, 8.0),
        };

        var polys = new List<TerrainPolygon>
        {
            new(TerrainKind.Ground, ground),
            new(TerrainKind.Overhang, overhang),
            new(TerrainKind.Shelf, shelf),
        };

        return new Level
        {
            Id = LevelId,
            Name = "M0 Greybox Test Climb",
            Terrain = new Terrain(polys),
            Start = new Vec2(0, 0.45),
            SummitX = 145,
            SummitY = 21.5,
            BoundsMin = new Vec2(-14, -12),
            BoundsMax = new Vec2(160, 34),
            Markers = new List<LevelMarker>
            {
                new(new Vec2(0, 3.5), "START"),
                new(new Vec2(17, 4.5), "SLOPE"),
                new(new Vec2(29, 6.5), "STEPS"),
                new(new Vec2(38, 7.5), "BUMPS"),
                new(new Vec2(48, 11.2), "OVERHANG - mind your head"),
                new(new Vec2(61, 12.5), "31 DEG"),
                new(new Vec2(77.5, 14.5), "RAVINE - commit"),
                new(new Vec2(92, 4.8), "THE VALLEY (you fell)"),
                new(new Vec2(126, 16), "FINAL PITCH"),
                new(new Vec2(149.5, 25.5), "SUMMIT"),
            },
        };
    }

    private static void AddBumps(List<Vec2> pts, double x0, double x1, double baseY, double[] heights)
    {
        double width = (x1 - x0) / heights.Length;
        const int samples = 8;
        for (int b = 0; b < heights.Length; b++)
        {
            for (int s = 1; s <= samples; s++)
            {
                double u = (double)s / samples;
                double px = x0 + width * (b + u);
                // Raised cosine bump: smooth at both ends.
                double py = baseY + heights[b] * 0.5 * (1 - DetMath.Cos(DetMath.TwoPi * u));
                pts.Add(new Vec2(px, py));
            }
        }
    }
}
