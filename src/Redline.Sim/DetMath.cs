using System;

namespace Redline.Sim;

/// <summary>
/// Trigonometry built only from IEEE-754 basic operations (+ - * / sqrt, floor, round), so results are
/// bit-identical on every platform and runtime. System.Math.Sin/Cos defer to the C runtime and are not.
/// </summary>
public static class DetMath
{
    public const double Pi = 3.14159265358979323846;
    public const double TwoPi = 2.0 * Pi;
    public const double HalfPi = 0.5 * Pi;

    /// <summary>Wraps an angle to [-Pi, Pi].</summary>
    public static double WrapAngle(double a)
    {
        return a - TwoPi * Math.Round(a / TwoPi, MidpointRounding.ToEven);
    }

    public static double Sin(double x)
    {
        x = WrapAngle(x);
        if (x > HalfPi) x = Pi - x;
        else if (x < -HalfPi) x = -Pi - x;
        return SinPoly(x);
    }

    public static double Cos(double x)
    {
        x = WrapAngle(x);
        double sign = 1.0;
        if (x > HalfPi) { x = Pi - x; sign = -1.0; }
        else if (x < -HalfPi) { x = -Pi - x; sign = -1.0; }
        return sign * CosPoly(x);
    }

    // Taylor series on [-Pi/2, Pi/2]; truncation error is below 1e-11.
    private static double SinPoly(double x)
    {
        double x2 = x * x;
        double p = 1.0 / 1307674368000.0;            // 1/15!
        p = p * -x2 + 1.0 / 6227020800.0;            // 1/13!
        p = p * -x2 + 1.0 / 39916800.0;              // 1/11!
        p = p * -x2 + 1.0 / 362880.0;                // 1/9!
        p = p * -x2 + 1.0 / 5040.0;                  // 1/7!
        p = p * -x2 + 1.0 / 120.0;                   // 1/5!
        p = p * -x2 + 1.0 / 6.0;                     // 1/3!
        p = p * -x2 + 1.0;
        return x * p;
    }

    private static double CosPoly(double x)
    {
        double x2 = x * x;
        double p = 1.0 / 20922789888000.0;           // 1/16!
        p = p * -x2 + 1.0 / 87178291200.0;           // 1/14!
        p = p * -x2 + 1.0 / 479001600.0;             // 1/12!
        p = p * -x2 + 1.0 / 3628800.0;               // 1/10!
        p = p * -x2 + 1.0 / 40320.0;                 // 1/8!
        p = p * -x2 + 1.0 / 720.0;                   // 1/6!
        p = p * -x2 + 1.0 / 24.0;                    // 1/4!
        p = p * -x2 + 0.5;                           // 1/2!
        p = p * -x2 + 1.0;
        return p;
    }

    public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
}
