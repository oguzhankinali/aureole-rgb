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

    private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x19)));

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
            var c = frame[i];
            context.DrawEllipse(Freeze(new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B))), null, dot, dotRadius, dotRadius);
        }
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
