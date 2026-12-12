using Aureole.Core.Audio;
using Aureole.Core.Screen;
using Aureole.Core.Configuration;
using Aureole.Core.Devices;

namespace Aureole.Core.Session;

/// <summary>
/// Owns one lighting session: checks the controller baseline, takes software control, runs the
/// frame loop and always tries to hand control back to the controller, verifying the result.
/// </summary>
public sealed class SessionEngine(DeviceProfile profile, Action<string> log)
{
    private const double TakeControlSettleMs = 100;
    private const double RestoreSettleMs = 150;

    public void Run(ILampArrayDevice device, IDeviceStateGuard guard, IFrameClock clock, Func<Settings> settings,
        CancellationToken stop, Action<string> status, Action<FramePreview> preview, Func<AudioLevels>? audio = null, Func<ScreenColors>? screen = null)
    {
        string baseline = guard.ReadState();
        Log("Baseline " + baseline);
        if (!guard.IsReadyToStart(baseline)) throw new PreflightException(guard.ReadinessHint);
        SettingsValidator.Validate(settings(), profile);
        stop.ThrowIfCancellationRequested();

        var packets = new LampArrayPackets(profile.Format, profile.ChannelBudget);
        var packet = packets.CreateBuffer();
        Exception? failure = null;

        try
        {
            packets.Autonomous(packet, enabled: false);
            device.SendFeatureReport(packet);
            clock.WaitUntil(clock.NowMs + TakeControlSettleMs, cancellable: false);
            status("Running — software lighting");
            new FrameLoop(profile, device, clock, settings, stop, preview, audio, screen).Run();
        }
        catch (Exception e)
        {
            failure = e;
            Log("Run failed " + e);
        }

        var (restored, restoreError) = Restore(device, guard, clock, packets, packet, baseline);
        if (failure != null || !restored)
            throw new SessionFailedException(failure?.Message ?? restoreError ?? "Restore not verified", failure, restored, restoreError);

        status("Stopped — controller state restored. Check physical lighting.");
    }

    private (bool Restored, string? Error) Restore(ILampArrayDevice device, IDeviceStateGuard guard, IFrameClock clock,
        LampArrayPackets packets, byte[] packet, string baseline)
    {
        try
        {
            packets.Autonomous(packet, enabled: true);
            device.SendFeatureReport(packet);
            clock.WaitUntil(clock.NowMs + RestoreSettleMs, cancellable: false);

            string after = guard.ReadState();
            Log("Restoration " + after);
            return after == baseline ? (true, null) : (false, "Controller state differs from baseline: " + after);
        }
        catch (Exception e)
        {
            Log("Restore failed " + e);
            return (false, e.ToString());
        }
    }

    private void Log(string message)
    {
        try { log(message); }
        catch { /* Logging must never break hardware restoration. */ }
    }
}
