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

    // Attach to Explorer by default. Only the optional pinned mode floats above apps.
    sealed class Widget : NativeWindow, IDisposable
    {
        static readonly string Preferences = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Countdown2027", "claude.txt");
        readonly Timer clock = new Timer();
        readonly LayeredSurface surface = new LayeredSurface();
        readonly Timer animation = new Timer { Interval = 15 };
        readonly Stopwatch elapsed = Stopwatch.StartNew();
        Face.Scene scene;
        long lastMotionMs = -1;
        Face.Tween details, tab, highlight;
        bool pendingLayout;
        readonly Timer drag = new Timer { Interval = 16 };
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
        readonly TimeSync sync = new TimeSync();
        readonly Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        Point position, anchor, grab, pressed;
        Size size;
        bool automatic = true, dark = true, motion = true;
        bool locked, alwaysOnTop, transparent, expanded, moved, showStatus, tracking;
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
            surface.Dispose();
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
            if (scene == null || !motion || !DesktopLayer.CanPaint(Handle, alwaysOnTop)) {
                ReleaseScene();
                return;
            }
            long frameMs = elapsed.ElapsedMilliseconds;
            if (pendingLayout && !details.Active(frameMs) && !tab.Active(frameMs)) {
                // Retire the full-size transition buffer only once, after the slide.
                RefreshFace();
                return;
            }
            bool hoverChanging = highlight.Active(frameMs);
            if (!pendingLayout && !hoverChanging && !scene.HasMotion(frameMs)) animation.Stop();
            if (!pendingLayout && !hoverChanging && !highlight.Active(lastMotionMs) &&
                scene.SameMotionFrame(lastMotionMs, frameMs)) return;
            if (pendingLayout && tracking && !drag.Enabled && !menu.Visible)
                UpdateHighlight(PointerAction(), frameMs);
            Repaint(frameMs);
        }

        Bitmap Frame(long ms)
        {
            return scene.Render(motion ? ms : -1, hover, details.Value(ms), tab.Value(ms), highlight.Value(ms));
        }

        void Repaint(long frameMs)
        {
            try {
                using (var frame = Frame(frameMs)) Paint(frame);
                lastMotionMs = frameMs;
            } catch (Win32Exception) {
                ReleaseScene();
                // Keep the last complete frame. Attach checks for a stale handle on retry.
            }
        }

        void RefreshFace()
        {
            clock.Stop();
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
                    bool open = expanded && !showStatus;
                    details.Target(open, sampleMs, motion ? (open ? 260 : 210) : 0);
                    tab.Target(showStatus, sampleMs, motion ? 195 : 0);
                    pendingLayout = details.Active(sampleMs) || tab.Active(sampleMs);
                    if (scene != null) scene.Dispose();
                    scene = new Face.Scene(new Usage(now, zone), scale, dark, transparent, expanded,
                                           sampleMs, showStatus, showStatus || tab.Active(sampleMs) ? ClockSummary() : "",
                                           details.Active(sampleMs), tab.Active(sampleMs));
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
                    lastMotionMs = elapsed.ElapsedMilliseconds;
                    UpdateHighlight(tracking && !drag.Enabled && !menu.Visible ? PointerAction() :
                                    Face.ShellAction.None, lastMotionMs);
                    using (var frame=Frame(lastMotionMs)) Paint(frame);
                    Place();
                    // Do not restart the frame timer every second. Its cadence is
                    // independent of wall-clock corrections and second boundaries.
                    animation.Enabled = motion && (pendingLayout || highlight.Active(lastMotionMs) ||
                                                   scene.HasMotion(lastMotionMs));
                } else ReleaseScene();
            } catch (Win32Exception) {
                // Explorer can disappear between locating the desktop and painting.
                ReleaseScene();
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
            IntPtr previous = Handle;
            bool ready = DesktopLayer.Attach(this, alwaysOnTop, automatic ? Screen.PrimaryScreen.WorkingArea.Location : anchor);
            if (previous != Handle) {
                drag.Stop();
                tracking = false;
            }
            return ready;
        }

        void Paint(Bitmap frame)
        {
            surface.Paint(Handle, frame);
        }

        void KeepOnScreen(Screen screen)
        {
            var area = screen.WorkingArea;
            position.X = Math.Max(area.Left, Math.Min(position.X, area.Right - size.Width));
            position.Y = Math.Max(area.Top, Math.Min(position.Y, area.Bottom - size.Height));
        }

        void Place()
        {
            surface.Place(Handle, GetParent(Handle), position);
        }

        Face.ShellAction ActionAt(Point local)
        {
            if (size.Width <= 0) return Face.ShellAction.None;
            float factor=Face.ShellWidth/(float)size.Width;
            float extra = (float)(Face.ShellExtra * details.Value(elapsed.ElapsedMilliseconds));
            return Face.HitShell(local.X*factor, local.Y*factor, extra, showStatus);
        }

        Face.ShellAction PointerAction()
        {
            var p=Cursor.Position;
            return ActionAt(new Point(p.X-position.X,p.Y-position.Y));
        }

        void UpdateHighlight(Face.ShellAction action, long now)
        {
            if (action != Face.ShellAction.None) {
                if (action != hover) highlight = new Face.Tween();
                hover = action;
            }
            highlight.Target(action != Face.ShellAction.None, now, motion ? 95 : 0);
        }

        void SetHover(Face.ShellAction action)
        {
            if ((highlight.Enabled ? hover : Face.ShellAction.None) == action) return;
            long now = elapsed.ElapsedMilliseconds;
            UpdateHighlight(action, now);
            if (scene == null || Handle == IntPtr.Zero) return;
            if (motion) animation.Start();
            else Repaint(now);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg) {
                case 0x0014: m.Result = (IntPtr)1; return; // WM_ERASEBKGND: all pixels come from the layered surface.
                case 0x0020: // WM_SETCURSOR: leave the desktop unactivated.
                    if (size.Width > 0) {
                        bool moving=drag.Enabled && moved;
                        bool title=Cursor.Position.Y-position.Y<Face.HeaderHeight*(float)size.Width/Face.ShellWidth;
                        Cursor.Current=!locked && (moving || title) ? Cursors.SizeAll :
                            PointerAction()!=Face.ShellAction.None ? Cursors.Hand : Cursors.Default;
                        m.Result=(IntPtr)1;
                        return;
                    }
                    break;
                case 0x0021: m.Result = (IntPtr)3; return; // MA_NOACTIVATE
                case 0x0200: // WM_MOUSEMOVE
                    if (!drag.Enabled && !menu.Visible) {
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
                    LayeredSurface.Raise(Handle, alwaysOnTop);
                    pressedAt = Environment.TickCount;
                    pressed = Cursor.Position;
                    moved = false;
                    grab = new Point(pressed.X - position.X, pressed.Y - position.Y);
                    SetCapture(Handle);
                    drag.Start();
                    return;
                case 0x0202: // WM_LBUTTONUP
                    if (drag.Enabled) DragToCursor(true);
                    return;
                case 0x0205: // WM_RBUTTONUP
                    if (!drag.Enabled) menu.Show(Cursor.Position);
                    return;
            }
            base.WndProc(ref m);
        }

        void DragToCursor(bool released)
        {
            // Keep tracking a locked press so a drag attempt cannot become a click.
            if (Handle == IntPtr.Zero) { drag.Stop(); return; }
            Point p = Cursor.Position;
            if (!moved) {
                Size threshold = SystemInformation.DragSize;
                moved = Math.Abs(p.X - pressed.X) >= Math.Max(4, threshold.Width) ||
                        Math.Abs(p.Y - pressed.Y) >= Math.Max(4, threshold.Height);
                if (moved) SetHover(Face.ShellAction.None);
            }
            Point next = new Point(p.X - grab.X, p.Y - grab.Y);
            if (!locked && moved && next != position) {
                automatic = false;
                position = next;
                KeepOnScreen(Screen.FromPoint(p));
                anchor = new Point(position.X + size.Width / 2, position.Y);
                Place();
            }
            if (released) {
                drag.Stop();
                if (GetCapture() == Handle) ReleaseCapture();
                if (moved) {
                    if (!locked) Save();
                } else if (unchecked((uint)(Environment.TickCount - pressedAt)) <= 500) ClickWidget();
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
            var pin = AddToggle("Lock position", delegate { locked = !locked; Save(); });
            var top = AddToggle("Always on top", delegate { alwaysOnTop = !alwaysOnTop; Changed(); });
            menu.Items.Add("Reset position", null, delegate { automatic = true; Changed(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Application.ExitThread(); });
            menu.Opening += delegate {
                details.Text = expanded && !showStatus ? "Hide details" : "Show details";
                ink.Checked = dark;
                clear.Checked = transparent;
                effects.Checked = motion;
                pin.Checked = locked;
                top.Checked = alwaysOnTop;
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
                if (data.Length != 8 && data.Length != 9) return;
                anchor = new Point(data[0], data[1]);
                automatic = data[2] != 0;
                if (data[3] == 80 || data[3] == 125) percent = data[3];
                dark = data[4] != 0;
                locked = data[5] != 0;
                transparent = data[6] != 0;
                motion = data[7] != 0;
                alwaysOnTop = data.Length == 9 && data[8] != 0;
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
              catch (FormatException) { } catch (OverflowException) { }
        }

        void Save()
        {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Preferences));
                var data = new[] { anchor.X, anchor.Y, automatic ? 1 : 0, percent,
                                   dark ? 1 : 0, locked ? 1 : 0, transparent ? 1 : 0, motion ? 1 : 0,
                                   alwaysOnTop ? 1 : 0 };
                File.WriteAllLines(Preferences, Array.ConvertAll(data, i => i.ToString()));
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseTracking { public int Size,Flags; public IntPtr Window; public int HoverTime; }
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref MouseTracking request);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetCapture();
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
}
