using Aureole.Core.Devices;
using Aureole.Core.Session;

namespace Aureole.Infrastructure;

/// <summary>
/// Everything needed to talk to one controller: the LampArray device and the matching state guard.
/// Shared by the Studio session and the Recovery tool.
/// </summary>
public sealed class ControllerConnection : IDisposable
{
    private readonly EneRegisterReader? registers;

    private ControllerConnection(DeviceProfile profile, HidLampArrayDevice device, EneRegisterReader? registers, IDeviceStateGuard guard)
    {
        Profile = profile;
        Device = device;
        Guard = guard;
        this.registers = registers;
    }

    public DeviceProfile Profile { get; }
    public HidLampArrayDevice Device { get; }
    public IDeviceStateGuard Guard { get; }

    public static ControllerConnection Open(DeviceProfile profile, Action<string> log)
    {
        var registers = profile.Family == ControllerFamily.Ene6K7732 ? new EneRegisterReader(profile, log) : null;
        try
        {
            IDeviceStateGuard guard = registers is null ? new NoStateGuard() : new EneStateGuard(registers);
            return new ControllerConnection(profile, HidLampArrayDevice.Open(profile), registers, guard);
        }
        catch
        {
            registers?.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Device.Dispose();
        registers?.Dispose();
    }
}
