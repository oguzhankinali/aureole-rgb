using System.Buffers.Binary;
using Aureole.Core.Colors;
using Aureole.Core.Devices;

namespace Aureole.Core.Session;

/// <summary>
/// Builds HID LampArray feature reports. Every packet is validated (lamp IDs, color budget)
/// before any byte is written, so an invalid frame can never reach the device.
/// </summary>
public sealed class LampArrayPackets(LampArrayFormat format, int channelBudget)
{
    private const byte Intensity = 255;

    public byte[] CreateBuffer() => new byte[format.FeatureReportLength];

    /// <summary>Control report: true hands lighting back to the controller's own effect.</summary>
    public void Autonomous(Span<byte> packet, bool enabled)
    {
        Reset(packet);
        packet[0] = format.ControlReportId;
        packet[1] = (byte)(enabled ? 1 : 0);
    }

    /// <summary>Range update: one color for lamps start..end (inclusive).</summary>
    public void Range(Span<byte> packet, int start, int end, Rgb color, bool commit)
    {
        if (start < 0 || end < start || end >= format.LampCount || !OutputColor.IsWithinBudget(color, channelBudget))
            throw new ArgumentException("Invalid range/color");

        Reset(packet);
        packet[0] = format.RangeUpdateReportId;
        packet[1] = (byte)(commit ? 1 : 0);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.Slice(2, 2), (ushort)start);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.Slice(4, 2), (ushort)end);
        WriteColor(packet, 6, color);
    }

    /// <summary>Multi update: a fixed batch of lamp IDs, each with its color from <paramref name="lamps"/>.</summary>
    public void Multi(Span<byte> packet, ReadOnlySpan<int> ids, ReadOnlySpan<Rgb> lamps, bool commit)
    {
        int batch = format.MultiUpdateBatch;
        if (ids.Length != batch || lamps.Length != format.LampCount)
            throw new ArgumentException("Invalid frame or packet size");

        Reset(packet);
        packet[0] = format.MultiUpdateReportId;
        packet[1] = (byte)batch;
        packet[2] = (byte)(commit ? 1 : 0);

        int colorOffset = 3 + batch * 2;
        for (int i = 0; i < batch; i++)
        {
            int id = ids[i];
            if (id < 0 || id >= format.LampCount) throw new ArgumentException("Invalid ID");

            var color = lamps[id];
            if (!OutputColor.IsWithinBudget(color, channelBudget)) throw new ArgumentException("RGB budget exceeded");

            BinaryPrimitives.WriteUInt16LittleEndian(packet.Slice(3 + i * 2, 2), (ushort)id);
            WriteColor(packet, colorOffset + i * 4, color);
        }
    }

    public static bool IsCommit(ReadOnlySpan<byte> packet, LampArrayFormat format) =>
        (packet[0] == format.MultiUpdateReportId && packet[2] == 1)
        || (packet[0] == format.RangeUpdateReportId && packet[1] == 1);

    private void Reset(Span<byte> packet)
    {
        if (packet.Length != format.FeatureReportLength)
            throw new ArgumentException($"Expected {format.FeatureReportLength} bytes");
        packet.Clear();
    }

    private static void WriteColor(Span<byte> packet, int offset, Rgb color)
    {
        packet[offset] = color.R;
        packet[offset + 1] = color.G;
        packet[offset + 2] = color.B;
        packet[offset + 3] = Intensity;
    }
}
