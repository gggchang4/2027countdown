using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("2027 Countdown - Codex Edition")]
[assembly: System.Reflection.AssemblyProduct("2027 Countdown")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

static class Program
{
    static void CheckFrame(Blossie animator, string directory, string name, long ms,
                           bool expanded, bool dark, bool zh, Blossie.Clip clip, int time)
    {
        var sample = new Usage(ms, TimeZoneInfo.Utc);
        using (var background = Bubble.Background(sample, 2, expanded ? 1 : 0, dark, zh, -1, -1))
        using (var frame = Bubble.Frame(background, animator, new Blossie.Pose(clip, time), 2)) {
            if (frame.GetPixel(100,100).A == 0 || frame.GetPixel(300,100).A == 0 ||
                frame.GetPixel(0,0).A != 0 || frame.Width != (expanded ? 820 : 656))
                throw new InvalidDataException("Invalid rendered frame for " + clip + " " + frame.Width + " " +
                    frame.GetPixel(100,100) + " " + frame.GetPixel(300,100) + " " +frame.GetPixel(0,0));
            if (name != null && directory != null)
                frame.Save(Path.Combine(directory, name + ".png"), ImageFormat.Png);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length > 0 && args[0] == "--self-test") {
            try {
                string dir = args.Length > 1 ? args[1] : null;
                if (dir != null) Directory.CreateDirectory(dir);
                long oct = new DateTimeOffset(2026, 10, 12, 15, 34, 16, TimeSpan.Zero).ToUnixTimeMilliseconds();
                using (var dot = new Blossie()) {
                    CheckFrame(dot, dir, null, oct, false, true, false, Blossie.Clip.Intro, 1200);
                    CheckFrame(dot, dir, "windows", oct, false, true, false, Blossie.Clip.Idle, 480);
                    CheckFrame(dot, dir, null, oct, true, true, false, Blossie.Clip.Open, 120);
                    CheckFrame(dot, dir, "windows-expanded", oct, true, true, false, Blossie.Clip.Watching, 2200);
                    CheckFrame(dot, dir, "windows-light", oct, true, false, true, Blossie.Clip.Watching, 800);
                    CheckFrame(dot, dir, null, oct, false, true, false, Blossie.Clip.Close, 80);
                    CheckFrame(dot, dir, "windows-midnight", 1798761600220L, true, true, false, Blossie.Clip.Hop, 220);
                }
                return 0;
            } catch (Exception ex) {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
        Desktop.Run();
        return 0;
    }
}
