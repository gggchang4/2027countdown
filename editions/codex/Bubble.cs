using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

static class Bubble
{
    public const int Pad = 16;
    const int Left = 82, GridX = Left + 16, GridY = 104;
    static readonly string[] Months = "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec".Split(' ');
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Clock(Usage usage, bool zh)
    {
        var r = new Remaining(usage.MsLeft);
        string days = r.Days == 0 ? "" : r.Days.ToString(Invariant) + (zh ? " 天 " : "d ");
        return days + string.Format(Invariant, "{0:00}:{1:00}:{2:00}", r.Hours, r.Minutes, r.Seconds);
    }

    public static string Percent(Usage usage)
    {
        if (usage.MsLeft == 0) return "0.00%";
        string left = ((1 - usage.Annual) * 100).ToString("F2", Invariant);
        if (usage.Annual > 0 && left == "100.00") return ">99.99%";
        return left == "0.00" ? "<0.01%" : left + "%";
    }

    public static float Progress(bool expanded, float initial, long age)
    {
        double u = Math.Min(1, Math.Max(0, age / (expanded ? 355.0 : 260.0)));
        return (float)(expanded ? 1 - (1-initial) * Math.Pow(1-u, 4) : initial * (1-u*u*(3-2*u)));
    }

    static float Width(float p) { return 296 - 82 * (float)Math.Pow(1-p, 1.45); }

    public static bool Hit(float x, float y, float p)
    {
        return x >= Left - 6 && x < Left + Width(p) && y >= 1 && y < 67 + p*104;
    }

    // A leap year starting on Sunday needs the Monday in a 54th column.
    // Center that wider grid without scaling the tiles or the bubble.
    static int GridStart(Usage usage)
    {
        return usage.FirstWeekday + usage.DaysInYear > 53*7 ? GridX - 2 : GridX;
    }

    static Point Cell(Usage usage, int day)
    {
        int index = usage.FirstWeekday + day;
        return new Point(GridStart(usage) + index/7*5, GridY + index%7*5);
    }

    public static int DayAt(Usage usage, float x, float y)
    {
        int start = GridStart(usage);
        if (x < start || y < GridY || x >= start + 270 || y >= GridY + 35) return -1;
        int day = (int)((x-start)/5)*7 + (int)((y-GridY)/5) - usage.FirstWeekday;
        return day >= 0 && day < usage.DaysInYear ? day : -1;
    }

    static Color Rgb(int color) { return Color.FromArgb(unchecked((int)0xff000000) | color); }

    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        float d = r*2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x+w-d, y, d, d, 270, 90);
        path.AddArc(x+w-d, y+h-d, d, d, 0, 90);
        path.AddArc(x, y+h-d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    static void Label(Graphics g, string text, float x, float centerY, Font font, Color ink, bool right = false)
    {
        using (var f = StringFormat.GenericTypographic)
        using (var brush = new SolidBrush(ink)) {
            f.Alignment = right ? StringAlignment.Far : StringAlignment.Near;
            f.LineAlignment = StringAlignment.Center;
            f.FormatFlags |= StringFormatFlags.NoWrap;
            g.DrawString(text, font, brush, new PointF(x, centerY), f);
        }
    }

    static Font Typeface(float px, bool zh, bool medium)
    {
        string face = zh ? "Microsoft YaHei UI" : medium ? "Segoe UI Semibold" : "Segoe UI";
        return new Font(face, px, FontStyle.Regular, GraphicsUnit.Pixel);
    }

    // Only the mascot changes between adjacent frames except when the bubble opens,
    // a midnight pulse runs, or the pointer moves to a different day.
    public static Size Extent(float scale, float p)
    {
        return new Size((int)Math.Ceiling((Left + Width(p) + 2*Pad)*scale),
                        (int)Math.Ceiling((Math.Max(82, 67+104*p) + 2*Pad)*scale));
    }

    public static Bitmap Background(Usage usage, float scale, float p, bool dark, bool zh, int hover, long pulse,
                                    bool reserveCalendar = false)
    {
        // Reveal the calendar inside a stable transparent surface. Resizing a
        // layered child on every tick can expose the wallpaper for one frame.
        Size extent = Extent(scale, reserveCalendar ? 1 : p);
        var bmp = new Bitmap(extent.Width, extent.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp)) {
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(Pad, Pad);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float width = Width(p), height = 66 + 104*p, right = Left + width - 14;
            var bg = Rgb(dark ? 0x282828 : 0xffffff);
            var fg = Rgb(dark ? 0xdfdfdf : 0x1a1c1f);
            var sub = Rgb(dark ? 0xbfbfbf : 0x5f6062);
            var hint = Rgb(dark ? 0x939393 : 0x8c8e8f);
            for (int i = 12; i >= 1; i--) {
                using (var shadow = Round(Left-i, 2-i*.60f, width+2*i, height+i*1.7f, 17+i))
                using (var shade = new SolidBrush(Color.FromArgb((dark ? 13 : 8)*(13-i)/12, 18,36,66)))
                    g.FillPath(shade, shadow);
            }
            using (var body = Round(Left, 1, width, height, 17))
            using (var surface = new SolidBrush(bg))
            using (var outline = new Pen(Color.FromArgb(16, dark ? Color.White : Color.Black), .75f)) {
                g.FillPath(surface, body);
                g.DrawPath(outline, body);
                g.FillPolygon(surface, new[] { new Point(Left-6,34), new Point(Left+2,26), new Point(Left+2,42) });
                g.SetClip(body);
            }
            using (var small = Typeface(13, zh, false))
            using (var big = Typeface(18, zh, true)) {
                bool done = usage.MsLeft == 0;
                string title = (done ? "" : zh ? "距离 " : "Until ") + usage.TargetYear.ToString(Invariant);
                string left = zh ? "剩余 " + Percent(usage) : Percent(usage) + " left";
                Label(g, title, Left+15, 20, small, sub);
                if (done) NewYearShow.Star(g, Rgb(dark ? 0x75c5ff : 0x1888ed), Left+53, 20, false);
                Label(g, left, right, 20, small, fg, true);
                Label(g, done ? (zh ? "新年快乐！" : NewYearShow.Greeting) : Clock(usage, zh), Left+15, 44, big, fg);
                float center;
                using (var f = StringFormat.GenericTypographic)
                    center = right - g.MeasureString(left, small, 500, f).Width - 13;
                using (var pen = new Pen(hint, 1.12f))
                    g.DrawEllipse(pen, center-5.8f, 14.2f, 11.6f, 11.6f);
                if (usage.MsLeft > 0)
                    using (var ink = new SolidBrush(fg))
                        g.FillPie(ink, center-4.2f, 15.8f, 8.4f, 8.4f, -90, (float)(360*(1-usage.Annual)));
                var state = g.Save();
                g.TranslateTransform(right-8, 44);
                g.RotateTransform(90*p);
                using (var pen = new Pen(p > .5 ? fg : hint, 1.3f)) {
                    pen.LineJoin = LineJoin.Round;
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new[] { new PointF(-1.6f,-3.6f), new PointF(2,0), new PointF(-1.6f,3.6f) });
                }
                g.Restore(state);
            }
            if (p > .33f)
                Calendar(g, usage, dark, zh, fg, sub, bg, hover, pulse, Math.Min(1, (p-.33f)/.67f));
        }
        return bmp;
    }

    static void Calendar(Graphics g, Usage usage, bool dark, bool zh, Color fg, Color sub, Color bg,
                         int hover, long pulse, float visibility)
    {
        int count = usage.DaysElapsed;
        g.TranslateTransform(0, -5*(1-visibility));
        int alpha = (int)Math.Round(visibility*255);
        using (var line = new Pen(Color.FromArgb((int)(21*visibility), dark ? Color.White : Color.Black)))
            g.DrawLine(line, GridX-1, 67, GridX+265, 67);
        string title = usage.CalendarYear.ToString(Invariant);
        string total = count + " / " + usage.DaysInYear;
        string status = zh ? "已过 " + total + " 天" : total + " days elapsed";
        bool hovering = hover >= 0 && hover < usage.DaysInYear;
        if (hovering) {
            var date = new DateTime(usage.CalendarYear,1,1).AddDays(hover);
            title = zh ? date.Month + "月" + date.Day + "日" : Months[date.Month-1] + " " + date.Day;
            status = hover < count ? (zh ? "已过" : "Past") : hover == count ? (zh ? "今天" : "Today") : (zh ? "未来" : "Ahead");
        }
        using (var caption = Typeface(12, zh, false))
        using (var month = Typeface(10, zh, false)) {
            Label(g, title, GridX, 86, caption, Color.FromArgb(alpha, fg));
            Label(g, status, GridX+264, 86, caption, Color.FromArgb(alpha, sub), true);
            for (int i=0; i<12; i++) {
                string name = zh ? (i+1)+"月" : Months[i];
                Label(g, name, GridX + 22.3f*i, 150, month, Color.FromArgb(alpha, sub));
            }
        }
        using (var past = new SolidBrush(Color.FromArgb(alpha, Rgb(dark ? 0x65b5ff : 0x339cff))))
        using (var future = new SolidBrush(Color.FromArgb(alpha, Rgb(dark ? 0x494949 : 0xe3e7ec))))
        using (var today = new SolidBrush(Color.FromArgb(alpha, fg)))
        using (var tile = Round(0,0,4,4,1.1f)) {
            for (int day=0; day<usage.DaysInYear; day++) {
                Point tileOrigin = Cell(usage, day);
                g.TranslateTransform(tileOrigin.X, tileOrigin.Y);
                g.FillPath(day < count ? past : day == count ? today : future, tile);
                g.TranslateTransform(-tileOrigin.X, -tileOrigin.Y);
            }
        }
        if (count < usage.DaysInYear) Highlight(g, Cell(usage, count), Color.FromArgb(alpha, fg), bg);
        if (hovering) Highlight(g, Cell(usage, hover), Color.FromArgb(alpha, fg), bg);
        if (pulse >= 0 && pulse < 950 && count > 0) {
            float radius = 3 + 7 * pulse/950f;
            Point last = Cell(usage, count - 1);
            using (var pen = new Pen(Color.FromArgb((int)(alpha*(1 - pulse/950f)), Rgb(dark ? 0xacd9ff : 0x0285ff))))
                g.DrawEllipse(pen, last.X+2-radius, last.Y+2-radius, 2*radius, 2*radius);
        }
    }

    static void Highlight(Graphics g, Point cell, Color ink, Color bg)
    {
        using (var border = Round(cell.X-1.3f,cell.Y-1.3f,6.6f,6.6f,2.3f))
        using (var gap = new Pen(bg, 2))
        using (var line = new Pen(ink, 1)) {
            g.DrawPath(gap, border);
            g.DrawPath(line, border);
        }
    }

    public static Bitmap Frame(Bitmap background, Blossie animator, Blossie.Pose pose, float scale,
                               long celebrationAge = -1, bool dark = true)
    {
        var frame = (Bitmap)background.Clone();
        using (var g = Graphics.FromImage(frame)) {
            if (NewYearShow.Frame(celebrationAge) >= 0) {
                var portrait = g.Save();
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(Pad-14, Pad-14);
                NewYearShow.Draw(g, celebrationAge, false, dark);
                g.Restore(portrait);
            }
            animator.Draw(g, pose, scale);
        }
        return frame;
    }
}
