using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static partial class Face
{
    // Animation cells were sampled from the supplied archives. The decoded
    // atlas is shared by every scene, including during DPI and skin changes.
    static class Clawd
    {
        sealed class Track {
            readonly int first, total;
            readonly int[] starts;
            public Track(string line,string name) {
                var s=line.Split(' ');
                if(s[0]!=name) throw new InvalidDataException(line);
                first=int.Parse(s[1]); total=int.Parse(s[2]);
                starts=new int[s.Length-3];
                for(int i=0;i<starts.Length;i++) starts[i]=int.Parse(s[i+3]);
            }
            public int At(long ms,bool loop=false) {
                long ticks=(ms*24-(ms<0?999:0))/1000;
                int tick=loop?(int)(((ticks%total)+total)%total):(int)Math.Max(0,Math.Min(total-1,ticks));
                int index=Array.BinarySearch(starts,tick);
                return first+(index>=0?index:(~index)-1);
            }
        }
        static readonly Track walk,inspect,jump;
        static readonly Bitmap atlas=Asset("Clawd");
        static readonly ImageAttributes day=new ImageAttributes(), night=new ImageAttributes();
        static Clawd() {
            using(var r=new StreamReader(typeof(Face).Assembly.GetManifestResourceStream("Clawd.txt"))) {
                walk=new Track(r.ReadLine(),"loop");
                inspect=new Track(r.ReadLine(),"inspect");
                jump=new Track(r.ReadLine(),"jump");
            }
            // Keep the dark hat and lens legible on charcoal without recolouring the body.
            night.SetRemapTable(new[]{
                new ColorMap{ OldColor=Rgb(0x141413),NewColor=Rgb(0x535359) },
                new ColorMap{ OldColor=Rgb(0x3e387d),NewColor=Rgb(0x9288e1) }
            });
            day.SetWrapMode(WrapMode.TileFlipXY);
            night.SetWrapMode(WrapMode.TileFlipXY);
        }
        public static int Frame(long delta,bool moving) {
            if(!moving) return inspect.At(0);
            if(delta>=0) return jump.At(delta);
            if(delta>=-10000) return inspect.At(delta+10000);
            // At 12.125 s in the walk the feet are centred, ready to inspect.
            return walk.At(delta+22125,true);
        }
        public static void Paint(Graphics g,int index,bool dark,int shift) {
            var s=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.SmoothingMode=SmoothingMode.None;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(atlas,new Rectangle(39,69+shift,88,60),index%16*88,index/16*60,88,60,
                GraphicsUnit.Pixel,dark?night:day);
            g.Restore(s);
        }
    }
}
