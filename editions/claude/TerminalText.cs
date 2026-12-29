using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

static class TerminalText
{
    // Optional personal builds can embed two private faces. Each weight gets
    // its own collection so GDI+ keeps the native outlines distinct.
    sealed class PrivateFace : IDisposable
    {
        readonly PrivateFontCollection collection = new PrivateFontCollection();
        readonly IntPtr buffer;
        public readonly FontFamily Family;

        public PrivateFace(string resource)
        {
            using (var stream = typeof(TerminalText).Assembly.GetManifestResourceStream(resource))
            using (var reader = new BinaryReader(stream)) {
                int length = checked((int)stream.Length);
                buffer = Marshal.AllocCoTaskMem(length);
                Marshal.Copy(reader.ReadBytes(length), 0, buffer, length);
                collection.AddMemoryFont(buffer, length);
            }
            Family = collection.Families[0];
        }

        public void Dispose()
        {
            Family.Dispose();
            collection.Dispose();
            Marshal.FreeCoTaskMem(buffer);
        }
    }

    static readonly FontFamily regular, heading, symbols;
    static readonly FontStyle headingStyle;
    static readonly float widthScale = 1;

    static TerminalText()
    {
        if (typeof(TerminalText).Assembly.GetManifestResourceInfo("AnthropicMono.ttf") != null) {
            var normal = new PrivateFace("AnthropicMono.ttf");
            var bold = new PrivateFace("AnthropicMono600.ttf");
            regular = symbols = normal.Family;
            heading = bold.Family;
            AppDomain.CurrentDomain.ProcessExit += delegate { normal.Dispose(); bold.Dispose(); };
        } else {
            try {
                regular = new FontFamily("Cascadia Mono");
                widthScale = .6f * 2048 / 1200;
            } catch (ArgumentException) {
                regular = new FontFamily("Consolas");
                widthScale = .6f * 2048 / 1126;
            }
            heading = regular;
            headingStyle = regular.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
            symbols = new FontFamily("Segoe UI Symbol");
            AppDomain.CurrentDomain.ProcessExit += delegate { regular.Dispose(); symbols.Dispose(); };
        }
    }

    public static float Cell(float em) { return em * .6f; }

    public static GraphicsPath Glyph(string text, bool bold, float em, float x, float baseline)
    {
        FontFamily family = bold ? heading : regular;
        FontStyle style = bold ? headingStyle : FontStyle.Regular;
        var path = new GraphicsPath(FillMode.Winding);
        float ascent = em * family.GetCellAscent(style) / family.GetEmHeight(style);
        using (var format = StringFormat.GenericTypographic)
            path.AddString(text, family, (int)style, em, new PointF(0, baseline - ascent), format);
        using (var transform = new Matrix(widthScale, 0, 0, 1, x, 0))
            path.Transform(transform);
        return path;
    }

    public static GraphicsPath SymbolPath(string text, float em, float x, float y)
    {
        var path = new GraphicsPath(FillMode.Winding);
        using (var format = StringFormat.GenericTypographic)
            path.AddString(text, symbols, 0, em, PointF.Empty, format);
        var box = path.GetBounds();
        using (var shift = new Matrix(1, 0, 0, 1, x - box.Left - box.Width / 2, y - box.Top - box.Height / 2))
            path.Transform(shift);
        return path;
    }

    public static void Symbol(Graphics g, Color ink, string text, float x, float y, float em)
    {
        using (var brush = new SolidBrush(ink))
        using (var path = SymbolPath(text, em, x, y)) g.FillPath(brush, path);
    }

    public static void Line(Graphics g, Color ink, string text, float x, float baseline, float em,
                            bool bold = false, bool right = false)
    {
        using (var brush = new SolidBrush(ink))
        using (var path = Glyph(text, bold, em, x, baseline)) {
            if (right) {
                using (var shift = new Matrix(1, 0, 0, 1, x - path.GetBounds().Right, 0))
                    path.Transform(shift);
            }
            g.FillPath(brush, path);
        }
    }
}
