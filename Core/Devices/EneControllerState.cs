namespace Biostar.Core.Devices;

/// <summary>
/// Summary of the ENE 6K7732 mode and color registers, e.g. "E021=02 E051=01 E6F2=00 RGB=FF0700".
/// </summary>
public static class EneControllerState
{
    public const string ReadinessHint =
        "Set breathing mode in BIOS or Vivid LED DJ, close Vivid LED DJ, then start again.";

    private const string BreathingMode = "02";
    private const string NotOwnedByDynamicLighting = "00";

    // E051 is 01 after BIOS breathing and 02 after Vivid LED DJ breathing; restoration is verified in both cases.
    private static readonly string[] AcceptedSecondGroupModes = ["01", "02"];

    public static string Format(ReadOnlySpan<byte> modeBlock, ReadOnlySpan<byte> colorBlock) =>
        $"E021={modeBlock[1]:X2} E051={modeBlock[49]:X2} E6F2={colorBlock[34]:X2} RGB={Convert.ToHexString(colorBlock.Slice(36, 3))}";

    /// <summary>
    /// True when the ARGB group is in hardware breathing mode and Windows Dynamic Lighting does not own
    /// the controller — the states from which handing control back has been verified.
    /// </summary>
    public static bool IsReadyToStart(string state)
    {
        var values = Parse(state);
        return values.GetValueOrDefault("E021") == BreathingMode
            && values.GetValueOrDefault("E6F2") == NotOwnedByDynamicLighting
            && AcceptedSecondGroupModes.Contains(values.GetValueOrDefault("E051"));
    }

    private static Dictionary<string, string> Parse(string state) =>
        state.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0])
            .ToDictionary(group => group.Key, group => group.First()[1]);
}
