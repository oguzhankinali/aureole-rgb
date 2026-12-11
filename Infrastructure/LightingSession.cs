using Biostar.Core.Audio;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Session;

namespace Biostar.Infrastructure;

/// <summary>Runs a <see cref="SessionEngine"/> against real hardware. Blocks until the session ends.</summary>
public sealed class LightingSession(DeviceProfile profile, Action<string> log, Func<AudioLevels>? audio = null) : ILightingSession
{
    public void Run(Func<Settings> settings, CancellationToken stop, Action<string> status, Action<FramePreview> preview)
    {
        using var deviceLock = DeviceLock.TryAcquire(profile)
            ?? throw new PreflightException("Another Studio or Recovery session is active.");
        stop.ThrowIfCancellationRequested();

        using var connection = ControllerConnection.Open(profile, log);
        using var clock = new FrameClock(stop, log);
        new SessionEngine(profile, log).Run(connection.Device, connection.Guard, clock, settings, stop, status, preview, audio);
    }
}
