using System;
using System.Text;

namespace Redline.Sim;

[Flags]
public enum Buttons : ushort
{
    None = 0,
    Left = 1 << 0,
    Right = 1 << 1,
    Up = 1 << 2,
    Down = 1 << 3,
    Jump = 1 << 4,
    Dash = 1 << 5,
    Shoot = 1 << 6,
    WeaponPrev = 1 << 7,
    WeaponNext = 1 << 8,
    Vent = 1 << 9,
    Coolant = 1 << 10,
}

/// <summary>
/// One simulation tick of player input: a digital button bitmask (sticks are read as digital before this point).
/// The simulation derives presses and releases by comparing with the previous tick, so a frame is self-contained.
/// </summary>
public readonly record struct InputFrame(Buttons Buttons)
{
    public static readonly InputFrame Idle = default;

    public bool Has(Buttons b) => (Buttons & b) == b;

    /// <summary>-1, 0 or +1. Left and right together cancel out.</summary>
    public int MoveX => (Has(Buttons.Right) ? 1 : 0) - (Has(Buttons.Left) ? 1 : 0);

    /// <summary>Single-letter codes used by input scripts and traces: L R U D J X(dash) S(shoot) Q E V(vent) C(coolant).</summary>
    public static readonly (Buttons Button, char Code)[] Codes =
    {
        (Buttons.Left, 'L'), (Buttons.Right, 'R'), (Buttons.Up, 'U'), (Buttons.Down, 'D'), (Buttons.Jump, 'J'),
        (Buttons.Dash, 'X'), (Buttons.Shoot, 'S'), (Buttons.WeaponPrev, 'Q'), (Buttons.WeaponNext, 'E'),
        (Buttons.Vent, 'V'), (Buttons.Coolant, 'C'),
    };

    public static Buttons ParseCode(char c)
    {
        foreach (var (b, code) in Codes)
            if (code == char.ToUpperInvariant(c)) return b;
        throw new FormatException($"Unknown button code '{c}'.");
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var (b, code) in Codes) sb.Append(Has(b) ? code : '.');
        return sb.ToString();
    }
}
