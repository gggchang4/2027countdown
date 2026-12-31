using System;
using System.Drawing;

// Render to memory at fixed UTC instants. No desktop or network access required.
static class WidgetTest
{
    static readonly long Midnight = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)
        .ToUnixTimeMilliseconds();
    static readonly Rectangle Actor = new Rectangle(39, 75, 88, 54);
    static readonly Rectangle Clock = new Rectangle(14, 132, 137, 21);

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static Usage At(long msLeft)
    {
        return new Usage(Midnight - msLeft, TimeZoneInfo.Utc);
    }

    static Bitmap Snapshot(long msLeft, double scale = 1, long elapsed = -1)
    {
        using (var scene = new Face.Scene(At(msLeft), scale, true, false, false))
            return scene.Render(elapsed);
    }

    static bool Differs(Bitmap a, Bitmap b, Rectangle area)
    {
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
                if (a.GetPixel(x, y) != b.GetPixel(x, y)) return true;
        return false;
    }

    static void TimeAndUsage()
    {
        var day = new Remaining(86400001);
        Check(day.Days == 1 && day.Hours == 0 && day.Minutes == 0 && day.Seconds == 1,
              "A partial second must round up");
        Check(new Remaining(1).Seconds == 1 && new Remaining(0).Arrived && new Remaining(-1).Arrived,
              "Countdown boundary");
        Check(Face.LeftPercent(1) == "100.00%" && Face.LeftPercent(.006438) == "0.64%" &&
              Face.LeftPercent(.006469) == "0.65%" && Face.LeftPercent(.00009) == "0.01%" &&
              Face.LeftPercent(.000001) == "<0.01%" && Face.LeftPercent(0) == "0.00%",
              "Percent rounding or early zero");

        const long year = 365L * 86400000;
        foreach (long left in new[] { year, year * 3 / 4, year / 2, year / 4, 0, -3199, -3200, -86400000 }) {
            using (var image = Snapshot(left)) {
                long remaining = left <= -3200 ? left + year : left;
                // Sample the middle of each terminal cell to avoid its seam.
                for (int x = 4; x < 208; x += 8) {
                    bool lit = image.GetPixel(171 + x, 117).B > 180;
                    Check(lit == (x < 208.0 * remaining / year), "Incorrect year bar at " + left);
                }
            }
        }
        foreach (double scale in new[] { .8, 1, 1.25, 1.5, 2, 2.5 }) {
            using (var last = Snapshot(1, scale))
            using (var zero = Snapshot(0, scale)) {
                int x = (int)Math.Round(171 * scale), y = (int)Math.Round(117 * scale);
                Check(last.GetPixel(x, y).B > 180 && last.GetPixel(x + 1, y).B < 180 &&
                      zero.GetPixel(x, y).B < 180, "Final pixel at scale " + scale);
            }
        }
    }

    static void Interaction()
    {
        Check(Face.HitShell(288, 65) == Face.ShellAction.Status &&
              Face.HitShell(360, 65) == Face.ShellAction.Config &&
              Face.HitShell(443, 65, true, true) == Face.ShellAction.Usage &&
              Face.HitShell(443, 65) == Face.ShellAction.None, "Tab hit targets");
        Check(Face.HitShell(84, 12) == Face.ShellAction.None &&
              Face.HitShell(75, 113) == Face.ShellAction.None &&
              Face.HitShell(220, 115) == Face.ShellAction.ToggleDetails &&
              Face.HitShell(220, 115, true, true) == Face.ShellAction.None &&
              Face.HitShell(55, 188, true) == Face.ShellAction.None &&
              Face.HitShell(55, 332, true) == Face.ShellAction.ToggleDetails, "Row hit targets");

        var sample = At(216000000); // December 29, noon UTC.
        using (var compact = new Face.Scene(sample, 1, true, false, false))
        using (var details = new Face.Scene(sample, 1, true, false, true))
        using (var info = new Face.Scene(sample, 1, true, false, true, showStatus: true))
        using (var normal = compact.Render(-1))
        using (var hint = compact.Render(-1, Face.ShellAction.ToggleDetails))
        using (var expanded = details.Render(-1))
        using (var status = info.Render(-1)) {
            var panel = new Rectangle(161, 52, 332, 99);
            Check(!Differs(normal, hint, panel) && Differs(normal, hint, new Rectangle(101, 174, 196, 26)),
                  "Hover hint should only affect the prompt");
            Check(status.Size == normal.Size && Differs(normal, status, panel) &&
                  !Differs(normal, status, Clock), "Status page layout");
            Check(expanded.Height == normal.Height + Face.ShellExtra && !Differs(normal, expanded, panel) &&
                  expanded.GetPixel(181, 189).B > 180 && expanded.GetPixel(213, 189).B < 180 &&
                  expanded.GetPixel(267, 261).B > 180 && expanded.GetPixel(279, 261).B < 180,
                  "Expanded month and day bars");
        }
    }

    static void Transitions()
    {
        var details = new Face.Tween();
        details.Target(true, 0, 260);
        Check(details.Value(130) == .5, "Halfway through opening");
        details.Target(true, 130, 260);
        Check(details.Value(140) > .55, "A clock refresh must not slow the transition");
        double position = details.Value(140);
        details.Target(false, 140, 210);
        Check(details.Value(140) == position && details.Value(150) < position &&
              details.Value(350) == 0 && !details.Active(350), "Continuous reversal");
        details.Target(true, 360, 0);
        Check(details.Value(360) == 1 && !details.Active(360), "Reduced motion");
        Check(Face.HitShell(50, 260, 72f, false) == Face.ShellAction.ToggleDetails &&
              Face.HitShell(50, 188, 72f, false) == Face.ShellAction.None, "Moving prompt hit target");

        const Face.ShellAction none = Face.ShellAction.None;
        using (var scene = new Face.Scene(At(216000000), 1, true, false, true,
                                          reserveDetails: true, blendTabs: true))
        using (var compact = scene.Render(400, none, 0, 0, 0))
        using (var half = scene.Render(400, none, .5, 0, 0))
        using (var full = scene.Render(400, none, 1, 0, 0))
        using (var slide = scene.Render(400, none, .5, .5, 0)) {
            Check(compact.Size == half.Size && full.Size == half.Size &&
                  compact.GetPixel(22, 220).A == 0 && half.GetPixel(22, 270).A == 255 &&
                  half.GetPixel(22, 290).A == 0 && full.GetPixel(22, 290).A == 255, "Reveal clipping");
            var panel = new Rectangle(161, 52, 332, 99);
            Check(!Differs(compact, half, panel) && !Differs(half, full, panel) &&
                  Differs(half, slide, panel) && !Differs(half, slide, new Rectangle(11, 48, 144, 166)),
                  "Only the selected panel should move");
            for (int y = 52; y < 151; y++)
                for (int x = 17; x < 154; x++)
                    Check(compact.GetPixel(x, y) == half.GetPixel(x, y + 36), "No portrait stretching");
        }
    }

    static void Animation()
    {
        using (var scene = new Face.Scene(At(45296000), 1, true, true, false))
        using (var on = scene.Render(250))
        using (var fading = scene.Render(500))
        using (var off = scene.Render(750))
        using (var rising = scene.Render(1000)) {
            const int x = 89; // Inside the /usage caret at 100% scale.
            Check(off.GetPixel(210, 12).A == 1 && off.GetPixel(174, 87).A == 1 &&
                  off.GetPixel(0, 0).A == 0, "Transparent mode hit area");
            Check(on.GetPixel(x, 185).A == 255 && off.GetPixel(x, 185).A == 1 &&
                  Math.Abs(fading.GetPixel(x, 185).A - 127) <= 1 &&
                  fading.GetPixel(x, 185).A == rising.GetPixel(x, 185).A, "Soft caret blink");
        }
        using (var scene = new Face.Scene(At(45296000), 1, true, false, false))
        using (var first = scene.Render(0))
        using (var moving = scene.Render(4000))
        using (var still = scene.Render(-1))
        using (var next = Snapshot(45295000)) {
            Check(Differs(first, moving, Actor) && !Differs(first, moving, Clock), "Walking animation");
            Check(!Differs(still, next, Actor) && Differs(still, next, Clock), "Reduced motion stopped time");
        }
        // Fireworks start beside the mascot at zero. Only compare the actual
        // central sprite for continuity across that boundary.
        var portrait = new Rectangle(58, 75, 50, 54);
        using (var done = Snapshot(-3199, elapsed: 0))
        using (var resumed = Snapshot(-3200, elapsed: 0))
        using (var moving = Snapshot(-7200, elapsed: 0)) {
            Check(!Differs(done, resumed, portrait) && Differs(resumed, moving, Actor),
                  "The walk resumes from the landing position");
            Check(Differs(done, resumed, Clock) && Differs(done, resumed, new Rectangle(114, 30, 42, 20)),
                  "Clock and target caption switch together");
        }
        foreach (long boundary in new long[] { 10000, 0 }) {
            using (var before = Snapshot(boundary + 1, elapsed: 0))
            using (var after = Snapshot(boundary, elapsed: 0))
                Check(!Differs(before, after, boundary == 0 ? portrait : Actor), "Pose discontinuity at " + boundary);
        }
        using (var scene = new Face.Scene(At(0), 1, true, false, false))
        using (var first = scene.Render(0))
        using (var jump = scene.Render(680))
        using (var trail = scene.Render(2200))
        using (var late = Snapshot(-2200, elapsed: 0))
        using (var quiet = scene.Render(-1))
        using (var end = scene.Render(4000)) {
            var side = new Rectangle(18, 75, 38, 55);
            Check(Differs(first, jump, portrait) && !Differs(first, end, portrait),
                  "Midnight jump must play once and settle");
            Check(Differs(trail, end, side) && !Differs(trail, late, side) && !Differs(quiet, end, side),
                  "Fireworks follow midnight after a refresh and respect the motion preference");
            Check(!scene.SameMotionFrame(2200, 2240) && !scene.SameMotionFrame(3199, 3200) &&
                  scene.HasMotion(3199) && !scene.HasMotion(3200) && scene.SameMotionFrame(3200, 4200),
                  "Refresh the last spark and clear it before stopping the timer");
            Check(!Differs(quiet, end, new Rectangle(18, 51, 128, 18)) && !Differs(quiet, end, Clock),
                  "Motion preferences must not affect the greeting");
        }
    }

    static void Main()
    {
        TimeAndUsage();
        Interaction();
        Transitions();
        Animation();
        Console.WriteLine("Claude widget tests passed.");
    }
}
