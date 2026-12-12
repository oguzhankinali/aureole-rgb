namespace Aureole.Core.Devices;

/// <summary>Layout identifiers. Numeric values are persisted in settings files; do not renumber.</summary>
public enum LayoutKind
{
    Ring20,
    Legacy24
}

/// <summary>
/// An ordered set of visible slots. Each slot has a position (0..1) along the effect path and,
/// by default, one logical lamp ID. Users may permute which ID drives which slot.
/// </summary>
public sealed class SlotLayout
{
    private readonly int[] defaultOrder;
    private readonly double[] positions;

    private SlotLayout(LayoutKind kind, string description, int[] defaultOrder, double[] positions)
    {
        Kind = kind;
        Description = description;
        this.defaultOrder = defaultOrder;
        this.positions = positions;
    }

    public LayoutKind Kind { get; }
    public string Description { get; }
    public int Count => defaultOrder.Length;
    public IReadOnlyList<double> Positions => positions;

    /// <summary>Slots spread evenly along the path, in list order.</summary>
    public static SlotLayout Evenly(LayoutKind kind, string description, int[] ids) =>
        new(kind, description, ids, ids.Select((_, i) => (i + 0.5) / ids.Length).ToArray());

    /// <summary>Slots placed by their lamp ID within the device's ID space.</summary>
    public static SlotLayout ByLampId(LayoutKind kind, string description, int[] ids, int lampCount) =>
        new(kind, description, ids, ids.Select(id => (id + 0.5) / lampCount).ToArray());

    public int[] DefaultOrder() => (int[])defaultOrder.Clone();

    /// <summary>Returns a copy of <paramref name="order"/> (or the default) after checking it is a permutation of this layout's IDs.</summary>
    public int[] ValidateOrder(int[]? order)
    {
        var candidate = order ?? defaultOrder;
        if (candidate.Length != defaultOrder.Length || !candidate.Order().SequenceEqual(defaultOrder.Order()))
            throw new ArgumentException($"Order must contain all {defaultOrder.Length} profile IDs exactly once.");
        return (int[])candidate.Clone();
    }
}
