using System.Collections.Generic;

namespace Redline.Sim;

public sealed record LevelMarker(Vec2 Position, string Text);

public sealed class Level
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required Terrain Terrain { get; init; }
    /// <summary>Wheel centre at the start.</summary>
    public required Vec2 Start { get; init; }
    public required IReadOnlyList<LevelMarker> Markers { get; init; }
    /// <summary>Reaching x &gt;= SummitX with the wheel above SummitY counts as summiting.</summary>
    public required double SummitX { get; init; }
    public required double SummitY { get; init; }
    /// <summary>Axis-aligned bounds of the playable area (min, max), for cameras and kill checks.</summary>
    public required Vec2 BoundsMin { get; init; }
    public required Vec2 BoundsMax { get; init; }

    public static Level ById(string id) => id switch
    {
        TestClimb.LevelId => TestClimb.Build(),
        _ => throw new KeyNotFoundException($"Unknown level '{id}'."),
    };
}
