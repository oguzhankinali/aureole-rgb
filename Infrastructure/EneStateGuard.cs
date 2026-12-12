using Aureole.Core.Devices;
using Aureole.Core.Session;

namespace Aureole.Infrastructure;

/// <summary>Reads the ENE mode/color registers and applies the start rule from <see cref="EneControllerState"/>.</summary>
public sealed class EneStateGuard(EneRegisterReader reader) : IDeviceStateGuard
{
    public string ReadinessHint => EneControllerState.ReadinessHint;

    public string ReadState() =>
        EneControllerState.Format(reader.ReadBlock(EneRegisterReader.ModeBlock), reader.ReadBlock(EneRegisterReader.ColorBlock));

    public bool IsReadyToStart(string state) => EneControllerState.IsReadyToStart(state);
}
