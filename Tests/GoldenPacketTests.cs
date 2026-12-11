using System.Security.Cryptography;
using Biostar.Core.Configuration;
using Biostar.Core.Devices;
using Biostar.Core.Effects;
using Biostar.Core.Session;
using Xunit;

namespace Biostar.Tests;

// Locks the exact HID report stream (bytes and pacing) produced by v1.3 so that
// refactoring cannot silently change what is sent to the controller.
public class GoldenPacketTests
{
    private static readonly DeviceProfile Device = KnownDevices.BiostarB850MT2EDJ;

    private static readonly Effect[] V13Effects =
        [Effect.Rainbow, Effect.Meteor, Effect.Scanner, Effect.Chase, Effect.Aurora, Effect.Static, Effect.Breathing];

    // Runs a session; `next` may return new settings after each committed frame (index = commits so far).
    private static string Capture(Settings initial, int commits, Func<int, Settings, Settings>? next = null)
    {
        using var stop = new CancellationTokenSource();
        var clock = new FakeClock(stop.Token, limitMs: 600_000);
        var device = new FakeController(clock, packetLimit: 20_000);
        var settings = initial;
        int count = 0;
        device.AfterSend = p =>
        {
            if (!LampArrayPackets.IsCommit(p, Device.Format)) return;
            count++;
            if (next != null) settings = next(count, settings);
            if (count >= commits) stop.Cancel();
        };
        new SessionEngine(Device, _ => { }).Run(device, device, clock, () => settings, stop.Token, _ => { }, _ => { });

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
        foreach (var effect in V13Effects)
        foreach (var layout in Enum.GetValues<LayoutKind>())
            yield return ($"{effect}-{layout}", () => Capture(new Settings(effect, Layout: layout), 40));

        yield return ("RainbowCustomHue", () => Capture(new Settings(Effect.Rainbow, Speed: 2, Brightness: 55, Hex: "FF0000", SecondaryHex: "00FFFF", CustomColors: true, HueBlend: true, Reverse: true), 40));
        yield return ("ChaseCustom30", () => Capture(new Settings(Effect.Chase, Fps: 30, CustomColors: true, Hex: "FFCC00", SecondaryHex: "6633FF"), 40));
        yield return ("MeteorSingle", () => Capture(new Settings(Effect.Meteor, MeteorCount: 1, Speed: 5, CustomColors: true, Hex: "00DD55"), 40));
        yield return ("ScannerLegacyCustomOrder", () => Capture(new Settings(Effect.Scanner, Layout: LayoutKind.Legacy24, LegacyOrder: Device.GetLayout(LayoutKind.Legacy24).DefaultOrder().Reverse().ToArray()), 40));
        yield return ("AuroraReversedOrder", () => Capture(new Settings(Effect.Aurora, Order: Device.GetLayout(LayoutKind.Ring20).DefaultOrder().Reverse().ToArray(), Brightness: 30), 40));
        yield return ("BreathingWhite", () => Capture(new Settings(Effect.Breathing, Hex: "FFFFFF", Speed: 1, Brightness: 100), 60));
        yield return ("StaticToAurora", () => Capture(new Settings(Effect.Static), 12, (n, s) => n == 2 ? s with { Effect = Effect.Aurora } : s));
        yield return ("StaticToAuroraSeparateClear", () => Capture(new Settings(Effect.Static, SeparateClear: true), 12, (n, s) => n == 2 ? s with { Effect = Effect.Aurora } : s));
        yield return ("StaticColorChange", () => Capture(new Settings(Effect.Static, Hex: "FF0000"), 6, (n, s) => n == 2 ? s with { Hex = "0000FF" } : s));
        yield return ("MixedSequence", () => Capture(new Settings(Effect.Breathing), 40, (n, s) => n switch
        {
            10 => s with { Effect = Effect.Static },
            12 => s with { Effect = Effect.Rainbow, Speed = 1 },
            20 => s with { Speed = 5, Reverse = true },
            25 => s with { Layout = LayoutKind.Legacy24 },
            30 => s with { Effect = Effect.Meteor, Fps = 30 },
            _ => s
        }));
    }

    // Recorded from the unmodified v1.3 engine (commit b078a15). Format: packetCount:sha256-prefix.
    // Intentional change: the Aurora entries were re-recorded after fixing the v1.3 ring seam in Aurora.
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
        ["Aurora-Ring20"] = "120:06FE82A15B3448B3",
        ["Aurora-Legacy24"] = "120:84760D4297124B39",
        ["Static-Ring20"] = "42:EA8901A6B8C70314",
        ["Static-Legacy24"] = "42:EA8901A6B8C70314",
        ["Breathing-Ring20"] = "120:6E633AE065FFB80E",
        ["Breathing-Legacy24"] = "120:7E167E486111DCD9",
        ["RainbowCustomHue"] = "120:F6F49DA95AB81B5D",
        ["ChaseCustom30"] = "120:1991114DD01158D2",
        ["MeteorSingle"] = "120:9708505B956CBBCF",
        ["ScannerLegacyCustomOrder"] = "120:C94BE3F6E4069097",
        ["AuroraReversedOrder"] = "120:004042C69F3E6F03",
        ["BreathingWhite"] = "180:B3498A14978626FE",
        ["StaticToAurora"] = "35:A2A64C624656D086",
        ["StaticToAuroraSeparateClear"] = "32:1FB84C57AAED646E",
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
