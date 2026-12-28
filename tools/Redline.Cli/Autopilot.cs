using Redline.Sim;

/// <summary>
/// A crude closed-loop driver that only presses digital keys (W, S, A, D, F) with a minimum hold time, like a
/// keyboard player. Used to prove the greybox climb is completable with the base kit and to produce replays.
/// It is a test tool, not part of the game.
/// </summary>
public sealed class Autopilot
{
    /// <param name="UntilFirstBail">Section only applies until the first bail (a one-off mistake).</param>
    public sealed record Section(double FromX, double TargetSpeed, double TargetTilt, bool UntilFirstBail = false);

    private readonly IReadOnlyList<Section> _sections;
    private readonly int _minHoldTicks;
    private bool _w, _s, _a, _d;
    private int _holdW, _holdS, _holdLean;

    public Autopilot(IReadOnlyList<Section> sections, double minHoldSeconds = 0.05)
    {
        _sections = sections;
        _minHoldTicks = (int)Math.Round(minHoldSeconds * WheelBot.SimHz);
    }

    public static readonly IReadOnlyList<Section> ClimbPlan = new List<Section>
    {
        new(-100, 3.5, 0),     // start flat, gentle slope
        new(23, 2.6, 0),       // steps
        new(33.5, 2.4, -3),    // bumps
        new(42, 2.0, 0),       // overhang: slow and upright
        new(55, 3.5, -12),     // 31 degree slope: lean in
        new(65.5, 9.0, -6),    // take-off ledge: full send
        new(75.3, 4.0, 0),     // airborne / shelf
        new(107.5, 2.0, 12),   // drop off the shelf end: slow, lean back
        new(112, 3.0, -10),    // exit ramp
        new(120, 3.5, 0),
        new(129.5, 3.0, -14),  // final pitch
        new(144.5, 1.0, 0),    // summit plateau
    };

    /// <summary>Same route, but flips over backwards once on the 31 degree slope (head hit) and under-commits the
    /// ravine jump (fall into the valley).</summary>
    public static readonly IReadOnlyList<Section> MistakesPlan = new List<Section>
    {
        new(-100, 3.5, 0),
        new(23, 2.6, 0),
        new(33.5, 2.4, -3),
        new(42, 2.0, 0),
        new(55, 3.5, -12),
        new(58, 6.0, 25, UntilFirstBail: true),   // greedy throttle, leaning back: flips onto its head
        new(65.5, 3.2, -6),    // timid take-off: drops into the valley
        new(75.3, 4.0, 0),
        new(107.5, 2.0, 12),
        new(112, 3.0, -10),
        new(120, 3.5, 0),
        new(129.5, 3.0, -14),
        new(144.5, 1.0, 0),
    };

    public InputFrame Next(WheelBot bot)
    {
        var sec = _sections[0];
        foreach (var s in _sections)
            if (bot.WheelPos.X >= s.FromX && !(s.UntilFirstBail && bot.Bails > 0)) sec = s;

        double tilt = bot.TiltRadians * 180 / Math.PI;
        double speedFwd = bot.WheelVel.X * bot.Facing;

        // Lean: bang-bang on tilt error with a deadband, predicting a little with angular velocity.
        double predicted = tilt + bot.TorsoAngVel * 180 / Math.PI * 0.12;
        double err = predicted - sec.TargetTilt;
        bool wantD = err > 4, wantA = err < -4;
        if (sec.UntilFirstBail) { wantD = sec.TargetTilt < 0; wantA = sec.TargetTilt > 0; }
        if (_holdLean > 0) _holdLean--;
        else if (wantD != _d || wantA != _a)
        {
            _d = wantD; _a = wantA; _holdLean = _minHoldTicks;
        }

        // Throttle: hold target speed, but back off when the torso is already whipped back.
        bool greedy = sec.UntilFirstBail;
        bool wantW = greedy || (speedFwd < sec.TargetSpeed && tilt < 18);
        bool wantS = !greedy && (speedFwd > sec.TargetSpeed + 1.5 || tilt < -35);
        if (_holdW > 0) _holdW--;
        else if (wantW != _w) { _w = wantW; _holdW = _minHoldTicks; }
        if (_holdS > 0) _holdS--;
        else if (wantS != _s) { _s = wantS; _holdS = _minHoldTicks; }

        return InputFrame.FromAnalog(_w ? 1 : 0, _s && !_w ? 1 : 0, _d ? 1 : (_a ? -1 : 0), false);
    }
}
