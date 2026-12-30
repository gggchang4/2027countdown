using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Opt-in native smoke test. Do not call Start or Place. They would show a tray
// icon and the widget, touch user preferences and start the network clock.
static class SurfaceTest
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int field);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rectangle rect);

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static IntPtr CheckAttachment(NativeWindow widget, IntPtr shell, bool alwaysOnTop)
    {
        var type = widget.GetType();
        type.GetField("alwaysOnTop", Private).SetValue(widget, alwaysOnTop);
        Check((bool)type.GetMethod("Attach", Private).Invoke(widget, null), "Attachment failed");
        var window = widget.Handle;
        Check(window != IntPtr.Zero && !IsWindowVisible(window), "Expected hidden test widget");
        Check(GetParent(window) == (alwaysOnTop ? IntPtr.Zero : shell), "Unexpected parent");
        const int Child = 0x40000000, Popup = unchecked((int)0x80000000);
        const int NoActivate = 0x08000000, ToolWindow = 0x80, Topmost = 8, Transparent = 0x20;
        Check((GetWindowLong(window, -16) & (Child | Popup)) == (alwaysOnTop ? Popup : Child),
              "Expected desktop child or top-level popup");
        int flags = GetWindowLong(window, -20);
        Check((flags & (NoActivate | ToolWindow)) == (NoActivate | ToolWindow), "Widget must not take focus");
        Check(((flags & Topmost) != 0) == alwaysOnTop, "Incorrect topmost state");
        Check((flags & Transparent) == 0, "Lock position swallowed pointer events");
        return window;
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (!Array.Exists(args, arg => arg.Equals("--surface", StringComparison.OrdinalIgnoreCase) ||
                                       arg.Equals("-Surface", StringComparison.OrdinalIgnoreCase))) return;
        IntPtr shell = DesktopLayer.Host();
        if (!Environment.UserInteractive || shell == IntPtr.Zero || !IsWindowVisible(shell)) {
            Console.WriteLine("Skipped Windows surface check. No interactive Explorer desktop.");
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var type = typeof(Desktop).GetNestedType("Widget", BindingFlags.NonPublic);
        using (var widget = (IDisposable)Activator.CreateInstance(type, true)) {
            type.GetMethod("BuildMenu", Private).Invoke(widget, null);
            var menu = (ContextMenuStrip)type.GetField("menu", Private).GetValue(widget);
            var tray = (NotifyIcon)type.GetField("tray", Private).GetValue(widget);
            Check(menu.Items.Count > 0 && !menu.Visible && !tray.Visible, "Menu or tray initialization failed");
            foreach (string label in new[] { "Lock position", "Always on top" })
                Check(menu.Items.OfType<ToolStripMenuItem>().Any(item => item.Text == label && item.Enabled),
                      "Missing menu option " + label);
            type.GetField("locked", Private).SetValue(widget, true);
            var native = (NativeWindow)widget;
            CheckAttachment(native, shell, false);
            CheckAttachment(native, shell, true);
            type.GetField("scale", Private).SetValue(widget, 1f);
            var bubble = type.GetMethod("IsBubble", Private).Invoke(widget, new object[] { new Point(160, 52) });
            Check((bool)bubble, "Locked bubble lost its click target");
            var window = CheckAttachment(native, shell, false);
            // A direct child of an unredirected Progman can receive clicks but
            // never appear. Check the DWM desktop arrangement independently.
            IntPtr root = GetShellWindow();
            IntPtr icons = FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (root != IntPtr.Zero && (GetWindowLong(root, -20) & 0x00200000) != 0 &&
                icons != IntPtr.Zero && IsWindowVisible(icons))
                Check(GetParent(window) == icons, "Widget is behind the raised desktop");

            var now = new DateTimeOffset(2026, 12, 31, 23, 59, 52, TimeSpan.Zero);
            var usage = new Usage(now.ToUnixTimeMilliseconds(), TimeZoneInfo.Utc);
            using (var animator = new Blossie())
            foreach (float scale in new[] { .8f, 1, 1.25f, 1.5f, 2.0f })
            foreach (bool expanded in new[] { false, true }) {
                using (var scene = Bubble.Background(usage, scale, expanded ? 1 : 0, true, false, -1, -1))
                using (var frame = Bubble.Frame(scene, animator, new Blossie.Pose(Blossie.Clip.Idle, 400), scale)) {
                    type.GetField("size", Private).SetValue(widget, frame.Size);
                    type.GetMethod("Paint", Private).Invoke(widget, new object[] { frame });
                    // Win32 RECT supplies right/bottom in the last two fields.
                    Rectangle rect;
                    Check(GetWindowRect(window, out rect) && rect.Width - rect.X == frame.Width &&
                          rect.Height - rect.Y == frame.Height, "Layered window size mismatch");
                    Check(!IsWindowVisible(window), "Unexpected visible widget");
                }
            }
        }
        Console.WriteLine("Windows menus, locked hit targets, topmost switching and hidden rendering passed.");
    }
}
