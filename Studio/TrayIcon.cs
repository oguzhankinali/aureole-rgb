using System.Drawing;
using System.Windows.Forms;

namespace Aureole.Studio;

/// <summary>Notification-area icon with a small context menu. Owns no application logic.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ToolStripItem[] items;
    private readonly Icon image = LoadImage();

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

        icon = new NotifyIcon { Icon = image, Text = "Aureole", ContextMenuStrip = menu, Visible = true };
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

    /// <summary>The same icon the window and the exe use, picked at the size the notification area needs.</summary>
    private static Icon LoadImage()
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/aureole.ico"))
            ?? throw new InvalidOperationException("Tray icon resource is missing.");
        using var stream = resource.Stream;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
