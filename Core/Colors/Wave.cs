namespace Aureole.Core.Colors;

/// <summary>Small math helpers for periodic (0..1 wrapping) animation coordinates.</summary>
public static class Wave
{
    public static double Wrap(double x)
    {
        double value = x - Math.Floor(x);
        return value >= 1 ? 0 : value;
    }

    /// <summary>Shortest distance between two points on a ring of circumference 1.</summary>
    public static double RingDistance(double a, double b) => Math.Abs(Wrap(a - b + 0.5) - 0.5);

    public static double SmoothStep(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }
}
