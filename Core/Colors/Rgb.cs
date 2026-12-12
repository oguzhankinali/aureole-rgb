namespace Aureole.Core.Colors;

/// <summary>8-bit color exactly as it is written to a lamp.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb Black = default;

    public int ChannelSum => R + G + B;
}
