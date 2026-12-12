using System.Windows;
using System.Windows.Media;
using Biostar.Core.Colors;

namespace Biostar.Studio.Controls;

/// <summary>Draws slot colors as dots on a ring, clockwise from the top, like a case fan seen from the front.</summary>
public sealed class RingPreview : FrameworkElement
{
    public static readonly DependencyProperty FrameProperty = DependencyProperty.Register(
        nameof(Frame), typeof(IReadOnlyList<Rgb>), typeof(RingPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const int MaxCachedBrushes = 2048;

    private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x19)));
    private static readonly Dictionary<int, Brush> BrushCache = [];

    public IReadOnlyList<Rgb>? Frame
    {
        get => (IReadOnlyList<Rgb>?)GetValue(FrameProperty);
        set => SetValue(FrameProperty, value);
    }

    protected override void OnRender(DrawingContext context)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        double ringRadius = size * 0.38;
        context.DrawEllipse(TrackBrush, null, center, size / 2, size / 2);

        var frame = Frame;
        if (frame is null || frame.Count == 0) return;

        double dotRadius = Math.Min(size * 0.09, Math.PI * ringRadius / frame.Count * 0.85);
        for (int i = 0; i < frame.Count; i++)
        {
            double angle = 2 * Math.PI * (i + 0.5) / frame.Count - Math.PI / 2;
            var dot = new Point(center.X + ringRadius * Math.Cos(angle), center.Y + ringRadius * Math.Sin(angle));
            context.DrawEllipse(BrushFor(frame[i]), null, dot, dotRadius, dotRadius);
        }
    }

    /// <summary>Reuses frozen brushes: animations repeat the same colors, so most dots need no new object.</summary>
    private static Brush BrushFor(Rgb color)
    {
        int key = color.R << 16 | color.G << 8 | color.B;
        if (BrushCache.TryGetValue(key, out var brush)) return brush;

        if (BrushCache.Count >= MaxCachedBrushes) BrushCache.Clear();
        return BrushCache[key] = Freeze(new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B)));
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
