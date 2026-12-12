using System.Globalization;
using System.Text.Json;

namespace Aureole.Core.Devices;

/// <summary>
/// Reads a device profile from a JSON file written by the user or a contributor. Profiles from files are
/// never marked as verified, and every value is checked so that a typo cannot produce an invalid packet.
/// </summary>
public static class DeviceProfileJson
{
    private const int MaxLamps = 4096;
    private const int MultiUpdateOverhead = 3;
    private const int BytesPerMultiLamp = 6;

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <exception cref="FormatException">The text is not valid JSON or a value is missing or out of range.</exception>
    public static DeviceProfile Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, Options);
            return Read(document.RootElement);
        }
        catch (JsonException error)
        {
            throw new FormatException($"Not valid JSON: {error.Message}", error);
        }
    }

    private static DeviceProfile Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) throw new FormatException("The file must contain one JSON object.");

        var format = new LampArrayFormat(
            LampCount: Number(root, "lampCount", 1, MaxLamps),
            MinUpdateIntervalUs: Number(root, "minUpdateIntervalUs", 1_000, 1_000_000),
            FeatureReportLength: Number(root, "featureReportLength", 8, 1024),
            MultiUpdateBatch: Number(root, "multiUpdateBatch", 1, 64));

        if (MultiUpdateOverhead + BytesPerMultiLamp * format.MultiUpdateBatch > format.FeatureReportLength)
            throw new FormatException("multiUpdateBatch does not fit into featureReportLength.");

        var transmitIds = Ids(root, "transmitIds", format.LampCount);
        if (transmitIds.Length % format.MultiUpdateBatch != 0)
            throw new FormatException($"transmitIds must contain a multiple of {format.MultiUpdateBatch} IDs.");

        var layouts = ReadLayouts(root, format.LampCount, transmitIds);

        return new DeviceProfile(
            DisplayName: Text(root, "displayName"),
            VendorId: (ushort)HexNumber(root, "vendorId"),
            ProductId: (ushort)HexNumber(root, "productId"),
            HidInterface: Text(root, "hidInterface"),
            Family: Family(root),
            Format: format,
            TransmitIds: transmitIds,
            Layouts: layouts,
            ChannelBudget: Number(root, "channelBudget", 1, 765),
            Verified: false);
    }

    private static SlotLayout[] ReadLayouts(JsonElement root, int lampCount, int[] transmitIds)
    {
        if (!root.TryGetProperty("layouts", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
            throw new FormatException("layouts must be a non-empty array.");

        var layouts = new List<SlotLayout>();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new FormatException("Each layout must be a JSON object.");

            string kindText = Text(item, "kind");
            if (!Enum.TryParse<LayoutKind>(kindText, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
                throw new FormatException($"Unknown layout kind '{kindText}'. Use {string.Join(" or ", Enum.GetNames<LayoutKind>())}.");
            if (layouts.Any(existing => existing.Kind == kind)) throw new FormatException($"Layout {kind} is defined twice.");

            var ids = Ids(item, "ids", lampCount);
            if (ids.Except(transmitIds).Any()) throw new FormatException($"Layout {kind} uses IDs that are missing from transmitIds.");

            string description = Text(item, "description");
            string spacing = Text(item, "spacing");
            layouts.Add(spacing.ToLowerInvariant() switch
            {
                "even" => SlotLayout.Evenly(kind, description, ids),
                "bylampid" => SlotLayout.ByLampId(kind, description, ids, lampCount),
                _ => throw new FormatException($"Unknown spacing '{spacing}'. Use even or byLampId.")
            });
        }

        if (layouts.All(layout => layout.Kind != LayoutKind.Ring20))
            throw new FormatException("A Ring20 layout is required; it is the default layout.");
        return [.. layouts];
    }

    private static ControllerFamily Family(JsonElement root)
    {
        string text = Text(root, "family");
        if (!Enum.TryParse<ControllerFamily>(text, ignoreCase: true, out var family) || !Enum.IsDefined(family))
            throw new FormatException($"Unknown family '{text}'. Use {string.Join(" or ", Enum.GetNames<ControllerFamily>())}.");
        return family;
    }

    private static string Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            throw new FormatException($"{name} is required and must be text.");
        return value.GetString()!.Trim();
    }

    private static int Number(JsonElement element, string name, int min, int max)
    {
        if (!element.TryGetProperty(name, out var value) || !value.TryGetInt32(out int number))
            throw new FormatException($"{name} is required and must be a whole number.");
        if (number < min || number > max) throw new FormatException($"{name} must be between {min} and {max}.");
        return number;
    }

    /// <summary>USB IDs are written as hexadecimal text such as "04FB".</summary>
    private static int HexNumber(JsonElement element, string name)
    {
        string text = Text(element, name);
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text[2..];
        if (!int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int number) || number is < 1 or > 0xFFFF)
            throw new FormatException($"{name} must be a hexadecimal number between 0001 and FFFF.");
        return number;
    }

    private static int[] Ids(JsonElement element, string name, int lampCount)
    {
        if (!element.TryGetProperty(name, out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
            throw new FormatException($"{name} must be a non-empty array of lamp IDs.");

        var ids = new List<int>();
        foreach (var item in list.EnumerateArray())
        {
            if (!item.TryGetInt32(out int id) || id < 0 || id >= lampCount)
                throw new FormatException($"{name} contains an ID outside 0..{lampCount - 1}.");
            ids.Add(id);
        }

        if (ids.Distinct().Count() != ids.Count) throw new FormatException($"{name} contains the same ID twice.");
        return [.. ids];
    }
}
