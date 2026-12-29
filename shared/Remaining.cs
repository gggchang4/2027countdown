// Integer seconds are rounded up. The last fraction of a second is still
// part of the countdown. Zero first appears at the target instant.
struct Remaining
{
    public readonly long Days;
    public readonly int Hours, Minutes, Seconds;
    public readonly bool Arrived;
    public Remaining(long milliseconds)
    {
        Arrived = milliseconds <= 0;
        long total = Arrived ? 0 : (milliseconds - 1) / 1000 + 1;
        Days = total / 86400;
        Hours = (int)(total / 3600 % 24);
        Minutes = (int)(total / 60 % 60);
        Seconds = (int)(total % 60);
    }
}
