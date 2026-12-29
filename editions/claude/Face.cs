using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static partial class Face
{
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
        readonly Bitmap backing;
        readonly float scale, caret;
        readonly bool dark;
        readonly Color ink, accent, highlight, hintInk, statusInk;
        readonly GraphicsPath[] label, marks;
        readonly GraphicsPath detailHint;
        readonly long targetFrameMs;
        readonly int extra;
        public readonly bool Arrived;
        public Size SurfaceSize { get { return backing.Size; } }

        public Scene(Usage u, double zoom, bool dark, bool clear, bool expanded, long animationOriginMs = 0,
                     bool showStatus = false, string clockState = "System time")
        {
            this.dark = dark;
            scale = (float)zoom;
            Arrived = u.MsLeft == 0;
            // The status page only hides the extra rows. The host remembers the user's choice.
            if (showStatus) expanded = false;
            extra = expanded ? ShellExtra : 0;
            targetFrameMs = animationOriginMs + u.MsLeft - u.MsSinceTarget;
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
                if (!clear) ShellBackground(g, Rgb(dark ? 0x1e1e1f : 0xfaf9f5), dark, height);
                Shell(g, u, ink, hintInk, accent, dark, clear, expanded, showStatus, clockState);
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

        public bool HasMotion(long ms) { return !Arrived || ms - targetFrameMs < 1750; }

        public bool SameMotionFrame(long previous, long now)
        {
            if (previous < 0 || now < 0) return previous == now;
            if (Clawd.Frame(previous - targetFrameMs, true) != Clawd.Frame(now - targetFrameMs, true)) return false;
            return Arrived || (previous / 40 == now / 40 && previous / 500 == now / 500);
        }

        public Bitmap Render(long elapsedMs, ShellAction hover = ShellAction.None)
        {
            var frame = (Bitmap)backing.Clone();
            bool moving = elapsedMs >= 0 && !Arrived;
            using (var g = Graphics.FromImage(frame))
            using (var brush = new SolidBrush(accent)) {
                Configure(g);
                Clawd.Paint(g, Clawd.Frame(elapsedMs - targetFrameMs, elapsedMs >= 0), dark, extra / 2);
                if (hover == ShellAction.ToggleDetails && detailHint != null) {
                    brush.Color = hintInk;
                    g.FillPath(brush, detailHint);
                } else if (hover >= ShellAction.Status && hover <= ShellAction.Usage) {
                    brush.Color = Color.FromArgb(dark ? 44 : 32, Rgb(dark ? 0xb1b9f9 : 0x5059aa));
                    g.FillRectangle(brush, TabBox((int)hover - 1));
                }
                if (moving && elapsedMs % 1000 < 500) {
                    brush.Color = ink;
                    g.FillRectangle(brush, caret, 180 + extra, 8, 15);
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
            backing.Dispose();
        }
    }
}
