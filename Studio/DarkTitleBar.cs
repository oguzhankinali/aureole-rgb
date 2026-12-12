using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Aureole.Studio;

/// <summary>Gives the standard window title bar the app's dark colors on Windows 11. Does nothing where unsupported.</summary>
internal static class DarkTitleBar
{
    private const int ImmersiveDarkMode = 20;
    private const int CaptionColor = 35;
    private const int TextColor = 36;

    private const int Background = 0x201814; // #141820 as a Windows COLORREF (blue, green, red).
    private const int Foreground = 0xF5EDE9; // #E9EDF5

    public static void Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        Set(handle, ImmersiveDarkMode, 1);
        Set(handle, CaptionColor, Background);
        Set(handle, TextColor, Foreground);
    }

    private static void Set(IntPtr window, int attribute, int value)
    {
        try { DwmSetWindowAttribute(window, attribute, ref value, sizeof(int)); }
        catch (Exception) { /* Older Windows versions simply keep the default title bar. */ }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
