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
        (12 * 16, 155 * 16), (13 * 16, 152 * 16), (20 * 16, 149 * 16), (20 * 16, 146 * 16),
        (12 * 16, 143 * 16), (13 * 16, 140 * 16),
        (20 * 16, 137 * 16), (20 * 16, 134 * 16), (12 * 16, 131 * 16), (13 * 16, 128 * 16),
        (20 * 16, 125 * 16), (20 * 16, 122 * 16), (12 * 16, 119 * 16), (13 * 16, 116 * 16),
        (20 * 16, 113 * 16), (20 * 16, 110 * 16), (12 * 16, 107 * 16), (13 * 16, 104 * 16),
        (20 * 16, 101 * 16), (20 * 16, 98 * 16), (12 * 16, 95 * 16),
        (14 * 16, 92 * 16), (8 * 16, Climb.JunctionFloor * 16),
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
        if (w.BossDefeats > 0)
        {
            if (p.Y > 14 * Fx.Tile)
            {
                if (p.Grounded && Math.Abs(p.X - 56 * Fx.Tile) > Fx.Px(3))
                    return new(p.X < 56 * Fx.Tile ? Buttons.Right : Buttons.Left);
                return new(!p.Grounded && !p.AirJumpUsed && p.Vy >= 0 && p.Prev.HasFlag(Buttons.Jump)
                    ? Buttons.None : Buttons.Jump);
            }
            if (!p.Grounded) return InputFrame.Idle;
            return new(w.ScrapBroken ? Buttons.Left : Buttons.Left | Buttons.WeaponNext | Buttons.Shoot);
        }
        if (FightingBoss || p.Grounded && p.Y == Climb.BossFloor * Fx.Tile && p.X <= 68 * Fx.Tile)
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

        if (w.WavesLocked)
        {
            b = x > 63 * 16 || p.Facing > 0 ? Buttons.Left : Buttons.None;
            if (w.Wave == 2 && (!p.Grounded || !p.Prev.HasFlag(Buttons.Jump))) b |= Buttons.Jump;
            if (w.Arsenal.Heat.WouldOverheat(w.Tuning)) b |= Buttons.Vent;
            else if (x <= 67 * 16 && (w.Wave == 1 || y < 42 * 16 - 20)) b |= Buttons.Shoot;
            return new(b);
        }

        // Under the junction hole: step onto the row-92 ledge, jump through, then land on the right lip.
        if (_goal == 22 && y >= 92 * 16 - 2)
        {
            b = p.Grounded && p.Prev.HasFlag(Buttons.Jump) ? Buttons.None : Buttons.Left | Buttons.Jump | Buttons.Dash;
        }
        if (_goal == 23 && x < 19 * 16)
        {
            b = Buttons.Right;
            if (!p.Grounded || x >= 9 * 16) b |= Buttons.Dash | Buttons.Jump;
        }

        return new InputFrame(b);
    }
}
