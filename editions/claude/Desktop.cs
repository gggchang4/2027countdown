using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

public static class Desktop
{
    public static void Run()
    {
        bool first;
        using (var instance = new System.Threading.Mutex(false, @"Local\Countdown2027.Claude", out first)) {
            if (!first) return;
            using (var widget = new Widget()) {
                widget.Start();
                Application.Run();
            }
        }
    }

    // A native child of the Explorer desktop. There is no top-level form to
    // minimize on Win+D, and no need to change the wallpaper or icon view.
    sealed class Widget : NativeWindow, IDisposable
    {
        static readonly string Preferences = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Countdown2027", "claude.txt");
        readonly Timer clock = new Timer();
        readonly Timer animation = new Timer { Interval = 32 };
        readonly Stopwatch elapsed = Stopwatch.StartNew();
        Face.Scene scene;
        long lastMotionMs = -1;
        readonly Timer drag = new Timer { Interval = 16 };
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
        readonly TimeSync sync = new TimeSync();
        readonly Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        Point position, anchor, grab, pressed;
        Size size;
        bool automatic = true, dark = true, motion = true;
        bool locked, transparent, expanded, moved, showStatus, tracking;
        Face.ShellAction hover;
        int percent = 100, pressedAt;
        volatile bool zoneChanged = true, resumed;
        TimeZoneInfo zone;
        long lastZoneCheck;

        public void Start()
        {
            Load();
            BuildMenu();
            tray.Icon = icon;
            tray.Text = "Countdown 2027 · Claude Edition";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            clock.Tick += delegate { RefreshFace(); };
            animation.Tick += delegate { Animate(); };
            drag.Tick += delegate { DragToCursor((Control.MouseButtons & MouseButtons.Left) == 0); };
            SystemEvents.TimeChanged += TimeChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            sync.Refresh();
            RefreshFace();
        }

        public void Dispose()
        {
            SystemEvents.TimeChanged -= TimeChanged;
            SystemEvents.PowerModeChanged -= PowerChanged;
            clock.Dispose();
            ReleaseScene();
            animation.Dispose();
            drag.Dispose();
            if (Handle != IntPtr.Zero) DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
        }

        void TimeChanged(object sender, EventArgs e) { zoneChanged = true; }
        void PowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) resumed = true;
        }

        long Now() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + sync.CorrectionMs; }

        void ReleaseScene()
        {
            animation.Stop();
            if (scene != null) scene.Dispose();
            scene = null;
            lastMotionMs = -1;
        }

        void Animate()
        {
            if (scene == null || !motion || Handle == IntPtr.Zero ||
                !IsWindow(Handle) || !IsWindowVisible(GetParent(Handle))) {
                ReleaseScene();
                return;
            }
            long frameMs = elapsed.ElapsedMilliseconds;
            if (!scene.HasMotion(frameMs)) animation.Stop();
            if (scene.SameMotionFrame(lastMotionMs, frameMs)) return;
            Repaint(frameMs);
        }

        void Repaint(long frameMs)
        {
            try {
                using (var frame = scene.Render(frameMs,hover)) Paint(frame);
                lastMotionMs = frameMs;
            } catch (Win32Exception) {
                ReleaseScene();
                if (Handle != IntPtr.Zero) DestroyHandle();
            }
        }

        void RefreshFace()
        {
            clock.Stop();
            ReleaseScene();
            if (resumed) {
                resumed = false;
                zoneChanged = true;
                sync.Refresh();
            }
            sync.Tick();
            long now = Now();
            long sampleMs = elapsed.ElapsedMilliseconds;
            if (zoneChanged || Math.Abs(now - lastZoneCheck) >= 30000) {
                zoneChanged = false;
                lastZoneCheck = now;
                TimeZoneInfo.ClearCachedData();
                zone = TimeZoneInfo.Local;
            }
            try {
                if (Attach()) {
                    var screen = automatic ? Screen.PrimaryScreen : Screen.FromPoint(anchor);
                    int dpi = (int)GetDpiForWindow(Handle);
                    double scale = percent / 100.0 * (dpi == 0 ? 96 : dpi) / 96.0;
                    scene = new Face.Scene(new Usage(now, zone), scale, dark, transparent,
                                           expanded, sampleMs, showStatus, showStatus ? ClockSummary() : "");
                    bool animate = motion && scene.HasMotion(sampleMs);
                    size = scene.SurfaceSize;
                    if (automatic) {
                        var area = screen.WorkingArea;
                        int margin = (int)Math.Round(64 * dpi / 96.0);
                        position = new Point(area.Right - margin - size.Width, area.Top + margin);
                    } else {
                        // Keep the chosen top-centre fixed across width changes. Any
                        // clamping for an expanded panel is undone when it closes.
                        position = new Point(anchor.X - size.Width / 2, anchor.Y);
                    }
                    KeepOnScreen(screen);
                    hover = tracking && !drag.Enabled && !menu.Visible ? PointerAction() : Face.ShellAction.None;
                    lastMotionMs = animate ? elapsed.ElapsedMilliseconds : -1;
                    using (var frame=scene.Render(lastMotionMs,hover)) Paint(frame);
                    Place();
                    if (animate) animation.Start();
                }
            } catch (Win32Exception) {
                // Explorer can disappear between locating the desktop and painting.
                ReleaseScene();
                if (Handle != IntPtr.Zero) DestroyHandle();
            }
            if (menu.Visible) UpdateStatus();
            // Recompute the next boundary after every frame. A delayed paint or a
            // suspended PC can never accumulate error as a decrementing timer would.
            long until = now - now % 1000 + 1005 - Now();
            clock.Interval = (int)Math.Max(10, Math.Min(1005, until));
            clock.Start();
        }

        bool Attach()
        {
            IntPtr shell = GetShellWindow();
            if (Handle != IntPtr.Zero && (!IsWindow(Handle) || GetParent(Handle) != shell)) {
                drag.Stop();
                DestroyHandle();
            }
            if (shell == IntPtr.Zero || !IsWindowVisible(shell)) return false;
            if (Handle == IntPtr.Zero) {
                tracking = false;
                CreateHandle(new CreateParams {
                    Parent = shell,
                    Style = 0x44000000, // WS_CHILD | WS_CLIPSIBLINGS
                    ExStyle = 0x08080080 | (locked ? 0x20 : 0), // NOACTIVATE, LAYERED, TOOLWINDOW, optional TRANSPARENT
                    Width = 1, Height = 1
                });
            }
            return true;
        }

        void Paint(Bitmap frame)
        {
            // GetHbitmap with transparent black preserves the renderer's premultiplied BGRA.
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
            IntPtr image = IntPtr.Zero, old = IntPtr.Zero;
            try {
                image = frame.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(dc, image);
                Point source = Point.Empty;
                uint blend = 0x01FF0000; // AC_SRC_OVER, 0, 255, AC_SRC_ALPHA
                if (!UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size,
                    dc, ref source, 0, ref blend, 2))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            } finally {
                if (old != IntPtr.Zero) SelectObject(dc, old);
                if (image != IntPtr.Zero) DeleteObject(image);
                DeleteDC(dc);
            }
        }

        void KeepOnScreen(Screen screen)
        {
            var area = screen.WorkingArea;
            position.X = Math.Max(area.Left, Math.Min(position.X, area.Right - size.Width));
            position.Y = Math.Max(area.Top, Math.Min(position.Y, area.Bottom - size.Height));
        }

        void Place()
        {
            Point client = position;
            if (!ScreenToClient(GetParent(Handle), ref client)) return;
            // HWND_TOP here is relative to the desktop's children only, never TOPMOST.
            SetWindowPos(Handle, IntPtr.Zero, client.X, client.Y, 0, 0, 0x0051);
        }

        Face.ShellAction ActionAt(Point local)
        {
            if (locked || size.Width <= 0) return Face.ShellAction.None;
            float factor=Face.ShellWidth/(float)size.Width;
            return Face.HitShell(local.X*factor, local.Y*factor, expanded, showStatus);
        }

        Face.ShellAction PointerAction()
        {
            var p=Cursor.Position;
            return ActionAt(new Point(p.X-position.X,p.Y-position.Y));
        }

        void SetHover(Face.ShellAction action)
        {
            if (action==hover) return;
            hover=action;
            // Keep the current frame even with reduced motion or after midnight.
            if (scene!=null && Handle!=IntPtr.Zero) Repaint(lastMotionMs);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg) {
                case 0x0020: // WM_SETCURSOR: leave the desktop unactivated.
                    if (!locked && size.Width > 0) {
                        bool moving=drag.Enabled && moved;
                        bool title=Cursor.Position.Y-position.Y<Face.HeaderHeight*(float)size.Width/Face.ShellWidth;
                        Cursor.Current=moving || title ? Cursors.SizeAll :
                            PointerAction()!=Face.ShellAction.None ? Cursors.Hand : Cursors.Default;
                        m.Result=(IntPtr)1;
                        return;
                    }
                    break;
                case 0x0021: m.Result = (IntPtr)3; return; // MA_NOACTIVATE
                case 0x0200: // WM_MOUSEMOVE
                    if (!locked && !drag.Enabled && !menu.Visible) {
                        if (!tracking) {
                            var request=new MouseTracking {
                                Size=Marshal.SizeOf(typeof(MouseTracking)), Flags=2, Window=Handle
                            };
                            tracking=TrackMouseEvent(ref request);
                        }
                        SetHover(PointerAction());
                    }
                    return;
                case 0x02A3: // WM_MOUSELEAVE
                    tracking=false;
                    SetHover(Face.ShellAction.None);
                    return;
                case 0x0201: // WM_LBUTTONDOWN
                    if (!locked) {
                        pressedAt = Environment.TickCount;
                        pressed = Cursor.Position;
                        moved = false;
                        grab = new Point(pressed.X - position.X, pressed.Y - position.Y);
                        SetCapture(Handle);
                        drag.Start();
                    }
                    return;
                case 0x0202: // WM_LBUTTONUP
                    if (drag.Enabled) DragToCursor(true);
                    return;
                case 0x0205: // WM_RBUTTONUP
                    if (!locked && !drag.Enabled) menu.Show(Cursor.Position);
                    return;
            }
            base.WndProc(ref m);
        }

        void DragToCursor(bool released)
        {
            // A non-activating child can lose mouse capture outside its bounds.
            // Sample the pointer only while dragging, without global mouse hooks.
            if (Handle == IntPtr.Zero) { drag.Stop(); return; }
            Point p = Cursor.Position;
            if (!moved) {
                Size threshold = SystemInformation.DragSize;
                moved = Math.Abs(p.X - pressed.X) >= Math.Max(4, threshold.Width) ||
                        Math.Abs(p.Y - pressed.Y) >= Math.Max(4, threshold.Height);
                if (moved) SetHover(Face.ShellAction.None);
            }
            Point next = new Point(p.X - grab.X, p.Y - grab.Y);
            if (moved && next != position) {
                automatic = false;
                position = next;
                KeepOnScreen(Screen.FromPoint(p));
                anchor = new Point(position.X + size.Width / 2, position.Y);
                Place();
            }
            if (released) {
                drag.Stop();
                if (GetCapture() == Handle) ReleaseCapture();
                if (moved) Save();
                else if (unchecked((uint)(Environment.TickCount - pressedAt)) <= 500) ClickWidget();
            }
        }

        void ClickWidget()
        {
            switch (ActionAt(grab)) {
                case Face.ShellAction.Config:
                    SetHover(Face.ShellAction.None);
                    menu.Show(Cursor.Position);
                    break;
                case Face.ShellAction.Status:
                    showStatus = true;
                    RefreshFace();
                    break;
                case Face.ShellAction.Usage:
                    showStatus = false;
                    RefreshFace();
                    break;
                case Face.ShellAction.ToggleDetails:
                    ToggleDetails();
                    break;
            }
        }

        void ToggleDetails()
        {
            expanded = showStatus || !expanded;
            showStatus = false;
            RefreshFace();
        }

        ToolStripMenuItem AddToggle(string label, EventHandler action)
        {
            var item = new ToolStripMenuItem(label, null, action);
            menu.Items.Add(item);
            return item;
        }

        void BuildMenu()
        {
            menu.Items.Add(status);
            menu.Items.Add("Sync now", null, delegate { sync.Refresh(); RefreshFace(); });
            menu.Items.Add(new ToolStripSeparator());
            var details = menu.Items.Add("Show details", null, delegate { ToggleDetails(); });
            var zoom = new ToolStripMenuItem("Scale");
            foreach (int factor in new[] { 80, 100, 125 }) {
                var item = new ToolStripMenuItem(factor + "%");
                item.Click += delegate { percent = factor; Changed(); };
                menu.Opening += delegate { item.Checked = percent == factor; };
                zoom.DropDownItems.Add(item);
            }
            menu.Items.Add(zoom);
            var ink = AddToggle("Dark mode", delegate { dark = !dark; Changed(); });
            var clear = AddToggle("Transparent background", delegate { transparent = !transparent; Changed(); });
            var effects = AddToggle("Animations", delegate { motion = !motion; Changed(); });
            var pin = AddToggle("Lock position and click through", delegate {
                locked = !locked;
                if (Handle != IntPtr.Zero) DestroyHandle();
                Changed();
            });
            menu.Items.Add("Reset position", null, delegate { automatic = true; Changed(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Application.ExitThread(); });
            menu.Opening += delegate {
                details.Text = expanded && !showStatus ? "Hide details" : "Show details";
                ink.Checked = dark;
                clear.Checked = transparent;
                effects.Checked = motion;
                pin.Checked = locked;
                UpdateStatus();
            };
        }

        string ClockSummary()
        {
            string state=sync.Status;
            long last=sync.LastSyncMs;
            if (state=="syncing") return "Syncing…";
            if (last==0) return state=="offline" ? "Offline · system time" : "System time";
            string stamp=DateTimeOffset.FromUnixTimeMilliseconds(last).ToLocalTime()
                .ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
            return (state=="offline" ? "Offline · last sync " : "Synced at ")+stamp;
        }

        void UpdateStatus()
        {
            status.Text = Handle == IntPtr.Zero ? "Connecting to desktop…" :
                "UTC" + DateTimeOffset.Now.ToString("zzz") + "  ·  " + ClockSummary();
        }

        void Changed() { RefreshFace(); Save(); }

        void Load()
        {
            try {
                if (!File.Exists(Preferences)) return;
                int[] data = Array.ConvertAll(File.ReadAllLines(Preferences), int.Parse);
                if (data.Length != 8) return;
                anchor = new Point(data[0], data[1]);
                automatic = data[2] != 0;
                if (data[3] == 80 || data[3] == 125) percent = data[3];
                dark = data[4] != 0;
                locked = data[5] != 0;
                transparent = data[6] != 0;
                motion = data[7] != 0;
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
              catch (FormatException) { } catch (OverflowException) { }
        }

        void Save()
        {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Preferences));
                var data = new[] { anchor.X, anchor.Y, automatic ? 1 : 0, percent,
                                   dark ? 1 : 0, locked ? 1 : 0, transparent ? 1 : 0, motion ? 1 : 0 };
                File.WriteAllLines(Preferences, Array.ConvertAll(data, i => i.ToString()));
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseTracking { public int Size,Flags; public IntPtr Window; public int HoverTime; }
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref MouseTracking request);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
        int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetCapture();
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr destDC, IntPtr dest, ref Size size, IntPtr sourceDC, ref Point origin,
        uint key, ref uint blend, uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
}
