using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class DesktopLayer
{
    const int ExStyle = -20;
    const int NoRedirectionBitmap = 0x00200000;
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int field);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr window);

    public static IntPtr Host()
    {
        IntPtr shell = GetShellWindow();
        if (shell == IntPtr.Zero || (GetWindowLong(shell, ExStyle) & NoRedirectionBitmap) == 0)
            return shell;
        // The raised desktop can hit-test child windows of Progman without
        // including them in the displayed image. Use the desktop icon layer.
        IntPtr view = FindWindowEx(shell, IntPtr.Zero, "SHELLDLL_DefView", null);
        return view != IntPtr.Zero && IsWindowVisible(view) ? view : shell;
    }

    // A child can only be raised above its siblings. Use an unowned popup
    // when pinned so it can sit above apps without taking focus or a taskbar slot.
    public static bool Attach(NativeWindow widget, bool alwaysOnTop, Point origin)
    {
        IntPtr host = alwaysOnTop ? IntPtr.Zero : Host();
        if (!alwaysOnTop && (host == IntPtr.Zero || !IsWindowVisible(host))) return false;
        if (widget.Handle != IntPtr.Zero) {
            if (IsWindow(widget.Handle) && GetParent(widget.Handle) == host) return true;
            widget.DestroyHandle();
        }
        const int Child = 0x44000000; // WS_CHILD | WS_CLIPSIBLINGS
        const int Popup = unchecked((int)0x80000000);
        const int LayeredTool = 0x08080080; // WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TOOLWINDOW
        const int Topmost = 0x00000008;
        widget.CreateHandle(new CreateParams {
            Parent = host,
            Style = alwaysOnTop ? Popup : Child,
            ExStyle = LayeredTool | (alwaysOnTop ? Topmost : 0),
            X = alwaysOnTop ? origin.X : 0, Y = alwaysOnTop ? origin.Y : 0,
            Width = 1, Height = 1
        });
        return true;
    }

    public static bool CanPaint(IntPtr window, bool alwaysOnTop)
    {
        return window != IntPtr.Zero && IsWindow(window) &&
               (alwaysOnTop || IsWindowVisible(GetParent(window)));
    }
}
