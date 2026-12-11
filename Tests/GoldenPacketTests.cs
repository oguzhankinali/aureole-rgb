using System.Security.Cryptography;
using Biostar.Core;
using Xunit;

// Locks the exact HID report stream (bytes and pacing) produced by v1.3 so that
// refactoring cannot silently change what is sent to the controller.
public class GoldenPacketTests
{
    private sealed class RecordingClock(CancellationToken token) : IFrameClock
    {
        public double NowMs { get; private set; }

        public void Advance(double ms) => NowMs += ms;

        public bool WaitUntil(double target, bool cancellable = true)
        {
            if (cancellable && token.IsCancellationRequested) return false;
            NowMs = Math.Max(NowMs, target);
            if (NowMs > 600_000) throw new InvalidOperationException("Clock limit exceeded");
            return true;
        }
    }

    private sealed class RecordingDevice(RecordingClock clock) : ILampDevice
    {
        public readonly List<(byte[] Bytes, double At)> Packets = [];
        public Action<byte[]>? AfterSend;

        public void SetFeature(byte[] report)
        {
            if (Packets.Count > 20_000) throw new InvalidOperationException("Packet limit exceeded");
            var copy = (byte[])report.Clone();
            Packets.Add((copy, clock.NowMs));
            clock.Advance(copy[0] == 5 ? 40 : 4);
            AfterSend?.Invoke(copy);
        }

        public string Snapshot() => "E021=02 E051=01 E6F2=00 RGB=FF0700";
    }

    private static bool IsCommit(byte[] p) => (p[0] == 4 && p[2] == 1) || (p[0] == 5 && p[1] == 1);

    // Runs a session; `next` may return new settings after each committed frame (index = commits so far).
    private static string Capture(Settings initial, int commits, Func<int, Settings, Settings>? next = null)
    {
        using var stop = new CancellationTokenSource();
        var clock = new RecordingClock(stop.Token);
        var device = new RecordingDevice(clock);
        var settings = initial;
        int count = 0;
        device.AfterSend = p =>
        {
            if (!IsCommit(p)) return;
            count++;
            if (next != null) settings = next(count, settings);
            if (count >= commits) stop.Cancel();
        };
        new SessionEngine(_ => { }).Run(device, clock, () => settings, stop.Token, _ => { }, _ => { });

        using var sha = SHA256.Create();
        foreach (var (bytes, at) in device.Packets)
        {
            sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
            var time = BitConverter.GetBytes(at);
            sha.TransformBlock(time, 0, time.Length, null, 0);
        }
        sha.TransformFinalBlock([], 0, 0);
        return $"{device.Packets.Count}:{Convert.ToHexString(sha.Hash!)[..16]}";
    }

    private static IEnumerable<(string Name, Func<string> Run)> Scenarios()
    {
        foreach (var effect in Enum.GetValues<Effect>())
        foreach (var layout in Enum.GetValues<Layout>())
            yield return ($"{effect}-{layout}", () => Capture(new Settings(effect, Layout: layout), 40));

        yield return ("RainbowCustomHue", () => Capture(new Settings(Effect.Rainbow, Speed: 2, Brightness: 55, Hex: "FF0000", SecondaryHex: "00FFFF", CustomColors: true, HueBlend: true, Reverse: true), 40));
        yield return ("ChaseCustom30", () => Capture(new Settings(Effect.Chase, Fps: 30, CustomColors: true, Hex: "FFCC00", SecondaryHex: "6633FF"), 40));
        yield return ("MeteorSingle", () => Capture(new Settings(Effect.Meteor, MeteorCount: 1, Speed: 5, CustomColors: true, Hex: "00DD55"), 40));
        yield return ("ScannerLegacyCustomOrder", () => Capture(new Settings(Effect.Scanner, Layout: Layout.Legacy24, LegacyOrder: Profile.DefaultOrder(Layout.Legacy24).Reverse().ToArray()), 40));
        yield return ("AuroraReversedOrder", () => Capture(new Settings(Effect.Aurora, Order: Profile.DefaultOrder().Reverse().ToArray(), Brightness: 30), 40));
        yield return ("BreathingWhite", () => Capture(new Settings(Effect.Breathing, Hex: "FFFFFF", Speed: 1, Brightness: 100), 60));
        yield return ("StaticToAurora", () => Capture(new Settings(Effect.Static), 12, (n, s) => n == 2 ? s with { Effect = Effect.Aurora } : s));
        yield return ("StaticToAuroraSeparateClear", () => Capture(new Settings(Effect.Static, SeparateClear: true), 12, (n, s) => n == 2 ? s with { Effect = Effect.Aurora } : s));
        yield return ("StaticColorChange", () => Capture(new Settings(Effect.Static, Hex: "FF0000"), 6, (n, s) => n == 2 ? s with { Hex = "0000FF" } : s));
        yield return ("MixedSequence", () => Capture(new Settings(Effect.Breathing), 40, (n, s) => n switch
        {
            10 => s with { Effect = Effect.Static },
            12 => s with { Effect = Effect.Rainbow, Speed = 1 },
            20 => s with { Speed = 5, Reverse = true },
            25 => s with { Layout = Layout.Legacy24 },
            30 => s with { Effect = Effect.Meteor, Fps = 30 },
            _ => s
        }));
    }

    // Recorded from the unmodified v1.3 engine (commit b078a15). Format: packetCount:sha256-prefix.
    private static readonly Dictionary<string, string> Expected = new()
    {
        ["Rainbow-Ring20"] = "120:FFE9DB3A5703955C",
        ["Rainbow-Legacy24"] = "120:7460630B9B335BAE",
        ["Meteor-Ring20"] = "120:455718FFE2D31863",
        ["Meteor-Legacy24"] = "120:EE9B18E7A26E28A6",
        ["Scanner-Ring20"] = "120:59A5FDA83347F1E1",
        ["Scanner-Legacy24"] = "120:9364F5E0F5B878F0",
        ["Chase-Ring20"] = "120:15C50F6844FE26EB",
        ["Chase-Legacy24"] = "120:D0AEA7612ACE61C6",
        ["Aurora-Ring20"] = "120:B9183A08397CE674",
        ["Aurora-Legacy24"] = "120:8C723BAEB5E75221",
        ["Static-Ring20"] = "42:EA8901A6B8C70314",
        ["Static-Legacy24"] = "42:EA8901A6B8C70314",
        ["Breathing-Ring20"] = "120:6E633AE065FFB80E",
        ["Breathing-Legacy24"] = "120:7E167E486111DCD9",
        ["RainbowCustomHue"] = "120:F6F49DA95AB81B5D",
        ["ChaseCustom30"] = "120:1991114DD01158D2",
        ["MeteorSingle"] = "120:9708505B956CBBCF",
        ["ScannerLegacyCustomOrder"] = "120:C94BE3F6E4069097",
        ["AuroraReversedOrder"] = "120:ABA633BA410B4C39",
        ["BreathingWhite"] = "180:B3498A14978626FE",
        ["StaticToAurora"] = "35:B1AEED2648782F36",
        ["StaticToAuroraSeparateClear"] = "32:D68C4D55EA9A86B5",
        ["StaticColorChange"] = "8:519806197F9AADCC",
        ["MixedSequence"] = "117:E1CAD6598A17C2D3",
    };

    [Fact]
    public void PacketStreamMatchesV13()
    {
        var actual = Scenarios().ToDictionary(s => s.Name, s => s.Run());
        var mismatches = actual.Where(a => !Expected.TryGetValue(a.Key, out var e) || e != a.Value).ToList();
        Assert.True(mismatches.Count == 0,
            "Golden mismatch:\n" + string.Join("\n", actual.Select(a => $"        [\"{a.Key}\"] = \"{a.Value}\",")));
    }
}
