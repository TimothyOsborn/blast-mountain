namespace Redline.Sim;

/// <summary>
/// Playable greybox climb: Base Camp, a short spine, a junction belay, one spur, and a boss gate.
/// Eighty by 161 tiles. Y grows downward, so the camp sits at the bottom.
/// <code>
///  y   0-22   [ rock                         ][ 7 Boss gate          ]
///  y  23-45   [ rock                         ][ 6 Combat gauntlet    ]
///  y  46-68   [ rock                         ][ 5 Precision gauntlet ]
///  y  69-91   [ 3 Junction belay             ][ 4 Spur mouth         ]
///  y  92-114  [ 2 Spine high                 ][ 8 Spur shaft         ]
///  y 115-137  [ 1 Spine low                  ][ 8 Spur shaft         ]
///  y 138-160  [ 0 Base Camp belay            ][ 9 Catch              ]
/// </code>
/// A missed spine jump drops one ledge (short) or into the right-hand channel down to camp (longer).
/// A miss on the spur drops the shaft back to the catch beside camp (one costly pitch). Falls deal no damage.
/// </summary>
public static class Climb
{
    public const string LevelId = "climb";
    public const int Width = 80;
    public const int Height = 161;

    public const int CampFloor = 158;
    public const int JunctionFloor = 91;
    public const int CombatFloor = 42;
    public const int BossFloor = 19;

    private const int T = Fx.TilePx;

    public static Level Build()
    {
        var l = new Level(LevelId, Width, Height);
        var S = Tile.Solid;
        l.Fill(0, 0, Width - 1, Height - 1, S);

        l.Rooms.Add(new Room("Base Camp", 0, 138, 40, 23));
        l.Rooms.Add(new Room("Spine low", 0, 115, 40, 23));
        l.Rooms.Add(new Room("Spine high", 0, 92, 40, 23));
        l.Rooms.Add(new Room("Junction", 0, 69, 40, 23));
        l.Rooms.Add(new Room("Spur mouth", 40, 69, 40, 23));
        l.Rooms.Add(new Room("Precision", 40, 46, 40, 23));
        l.Rooms.Add(new Room("Combat", 40, 23, 40, 23));
        l.Rooms.Add(new Room("Boss gate", 40, 0, 40, 23));
        l.Rooms.Add(new Room("Spur shaft", 40, 92, 40, 46));
        l.Rooms.Add(new Room("Catch", 40, 138, 40, 23));

        BuildCamp(l, S);
        BuildSpine(l, S);
        BuildJunction(l, S);
        BuildSpur(l, S);
        BuildBoss(l);
        BuildFallColumn(l);

        l.Spawns.Add(new Spawn(SpawnKind.Belay, 6 * T, CampFloor * T));
        l.Spawns.Add(new Spawn(SpawnKind.Belay, 8 * T, JunctionFloor * T));
        l.Spawns.Add(new Spawn(SpawnKind.Belay, 68 * T, BossFloor * T));
        l.Start = FxVec.FromPx(6 * T, CampFloor * T);
        return l;
    }

    private static void BuildCamp(Level l, Tile S)
    {
        // Camp floor, with a short slope so the route still uses the M0 slopes.
        l.Fill(2, 138, 37, CampFloor - 1, Tile.Empty);
        l.Fill(2, CampFloor, 37, 159, S);

        // Zig-zag up the left side. Each ledge is a full jump above the last.
        Ledge(l, 8, 24, 155);
        Ledge(l, 8, 24, 152);
        Ledge(l, 8, 24, 149);
        Ledge(l, 8, 24, 146);
        Ledge(l, 8, 24, 143);
        Ledge(l, 8, 26, 140);
        l.Fill(6, 136, 27, 139, Tile.Empty);           // opening into the spine

        // Right-hand channel: a longer fall from the spine lands back on the camp floor.
        l.Fill(30, 138, 37, CampFloor - 1, Tile.Empty);
        l.Fill(38, 154, 39, CampFloor - 1, Tile.Empty); // way back from the catch

        l.Signs.Add((4 * T, 150 * T, "BASE CAMP"));
        l.Signs.Add((8 * T, 136 * T, "SPINE: CLIMB"));
        l.Signs.Add((28 * T, 148 * T, "LONG DROP"));
    }

    private static void BuildSpine(Level l, Tile S)
    {
        l.Fill(2, 92, 28, 137, Tile.Empty);
        l.Fill(30, 92, 37, 157, Tile.Empty);           // long-drop channel beside the climb, down to camp
        l.Fill(29, 92, 29, 137, S);                    // lip so the channel is a choice, not a slip

        // Spine low: miss a jump and land on the ledge below. Step right off the lip for the long drop.
        Ledge(l, 8, 24, 137);
        Ledge(l, 8, 24, 134);
        Ledge(l, 8, 24, 131);
        Ledge(l, 8, 24, 128);
        Ledge(l, 8, 24, 125);
        Ledge(l, 8, 24, 122);
        Ledge(l, 8, 24, 119);
        Ledge(l, 8, 26, 116);
        l.Signs.Add((4 * T, 128 * T, "SHORT DROP"));
        l.Signs.Add((30 * T, 120 * T, "LONG DROP"));

        // Spine high: same rhythm, then a short wall-jump into the junction.
        Ledge(l, 8, 24, 113);
        Ledge(l, 8, 24, 110);
        Ledge(l, 8, 24, 107);
        Ledge(l, 8, 18, 104);
        l.Fill(26, 96, 27, 103, S);                    // optional wall beside the climb
        Ledge(l, 8, 22, 101);
        Ledge(l, 8, 22, 98);
        Ledge(l, 8, 22, 95);
        Ledge(l, 8, 18, 92);
        l.Fill(6, 89, 22, 91, Tile.Empty);             // opening into the junction
        l.Signs.Add((4 * T, 100 * T, "WALL JUMP"));
    }

    private static void BuildJunction(Level l, Tile S)
    {
        l.Fill(2, 71, 37, 90, Tile.Empty);
        l.Fill(2, JunctionFloor, 32, JunctionFloor, S);
        l.Fill(10, JunctionFloor, 17, JunctionFloor, Tile.Empty); // hole from the spine
        l.Fill(2, 92, 7, 94, S);
        l.Fill(23, 92, 32, 94, S);
        l.Fill(8, 92, 22, 94, Tile.Empty);
        Ledge(l, 11, 17, 92);                         // last step under the junction hole
        l.Fill(33, 84, 37, 157, Tile.Empty);           // long drop stays open through the junction, down to camp
        l.Fill(30, 88, 41, 88, Tile.OneWay);           // bridge over the drop, landing visible
        l.Fill(38, 85, 41, 90, Tile.Empty);            // door to the spur
        l.Signs.Add((4 * T, 86 * T, "JUNCTION BELAY"));
        l.Signs.Add((22 * T, 86 * T, "SPUR ->"));
        l.Signs.Add((30 * T, 80 * T, "LONG DROP"));
    }

    private static void BuildSpur(Level l, Tile S)
    {
        // Mouth: walk in from the junction. The hole on the right is the costly pitch.
        l.Fill(41, 69, 77, 90, Tile.Empty);            // open the seam under the precision room
        l.Fill(41, JunctionFloor, 69, 94, S);
        l.Fill(72, 71, 76, 94, Tile.Empty);
        l.Fill(44, 88, 54, 88, Tile.OneWay);
        l.Signs.Add((42 * T, 82 * T, "SCRAPYARD SPUR"));
        l.Signs.Add((66 * T, 82 * T, "COSTLY PITCH"));

        // Precision: 3-tile steps, a wall to slide, then a dash-jump over the hole. The landing is visible.
        l.Fill(41, 47, 77, 68, Tile.Empty);
        l.Fill(52, 86, 62, 86, Tile.OneWay);
        l.Fill(44, 83, 54, 83, Tile.OneWay);
        l.Fill(52, 80, 62, 80, Tile.OneWay);
        l.Fill(44, 77, 54, 77, Tile.OneWay);
        l.Fill(52, 74, 62, 74, Tile.OneWay);
        l.Fill(44, 71, 54, 71, Tile.OneWay);
        l.Fill(52, 68, 62, 68, Tile.OneWay);
        l.Fill(44, 65, 54, 65, Tile.OneWay);
        l.Fill(64, 57, 65, 67, S);                     // wall to slide, below the dash ledge
        l.Fill(52, 62, 62, 62, Tile.OneWay);
        l.Fill(44, 59, 54, 59, Tile.OneWay);
        l.Fill(52, 56, 62, 56, Tile.OneWay);
        l.Fill(60, 53, 71, 53, S);                     // near side of the dash gap
        l.Fill(72, 47, 76, 90, Tile.Empty);            // hole through precision and the mouth
        l.Fill(76, 53, 79, 53, S);                     // landing, visible before the jump
        l.Fill(68, 45, 78, 52, Tile.Empty);            // up into combat, above the landing
        l.Fill(76, 50, 78, 50, Tile.OneWay);
        l.Fill(74, 47, 78, 47, Tile.OneWay);
        l.Spawns.Add(new Spawn(SpawnKind.Overclock, 56 * T, 56 * T));
        l.Signs.Add((42 * T, 50 * T, "PRECISION"));
        l.Signs.Add((50 * T, 53 * T, "OVERCLOCK"));
        l.Signs.Add((60 * T, 48 * T, "DASH JUMP"));

        // Combat: walker, turret, flyer. The right edge drops the costly pitch.
        l.Fill(41, 24, 77, CombatFloor - 1, Tile.Empty);
        l.Fill(41, CombatFloor, 71, 44, S);
        l.Fill(77, CombatFloor, 78, 44, S);            // stand past the hole
        l.Fill(72, 23, 77, 44, Tile.Empty);            // hole through the combat floor
        l.Fill(72, 44, 77, 44, Tile.OneWay);           // last step onto the combat floor
        l.Fill(62, CombatFloor - 1, 64, CombatFloor - 1, S);
        l.Fill(66, 39, 71, 39, Tile.OneWay);
        l.Fill(66, 36, 71, 36, Tile.OneWay);
        l.Fill(66, 33, 71, 33, Tile.OneWay);
        l.Fill(66, 30, 71, 30, Tile.OneWay);
        l.Fill(66, 27, 71, 27, Tile.OneWay);
        l.Fill(66, 24, 71, 24, Tile.OneWay);
        l.Fill(64, 23, 77, 23, Tile.Empty);            // headroom above the top combat ledge
        l.Fill(77, 40, 78, 40, Tile.OneWay);           // recovery ledge past the hole
        l.Spawns.Add(new Spawn(SpawnKind.Walker, 50 * T, CombatFloor * T, -1, 44 * T, 58 * T));
        l.Spawns.Add(new Spawn(SpawnKind.Turret, 63 * T + 8, (CombatFloor - 1) * T, -1));
        l.Spawns.Add(new Spawn(SpawnKind.Flyer, 68 * T, 36 * T, 1, 64 * T, 71 * T));
        l.Spawns.Add(new Spawn(SpawnKind.Coolant, 46 * T, CombatFloor * T));
        l.Signs.Add((42 * T, 32 * T, "COMBAT"));
        l.Signs.Add((44 * T, 38 * T, "COOLANT: C"));
        l.Signs.Add((66 * T, 36 * T, "EDGE DROP"));
    }

    private static void BuildBoss(Level l)
    {
        l.Fill(42, 2, 77, BossFloor - 1, Tile.Empty);
        l.Fill(42, BossFloor, 77, 21, Tile.Solid);
        l.Fill(72, BossFloor, 76, 22, Tile.Empty);     // climb up from combat through the floor
        l.Fill(66, 20, 71, 22, Tile.Empty);
        l.Fill(72, 21, 76, 21, Tile.OneWay);           // last step onto the boss floor
        l.Fill(72, 24, 76, 24, Tile.OneWay);
        l.Spawns.Add(new Spawn(SpawnKind.Boss, 54 * T, BossFloor * T, -1));
        l.Signs.Add((46 * T, 14 * T, "BOSS GATE"));
        l.Signs.Add((52 * T, 12 * T, "TEST RAM"));
    }

    private static void BuildFallColumn(Level l)
    {
        // Clear drop from the spur mouth down to the catch floor. No spikes: a fall costs height only.
        l.Fill(72, 92, 76, CampFloor - 1, Tile.Empty);
        l.Fill(42, 140, 77, CampFloor - 1, Tile.Empty);
        l.Fill(42, CampFloor, 77, 159, Tile.Solid);
        l.Set(52, CampFloor - 1, Tile.SlopeUp);
        l.Fill(52, CampFloor, 54, CampFloor, Tile.Solid);
        l.Set(55, CampFloor - 1, Tile.SlopeDown);
        l.Signs.Add((50 * T, 154 * T, "SLOPES"));
        l.Fill(40, 154, 41, CampFloor - 1, Tile.Empty);
        l.Fill(77, 154, 78, CampFloor - 1, Tile.Empty);
        l.Signs.Add((44 * T, 150 * T, "CATCH: BACK TO CAMP"));
        l.Signs.Add((60 * T, 110 * T, "COSTLY PITCH"));
    }

    private static void Ledge(Level l, int x0, int x1, int row) => l.Fill(x0, row, x1, row, Tile.OneWay);
}
