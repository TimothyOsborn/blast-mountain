using Redline.Sim;

/// <summary>
/// A scripted climber for the greybox route. It walks the authored ledges with the base moves, then hands
/// the boss gate to <see cref="BossBot"/>. Used to bake the climb replay, not as a player aid.
/// </summary>
public sealed class ClimbBot
{
    // Feet positions in pixels, in climb order. The last point is the boss-gate belay.
    private static readonly (int X, int Y)[] Route =
    {
        (16 * 16, 155 * 16), (16 * 16, 152 * 16), (16 * 16, 149 * 16), (16 * 16, 146 * 16),
        (16 * 16, 143 * 16), (16 * 16, 140 * 16),
        (16 * 16, 137 * 16), (16 * 16, 134 * 16), (16 * 16, 131 * 16), (16 * 16, 128 * 16),
        (16 * 16, 125 * 16), (16 * 16, 122 * 16), (16 * 16, 119 * 16), (16 * 16, 116 * 16),
        (16 * 16, 113 * 16), (16 * 16, 110 * 16), (16 * 16, 107 * 16), (14 * 16, 104 * 16),
        (14 * 16, 101 * 16), (14 * 16, 98 * 16), (14 * 16, 95 * 16),
        (14 * 16, 92 * 16), (22 * 16, Climb.JunctionFloor * 16), (8 * 16, Climb.JunctionFloor * 16),
        (34 * 16, 88 * 16), (48 * 16, Climb.JunctionFloor * 16),
        (49 * 16, 88 * 16), (57 * 16, 86 * 16), (49 * 16, 83 * 16), (57 * 16, 80 * 16),
        (49 * 16, 77 * 16), (57 * 16, 74 * 16), (49 * 16, 71 * 16),
        (57 * 16, 68 * 16), (49 * 16, 65 * 16), (57 * 16, 62 * 16),
        (49 * 16, 59 * 16), (57 * 16, 56 * 16),
        (62 * 16, 53 * 16), (77 * 16, 53 * 16), (77 * 16, 50 * 16), (76 * 16, 47 * 16),
        (74 * 16, 44 * 16), (68 * 16, Climb.CombatFloor * 16),
        (68 * 16, 39 * 16), (68 * 16, 36 * 16), (68 * 16, 33 * 16), (68 * 16, 30 * 16),
        (68 * 16, 27 * 16), (68 * 16, 24 * 16), (74 * 16, 21 * 16),
        (68 * 16, Climb.BossFloor * 16),
    };

    private int _goal;
    private int _jumpHold;
    private readonly BossBot _boss = new();

    public bool FightingBoss { get; private set; }
    public int Goal => _goal;

    public InputFrame Next(World w)
    {
        var p = w.Player;
        if (p.Dead) return InputFrame.Idle;
        if (w.Boss is { } boss && p.Grounded && p.Y <= Climb.BossFloor * Fx.Tile + Fx.Px(2) && p.X > 46 * Fx.Tile
            && boss.State != Boss.Defeated)
        {
            FightingBoss = true;
            return _boss.Next(w);
        }

        if (_goal < Route.Length)
        {
            var (gx, gy) = Route[_goal];
            int px = p.X >> Fx.Shift, py = p.Y >> Fx.Shift;
            if (Math.Abs(px - gx) <= 14 && Math.Abs(py - gy) <= 3 && p.Grounded)
                _goal++;
        }

        if (_goal >= Route.Length) return _boss.Next(w);

        var (tx, ty) = Route[Math.Min(_goal, Route.Length - 1)];
        int x = p.X >> Fx.Shift, y = p.Y >> Fx.Shift;
        var b = Buttons.None;
        int dx = tx - x;

        bool needUp = ty < y - 4;
        bool closeX = Math.Abs(dx) <= (needUp ? 56 : 20);
        if (_jumpHold > 0)
        {
            _jumpHold--;
            b |= Buttons.Jump;
        }
        bool blocked = p.Grounded && dx != 0 && TileCollision.WallWithin(w.Level, p.Box, dx > 0 ? 1 : -1, Fx.Px(2));
        if (needUp && (closeX || blocked) && p.Grounded && (p.Prev & Buttons.Jump) == 0)
        {
            b |= Buttons.Jump;
            _jumpHold = 24;
        }
        else if (p.WallDir != 0 && needUp && (p.Prev & Buttons.Jump) == 0)
        {
            b |= Buttons.Jump;
            _jumpHold = 16;
        }

        if (Math.Abs(dx) > 2)
            b |= dx > 0 ? Buttons.Right : Buttons.Left;
        else if (needUp && p.WallDir != 0)
            b |= p.WallDir > 0 ? Buttons.Left : Buttons.Right;

        // Dash the precision gap onto the visible landing.
        if (p.Grounded && y >= 53 * 16 - 2 && y <= 53 * 16 + 2 && x >= 69 * 16 && x < 72 * 16 && tx >= 76 * 16)
            b |= Buttons.Dash | Buttons.Right | Buttons.Jump;
        else if (!p.Grounded && y <= 53 * 16 && x < 76 * 16 && tx >= 76 * 16 && x > 68 * 16)
            b |= Buttons.Right | Buttons.Jump;
        if (p.Grounded && x >= 76 * 16 && y <= 53 * 16 + 2 && y >= 52 * 16)
            b &= ~(Buttons.Dash | Buttons.Right);

        // Shoot anything in the combat room that is ahead.
        if (w.Room == 6)
        {
            foreach (var e in w.Enemies)
            {
                if (!e.Alive || e.Room != 6) continue;
                if (Math.Abs((e.X >> Fx.Shift) - x) < 140 && Math.Abs((e.Y >> Fx.Shift) - y) < 28)
                {
                    b |= Buttons.Shoot;
                    if ((e.X > p.X) != (dx > 0) && Math.Abs(dx) <= 3)
                        b |= e.X > p.X ? Buttons.Right : Buttons.Left;
                }
            }
            if (w.Arsenal.Heat.WouldOverheat(w.Tuning) || w.Arsenal.Heat.InPerfectWindow(w.Tuning))
                b |= Buttons.Vent;
        }

        // Under the junction hole: step onto the row-92 ledge, jump through, then land on the right lip.
        if (w.Room == 2 && y >= 92 * 16 - 2 && y <= 95 * 16 + 2 && x < 22 * 16)
        {
            b = Buttons.None;
            if (y > 92 * 16 + 2)
            {
                if (x < 13 * 16) b |= Buttons.Right;
                else if (x > 15 * 16) b |= Buttons.Left;
                else if (p.Grounded && (p.Prev & Buttons.Jump) == 0) { b |= Buttons.Jump; _jumpHold = 20; }
                else if (_jumpHold > 0 || !p.Grounded) { if (_jumpHold > 0) _jumpHold--; b |= Buttons.Jump; }
            }
            else if (p.Grounded)
            {
                if (x < 14 * 16) b |= Buttons.Right;
                else { b |= Buttons.Jump | Buttons.Right; _jumpHold = 16; }
            }
            else b |= Buttons.Right | Buttons.Jump;
        }
        if (y < 92 * 16 && y > 88 * 16 && x < 19 * 16 && _goal <= 22)
        {
            b &= ~Buttons.Left;
            b |= Buttons.Right;
            if (!p.Grounded) b |= Buttons.Jump;
        }

        return new InputFrame(b);
    }
}
