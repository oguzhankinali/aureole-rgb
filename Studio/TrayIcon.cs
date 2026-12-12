using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Biostar.Studio;

/// <summary>Notification-area icon with a small context menu. Owns no application logic.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ToolStripItem[] items;
    private readonly Icon image = CreateImage();

    public TrayIcon(Action open, Action startLighting, Action stopLighting, Action exit)
    {
        var menu = new ContextMenuStrip();
        items =
        [
            menu.Items.Add(string.Empty, null, (_, _) => open()),
            menu.Items.Add(string.Empty, null, (_, _) => startLighting()),
            menu.Items.Add(string.Empty, null, (_, _) => stopLighting()),
            menu.Items.Add(string.Empty, null, (_, _) => exit())
        ];
        menu.Items.Insert(1, new ToolStripSeparator());
        menu.Items.Insert(4, new ToolStripSeparator());

        icon = new NotifyIcon { Icon = image, Text = "BIOSTAR RGB Studio", ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) open(); };
    }

    public void SetMenuTexts(string open, string start, string stop, string exit)
    {
        items[0].Text = open;
        items[1].Text = start;
        items[2].Text = stop;
        items[3].Text = exit;
    }

    /// <summary>Tooltip text; the notification area limits it to 63 characters.</summary>
    public string Text
    {
        set => icon.Text = value.Length <= 63 ? value : value[..63];
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        image.Dispose();
    }

    /// <summary>Draws a small ring of colored dots so no binary icon file has to be shipped.</summary>
    private static Icon CreateImage()
    {
        const int size = 32;
        const int dots = 8;
        using var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < dots; i++)
            {
                double angle = 2 * Math.PI * i / dots;
                float x = size / 2f + (float)Math.Cos(angle) * 11 - 3.5f;
                float y = size / 2f + (float)Math.Sin(angle) * 11 - 3.5f;
                using var brush = new SolidBrush(ColorFromHsv(360.0 * i / dots));
                g.FillEllipse(brush, x, y, 7, 7);
            }
        }

        using var temporary = Icon.FromHandle(bitmap.GetHicon());
        return (Icon)temporary.Clone();
    }

    private static Color ColorFromHsv(double hue)
    {
        double x = 1 - Math.Abs(hue / 60 % 2 - 1);
        var (r, g, b) = (int)(hue / 60) switch
        {
            0 => (1.0, x, 0.0),
            1 => (x, 1.0, 0.0),
            2 => (0.0, 1.0, x),
            3 => (0.0, x, 1.0),
            4 => (x, 0.0, 1.0),
            _ => (1.0, 0.0, x)
        };
        return Color.FromArgb((int)(r * 255), (int)(g * 255), (int)(b * 255));
    }
}
