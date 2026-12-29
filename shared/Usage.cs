using System;

public sealed class Usage
{
    public readonly long MsLeft, MsSinceTarget;
    public readonly int Year, Month, Day, TargetOffsetMinutes;
    public readonly double Annual, Monthly, Daily;

    public Usage(long correctedUnixMs, TimeZoneInfo zone)
    {
        long now = Math.Max(DateTimeOffset.MinValue.ToUnixTimeMilliseconds(),
                            Math.Min(DateTimeOffset.MaxValue.ToUnixTimeMilliseconds(), correctedUnixMs));
        DateTime date = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(now), zone).Date;
        Year = date.Year;
        Month = date.Month;
        Day = date.Day;

        long target = Midnight(new DateTime(2027, 1, 1), zone);
        TargetOffsetMinutes=(int)zone.GetUtcOffset(DateTimeOffset.FromUnixTimeMilliseconds(target)).TotalMinutes;
        MsLeft = Math.Max(0L, target - now);
        MsSinceTarget = Math.Max(0L, now - target);
        if (MsLeft == 0) return;

        DateTime month = new DateTime(Year, Month, 1);
        Annual = Fraction(now, Midnight(new DateTime(2026, 1, 1), zone), target);
        Monthly = Fraction(now, Midnight(month, zone), Midnight(month.AddMonths(1), zone));
        Daily = Fraction(now, Midnight(date, zone), Midnight(date.AddDays(1), zone));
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
