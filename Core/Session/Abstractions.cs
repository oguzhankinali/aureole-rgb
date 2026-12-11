using Biostar.Core.Colors;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Effects;

namespace Biostar.Core.Session;

/// <summary>Sends HID LampArray feature reports to a device.</summary>
public interface ILampArrayDevice
{
    void SendFeatureReport(byte[] report);
}

/// <summary>
/// Reads the controller's own state so a session only starts from a known baseline and can verify
/// that the controller returned to it afterwards.
/// </summary>
public interface IDeviceStateGuard
{
    string ReadState();

    bool IsReadyToStart(string state);

    /// <summary>What the user should do when <see cref="IsReadyToStart"/> is false.</summary>
    string ReadinessHint { get; }
}

/// <summary>Guard for devices without a readable state; any state is accepted.</summary>
public sealed class NoStateGuard : IDeviceStateGuard
{
    public string ReadState() => "unavailable";
    public bool IsReadyToStart(string state) => true;
    public string ReadinessHint => string.Empty;
}

public interface IFrameClock
{
    double NowMs { get; }

    /// <summary>Waits until <paramref name="targetMs"/>. Returns false if cancelled first.</summary>
    bool WaitUntil(double targetMs, bool cancellable = true);
}

public interface ILightingSession
{
    void Run(Func<Settings> settings, CancellationToken stop, Action<string> status, Action<FramePreview> preview);
}

/// <summary>Snapshot of what was sent, for the live preview and logs.</summary>
public sealed record FramePreview(
    Rgb[] Colors,
    LayoutKind Layout,
    Effect Effect,
    double Fps,
    double P95Gap,
    double MaxGap,
    double MeanWork,
    int Reports);

/// <summary>The session refused to start; nothing was written to the device.</summary>
public sealed class PreflightException(string message) : Exception(message);

public sealed class SessionFailedException(string message, Exception? inner, bool restored, string? restoreError)
    : Exception(message, inner)
{
    public bool Restored { get; } = restored;
    public string? RestoreError { get; } = restoreError;
}
