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
        using (var instance = new System.Threading.Mutex(false, @"Local\Countdown2027.Codex", out first)) {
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
            "Countdown2027", "codex.txt");
        readonly Timer clock = new Timer();
        readonly LayeredSurface surface = new LayeredSurface();
        readonly Timer animation = new Timer { Interval = 15 };
        readonly Stopwatch elapsed = Stopwatch.StartNew();
        readonly Blossie mascot = new Blossie();
        long introAt, changedAt = -1000000, midnightAt = -1000000;
        long targetAt;
        Blossie.Pose lastPose;
        int lastBurst = -1;
        Bitmap background;
        Usage sample;
        float scale, progress, initial;
        int hover = -1;
        readonly Timer drag = new Timer { Interval = 16 };
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly ToolStripMenuItem status = new ToolStripMenuItem { Enabled = false };
        readonly TimeSync sync = new TimeSync();
        readonly Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        Point position, anchor, grab, pressed;
        Size size;
        bool automatic = true, dark = true, motion = true;
        bool locked, alwaysOnTop, chinese, expanded, moved, tracking;
        int percent = 100, pressedAt;
        volatile bool zoneChanged = true, resumed;
        TimeZoneInfo zone;
        long lastZoneCheck;

        public void Start()
        {
            Load();
            BuildMenu();
            tray.Icon = icon;
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            clock.Tick += delegate { RefreshFace(); };
            animation.Tick += delegate { Draw(false); };
            drag.Tick += delegate { DragToCursor((Control.MouseButtons & MouseButtons.Left) == 0); };
            SystemEvents.TimeChanged += TimeChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            sync.Refresh();
            mascot.Prepare(motion);
            introAt = motion ? elapsed.ElapsedMilliseconds : -1000000;
            RefreshFace();
        }

        public void Dispose()
        {
            SystemEvents.TimeChanged -= TimeChanged;
            SystemEvents.PowerModeChanged -= PowerChanged;
            clock.Dispose();
            if (background != null) background.Dispose();
            mascot.Dispose();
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

        void Draw(bool refresh)
        {
            if (sample == null || !DesktopLayer.CanPaint(Handle, alwaysOnTop)) {
                animation.Stop();
                return;
            }
            long ms = elapsed.ElapsedMilliseconds;
            long toggleAge = ms - changedAt;
            float p = motion ? Bubble.Progress(expanded, initial, toggleAge) : expanded ? 1 : 0;
            long celebration = !motion || sample.MsLeft > 0 ? -1 : ms - targetAt;
            int burst = NewYearShow.Frame(celebration);
            long pulse = !motion || !expanded ? -1 : sample.MsLeft == 0 ? celebration : ms - midnightAt;
            bool changed = progress != p || (pulse >= 0 && pulse <= 1100);
            var pose = Blossie.At(expanded, motion, ms-introAt, toggleAge, celebration, initial);
            // Sample the opening animation each tick, independent of the
            // 25 fps mascot. At rest only publish genuinely new frames.
            if (!refresh && !changed && background != null && burst == lastBurst &&
                pose.Track == lastPose.Track && pose.Index == lastPose.Index) return;
            progress = p;
            if (refresh || changed || background == null) {
                var next = Bubble.Background(sample, scale, p, dark, chinese, hover, pulse, expanded || p > 0);
                if (background != null) background.Dispose();
                background = next;
                size = Bubble.Extent(scale, p);
                var screen = automatic ? Screen.PrimaryScreen : Screen.FromPoint(anchor);
                if (automatic) {
                    // Reserve space to reveal the calendar without moving the mascot.
                    var area = screen.WorkingArea;
                    int margin = (int)Math.Round(48 * scale);
                    position = new Point(area.Right - margin - (int)(410*scale), area.Top + margin);
                } else position = anchor;
                KeepOnScreen(screen);
            }
            try {
                using (var frame = Bubble.Frame(background, mascot, pose, scale, celebration, dark)) Paint(frame);
                lastPose = pose;
                lastBurst = burst;
                if (refresh || changed) Place();
            } catch (Win32Exception) {
                animation.Stop();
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
            var next = new Usage(now, zone);
            bool newCalendar = sample == null || next.TargetYear != sample.TargetYear;
            if (newCalendar) tray.Text = "Countdown " + next.TargetYear + " · Codex Edition";
            try {
                if (Attach()) {
                    int dpi = (int)GetDpiForWindow(Handle);
                    scale = percent / 100f * (dpi == 0 ? 96 : dpi) / 96f;
                    if (newCalendar) {
                        midnightAt = -1000000;
                        hover = tracking && !drag.Enabled && !menu.Visible ? PointerDay(next) : -1;
                    } else if (next.DaysElapsed == sample.DaysElapsed + 1) {
                        midnightAt = sampleMs;
                    }
                    if (next.MsLeft == 0) {
                        if (sample == null) introAt = -1000000;
                        introAt = sampleMs - Blossie.IntroAfterHop(sampleMs - introAt, next.MsSinceTarget);
                    }
                    sample = next;
                    targetAt = sampleMs + next.MsLeft - next.MsSinceTarget;
                    Draw(true);
                    animation.Enabled = motion && Handle != IntPtr.Zero;
                }
            } catch (Win32Exception) {
                // Explorer may restart between locating the desktop and painting.
                animation.Stop();
            }
            if (menu.Visible) UpdateStatus();
            clock.Interval = next.NextRefreshMs(Now());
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

        bool IsBubble(Point point)
        {
            return scale > 0 && Bubble.Hit(point.X/scale - Bubble.Pad, point.Y/scale - Bubble.Pad, progress);
        }

        Point Pointer()
        {
            var p = Cursor.Position;
            return new Point(p.X-position.X, p.Y-position.Y);
        }

        int PointerDay(Usage calendar)
        {
            if (calendar == null || progress != 1 || scale <= 0) return -1;
            var pt = Pointer();
            return Bubble.DayAt(calendar, pt.X/scale - Bubble.Pad, pt.Y/scale - Bubble.Pad);
        }

        void SetHover(int day)
        {
            if (hover == day) return;
            hover = day;
            Draw(true);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg) {
                case 0x0014: m.Result = (IntPtr)1; return; // WM_ERASEBKGND: all pixels come from the layered surface.
                case 0x0020: // WM_SETCURSOR: leave the desktop unactivated.
                    if (size.Width > 0) {
                        bool moving=drag.Enabled && moved;
                        Cursor.Current = !locked && moving ? Cursors.SizeAll :
                            IsBubble(Pointer()) ? Cursors.Hand : locked ? Cursors.Default : Cursors.SizeAll;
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
                        SetHover(PointerDay(sample));
                    }
                    return;
                case 0x02A3: // WM_MOUSELEAVE
                    tracking=false;
                    SetHover(-1);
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
                if (moved) SetHover(-1);
            }
            Point next = new Point(p.X - grab.X, p.Y - grab.Y);
            if (!locked && moved && next != position) {
                automatic = false;
                position = next;
                KeepOnScreen(Screen.FromPoint(p));
                anchor = position;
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
            if (IsBubble(grab)) ToggleDetails();
        }

        void ToggleDetails()
        {
            expanded = !expanded;
            hover = -1;
            initial = progress;
            introAt = -1000000;
            changedAt = elapsed.ElapsedMilliseconds;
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
            var calibrate = menu.Items.Add("Sync now", null, delegate { sync.Refresh(); RefreshFace(); });
            menu.Items.Add(new ToolStripSeparator());
            var details = menu.Items.Add("Show calendar", null, delegate { ToggleDetails(); });
            var zoom = new ToolStripMenuItem("Scale");
            foreach (int factor in new[] { 80, 100, 125 }) {
                var item = new ToolStripMenuItem(factor + "%");
                item.Click += delegate { percent = factor; Changed(); };
                menu.Opening += delegate { item.Checked = percent == factor; };
                zoom.DropDownItems.Add(item);
            }
            menu.Items.Add(zoom);
            var ink = AddToggle("Dark mode", delegate { dark = !dark; Changed(); });
            var language = AddToggle("中文", delegate { chinese = !chinese; Changed(); });
            var effects = AddToggle("Animations", delegate {
                motion = !motion;
                introAt = changedAt = -1000000;
                Changed();
            });
            var replay = menu.Items.Add("Replay intro", null, delegate {
                motion = true;
                introAt = elapsed.ElapsedMilliseconds;
                Changed();
            });
            var pin = AddToggle("Lock position", delegate { locked = !locked; Save(); });
            var top = AddToggle("Always on top", delegate { alwaysOnTop = !alwaysOnTop; Changed(); });
            var reset = menu.Items.Add("Reset position", null, delegate { automatic = true; Changed(); });
            menu.Items.Add(new ToolStripSeparator());
            var quit = menu.Items.Add("Exit", null, delegate { Application.ExitThread(); });
            menu.Opening += delegate {
                calibrate.Text = chinese ? "立即校时" : "Sync now";
                details.Text = chinese ? (expanded ? "收起年历" : "展开年历") :
                    (expanded ? "Hide calendar" : "Show calendar");
                zoom.Text = chinese ? "缩放" : "Scale";
                ink.Text = chinese ? "深色模式" : "Dark mode";
                language.Text = chinese ? "English" : "中文";
                replay.Text = chinese ? "重播片头" : "Replay intro";
                effects.Text = chinese ? "动画" : "Animations";
                pin.Text = chinese ? "锁定位置" : "Lock position";
                top.Text = chinese ? "始终置顶" : "Always on top";
                reset.Text = chinese ? "重置位置" : "Reset position";
                quit.Text = chinese ? "退出" : "Exit";
                ink.Checked = dark;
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
            if (state=="syncing") return chinese ? "正在校时…" : "Syncing…";
            if (last==0) return chinese ? (state=="offline" ? "离线 · 系统时间" : "系统时间") :
                (state=="offline" ? "Offline · system time" : "System time");
            string stamp=DateTimeOffset.FromUnixTimeMilliseconds(last).ToLocalTime()
                .ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
            if (chinese) return (state=="offline" ? "离线 · 上次校时 " : "上次校时 ")+stamp;
            return (state=="offline" ? "Offline · last sync " : "Synced at ")+stamp;
        }

        void UpdateStatus()
        {
            status.Text = Handle == IntPtr.Zero ? (chinese ? "正在连接桌面…" : "Connecting to desktop…") :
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
                chinese = data[6] != 0;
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
                                   dark ? 1 : 0, locked ? 1 : 0, chinese ? 1 : 0, motion ? 1 : 0,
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
