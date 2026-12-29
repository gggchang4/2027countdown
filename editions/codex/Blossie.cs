using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Timings are sampled from a monotonic clock, not the number of WM_TIMER messages.
sealed class Blossie : IDisposable
{
    public enum Clip { Intro, Idle, Watching, Open, Close, Hop }
    static readonly int[] Counts = { 95, 185, 185, 10, 8, 16 };
    const int Tile = 192, Columns = 10;

    public struct Pose
    {
        public readonly Clip Track;
        public readonly int Index;
        public Pose(Clip track, long ms)
        {
            Track = track;
            Index = (int)(Math.Max(0, ms) / 40 % Counts[(int)track]);
        }
    }

    // Loading all animations at once would occupy more than 70 MiB uncompressed.
    Clip current;
    Bitmap atlas;
    public void Dispose()
    {
        if (atlas != null) atlas.Dispose();
        atlas = null;
    }

    public static int Duration(Clip track) { return 40 * Counts[(int)track]; }

    public static Pose At(bool expanded, bool motion, long introAge, long toggleAge, long newYearAge)
    {
        Clip loop = expanded ? Clip.Watching : Clip.Idle;
        Clip turn = expanded ? Clip.Open : Clip.Close;
        if (!motion) return new Pose(loop, 0);
        if (newYearAge >= 0 && newYearAge < Duration(Clip.Hop)) return new Pose(Clip.Hop, newYearAge);
        if (introAge < Duration(Clip.Intro)) return new Pose(Clip.Intro, introAge);
        if (toggleAge < Duration(turn)) return new Pose(turn, toggleAge);
        long loopAge = Math.Min(introAge - Duration(Clip.Intro), toggleAge - Duration(turn));
        if (newYearAge >= 0) loopAge = Math.Min(loopAge, newYearAge - Duration(Clip.Hop));
        return new Pose(loop, loopAge);
    }

    void Load(Clip track)
    {
        if (atlas != null && current == track) return;
        Dispose();
        current = track;
        string name = track + ".png";
        using (var stream = typeof(Blossie).Assembly.GetManifestResourceStream(name))
        using (var source = new Bitmap(stream)) {
            if (source.Width != Tile * Columns || source.Height < Tile * ((Counts[(int)track]+9)/Columns))
                throw new InvalidDataException(name);
            atlas = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(atlas)) {
                g.CompositingMode = CompositingMode.SourceCopy;
                // Ignore the PNG density metadata. Tile coordinates are always pixels.
                var full = new Rectangle(0, 0, source.Width, source.Height);
                g.DrawImage(source, full, full, GraphicsUnit.Pixel);
            }
        }
    }

    public void Draw(Graphics g, Pose pose, float scale)
    {
        Load(pose.Track);
        int n = pose.Index;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        float p = scale * (Bubble.Pad - 14);
        g.DrawImage(atlas, new RectangleF(p, p, 96 * scale, 96 * scale),
                    new RectangleF(n % Columns * Tile, n / Columns * Tile, Tile, Tile), GraphicsUnit.Pixel);
    }
}
