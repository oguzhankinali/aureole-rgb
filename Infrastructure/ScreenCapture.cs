using System.Runtime.InteropServices;

namespace Aureole.Infrastructure;

/// <summary>
/// Copies the primary monitor into a small bitmap using plain GDI (no extra packages). The result is a
/// tiny thumbnail that is analyzed and discarded right away. Protected video and some exclusive full-screen
/// games appear black to GDI; that is a Windows limitation.
/// </summary>
internal sealed class ScreenCapture : IDisposable
{
    private const int SourceCopy = 0x00CC0020;
    private const int ColorOnColor = 3; // Fast: picks pixels instead of blending; the sector averages smooth it out.
    private const int PrimaryMonitor = 1;

    private readonly int width;
    private readonly int height;
    private readonly IntPtr memoryDc;
    private readonly IntPtr bitmap;
    private readonly IntPtr oldBitmap;
    private readonly IntPtr bits;

    public ScreenCapture(int width, int height)
    {
        this.width = width;
        this.height = height;
        Pixels = new byte[width * height * 4];

        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            var header = new BitmapInfoHeader
            {
                Size = Marshal.SizeOf<BitmapInfoHeader>(),
                Width = width,
                Height = -height, // Negative height: rows run top to bottom.
                Planes = 1,
                BitCount = 32
            };
            bitmap = CreateDIBSection(screenDc, ref header, 0, out bits, IntPtr.Zero, 0);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        if (memoryDc == IntPtr.Zero || bitmap == IntPtr.Zero)
        {
            Dispose();
            throw new InvalidOperationException("Could not create the screen thumbnail buffer.");
        }

        oldBitmap = SelectObject(memoryDc, bitmap);
        SetStretchBltMode(memoryDc, ColorOnColor);
    }

    /// <summary>Blue, green, red, unused for each pixel, rows top to bottom.</summary>
    public byte[] Pixels { get; }

    public int Stride => width * 4;

    /// <summary>Fills <see cref="Pixels"/> from the primary monitor; false when Windows refuses (for example on a secure desktop).</summary>
    public bool TryGrab()
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var monitor = MonitorFromPoint(default, PrimaryMonitor);
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return false;

        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero) return false;
        try
        {
            var area = info.Monitor;
            if (!StretchBlt(memoryDc, 0, 0, width, height, screenDc, area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top, SourceCopy))
                return false;
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        Marshal.Copy(bits, Pixels, 0, Pixels.Length);
        return true;
    }

    public void Dispose()
    {
        if (oldBitmap != IntPtr.Zero) SelectObject(memoryDc, oldBitmap);
        if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
        if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Size;
        public int Width;
        public int Height;
        public short Planes;
        public short BitCount;
        public int Compression;
        public int SizeImage;
        public int XPixelsPerMeter;
        public int YPixelsPerMeter;
        public int ColorsUsed;
        public int ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect WorkArea;
        public int Flags;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point point, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader info, int usage, out IntPtr bits, IntPtr section, int offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr dest, int x, int y, int w, int h, IntPtr source, int sx, int sy, int sw, int sh, int rop);
}
