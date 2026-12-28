using System;

namespace Redline.Sim;

[Flags]
public enum InputButtons : byte
{
    None = 0,
    Turn = 1 << 0,
}

/// <summary>
/// One simulation tick of player input, quantised so that a recording replays bit-exactly.
/// Analog values are stored as bytes; the simulation never sees unquantised floats.
/// </summary>
public readonly struct InputFrame : IEquatable<InputFrame>
{
    /// <summary>Drive, 0..255.</summary>
    public readonly byte Throttle;
    /// <summary>Brake / reverse, 0..255.</summary>
    public readonly byte Brake;
    /// <summary>Lean, -127 (counter-clockwise, A / left) .. +127 (clockwise, D / right).</summary>
    public readonly sbyte Lean;
    public readonly InputButtons Buttons;

    public InputFrame(byte throttle, byte brake, sbyte lean, InputButtons buttons)
    {
        Throttle = throttle;
        Brake = brake;
        Lean = lean == sbyte.MinValue ? (sbyte)-127 : lean;
        Buttons = buttons;
    }

    public static readonly InputFrame Idle = default;

    public static InputFrame FromAnalog(double throttle, double brake, double lean, bool turn)
    {
        return new InputFrame(
            (byte)Math.Round(DetMath.Clamp(throttle, 0, 1) * 255.0),
            (byte)Math.Round(DetMath.Clamp(brake, 0, 1) * 255.0),
            (sbyte)Math.Round(DetMath.Clamp(lean, -1, 1) * 127.0),
            turn ? InputButtons.Turn : InputButtons.None);
    }

    public double ThrottleAmount => Throttle / 255.0;
    public double BrakeAmount => Brake / 255.0;
    public double LeanAmount => Lean / 127.0;
    public bool Turn => (Buttons & InputButtons.Turn) != 0;

    public bool Equals(InputFrame o) => Throttle == o.Throttle && Brake == o.Brake && Lean == o.Lean && Buttons == o.Buttons;
    public override bool Equals(object? obj) => obj is InputFrame f && Equals(f);
    public override int GetHashCode() => HashCode.Combine(Throttle, Brake, Lean, Buttons);
    public override string ToString() => $"T{Throttle} B{Brake} L{Lean} {(Turn ? "TURN" : "")}";
}
