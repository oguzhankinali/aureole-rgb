using Aureole.Core.Colors;

namespace Aureole.Core.Screen;

/// <summary>
/// Eases sector colors toward new values over a fraction of a second, so a scene cut or a flashing video
/// fades quickly instead of making the lights flicker.
/// </summary>
public sealed class ScreenSmoother(double timeConstantSeconds = 0.18)
{
    private ColorF[]? current;

    public ColorF[] Update(ColorF[] target, double elapsedSeconds)
    {
        if (current == null)
        {
            current = [.. target];
            return current;
        }

        double blend = 1 - Math.Exp(-Math.Max(0, elapsedSeconds) / timeConstantSeconds);
        var next = new ColorF[target.Length];
        for (int i = 0; i < next.Length; i++)
            next[i] = ColorF.Lerp(current[i], target[i], blend);
        current = next;
        return next;
    }
}
