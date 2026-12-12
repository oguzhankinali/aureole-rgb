using Aureole.Core.Devices;
using Aureole.Core.Session;

namespace Aureole.Tests;

/// <summary>Deterministic clock: waiting simply jumps time forward.</summary>
internal sealed class FakeClock(CancellationToken token, double limitMs = 10_000) : IFrameClock
{
    public double NowMs { get; private set; }

    public void Advance(double ms) => NowMs += ms;

    public bool WaitUntil(double targetMs, bool cancellable = true)
    {
        if (cancellable && token.IsCancellationRequested) return false;
        NowMs = Math.Max(NowMs, targetMs);
        if (NowMs > limitMs) throw new InvalidOperationException("Fake clock deadline exceeded");
        return true;
    }
}

/// <summary>
/// Records every report and simulates USB cost (range updates are slow, the rest fast).
/// Also acts as the state guard, mimicking the ENE BIOS-breathing baseline check.
/// </summary>
internal sealed class FakeController(FakeClock clock, int packetLimit = 1000) : ILampArrayDevice, IDeviceStateGuard
{
    public const string BreathingBaseline = "E021=02 E051=01 E6F2=00 RGB=FF0700";

    public string Baseline { get; init; } = BreathingBaseline;
    public string? StateAfterRestore { get; init; }
    public List<(byte[] Bytes, double At)> Packets { get; } = [];
    public Action<byte[]>? AfterSend { get; set; }

    private int stateReads;

    public void SendFeatureReport(byte[] report)
    {
        if (Packets.Count > packetLimit) throw new InvalidOperationException("Fake device packet limit exceeded");
        var copy = (byte[])report.Clone();
        Packets.Add((copy, clock.NowMs));
        clock.Advance(copy[0] == 5 ? 40 : 4);
        AfterSend?.Invoke(copy);
    }

    public string ReadState() => ++stateReads > 1 ? StateAfterRestore ?? Baseline : Baseline;

    public bool IsReadyToStart(string state) => EneControllerState.IsReadyToStart(state);

    public string ReadinessHint => EneControllerState.ReadinessHint;
}
