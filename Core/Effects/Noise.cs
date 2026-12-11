using Biostar.Core.Colors;

namespace Biostar.Core.Effects;

/// <summary>Deterministic pseudo-random helpers, so "random" effects stay pure functions of position and phase.</summary>
public static class Noise
{
    /// <summary>Stable pseudo-random value in 0..1 for any input.</summary>
    public static double Hash(double n) => Wave.Wrap(Math.Sin(n * 12.9898 + 78.233) * 43758.5453);

    /// <summary>Stable pseudo-random value in 0..1 for a pair of lattice coordinates.</summary>
    public static double Hash(int x, int y) => Hash(x * 157.0 + y * 113.0);

    /// <summary>
    /// Smooth value noise in 0..1. It repeats every <paramref name="period"/> units along x, so an
    /// effect sampled with x = position * period has no seam where the ring closes.
    /// </summary>
    public static double Periodic(double x, int period, double y)
    {
        int x0 = (int)Math.Floor(x);
        int y0 = (int)Math.Floor(y);
        double fx = Wave.SmoothStep(x - x0);
        double fy = Wave.SmoothStep(y - y0);
        int i0 = Mod(x0, period);
        int i1 = Mod(x0 + 1, period);

        double bottom = Lerp(Hash(i0, y0), Hash(i1, y0), fx);
        double top = Lerp(Hash(i0, y0 + 1), Hash(i1, y0 + 1), fx);
        return Lerp(bottom, top, fy);
    }

    private static int Mod(int value, int period) => ((value % period) + period) % period;

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}
