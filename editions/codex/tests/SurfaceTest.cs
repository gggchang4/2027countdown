using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Opt-in native smoke test. Do not call Start or Place. They would show a tray
// icon and the widget, touch user preferences and start the network clock.
static class SurfaceTest
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rectangle rect);

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (!Array.Exists(args, arg => arg.Equals("--surface", StringComparison.OrdinalIgnoreCase) ||
                                       arg.Equals("-Surface", StringComparison.OrdinalIgnoreCase))) return;
        IntPtr shell = GetShellWindow();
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
            Check((bool)type.GetMethod("Attach", Private).Invoke(widget, null), "Desktop attachment failed");
            var window = ((NativeWindow)widget).Handle;
            Check(window != IntPtr.Zero && GetParent(window) == shell, "Unexpected desktop parent");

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
        Console.WriteLine("Windows tray menu, Explorer parent and hidden layered rendering passed.");
    }
}
