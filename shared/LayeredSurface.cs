using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// One premultiplied back buffer per widget. Publish a complete frame in a
// single operation without erasing the previous frame or changing z-order.
internal sealed class LayeredSurface : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public uint Bytes;
        public int Width, Height;
        public ushort Planes, Bits;
        public uint Compression, ImageBytes;
        public int XResolution, YResolution;
        public uint Colors, Important;
    }

    IntPtr dc, dib, bits, original;
    Size capacity;
    IntPtr placed;
    Point clientPosition;

    void Reserve(Size size)
    {
        if (dc != IntPtr.Zero && capacity.Width >= size.Width && capacity.Height >= size.Height) return;
        var next = new Size(Math.Max(capacity.Width, size.Width), Math.Max(capacity.Height, size.Height));
        Dispose();
        var header = new Header {
            Bytes = (uint)Marshal.SizeOf(typeof(Header)), Width = next.Width, Height = -next.Height,
            Planes = 1, Bits = 32
        };
        try {
            dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) throw new Win32Exception();
            dib = CreateDIBSection(dc, ref header, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || bits == IntPtr.Zero) throw new Win32Exception();
            original = SelectObject(dc, dib);
            if (original == IntPtr.Zero) throw new Win32Exception();
            capacity = next;
        } catch {
            Dispose();
            throw;
        }
    }

    internal void Paint(IntPtr window, Bitmap frame)
    {
        Size size = frame.Size;
        Reserve(size);
        // The input is already BGRA. Let GDI+ write the active rectangle
        // directly into the top-down DIB, including transparent pixels.
        var data = new BitmapData { Scan0 = bits, Stride = capacity.Width * 4,
            Width = size.Width, Height = size.Height, PixelFormat = PixelFormat.Format32bppPArgb };
        frame.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.ReadOnly | ImageLockMode.UserInputBuffer,
                       PixelFormat.Format32bppPArgb, data);
        frame.UnlockBits(data);
        Point source = Point.Empty;
        uint blend = 0x01FF0000; // AC_SRC_OVER, per-pixel alpha
        if (!UpdateLayeredWindow(window, IntPtr.Zero, IntPtr.Zero, ref size,
            dc, ref source, 0, ref blend, 2))
            throw new Win32Exception();
    }

    static readonly IntPtr Topmost = new IntPtr(-1);

    internal void Place(IntPtr window, IntPtr parent, Point position)
    {
        // Top-level positions already use screen coordinates.
        if (parent != IntPtr.Zero && !ScreenToClient(parent, ref position)) return;
        bool show = placed != window || !IsWindowVisible(window);
        if (!show && position == clientPosition) return;
        // Bring only a new child above the icons. Repeated HWND_TOP calls
        // make coexisting editions swap places on every clock tick.
        const uint NoSize = 1, NoZOrder = 4, NoActivate = 16, Show = 64;
        uint flags = NoSize | NoActivate | (show ? Show : NoZOrder);
        if (SetWindowPos(window, parent == IntPtr.Zero ? Topmost : IntPtr.Zero,
                         position.X, position.Y, 0, 0, flags)) {
            placed = window;
            clientPosition = position;
        }
    }

    // Overlapping widgets follow the user's clicks, never the timer order.
    internal static void Raise(IntPtr window, bool alwaysOnTop)
    {
        const uint NoSize = 1, NoMove = 2, NoActivate = 16;
        SetWindowPos(window, alwaysOnTop ? Topmost : IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
    }

    public void Dispose()
    {
        if (original != IntPtr.Zero) SelectObject(dc, original);
        if (dib != IntPtr.Zero) DeleteObject(dib);
        if (dc != IntPtr.Zero) DeleteDC(dc);
        original = dib = dc = bits = IntPtr.Zero;
        capacity = Size.Empty;
    }

    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window, ref Point position);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after,
        int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(
        IntPtr window, IntPtr destDC, IntPtr dest, ref Size size, IntPtr sourceDC, ref Point origin,
        uint key, ref uint blend, uint flags);
    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateDIBSection(
        IntPtr dc, ref Header info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
}
