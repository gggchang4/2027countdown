using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Both widgets sample the same one-shot sequence from local midnight.
// A missed frame, a clock refresh or opening a panel never restarts it.
internal static class NewYearShow
{
    internal const int Duration = 3200;
    internal const string Greeting = "Happy New Year!";

    internal static int Frame(long age)
    {
        return age >= 0 && age < Duration ? (int)(age / 40) : -1;
    }

    static readonly int[] Starts = { 0, 530, 1350, 1850 };
    static readonly Color[] TerminalNight = Palette(0xffa37d, 0xb1b9f9, 0xffd575);
    static readonly Color[] TerminalDay = Palette(0xc9512a, 0x6355c7, 0xc17e16);
    static readonly Color[] BubbleNight = Palette(0x65b5ff, 0xffd575, 0xabcfff);
    static readonly Color[] BubbleDay = Palette(0x278bff, 0xe6a72a, 0x68bbf9);

    static Color[] Palette(params int[] rgb)
    {
        return Array.ConvertAll(rgb, value => Color.FromArgb(255, Color.FromArgb(value)));
    }

    // Compact four-point star for the year label. Keep the terminal version
    // on a square pixel grid and the speech bubble version softly tapered.
    internal static void Star(Graphics g, Color color, float x, float y, bool pixel)
    {
        using (var brush = new SolidBrush(color)) {
            if (pixel) {
                g.FillRectangle(brush, x-4, y-1, 8, 2);
                g.FillRectangle(brush, x-1, y-4, 2, 8);
                g.FillRectangle(brush, x-2, y-2, 4, 4);
            } else {
                g.FillPolygon(brush, new[] {
                    new PointF(x,y-6), new PointF(x+1.8f,y-1.8f), new PointF(x+6,y), new PointF(x+1.8f,y+1.8f),
                    new PointF(x,y+6), new PointF(x-1.8f,y+1.8f), new PointF(x-6,y), new PointF(x-1.8f,y-1.8f)
                });
            }
        }
    }

    // Coordinates are relative to the portrait. Each burst opens quickly,
    // then its sparks arc down and fade, with no random changes between frames.
    internal static void Draw(Graphics g, long age, bool pixel, bool dark)
    {
        if (Frame(age) < 0) return;
        var colors = pixel ? (dark ? TerminalNight : TerminalDay) : (dark ? BubbleNight : BubbleDay);
        var state = g.Save();
        g.SmoothingMode = pixel ? SmoothingMode.None : SmoothingMode.AntiAlias;
        g.SetClip(pixel ? new Rectangle(18, 70, 130, 61) : new Rectangle(0, 0, 96, 96));
        using (var brush = new SolidBrush(colors[0])) {
            for (int n = 0; n < Starts.Length; n++) {
                int ms = (int)age - Starts[n];
                if (ms < 0 || ms >= 1350) continue;
                float cx = (n & 1) == 0 ? (pixel ? 37 : 15) : (pixel ? 129 : 81);
                float cy = n < 2 ? (pixel ? 91 : 19) : (pixel ? 110 : 75);
                if (ms < 220)
                    Star(g, Color.FromArgb(255 - ms * 255 / 220, colors[2]), cx, cy, pixel);
                for (int i = 0; i < 14; i++) {
                    double u = ms / (950.0 + 100 * ((i*3+n)%5));
                    if (u >= 1) continue;
                    double angle = i*Math.PI/7 + n*.61;
                    double radius = (pixel ? 17 : 14) * (1 - Math.Pow(1-u, 4)) * (i%2 == 0 ? 1 : .68);
                    float x = cx + (float)(radius*Math.Cos(angle));
                    float y = cy + (float)(radius*Math.Sin(angle) + 10*u*u);
                    brush.Color = Color.FromArgb((int)(255*(1-u*u)), colors[(i+n)%3]);
                    if (pixel) {
                        int side = u > .73 ? 1 : 2;
                        g.FillRectangle(brush, (int)Math.Round(x)-1, (int)Math.Round(y)-1, side, side);
                    } else {
                        float radiusPx = (float)(1.55 - .7*u);
                        g.FillEllipse(brush, x-radiusPx, y-radiusPx, 2*radiusPx, 2*radiusPx);
                    }
                }
                // A second, slower trail of tumbling confetti follows the sparks.
                double p = ms / 1350.0;
                int alpha = (int)(255 * Math.Min(1, Math.Min(p*6, (1-p)*3)));
                for (int i = 0; i < 5; i++) {
                    double phase = i*2.4 + n;
                    float x = cx + (float)((i-2)*(pixel?6.5:5)*Math.Min(1,p*4) + 2*Math.Sin(phase+p*7));
                    float y = cy + (float)(p*p*(n<2?30:18) - Math.Sin(p*Math.PI)*(7+5*Math.Cos(phase)));
                    brush.Color = Color.FromArgb(alpha, colors[(i+n)%3]);
                    if (pixel) g.FillRectangle(brush, (int)Math.Round(x), (int)Math.Round(y), 2, 3);
                    else {
                        var piece = g.Save();
                        g.TranslateTransform(x, y);
                        g.RotateTransform((float)((phase+p*8)*180/Math.PI));
                        g.FillRectangle(brush, -.8f, -1.6f, 1.6f, 3.2f);
                        g.Restore(piece);
                    }
                }
            }
        }
        g.Restore(state);
    }
}
