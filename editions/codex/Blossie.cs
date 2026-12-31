using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;

// Timings are sampled from a monotonic clock, not the number of WM_TIMER messages.
sealed class Blossie : IDisposable
{
    public enum Clip { Intro, Idle, Watching, Open, Close, Hop }
    static readonly int[] Counts = { 95, 185, 185, 10, 8, 16 };
    const int Tile = 192, Columns = 10;
    // Match Clawd's takeoff, peak and landing without resampling the artwork.
    const int HopDelay = 330;
    static int FrameMs(Clip track) { return track == Clip.Hop ? 50 : 40; }

    public struct Pose
    {
        public readonly Clip Track;
        public readonly int Index;
        public readonly Clip? Next;
        public Pose(Clip track, long ms, Clip? next = null)
        {
            Track = track;
            Index = (int)(Math.Max(0, ms) / FrameMs(track) % Counts[(int)track]);
            Next = next;
        }
    }

    // Keep only the short actions resident. One long sheet is in use and at
    // most one is being decoded. Only the UI thread ever draws a completed sheet.
    readonly Bitmap[] actions = new Bitmap[Counts.Length];
    Bitmap atlas;
    Clip current, requested;
    Task<Bitmap> pending;
    bool live;

    public void Prepare(bool motion)
    {
        if (live) return;
        foreach (var clip in new[] { Clip.Open, Clip.Close, Clip.Hop })
            actions[(int)clip] = Decode(clip);
        if (motion) Replace(Clip.Intro, Decode(Clip.Intro));
        live = true;
    }

    static void Discard(Task<Bitmap> task)
    {
        if (task.IsFaulted) System.Diagnostics.Trace.TraceError(task.Exception.ToString());
        else if (!task.IsCanceled) task.Result.Dispose();
    }

    public void Dispose()
    {
        for (int i = 0; i < actions.Length; i++) {
            if (actions[i] != null) actions[i].Dispose();
            actions[i] = null;
        }
        if (pending != null) {
            pending.ContinueWith(Discard, TaskScheduler.Default);
            pending = null;
        }
        if (atlas != null) atlas.Dispose();
        atlas = null;
    }

    public static int Duration(Clip track) { return FrameMs(track) * Counts[(int)track]; }

    static int Landing { get { return HopDelay + Duration(Clip.Hop); } }

    // The hop interrupts an earlier intro. Keep the same loop phase when the
    // calendar switches years, but let an explicit replay after landing run.
    public static long IntroAfterHop(long introAge, long newYearAge)
    {
        long sinceLanding = newYearAge - Landing;
        return introAge > sinceLanding ? Duration(Clip.Intro) + sinceLanding : introAge;
    }

    public static Pose At(bool expanded, bool motion, long introAge, long toggleAge, long newYearAge,
                          float initial = -1)
    {
        Clip loop = expanded ? Clip.Watching : Clip.Idle;
        Clip turn = expanded ? Clip.Open : Clip.Close;
        // The first frame of each turn is identical to its starting loop's
        // neutral pose. A paused widget need not decode a 185-frame sheet.
        if (!motion) return new Pose(expanded ? Clip.Close : Clip.Open, 0);
        if (newYearAge >= 0) {
            if (newYearAge < Landing) return new Pose(Clip.Hop, newYearAge - HopDelay, loop);
            introAge = IntroAfterHop(introAge, newYearAge);
        }
        if (introAge < Duration(Clip.Intro)) return new Pose(Clip.Intro, introAge, loop);
        if (toggleAge < Duration(turn)) {
            if (initial < 0 || initial == (expanded ? 0 : 1)) return new Pose(turn, toggleAge, loop);
            // The two turn sheets use different easing curves. On reversal find
            // the nearest frame of the new curve instead of restarting the turn.
            double angle = Bubble.Progress(expanded, initial, toggleAge);
            double best = double.MaxValue;
            int nearest = 0;
            for (int i = 0; i < Counts[(int)turn]; i++) {
                double t = (double)i / (Counts[(int)turn] - 1);
                double sample = expanded ? 1 - Math.Pow(1 - t, 4) : 1 - t*t*(3 - 2*t);
                double distance = Math.Abs(sample - angle);
                if (distance < best) { nearest = i; best = distance; }
            }
            return new Pose(turn, FrameMs(turn) * nearest, loop);
        }
        long loopAge = Math.Min(introAge - Duration(Clip.Intro), toggleAge - Duration(turn));
        return new Pose(loop, loopAge);
    }

    static Bitmap Decode(Clip track)
    {
        string name = track + ".png";
        using (var stream = typeof(Blossie).Assembly.GetManifestResourceStream(name))
        using (var source = new Bitmap(stream)) {
            if (source.Width != Tile * Columns || source.Height < Tile * ((Counts[(int)track]+9)/Columns))
                throw new InvalidDataException(name);
            var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            try {
                using (var g = Graphics.FromImage(result)) {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    var full = new Rectangle(0, 0, source.Width, source.Height);
                    g.DrawImage(source, full, full, GraphicsUnit.Pixel);
                }
                return result;
            } catch {
                result.Dispose();
                throw;
            }
        }
    }

    void Replace(Clip track, Bitmap next)
    {
        if (atlas != null) atlas.Dispose();
        atlas = next;
        current = track;
    }

    void Prefetch(Clip track)
    {
        if (pending != null || (atlas != null && current == track)) return;
        requested = track;
        pending = Task.Run(() => Decode(track));
    }

    bool Ready(Clip track)
    {
        if (pending != null && pending.IsCompleted) {
            if (requested == track && pending.Status == TaskStatus.RanToCompletion)
                Replace(track, pending.Result);
            else Discard(pending);
            pending = null;
        }
        if (atlas != null && current == track) return true;
        Prefetch(track);
        return false;
    }

    Bitmap Sheet(ref Pose pose)
    {
        if (!live) {
            // Offscreen previews and --self-test require the exact requested frame.
            if (atlas == null || current != pose.Track) Replace(pose.Track, Decode(pose.Track));
            return atlas;
        }
        if (pose.Track == Clip.Intro && atlas != null && current == Clip.Intro) {
            if (pose.Next.HasValue && pose.Index >= Counts[(int)Clip.Intro] - 16) Prefetch(pose.Next.Value);
            return atlas;
        }
        if (pose.Track == Clip.Open || pose.Track == Clip.Close || pose.Track == Clip.Hop) {
            if (pose.Next.HasValue) Ready(pose.Next.Value);
        } else {
            if (Ready(pose.Track)) return atlas;
            // Frame zero of each loop is also the endpoint of the matching
            // turn. Hold it on slow machines until the complete sheet is ready.
            bool watching = pose.Track == Clip.Watching || pose.Next == Clip.Watching;
            pose = new Pose(watching ? Clip.Close : Clip.Open, 0);
        }
        return actions[(int)pose.Track];
    }

    public void Draw(Graphics g, Pose pose, float scale)
    {
        Bitmap sheet = Sheet(ref pose);
        int n = pose.Index;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        float p = scale * (Bubble.Pad - 14);
        g.DrawImage(sheet, new RectangleF(p, p, 96 * scale, 96 * scale),
                    new RectangleF(n % Columns * Tile, n / Columns * Tile, Tile, Tile), GraphicsUnit.Pixel);
    }
}
