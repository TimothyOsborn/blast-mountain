namespace Redline.Sim;

/// <summary>
/// The M0 greybox movement gym. Five camera rooms on a 200 x 46 tile map:
/// <code>
///  y 0-22  [ solid rock        ][ 1 Wall shaft (2 screens) ][ 2 Combat          ][ 3 Boss arena ]
///  y 23-45 [ 0 Run and jump    ][   tall, x 60-99          ][ 4 Fall-back       ][ solid rock   ]
/// </code>
/// Room 0 teaches run, short and full jumps, the run-jump and dash-jump gaps (spike pits) and one-way platforms.
/// Room 1 is a wall-jump shaft from the floor up to the combat floor. Room 2 has a walker, a turret and a sine flyer
/// over a pit; falling in drops you to room 4, which leads back to the bottom of the shaft (a fall costs height).
/// Room 3 is the test boss arena, with a belay just outside its door. Room 4 also has a strip of 45 and 22.5 degree
/// slopes.
/// </summary>
public static class Gym
{
    public const string LevelId = "gym";
    public const int Width = 200;
    public const int Height = 46;

    private const int T = Fx.TilePx;

    public static Level Build()
    {
        var l = new Level(LevelId, Width, Height);
        var S = Tile.Solid;

        // Rock everywhere, then carve the rooms out.
        l.Fill(0, 0, Width - 1, Height - 1, S);

        // Room 0: run and jump (x 0-59, y 23-45). Floor top at row 42.
        l.Rooms.Add(new Room("Run and jump", 0, 23, 60, 23));
        l.Fill(2, 25, 59, 41, Tile.Empty);
        l.Fill(10, 41, 12, 41, S);                  // 1-tile step: short hop
        l.Fill(16, 40, 18, 41, S);                  // 2-tile step
        l.Fill(22, 39, 25, 41, S);                  // 3-tile wall: needs a full jump
        Pit(l, 29, 31, 42);                         // 3-tile spike pit: run-jump
        Pit(l, 35, 40, 42);                         // 6-tile spike pit: dash-jump
        l.Fill(45, 38, 48, 38, Tile.OneWay);        // one-way platforms up to a high ledge
        l.Fill(51, 35, 54, 35, Tile.OneWay);
        l.Fill(56, 32, 59, 32, Tile.OneWay);
        l.Signs.Add((4 * T, 36 * T, "RUN  JUMP (hold = higher)"));
        l.Signs.Add((20 * T, 34 * T, "FULL JUMP: 3 TILES"));
        l.Signs.Add((29 * T, 37 * T, "RUN-JUMP"));
        l.Signs.Add((35 * T, 35 * T, "DASH-JUMP"));

        // Room 1: wall shaft (x 60-99, y 0-45), two screens tall.
        l.Rooms.Add(new Room("Wall shaft", 60, 0, 40, 46));
        l.Fill(60, 2, 99, 41, Tile.Empty);
        l.Fill(60, 2, 61, 24, S);                   // left boundary above room 0's opening
        l.Fill(80, 12, 81, 38, S);                  // pillar
        l.Fill(88, 19, 99, 38, S);                  // right wall; its top is the combat floor
        l.Fill(64, 36, 68, 36, Tile.OneWay);
        l.Fill(66, 29, 70, 29, Tile.OneWay);
        l.Signs.Add((82 * T, 40 * T, "WALL-JUMP UP"));
        l.Signs.Add((90 * T, 41 * T, "<- way back"));

        // Room 2: combat (x 100-159, y 0-22). Floor top at row 19.
        l.Rooms.Add(new Room("Combat", 100, 0, 60, 23));
        l.Fill(100, 2, 159, 18, Tile.Empty);
        l.Fill(123, 15, 128, 15, Tile.OneWay);
        l.Fill(137, 18, 139, 18, S);                // turret plinth
        l.Fill(143, 19, 146, 22, Tile.Empty);       // pit into the fall-back room
        l.Spawns.Add(new Spawn(SpawnKind.Walker, 112 * T, 19 * T, -1, 104 * T, 121 * T));
        l.Spawns.Add(new Spawn(SpawnKind.Turret, 138 * T + 8, 18 * T, -1));
        l.Spawns.Add(new Spawn(SpawnKind.Flyer, 141 * T, 15 * T, 1, 139 * T, 151 * T));
        l.Spawns.Add(new Spawn(SpawnKind.Overclock, 106 * T, 19 * T));
        l.Spawns.Add(new Spawn(SpawnKind.Coolant, 132 * T, 19 * T));
        l.Spawns.Add(new Spawn(SpawnKind.Belay, 155 * T, 19 * T));
        l.Signs.Add((104 * T, 14 * T, "OVERCLOCK"));
        l.Signs.Add((130 * T, 14 * T, "COOLANT: C"));
        l.Signs.Add((150 * T, 15 * T, "BOSS GATE"));
        l.Signs.Add((148 * T, 12 * T, "VENT: U"));

        // Room 3: boss arena (x 160-199, y 0-22).
        l.Rooms.Add(new Room("Boss arena", 160, 0, 40, 23));
        l.Fill(162, 2, 197, 18, Tile.Empty);
        l.Fill(160, 16, 161, 18, Tile.Empty);       // door
        l.Spawns.Add(new Spawn(SpawnKind.Boss, 188 * T, 19 * T, -1));

        // Room 4: fall-back (x 100-159, y 23-45), connects under the shaft's right wall.
        l.Rooms.Add(new Room("Fall-back", 100, 23, 60, 23));
        l.Fill(88, 39, 157, 41, Tile.Empty);
        l.Fill(100, 23, 157, 38, Tile.Empty);
        l.Fill(143, 19, 146, 22, Tile.Empty);
        l.Fill(112, 36, 116, 36, Tile.OneWay);
        l.Signs.Add((102 * T, 37 * T, "FELL? CLIMB BACK"));
        // Slope test strip on the floor (row 42): a 45 degree hill, a plateau, a 22.5 degree way down, a V valley.
        l.Set(118, 41, Tile.SlopeUp);
        l.Set(119, 40, Tile.SlopeUp);
        l.Fill(119, 41, 125, 41, S);
        l.Fill(120, 40, 123, 40, S);
        l.Set(124, 40, Tile.GentleDownHigh);
        l.Set(125, 40, Tile.GentleDownLow);
        l.Set(126, 41, Tile.GentleDownHigh);
        l.Set(127, 41, Tile.GentleDownLow);
        l.Set(130, 42, Tile.SlopeDown);
        l.Set(131, 42, Tile.SlopeUp);
        l.Set(134, 41, Tile.GentleUpLow);
        l.Set(135, 41, Tile.GentleUpHigh);
        l.Fill(136, 41, 137, 41, S);
        l.Set(138, 41, Tile.SlopeDown);
        l.Signs.Add((118 * T, 37 * T, "SLOPES"));

        l.Spawns.Add(new Spawn(SpawnKind.Belay, 4 * T, 42 * T));
        l.Start = FxVec.FromPx(6 * T, 42 * T);
        return l;
    }

    private static void Pit(Level l, int x0, int x1, int floorRow)
    {
        l.Fill(x0, floorRow, x1, floorRow + 1, Tile.Empty);
        l.Fill(x0, floorRow + 2, x1, floorRow + 2, Tile.Spike);
    }
}
