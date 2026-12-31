using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;

static class MotionTest
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    static int Render(Blossie dot, Blossie.Pose pose)
    {
        using (var image = new Bitmap(112, 112, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(image)) dot.Draw(g, pose, 1);
            int fingerprint = 0;
            int opaque = 0;
            for (int y = 10; y < 92; y += 3)
                for (int x = 10; x < 92; x += 3) {
                    var pixel = image.GetPixel(x, y);
                    if (pixel.A > 200) opaque++;
                    fingerprint = unchecked(fingerprint * 31 + pixel.ToArgb());
                }
            Check(opaque > 60, "Blank animation frame");
            return fingerprint;
        }
    }

    static void Midnight()
    {
        Check(Blossie.Duration(Blossie.Clip.Hop) == 800, "Hop length");
        foreach (bool expanded in new[] { false, true }) {
            var loop = expanded ? Blossie.Clip.Watching : Blossie.Clip.Idle;
            Check(Blossie.At(expanded, true, 829, 9000, -1).Track == Blossie.Clip.Intro,
                  "No celebration before midnight");
            for (int ms = 0; ms < 1130; ms++) {
                var pose = Blossie.At(expanded, true, 830 + ms, 9000, ms);
                Check(pose.Track == Blossie.Clip.Hop && pose.Index == Math.Max(0, ms - 330) / 50 &&
                      pose.Next == loop, "Midnight pose or prefetch target");
            }
            var paused = Blossie.At(expanded, false, 0, 9000, 630);
            Check(paused.Track != Blossie.Clip.Hop && paused.Index == 0, "Reduced motion");
            var landed = Blossie.At(expanded, true, 1960, 9000, 1130);
            var late = Blossie.At(expanded, true, 500, 9000, 1370);
            Check(landed.Track == loop && landed.Index == 0 && late.Track == loop && late.Index == 6,
                  "Interrupted intro must yield to loop, even with a late start");
            Check(Blossie.At(expanded, true, 40, 9000, 2000).Track == Blossie.Clip.Intro,
                  "Intro replay after landing");
            Check(Blossie.At(expanded, true, 9000, 50, 2100).Track ==
                  (expanded ? Blossie.Clip.Open : Blossie.Clip.Close), "Turn after celebration");
            int switchAt = NewYearShow.Duration;
            foreach (int start in new[] { -20000, -500, 840, 2000 }) {
                // Rebase on a clock tick, then age the pose without another
                // greeting sample. A replay requested at 2 s stays in progress.
                long introAge = Blossie.IntroAfterHop(3000 - start, 3000) + switchAt - 3000;
                var expected = Blossie.At(expanded, true, switchAt - start, 9000, switchAt);
                var next = Blossie.At(expanded, true, introAge, 9000, -1);
                Check(next.Track == expected.Track && next.Index == expected.Index,
                      "No pose jump or interrupted intro at calendar rollover");
            }
        }
    }

    static void Main()
    {
        Midnight();
        // Reverse while the gaze is still looking mostly forward or sideways.
        var closing = Blossie.At(false, true, 12000, 0, -1, .04f);
        var opening = Blossie.At(true, true, 12000, 0, -1, .96f);
        Check(closing.Track == Blossie.Clip.Close && closing.Index >= 5, "Close reversal");
        Check(opening.Track == Blossie.Clip.Open && opening.Index >= 4, "Open reversal");

        using (var dot = new Blossie())
        using (var exact = new Blossie()) {
            dot.Prepare(true);
            var intro = Blossie.At(false, true, 1200, 10000, -1);
            Check(Render(dot, intro) == Render(exact, intro), "Opening frame");
            Render(dot, Blossie.At(false, true, 3520, 10000, -1));
            for (int i = 0; i < 15; i++)
                Render(dot, Blossie.At(i % 2 == 0, true, 12000, 25, -1, .6f));
            for (int ms = 330; ms < 1130; ms += 50) {
                var hop = Blossie.At(true, true, 830 + ms, 9000, ms);
                Check(Render(dot, hop) == Render(exact, hop), "Missing frame in live midnight animation");
            }
            foreach (bool expanded in new[] { true, false }) {
                Render(dot, Blossie.At(expanded, true, 12000, 100, -1));
                var loop = Blossie.At(expanded, true, 12000, 1170, -1);
                int expected = Render(exact, loop);
                var timeout = Stopwatch.StartNew();
                while (Render(dot, loop) != expected) {
                    Check(timeout.ElapsedMilliseconds < 5000, "Wrong loop after rapid reversals");
                    Thread.Sleep(10);
                }
            }
            // Disposing with a pending decode must not dispose the worker's bitmap.
            Render(dot, Blossie.At(true, true, 12000, 20, -1));
        }
        Console.WriteLine("Codex intro, midnight hop, rapid reversals and asynchronous frame handoff passed.");
    }
}
