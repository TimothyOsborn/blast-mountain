using Redline.Sim;

/// <summary>
/// A test bot that fights the test boss with only the base moves and the basic shot, reading the boss's state the way
/// a player reads its telegraphs. It shows the pattern can be beaten, and its inputs are saved as a replay.
/// </summary>
public sealed class BossBot
{
    private int _hopHold;
    private int _escapeDir;
    private int _tick;

    public InputFrame Next(World w)
    {
        _tick++;
        var p = w.Player;
        var boss = w.Boss!;
        var b = Buttons.None;
        var room = w.Level.Rooms[boss.Room];
        int floor = boss.Spawn.Y * Fx.One;
        int enterX = (room.X + 8) * Fx.Tile;

        if (p.Dead || boss.State == Boss.Defeated) return InputFrame.Idle;
        if (boss.State == Boss.Dormant || boss.State == Boss.Intro && Math.Abs(p.X - boss.X) > Fx.Px(80))
            return new InputFrame(p.X < boss.X ? Buttons.Right : Buttons.Left);

        int toBoss = Math.Sign(boss.X - p.X);
        int gap = Math.Abs(boss.X - p.X) - Fx.Px(Boss.WidthPx / 2 + Player.HurtWidthPx / 2);

        if (_hopHold > 0)
        {
            _hopHold--;
            b |= Buttons.Jump;
        }

        bool jump = false;
        int move = 0;
        switch (boss.State)
        {
            case Boss.Ram when Math.Sign(boss.Vx) == -toBoss && gap < Math.Abs(boss.Vx) * 7:
                jump = p.Grounded;
                _hopHold = 30;
                break;
            case Boss.Hop:
                if (_escapeDir == 0)
                {
                    int target = boss.HopTargetX;
                    int arenaMid = (room.X + room.W / 2) * Fx.Tile;
                    _escapeDir = p.X < arenaMid ? 1 : -1;
                    if (Math.Abs(p.X - target) > Fx.Px(56)) _escapeDir = 0;
                }
                move = _escapeDir;
                if (move != 0) b |= Buttons.Dash;
                break;
            default:
                _escapeDir = 0;
                // Between attacks, keep away from the walls so a ram can be jumped and a hop outrun.
                if (boss.State is Boss.Ready or Boss.Stunned or Boss.HopWindup or Boss.VolleyWindup)
                {
                    if (p.X < (room.X + 7) * Fx.Tile) move = 1;
                    else if (p.X > (room.X + room.W - 7) * Fx.Tile) move = -1;
                }
                break;
        }

        foreach (var shot in w.Projectiles)
        {
            if (shot.Team != Team.Enemy || !p.Grounded) continue;
            int dx = shot.X - p.X;
            if (Math.Sign(shot.Vx) != -Math.Sign(dx) || Math.Abs(dx) > Fx.Px(34)) continue;
            bool low = shot.Y > floor - Fx.Px(20);
            if (!low) continue;
            jump = true;
            _hopHold = shot.Kind == ProjectileKind.Scrap ? 5 : 12;
        }

        if (jump) b |= Buttons.Jump;
        if (move != 0) b |= move > 0 ? Buttons.Right : Buttons.Left;
        else if (p.Facing != toBoss && boss.State != Boss.Ram) b |= toBoss > 0 ? Buttons.Right : Buttons.Left;

        var heat = w.Arsenal.Heat;
        if (!heat.Locked && boss.Vulnerable)
        {
            if (heat.InPerfectWindow(w.Tuning)) b |= Buttons.Vent;
            else if (heat.WouldOverheat(w.Tuning)) b |= Buttons.Vent;
            else if (_tick % 2 == 0) b |= Buttons.Shoot;
        }
        return new InputFrame(b);
    }
}
