using System;
using System.Drawing;

static class WidgetTest
{
    static void Check(bool ok, string why)
    {
        if (!ok) {
            Console.Error.WriteLine(why);
            Environment.Exit(1);
        }
    }

    static void Main()
    {
        const long midnight = 1798761600000L;
        var first = new Usage(midnight - 365L*86400000, TimeZoneInfo.Utc);
        var sample = new Usage(midnight - 80L*86400000 - 30344000, TimeZoneInfo.Utc);
        var last = new Usage(midnight - 1, TimeZoneInfo.Utc);
        var end = new Usage(midnight, TimeZoneInfo.Utc);
        Check(first.DaysElapsed == 0 && Bubble.Percent(first) == "100.00%", "Jan 1");
        Check(sample.DaysElapsed == 284 && Bubble.Percent(sample) == "22.01%", "Oct 12");
        Check(Bubble.Clock(sample, false) == "80d 08:25:44", "Countdown");
        Check(last.DaysElapsed == 364 && Bubble.Percent(last) == "<0.01%" &&
            Bubble.Clock(last, false) == "00:00:01", "Last millisecond");
        Check(end.DaysElapsed == 365 && Bubble.Percent(end) == "0.00%" &&
            Bubble.Clock(end, false) == "00:00:00", "Midnight");
        var pacific = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        long wall = new DateTimeOffset(2026,3,9,7,0,0,TimeSpan.Zero).ToUnixTimeMilliseconds();
        Check(new Usage(wall-1, pacific).DaysElapsed == 66 &&
            new Usage(wall, pacific).DaysElapsed == 67, "23-hour calendar day");
        Check(Bubble.DayAt(sample,99,106) == -1 && Bubble.DayAt(sample,99,120) == 0 &&
            Bubble.DayAt(sample,359,120) == 364 && Bubble.DayAt(sample,359,130) == -1, "Calendar alignment");
        var next = new Usage(midnight + NewYearShow.Duration, TimeZoneInfo.Utc);
        Check(next.TargetYear == 2028 && next.DaysElapsed == 0 && Bubble.Percent(next) == ">99.99%" &&
            Bubble.Clock(next, false) == "364d 23:59:57", "Live clock immediately after greeting");
        Check(Bubble.DayAt(next,99,120) == -1 && Bubble.DayAt(next,99,125) == 0 &&
            Bubble.DayAt(next,359,125) == 364, "Shift to Friday for 2027");
        var leap = new Usage(new DateTimeOffset(2028,2,29,12,0,0,TimeSpan.Zero).ToUnixTimeMilliseconds(),
                             TimeZoneInfo.Utc);
        Check(leap.DaysInYear == 366 && Bubble.DayAt(leap,145,111) == leap.DaysElapsed &&
            Bubble.DayAt(leap,360,136) == 365, "Leap day and final Sunday of 2028");
        var wide = new Usage(new DateTimeOffset(2041,1,1,0,0,0,TimeSpan.Zero).ToUnixTimeMilliseconds(),
                             TimeZoneInfo.Utc);
        Check(Bubble.DayAt(wide,98,136) == 0 && Bubble.DayAt(wide,363,106) == 365 &&
            Bubble.DayAt(wide,363,111) == -1, "54th column for a Sunday-start leap year");
        using (var image = Bubble.Background(wide, 2, 1, true, true, -1, -1)) {
            Check(image.GetPixel(758,244).ToArgb() == Color.FromArgb(101,181,255).ToArgb(),
                  "Last day still visible at midnight in a 54-column year");
        }
        Check(Bubble.Hit(290,60,0) && !Bubble.Hit(320,120,0) && Bubble.Hit(320,120,1) &&
            !Bubble.Hit(35,20,1), "Click target");
        Check(Bubble.Progress(true,0,0) == 0 && Bubble.Progress(true,0,360) == 1 &&
            Bubble.Progress(false,1,260) == 0, "Transition endpoints");
        foreach (float scale in new[] { .8f, 1f, 1.25f, 2f }) {
            float p = 0;
            foreach (bool open in new[] { true, false, true, false }) {
                float start = p;
                foreach (int age in new[] { 0, 17, 33, 50, 67 }) {
                    p = Bubble.Progress(open, start, age);
                    if (age == 0) Check(Math.Abs(p - start) < 1e-6, "Jump at calendar reversal");
                    using (var image = Bubble.Background(sample, scale, p, false, false, -1, -1, true)) {
                        Check(image.Size == Bubble.Extent(scale, 1), "Resized calendar while animating");
                        Check(image.GetPixel((int)(140*scale), (int)(48*scale)).ToArgb() == Color.White.ToArgb(),
                              "Bubble background changed during transition");
                        int bottom = Bubble.Extent(scale, p).Height;
                        if (bottom < image.Height)
                            Check(image.GetPixel((int)(140*scale), bottom).A == 0, "Stale calendar pixels");
                    }
                }
            }
        }
        Check(Blossie.At(false,true,3799,8000,-1).Index == 94, "Final intro frame");
        Check(Blossie.At(false,true,3800,8000,-1).Track == Blossie.Clip.Idle, "Idle");
        Check(Blossie.At(true,true,9000,100,-1).Track == Blossie.Clip.Open, "Turning");
        Check(Blossie.At(true,true,9000,500,-1).Track == Blossie.Clip.Watching, "Watching");
        Check(Blossie.At(false,true,9000,100,-1).Track == Blossie.Clip.Close, "Closing");
        Check(Blossie.At(false,true,9000,800,100).Track == Blossie.Clip.Hop, "Celebration");
        Check(Blossie.At(false,false,9000,800,100).Index == 0, "Motion disabled");
        using (var image = Bubble.Background(sample, 2, 1, true, false, -1, -1)) {
            // Jan 1 and Dec 31 are both Thursdays.
            Check(image.GetPixel(232,274).ToArgb() == Color.FromArgb(101,181,255).ToArgb(), "Completed day blue");
            Check(image.GetPixel(752,274).ToArgb() == Color.FromArgb(73,73,73).ToArgb(), "Future day gray");
        }
        Console.WriteLine("Codex clock, calendar, hit testing, motion and rendering passed.");
    }
}
