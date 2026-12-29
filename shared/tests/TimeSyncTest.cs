using System;
using System.Threading;

class TimeSyncTest
{
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
    }

    static void Main(string[] args)
    {
        long t = 1798722334123L;
        byte[] request = new byte[48], response = new byte[48];
        response[0] = 0x24;
        response[1] = 3;
        TimeSync.WriteTime(request, 40, t);
        Array.Copy(request, 40, response, 24, 8);
        Func<long?> decode = () => TimeSync.Decode(request, response, t, t + 110);
        Check(decode() == null, "Empty timestamps");
        TimeSync.WriteTime(response, 32, t - 2000 + 50);
        TimeSync.WriteTime(response, 40, t - 2000 + 50 + 10);
        Check(decode() == -2000, "RTT and server processing");
        Check(TimeSync.Decode(request, response, t, t + 2000) == null, "Slow response");
        Check(TimeSync.Decode(request, new byte[47], t, t + 110) == null, "Truncated packet");
        response[24] ^= 1;
        Check(decode() == null, "Wrong request");
        response[24] ^= 1;
        response[0] = 0xe4;
        Check(decode() == null, "Unsynchronized server");
        response[0] = 0x24;
        response[1] = 0;
        Check(decode() == null, "Kiss of death");
        response[1] = 3;
        TimeSync.WriteTime(response, 32, t + 1200);
        Check(decode() == null, "Server transmit before receive");
        Check(TimeSync.Choose(22, null) == 22 && TimeSync.Choose(null, null) == null, "Single source");
        Check(TimeSync.Choose(null, -2000) == null, "Unconfirmed large offset");
        Check(TimeSync.Choose(-2100, -1900) == -2000, "Confirmed large offset");
        Check(TimeSync.Choose(460, -120) == null, "Disagreeing servers");
        var sync = new TimeSync();
        Check(sync.CorrectionMs == 0 && sync.LastSyncMs == 0 && sync.Status == "local", "Cold start");
        Console.WriteLine("TimeSync checks passed.");
        if (Array.IndexOf(args, "--network") < 0) return;
        sync.Refresh();
        for (int i = 0; i < 120 && sync.Status == "syncing"; ++i) Thread.Sleep(50);
        Console.WriteLine("Live status {0}, correction {1} ms, last sync {2}", sync.Status,
            sync.CorrectionMs, sync.LastSyncMs);
        Check(sync.Status == "synced" || sync.Status == "offline", "Timed out");
        string state = sync.Status;
        sync.Refresh();
        sync.Tick();
        Check(sync.Status == state, "Manual refresh throttled");
    }
}
