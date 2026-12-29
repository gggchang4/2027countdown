using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

// Read-only SNTP calibration. All adjustments apply only to the countdown.
public sealed class TimeSync
{
    readonly object gate = new object();
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    long correction, lastSync, lastGood, nextCheck, lastAttempt = -10000;
    long previousTick, anchorUtc, anchorTick;
    int generation;
    string status = "local";

    public long CorrectionMs { get { lock (gate) return correction; } }
    public long LastSyncMs { get { lock (gate) return lastSync; } }
    public string Status { get { lock (gate) return status; } }
    public void Refresh() { Update(true); }
    public void Tick() { Update(false); }

    static long UtcMs() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

    void Update(bool manual)
    {
        lock (gate)
        {
            long now = elapsed.ElapsedMilliseconds, utc = UtcMs();
            bool wake = now - previousTick > 10000;
            previousTick = now;
            bool changed = anchorUtc != 0 && Math.Abs((utc - anchorUtc) - (now - anchorTick)) > 200;
            if (changed || (lastSync != 0 && now - lastGood >= 4 * 3600000))
            {
                // A stored offset cannot be applied twice if Windows sets its own clock.
                correction = lastSync = 0;
            }
            if (!changed && !wake && (status == "syncing" ||
                now - lastAttempt < 10000 || (!manual && now < nextCheck))) return;
            lastAttempt = anchorTick = now;
            anchorUtc = utc;
            status = "syncing";
            Check(++generation);
        }
    }

    async void Check(int id)
    {
        // DNS and UDP never block the UI thread, even on a captive network.
        var a = Task.Run(() => Query("time.windows.com"));
        var b = Task.Run(() => Query("ntp.aliyun.com"));
        await Task.WhenAny(Task.WhenAll(a, b), Task.Delay(4500)).ConfigureAwait(false);
        long? offset = Choose(a.Status == TaskStatus.RanToCompletion ? a.Result : null,
                              b.Status == TaskStatus.RanToCompletion ? b.Result : null);
        lock (gate)
        {
            if (id != generation) return;
            long now = elapsed.ElapsedMilliseconds, utc = UtcMs();
            if (now - anchorTick > 5000 || Math.Abs((utc - anchorUtc) - (now - anchorTick)) > 200)
            {
                // The next tick will start a fresh check after sleep or a clock change.
                status = "local";
                nextCheck = lastAttempt = -10000;
                return;
            }
            if (offset.HasValue)
            {
                correction = offset.Value;
                lastSync = utc + correction;
                lastGood = now;
            }
            status = offset.HasValue ? "synced" : "offline";
            nextCheck = now + (offset.HasValue ? 30 : 2) * 60000;
        }
    }

    internal static long? Choose(long? a, long? b)
    {
        // An isolated source can refine a running clock but cannot move it by seconds.
        if (a.HasValue && b.HasValue)
            return Math.Abs(a.Value - b.Value) <= 250 ? (a + b) / 2 : null;
        long? single = a ?? b;
        return single.HasValue && Math.Abs(single.Value) < 1000 ? single : null;
    }

    static long? Query(string host)
    {
        try
        {
            IPAddress[] addresses = Dns.GetHostAddresses(host);
            if (addresses.Length == 0) return null;
            var address = Array.Find(addresses, ip => ip.AddressFamily == AddressFamily.InterNetwork)
                          ?? addresses[0];
            using (var udp = new UdpClient(address.AddressFamily))
            {
                udp.Connect(address, 123);
                udp.Client.ReceiveTimeout = 1600;
                udp.Client.SendTimeout = 1600;
                var request = new byte[48];
                request[0] = 0x23; // NTPv4 client
                long sent = UtcMs();
                WriteTime(request, 40, sent);
                udp.Send(request, request.Length);
                IPEndPoint remote = null;
                byte[] response = udp.Receive(ref remote);
                return Decode(request, response, sent, UtcMs());
            }
        }
        catch (SocketException) { return null; }
    }

    internal static long? Decode(byte[] request, byte[] reply, long sent, long arrived)
    {
        if (reply.Length < 48 || arrived < sent || arrived - sent > 1500) return null;
        int version = (reply[0] >> 3) & 7;
        if (version < 3 || version > 4 || (reply[0] & 7) != 4 || reply[0] >> 6 == 3 ||
            reply[1] == 0 || reply[1] >= 16) return null;
        for (int i = 0; i < 8; i++)
            if (reply[24 + i] != request[40 + i]) return null;
        long received = ReadTime(reply, 32), transmitted = ReadTime(reply, 40);
        if (received < 0 || transmitted < received || transmitted - received > arrived - sent + 16)
            return null;
        return ((received - sent) + (transmitted - arrived)) / 2;
    }

    internal static void WriteTime(byte[] data, int index, long ms)
    {
        ulong value = ((ulong)(ms / 1000 + 2208988800L) << 32) | ((ulong)(ms % 1000) << 32) / 1000;
        for (int i = 7; i >= 0; i--, value >>= 8) data[index + i] = (byte)value;
    }

    static long ReadTime(byte[] data, int index)
    {
        ulong value = 0;
        for (int i = 0; i < 8; i++) value = (value << 8) | data[index + i];
        if (value == 0) return -1;
        // Unsigned subtraction also handles the NTP epoch rollover in 2036.
        uint seconds = unchecked((uint)(value >> 32) - 2208988800U);
        return seconds * 1000L + (((uint)value * 1000L + 0x80000000L) >> 32);
    }
}
