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

    static void Main()
    {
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
        Console.WriteLine("Codex intro, rapid reversals and asynchronous frame handoff passed.");
    }
}
