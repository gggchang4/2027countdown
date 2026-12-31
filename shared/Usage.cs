using System;

public sealed class Usage
{
    public readonly long MsLeft, MsSinceTarget, YearDurationMs;
    public readonly int Year, Month, Day, TargetOffsetMinutes;
    public readonly int CalendarYear, TargetYear, DaysInYear, DaysElapsed, FirstWeekday;
    public readonly double Annual, Monthly, Daily;
    readonly long nextRefresh;

    public Usage(long correctedUnixMs, TimeZoneInfo zone)
    {
        long now = Math.Max(DateTimeOffset.MinValue.ToUnixTimeMilliseconds(),
                            Math.Min(DateTimeOffset.MaxValue.ToUnixTimeMilliseconds(), correctedUnixMs));
        DateTime date = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(now), zone).Date;
        Year = date.Year;
        Month = date.Month;
        Day = date.Day;

        // Select the displayed year from the local clock on every sample. During
        // the greeting, keep the completed calendar and its original target.
        CalendarYear = Math.Max(2026, Math.Min(9998, Year));
        DateTime first = new DateTime(CalendarYear, 1, 1);
        long start = Midnight(first, zone);
        if (CalendarYear > 2026 && now < start + NewYearShow.Duration) {
            CalendarYear--;
            first = first.AddYears(-1);
            start = Midnight(first, zone);
        }
        TargetYear = CalendarYear + 1;
        long target = Midnight(first.AddYears(1), zone);
        YearDurationMs = target - start;
        DaysInYear = DateTime.IsLeapYear(CalendarYear) ? 366 : 365;
        DaysElapsed = Year == CalendarYear ? date.DayOfYear - 1 : Year < CalendarYear ? 0 : DaysInYear;
        FirstWeekday = ((int)first.DayOfWeek + 6) % 7; // Monday first
        TargetOffsetMinutes=(int)zone.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(target)).TotalMinutes;
        MsLeft = Math.Max(0L, target - now);
        MsSinceTarget = Math.Max(0L, now - target);
        nextRefresh = now - now % 1000 + 1005;
        if (MsLeft > 0) nextRefresh = Math.Min(nextRefresh, target);
        else if (MsSinceTarget < NewYearShow.Duration)
            nextRefresh = Math.Min(nextRefresh, target + NewYearShow.Duration);
        if (MsLeft == 0) return;

        DateTime month = new DateTime(Year, Month, 1);
        Annual = Fraction(now, start, target);
        Monthly = Fraction(now, Midnight(month, zone), Midnight(month.AddMonths(1), zone));
        Daily = Fraction(now, Midnight(date, zone), Midnight(date.AddDays(1), zone));
    }

    // Wake for the 3.2 s handoff even when animation is disabled. Subtract
    // time spent drawing and re-sample the wall clock after every wake.
    public int NextRefreshMs(long correctedUnixMs)
    {
        return (int)Math.Max(10, Math.Min(1005, nextRefresh - correctedUnixMs));
    }

    // Use the first instant of a local date, including gaps and repeated midnights.
    static long Midnight(DateTime date, TimeZoneInfo zone)
    {
        while (zone.IsInvalidTime(date)) date = date.AddMinutes(1);
        TimeSpan offset = zone.GetUtcOffset(date);
        if (zone.IsAmbiguousTime(date))
        {
            TimeSpan[] offsets = zone.GetAmbiguousTimeOffsets(date);
            offset = offsets[0] > offsets[1] ? offsets[0] : offsets[1];
        }
        return new DateTimeOffset(date, TimeSpan.Zero).ToUnixTimeMilliseconds() - (long)offset.TotalMilliseconds;
    }

    static double Fraction(long now, long start, long end)
    {
        if (end <= start) return 0;
        return Math.Max(0.0, Math.Min(1.0, (double)(now - start) / (end - start)));
    }
}
