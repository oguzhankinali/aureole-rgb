using System.Buffers.Binary;
using Biostar.Core.Devices;

namespace Biostar.Core.Session;

/// <summary>Parsed LampArray attributes report (lamp count and minimum update interval).</summary>
public readonly record struct LampArrayAttributes(int LampCount, uint MinUpdateIntervalUs)
{
    // Report ID, LampCount (u16), bounding box W/H/D (3 x u32), LampArrayKind (u32), MinUpdateInterval (u32).
    private const int LampCountOffset = 1;
    private const int MinUpdateIntervalOffset = 19;

    public static LampArrayAttributes Parse(ReadOnlySpan<byte> report, LampArrayFormat format)
    {
        if (report.Length < MinUpdateIntervalOffset + 4 || report[0] != format.AttributesReportId)
            throw new PreflightException("Unexpected LampArray attributes report.");

        return new LampArrayAttributes(
            BinaryPrimitives.ReadUInt16LittleEndian(report.Slice(LampCountOffset, 2)),
            BinaryPrimitives.ReadUInt32LittleEndian(report.Slice(MinUpdateIntervalOffset, 4)));
    }

    public bool Matches(LampArrayFormat format) =>
        LampCount == format.LampCount && MinUpdateIntervalUs == format.MinUpdateIntervalUs;
}
