using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static partial class Face
{
    // Reversing an in-flight toggle starts at its current eased value, even
    // when an intervening clock tick rebuilt the underlying terminal scene.
    public struct Tween
    {
        long start;
        double from, duration;
        public bool Enabled { get; private set; }
        public bool Active(long ms) { return duration > 0 && ms < start + duration; }
        public double Value(long ms)
        {
            double end = Enabled ? 1 : 0;
            if (!Active(ms)) return end;
            double t = Math.Max(0, ms-start) / duration;
            return Math.Max(0, Math.Min(1, from + (end-from)*t*t*(3-2*t)));
        }
        public void Target(bool enable, long ms, int milliseconds)
        {
            if (enable == Enabled && milliseconds > 0) return;
            from = Value(ms);
            start = ms;
            Enabled = enable;
            duration = milliseconds * Math.Sqrt(enable ? 1-from : from);
        }
    }

    static Bitmap Asset(string name)
    {
        using (var stream = typeof(Face).Assembly.GetManifestResourceStream(name + ".png"))
        using (var image = Image.FromStream(stream)) return new Bitmap(image);
    }

    static Color Rgb(int value) { return Color.FromArgb(unchecked((int)0xff000000) | value); }

    static GraphicsPath Rounded(float x, float y, float w, float h, float radius)
    {
        float d = 2 * radius;
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // Build the terminal once per second. Animation frames reuse its pixels and glyphs.
    public sealed class Scene : IDisposable
    {
        readonly Bitmap backing, usagePanel, statusPanel;
        readonly float scale, caret;
        readonly bool dark, status;
        readonly Color ink, accent, highlight, hintInk, statusInk;
        readonly GraphicsPath[] label, marks;
        readonly GraphicsPath detailHint;
        readonly long targetFrameMs, walkDuration;
        readonly int extra;
        public readonly bool Arrived;
        public Size SurfaceSize { get { return backing.Size; } }

        public Scene(Usage u, double zoom, bool dark, bool clear, bool expanded, long animationOriginMs = 0,
                     bool showStatus = false, string clockState = "System time",
                     bool reserveDetails = false, bool blendTabs = false)
        {
            this.dark = dark;
            status = showStatus;
            scale = (float)zoom;
            Arrived = u.MsLeft == 0;
            // The status page only hides the extra rows. The host remembers the user's choice.
            if (showStatus) expanded = false;
            extra = expanded || reserveDetails ? ShellExtra : 0;
            targetFrameMs = animationOriginMs + u.MsLeft - u.MsSinceTarget;
            if (u.CalendarYear > 2026)
                walkDuration = u.YearDurationMs - NewYearShow.Duration - 10000;
            int height = ShellHeight + extra;
            backing = new Bitmap((int)Math.Round(ShellWidth * zoom), (int)Math.Round(height * zoom),
                                 PixelFormat.Format32bppPArgb);
            caret = CaretLeft(showStatus);
            ink = Rgb(dark ? 0xe3e3e5 : 0x141413);
            accent = Rgb(dark ? 0xe28b6a : 0xb64f2d);
            hintInk = clear ? Color.FromArgb(224, dark ? Color.White : ink) : Rgb(dark ? 0x9e9ea0 : 0x73726c);
            highlight = Rgb(dark ? 0xffbc99 : 0xa84221);
            statusInk = clear ? ink : Rgb(dark ? 0xbabac0 : 0x646469);
            if (!showStatus)
                detailHint = TerminalText.Glyph(expanded ? "(click to collapse)" : "(click to expand)",
                                                false, 12.5f, caret + 20, 192 + extra);
            using (var g = Graphics.FromImage(backing)) {
                Configure(g);
                if (clear) {
                    // Win32 passes clicks through zero-alpha pixels. Keep the
                    // gaps between letters and the title strip interactive.
                    using (var area = Rounded(.5f, .5f, ShellWidth-1, height-1, 10))
                    using (var hit = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillPath(hit, area);
                } else ShellBackground(g, Rgb(dark ? 0x1e1e1f : 0xfaf9f5), dark, height);
                Shell(g, u, ink, hintInk, accent, dark, clear, extra > 0, showStatus, clockState, blendTabs);
            }
            if (blendTabs) {
                usagePanel = PanelLayer(u, false, clockState);
                statusPanel = PanelLayer(u, true, clockState);
            }

            string title = ShellStatus(u);
            float step = TerminalText.Cell(StatusEm);
            float x = StatusRight - step * title.Length;
            string symbols = Arrived ? "✓" : "·✢✳✶✻✽";
            marks = new GraphicsPath[symbols.Length];
            for (int i = 0; i < marks.Length; i++)
                marks[i] = TerminalText.SymbolPath(symbols[i].ToString(), 16, x - 13, 188 + extra);
            label = new GraphicsPath[Arrived ? 0 : title.Length];
            for (int i = 0; i < label.Length; i++)
                if (title[i] != ' ')
                    label[i] = TerminalText.Glyph(title[i].ToString(), false, StatusEm, x + i * step, 193 + extra);
        }

        Bitmap PanelLayer(Usage usage, bool info, string state)
        {
            var panel = new Bitmap(backing.Width, backing.Height, backing.PixelFormat);
            using (var g = Graphics.FromImage(panel)) {
                Configure(g);
                Panel(g, usage, ink, hintInk, dark, extra > 0, info, state);
            }
            return panel;
        }

        // Keep the largest surface for the duration of the slide. Reveal rows
        // by clipping, and move the portrait and footer on whole device pixels.
        // SourceCopy also removes the old text on a transparent desktop.
        void DrawLayout(Graphics g, int hidden)
        {
            int cut = backing.Height - (int)Math.Round(58*scale) - hidden;
            int top = (int)Math.Round(51*scale);
            int left = (int)Math.Round(17*scale);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.SetClip(new Rectangle(0, 0, backing.Width, cut));
            g.DrawImageUnscaled(backing, 0, 0);
            g.SetClip(new Rectangle(left, top, (int)Math.Round(137*scale), cut-top));
            g.DrawImageUnscaled(backing, 0, -hidden/2);
            g.SetClip(new Rectangle(0, cut, backing.Width, backing.Height-cut-hidden));
            g.DrawImageUnscaled(backing, 0, -hidden);
            g.ResetClip();
            g.CompositingMode = CompositingMode.SourceOver;
        }

        // Slide only the data. Two translucent sets of glyphs on top of one
        // another would make labels shimmer, especially on a clear desktop.
        void DrawPanels(Graphics g, double tab, int hidden)
        {
            Bitmap active = tab < .5 ? usagePanel : statusPanel;
            int cut = active.Height - (int)Math.Round(58*scale) - hidden;
            int top = (int)Math.Round(80*scale);
            int left = (int)Math.Round(162*scale), width = (int)Math.Round(335*scale);
            int shift = (int)Math.Round(tab*width);
            g.SetClip(new Rectangle(0, 0, active.Width, top));
            g.DrawImageUnscaled(active, 0, 0);
            g.SetClip(new Rectangle(left, top, width, cut-top));
            if (shift < width) g.DrawImageUnscaled(usagePanel, shift, 0);
            if (shift > 0) g.DrawImageUnscaled(statusPanel, shift-width, 0);
            g.SetClip(new Rectangle(0, cut, active.Width, active.Height-cut-hidden));
            g.DrawImageUnscaled(active, 0, -hidden);
            g.ResetClip();
        }

        void Configure(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(scale, scale);
        }

        static Color Mix(Color a, Color b, double k)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k),
                                  (int)(a.B + (b.B - a.B) * k));
        }

        static int Bloom(long ms)
        {
            int phase = (int)(ms / 120 % 10);
            return Math.Min(phase, 10 - phase);
        }

        public bool HasMotion(long ms) { return !Arrived || ms - targetFrameMs < NewYearShow.Duration; }

        int PortraitFrame(long ms)
        {
            long delta = ms - targetFrameMs;
            // Start walking in the same centred pose where the jump landed.
            // Fit whole 26 s walks between the greeting and the last 10 s.
            if (walkDuration > 0 && delta < -10000)
                delta -= (delta + 10000) * (walkDuration % 26000) / walkDuration;
            return Clawd.Frame(Arrived ? delta : Math.Min(-1L, delta), ms >= 0);
        }

        public bool SameMotionFrame(long previous, long now)
        {
            if (previous < 0 || now < 0) return previous == now;
            if (Arrived && NewYearShow.Frame(previous-targetFrameMs) != NewYearShow.Frame(now-targetFrameMs))
                return false;
            if (PortraitFrame(previous) != PortraitFrame(now)) return false;
            return Arrived || (previous / 40 == now / 40 && previous / 500 == now / 500);
        }

        public Bitmap Render(long elapsedMs, ShellAction hover = ShellAction.None)
        {
            return Render(elapsedMs, hover, 1, status ? 1 : 0, 1);
        }

        public Bitmap Render(long elapsedMs, ShellAction hover, double reveal, double tab, double hoverOpacity)
        {
            int hidden = (int)Math.Round(extra * (1 - reveal) * scale);
            var frame = hidden == 0 ? (Bitmap)backing.Clone() :
                new Bitmap(backing.Width, backing.Height, backing.PixelFormat);
            bool moving = elapsedMs >= 0 && !Arrived;
            using (var g = Graphics.FromImage(frame))
            using (var brush = new SolidBrush(accent)) {
                if (hidden != 0) DrawLayout(g, hidden);
                if (usagePanel != null) DrawPanels(g, tab, hidden);
                g.TranslateTransform(0, -hidden/2);
                Configure(g);
                long age = elapsedMs - targetFrameMs;
                if (Arrived && elapsedMs >= 0 && NewYearShow.Frame(age) >= 0) {
                    var portrait = g.Save();
                    g.TranslateTransform(0, extra / 2);
                    NewYearShow.Draw(g, age, true, dark);
                    g.Restore(portrait);
                }
                // The clock and greeting must have switched before the jump can start.
                Clawd.Paint(g, PortraitFrame(elapsedMs), dark, extra / 2);
                g.TranslateTransform(0, hidden/2, MatrixOrder.Append);
                if (hover >= ShellAction.Status && hover <= ShellAction.Usage) {
                    brush.Color = Color.FromArgb((int)((dark ? 44 : 32)*hoverOpacity), Rgb(dark ? 0xb1b9f9 : 0x5059aa));
                    g.FillRectangle(brush, TabBox((int)hover - 1));
                }
                g.TranslateTransform(0, -hidden, MatrixOrder.Append);
                if (hover == ShellAction.ToggleDetails && detailHint != null && tab < .5 && hoverOpacity > 0) {
                    brush.Color = Color.FromArgb((int)(hintInk.A*hoverOpacity), hintInk);
                    g.FillPath(brush, detailHint);
                }
                if (moving) {
                    // Fade over four source frames on either side of the blink.
                    long phase = (elapsedMs + 250) % 1000 - 250;
                    double opacity = Math.Max(0, Math.Min(1, .5 + Math.Min(phase, 500-phase)/160.0));
                    brush.Color = Color.FromArgb((int)(ink.A*opacity*Math.Abs(1-2*tab)), ink);
                    g.FillRectangle(brush, status == (tab >= .5) ? caret : CaretLeft(!status), 180 + extra, 8, 15);
                }
                brush.Color = accent;
                g.FillPath(brush, marks[Arrived ? 0 : moving ? Bloom(elapsedMs) : 4]);
                const double radius = 3;
                double sweep = label.Length + radius - (elapsedMs / 200.0) % (label.Length + 2 * radius);
                for (int i = 0; i < label.Length; i++) {
                    if (label[i] == null) continue;
                    double distance = Math.Abs(i + .5 - sweep) / radius;
                    double glow = !moving || distance >= 1 ? 0 : .5 + .5 * Math.Cos(distance * Math.PI);
                    brush.Color = Mix(statusInk, highlight, glow);
                    g.FillPath(brush, label[i]);
                }
            }
            return frame;
        }

        public void Dispose()
        {
            foreach (var glyph in marks) glyph.Dispose();
            foreach (var glyph in label) if (glyph != null) glyph.Dispose();
            if (detailHint != null) detailHint.Dispose();
            if (usagePanel != null) usagePanel.Dispose();
            if (statusPanel != null) statusPanel.Dispose();
            backing.Dispose();
        }
    }
}
