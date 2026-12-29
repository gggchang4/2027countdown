using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

// Render documentation images with the public Windows fonts. Neither a live
// desktop, the current clock nor a network request is needed to take a still.
static class Preview
{
    static void Save(string directory, string filename, Usage sample, bool expanded, bool status)
    {
        const int margin = 32;
        const long elapsed = 27020;
        // The centred walking pose, an active cursor and a lit status glyph.
        long origin = (elapsed - sample.MsLeft + 22125 - 1600) % 26000;
        using (var scene = new Face.Scene(sample, 2, true, false, expanded, origin, status))
        using (var widget = scene.Render(elapsed))
        using (var image = new Bitmap(widget.Width + margin * 2, widget.Height + margin * 2))
        using (var graphics = Graphics.FromImage(image)) {
            graphics.Clear(Color.FromArgb(246, 245, 240));
            graphics.DrawImageUnscaled(widget, margin, margin);
            image.Save(Path.Combine(directory, filename), ImageFormat.Png);
        }
    }

    static void Main(string[] args)
    {
        string destination = args[0];
        Directory.CreateDirectory(destination);
        var instant = new DateTimeOffset(2026, 10, 12, 15, 34, 16, TimeSpan.Zero);
        var sample = new Usage(instant.ToUnixTimeMilliseconds(), TimeZoneInfo.Utc);
        Save(destination, "windows.png", sample, false, false);
        Save(destination, "expanded.png", sample, true, false);
        Save(destination, "status.png", sample, false, true);
    }
}
