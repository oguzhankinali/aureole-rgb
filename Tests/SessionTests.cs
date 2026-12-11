using System.Buffers.Binary;
using Biostar.Core.Colors;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Effects;
using Biostar.Core.Rendering;
using Biostar.Core.Session;
using Xunit;

namespace Biostar.Tests;

public class SessionTests
{
    private static readonly DeviceProfile Device = KnownDevices.BiostarB850MT2EDJ;
    private static readonly int[] PaddingIds = [2, 66, 74, 106];

    private static bool IsCommit(byte[] packet) => LampArrayPackets.IsCommit(packet, Device.Format);

    private static void RunSession(FakeController controller, FakeClock clock, Func<Settings> settings, CancellationToken stop) =>
        new SessionEngine(Device, _ => { }).Run(controller, controller, clock, settings, stop, _ => { }, _ => { });

    [Fact]
    public void PacketLayoutAndGuard()
    {
        var packets = new LampArrayPackets(Device.Format, Device.ChannelBudget);
        var p = packets.CreateBuffer();
        var ids = Device.TransmitIds;
        var lamps = new Rgb[Device.Format.LampCount];
        lamps[ids[0]] = new Rgb(255, 0, 0);

        packets.Multi(p, ids.AsSpan(0, 8), lamps, commit: false);
        Assert.Equal(new byte[] { 4, 8, 0 }, p[..3]);
        for (int j = 0; j < 8; j++)
        {
            Assert.Equal(ids[j], BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(3 + 2 * j, 2)));
            Assert.Equal((byte)255, p[22 + j * 4]);
        }
        Assert.Equal((byte)255, p[19]);

        packets.Range(p, 0, 219, new Rgb(96, 96, 96), commit: true);
        Assert.Equal(new byte[] { 5, 1, 0, 0, 219, 0, 96, 96, 96, 255 }, p[..10]);

        packets.Autonomous(p, enabled: true);
        Assert.Equal(new byte[] { 6, 1 }, p[..2]);
        Assert.All(p[2..], b => Assert.Equal((byte)0, b));

        Assert.Throws<ArgumentException>(() => packets.Range(p, 0, 219, new Rgb(255, 255, 255), commit: true));
    }

    [Fact]
    public void PaddingIdsStayBlack()
    {
        var settings = new Settings(Effect.Breathing, Brightness: 100, Hex: "FF0000");
        var order = SettingsValidator.ActiveOrder(settings, Device);
        var slots = new Rgb[order.Length];
        var lamps = new Rgb[Device.Format.LampCount];
        new FrameRenderer(Device).RenderSlots(slots, settings, Math.PI);
        FrameRenderer.MapToLamps(lamps, slots, order);

        Assert.All(PaddingIds, id => Assert.Equal(Rgb.Black, lamps[id]));
    }

    [Fact]
    public void BreathingUsesThreeMultiPacketsAndPacedCommits()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        int frames = 0;
        controller.AfterSend = p => { if (p[0] == 4 && p[2] == 1 && ++frames == 5) stop.Cancel(); };

        RunSession(controller, clock, () => new Settings(Effect.Breathing), stop.Token);

        var multi = controller.Packets.Where(x => x.Bytes[0] == 4).ToArray();
        Assert.Equal(15, multi.Length);
        Assert.All(multi, x => Assert.Equal((byte)8, x.Bytes[1]));
        Assert.Equal(new byte[] { 6, 1 }, controller.Packets[^1].Bytes[..2]);
        Assert.Single(controller.Packets, x => x.Bytes[0] == 5);

        var commits = controller.Packets.Where(x => IsCommit(x.Bytes)).ToArray();
        for (int i = 1; i < commits.Length; i++)
            Assert.True(commits[i].At - commits[i - 1].At >= 20 - 1e-8);
    }

    [Fact]
    public void StaticKeepAliveAndAtomicTransition()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        var settings = new Settings(Effect.Static);
        int ranges = 0;
        controller.AfterSend = p =>
        {
            if (p[0] == 5 && p[1] == 1 && ++ranges == 2) settings = settings with { Effect = Effect.Aurora };
            if (p[0] == 4 && p[2] == 1) stop.Cancel();
        };

        RunSession(controller, clock, () => settings, stop.Token);

        var packets = controller.Packets;
        var committedRanges = packets.Where(x => x.Bytes[0] == 5 && x.Bytes[1] == 1).ToArray();
        Assert.Equal(2, committedRanges.Length);
        Assert.True(committedRanges[1].At - committedRanges[0].At >= 1000);
        Assert.Equal(new byte[] { 5, 4, 4, 4 }, packets.Skip(3).Take(4).Select(x => x.Bytes[0]).ToArray());
        Assert.Equal((byte)0, packets[3].Bytes[1]);
        Assert.Equal((byte)1, packets[6].Bytes[2]);
    }

    [Fact]
    public void CancelAfterStagingCommitsThenRestores()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        controller.AfterSend = p => { if (p[0] == 4 && p[2] == 0) stop.Cancel(); };

        RunSession(controller, clock, () => new Settings(), stop.Token);

        Assert.Equal(3, controller.Packets.Count(x => x.Bytes[0] == 4));
        Assert.Equal((byte)1, controller.Packets[^2].Bytes[2]);
        Assert.Equal(new byte[] { 6, 1 }, controller.Packets[^1].Bytes[..2]);
    }

    [Fact]
    public void FailurePreservesOriginalErrorAndReportsRestoreFailure()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        var original = new IOException("staging failed");
        controller.AfterSend = p =>
        {
            if (p[0] == 4) throw original;
            if (p[0] == 6 && p[1] == 1) throw new IOException("restore failed");
        };

        var error = Assert.Throws<SessionFailedException>(() => RunSession(controller, clock, () => new Settings(), stop.Token));

        Assert.Same(original, error.InnerException);
        Assert.False(error.Restored);
        Assert.Contains("restore failed", error.RestoreError!);
        Assert.DoesNotContain(controller.Packets, x => x.Bytes[0] == 4 && x.Bytes[2] == 1);
        Assert.Equal(new byte[] { 6, 1 }, controller.Packets[^1].Bytes[..2]);
    }

    [Fact]
    public void PreflightFailureDoesNotWrite()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock) { Baseline = "E021=01 E051=01 E6F2=00" };

        Assert.Throws<PreflightException>(() => RunSession(controller, clock, () => new Settings(), stop.Token));
        Assert.Empty(controller.Packets);
    }

    [Fact]
    public void LayoutSwitchClearsPreviouslyUsedPadding()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        var settings = new Settings(Effect.Breathing, Layout: LayoutKind.Legacy24);
        int commits = 0;
        controller.AfterSend = p =>
        {
            if (p[0] != 4 || p[2] != 1) return;
            if (++commits == 1) settings = settings with { Layout = LayoutKind.Ring20 };
            else stop.Cancel();
        };

        RunSession(controller, clock, () => settings, stop.Token);

        foreach (var (bytes, _) in controller.Packets.Where(x => x.Bytes[0] == 4).TakeLast(3))
        for (int j = 0; j < 8; j++)
        {
            int id = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(3 + j * 2, 2));
            if (PaddingIds.Contains(id)) Assert.Equal(new byte[3], bytes[(19 + j * 4)..(22 + j * 4)]);
        }
    }

    [Fact]
    public void SeparateClearFallbackCommitsBlack()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        var settings = new Settings(Effect.Static, SeparateClear: true);
        controller.AfterSend = p =>
        {
            if (p[0] == 5 && p[1] == 1) settings = settings with { Effect = Effect.Aurora };
            if (p[0] == 4 && p[2] == 1) stop.Cancel();
        };

        RunSession(controller, clock, () => settings, stop.Token);

        var ranges = controller.Packets.Where(x => x.Bytes[0] == 5).ToArray();
        Assert.Equal(2, ranges.Length);
        Assert.Equal((byte)1, ranges[1].Bytes[1]);
        Assert.Equal(new byte[3], ranges[1].Bytes[6..9]);
    }

    [Fact]
    public void RestoreMismatchIsReported()
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock) { StateAfterRestore = "E021=0D E051=00 E6F2=01" };
        controller.AfterSend = p => { if (p[0] == 4 && p[2] == 1) stop.Cancel(); };

        var error = Assert.Throws<SessionFailedException>(() => RunSession(controller, clock, () => new Settings(), stop.Token));

        Assert.False(error.Restored);
        Assert.Contains("differs", error.RestoreError!);
    }

    [Theory]
    [InlineData(Effect.BeatFlash, true)]
    [InlineData(Effect.Rainbow, false)]
    public void AudioIsReadOnlyForMusicEffects(Effect effect, bool expectRead)
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token);
        var controller = new FakeController(clock);
        int reads = 0;
        controller.AfterSend = p => { if (p[0] == 4 && p[2] == 1) stop.Cancel(); };

        new SessionEngine(Device, _ => { }).Run(controller, controller, clock, () => new Settings(effect), stop.Token, _ => { }, _ => { },
            () => { reads++; return Biostar.Core.Audio.AudioLevels.Demo(0); });

        Assert.Equal(expectRead, reads > 0);
        if (expectRead)
        {
            // Demo(0) is exactly on a beat, so the flash is at full brightness.
            var lit = controller.Packets.Where(x => x.Bytes[0] == 4)
                .SelectMany(x => Enumerable.Range(0, 8).SelectMany(j => x.Bytes[(19 + j * 4)..(22 + j * 4)]))
                .Max();
            Assert.True(lit > 100);
        }
    }

    [Fact]
    public void GenericGuardAllowsStartWithoutStateChecks()
    {
        var guard = new NoStateGuard();
        Assert.True(guard.IsReadyToStart(guard.ReadState()));
    }
}
