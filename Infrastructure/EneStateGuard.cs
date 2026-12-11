using Biostar.Core.Session;

namespace Biostar.Infrastructure;

/// <summary>
/// Summarizes the ENE mode/color registers. A session only starts while the BIOS "breathing"
/// baseline is active, because that is the state restoration has been verified against.
/// </summary>
public sealed class EneStateGuard(EneRegisterReader reader) : IDeviceStateGuard
{
    private const string BiosBreathingPrefix = "E021=02 E051=01 E6F2=00";

    public string ReadinessHint => "Restore BIOS breathing first.";

    public string ReadState()
    {
        var mode = reader.ReadBlock(EneRegisterReader.ModeBlock);
        var color = reader.ReadBlock(EneRegisterReader.ColorBlock);
        return $"E021={mode[1]:X2} E051={mode[49]:X2} E6F2={color[34]:X2} RGB={Convert.ToHexString(color.AsSpan(36, 3))}";
    }

    public bool IsReadyToStart(string state) => state.StartsWith(BiosBreathingPrefix, StringComparison.Ordinal);
}
