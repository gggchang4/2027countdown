using System;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("2027 Countdown - Claude Edition")]
[assembly: System.Reflection.AssemblyProduct("2027 Countdown")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // Exercise the packaged executable and embedded atlas without touching the desktop.
        if (Array.IndexOf(args, "--self-test") >= 0) {
            var sample = new Usage(1798761595000L, TimeZoneInfo.Utc);
            using (var scene = new Face.Scene(sample, 1, true, false, false))
            using (var frame = scene.Render(0))
                return frame.Width == 512 && frame.Height == 210 && sample.MsLeft == 5000 ? 0 : 1;
        }
        Desktop.Run();
        return 0;
    }
}
