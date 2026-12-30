using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Exercise the same upload path as the widget in a hidden window. Check both
// the row pitch of smaller frames and the alpha channel after reusing a DIB.
static class LayeredSurfaceTest
{
    static IntPtr Buffer(LayeredSurface surface)
    {
        return (IntPtr)typeof(LayeredSurface).GetField("bits",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(surface);
    }

    [STAThread]
    static void Main()
    {
        var window = new NativeWindow();
        window.CreateHandle(new CreateParams {
            Style = unchecked((int)0x80000000), ExStyle = 0x08080080, Width = 1, Height = 1
        });
        try {
            using (var surface = new LayeredSurface()) {
                IntPtr previous = IntPtr.Zero;
                for (int i = 0; i < 64; i++) {
                    int width = i % 2 == 0 ? 410 : 328;
                    int height = i % 2 == 0 ? 203 : 114;
                    using (var image = new Bitmap(width, height, PixelFormat.Format32bppPArgb)) {
                        image.SetPixel(0, 0, Color.FromArgb(128, 255, 0, 0));
                        image.SetPixel(width - 1, height - 1, Color.FromArgb(255, i, 80, 245));
                        if (i % 2 == 0) image.SetPixel(123, 80, Color.White);
                        surface.Paint(window.Handle, image);
                        var bits = Buffer(surface);
                        if (i != 0 && previous != bits) throw new Exception("Reallocated on shrink");
                        previous = bits;
                        if (Marshal.ReadInt32(bits) != unchecked((int)0x80800000) ||
                            Marshal.ReadInt32(bits, (80 * 410 + 123) * 4) != (i % 2 == 0 ? -1 : 0) ||
                            Marshal.ReadInt32(bits, ((height-1) * 410 + width-1) * 4) != image.GetPixel(width-1,height-1).ToArgb())
                            throw new Exception("Incomplete pixel or alpha upload at frame " + i);
                    }
                }
            }
        } finally { window.DestroyHandle(); }
        Console.WriteLine("64 layered frames passed: stable buffer, row pitch, colors and transparency.");
    }
}
