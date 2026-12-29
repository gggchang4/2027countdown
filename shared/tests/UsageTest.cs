using System;

static class UsageTest
{
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }

    static long Utc(int year, int month, int day, int hour)
    {
        return new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
    }

    static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-12; }

    static void Main()
    {
        TimeZoneInfo asia = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        long target = Utc(2026, 12, 31, 16);
        Usage start = new Usage(Utc(2025, 12, 31, 16), asia);
        Check(start.MsLeft == 365L * 86400000 && start.Annual == 0 && start.Monthly == 0 &&
              start.Daily == 0 && start.Year == 2026, "2026 local midnight");
        Usage feb = new Usage(Utc(2026, 2, 14, 16), asia);
        Check(feb.Month == 2 && feb.Day == 15 && feb.Monthly == 0.5 && feb.Daily == 0 &&
              Near(feb.Annual, 45.0 / 365), "February midpoint");
        Usage last = new Usage(target - 1, asia);
        Check(last.MsLeft == 1 && last.Daily < 1 && last.Daily > 0.99999, "Last millisecond");
        foreach (long ms in new long[] { target, target + 86400000, long.MaxValue }) {
            Usage done = new Usage(ms, asia);
            Check(done.MsLeft == 0 && done.Annual == 0 && done.Monthly == 0 && done.Daily == 0 &&
                  done.Year >= 2027, "Target reached");
        }
        Usage early = new Usage(long.MinValue, asia);
        Check(early.MsLeft > 0 && early.Annual == 0, "Out-of-range system clock");

        TimeZoneInfo east = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        Usage spring = new Usage(Utc(2026, 3, 8, 16), east);
        Usage autumn = new Usage(Utc(2026, 11, 1, 17), east);
        Check(Near(spring.Daily, 11.0 / 23) && Near(spring.Monthly, (7 * 24 + 11.0) / 743),
              "23-hour day and March duration");
        Check(Near(autumn.Daily, 13.0 / 25) && Near(autumn.Monthly, 13.0 / 721),
              "25-hour day and November duration");
        Check(spring.MsLeft == Utc(2027, 1, 1, 5) - Utc(2026, 3, 8, 16), "Target in standard time");

        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 4, 1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 1, 0, 0), 10, 1));
        var custom = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.Zero, "Test", "S", "D", new[] { rule });
        Usage gap = new Usage(Utc(2026, 4, 1, 0), custom);
        Usage repeat = new Usage(Utc(2026, 10, 1, 0), custom);
        Check(gap.Daily == 0 && gap.Monthly == 0 && gap.Month == 4, "Skipped midnight");
        Check(Near(repeat.Daily, 1.0 / 25) && Near(repeat.Monthly, 1.0 / 745), "Repeated midnight");
        Console.WriteLine("Usage calendar tests passed.");
    }
}
