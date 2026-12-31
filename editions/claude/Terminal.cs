using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

static partial class Face
{
    public const int ShellWidth=512, ShellHeight=210, ShellExtra=144;
    public const int HeaderHeight=27;
    const int SplitX=155, ColumnX=171, TrackWidth=208;
    const float PromptX=30, PromptEm=15, StatusEm=13, StatusRight=496;
    const int TabTop=55, TabHeight=19, PercentRight=483;
    static readonly int[] TabX={268,350,433};
    static readonly string[] Tabs={"Status","Config","Usage"};
    public enum ShellAction { None, Status, Config, Usage, ToggleDetails }

    public static ShellAction HitShell(float x,float y,bool expanded=false,bool showStatus=false)
    {
        return HitShell(x,y,expanded ? ShellExtra : 0,showStatus);
    }

    public static ShellAction HitShell(float x,float y,float extra,bool showStatus)
    {
        if(y>=TabTop-5 && y<TabTop+TabHeight+5) {
            for(int i=0;i<TabX.Length;i++)
                if(i!=(showStatus?0:2) && x>=TabX[i]-12 && x<TabX[i]+Tabs[i].Length*8.4f+12)
                    return (ShellAction)(i+1);
        }
        if(!showStatus && ((x>=ColumnX-5 && x<493 && y>=86 && y<151+extra) ||
                           (x>=9 && x<101 && y>=174+extra && y<202+extra)))
            return ShellAction.ToggleDetails;
        return ShellAction.None;
    }

    static string Command(bool showStatus) { return showStatus?"/status":"/usage"; }
    static float CaretLeft(bool showStatus) {
        return PromptX+Command(showStatus).Length*TerminalText.Cell(PromptEm)+2;
    }

    static RectangleF TabBox(int i) {
        return new RectangleF(TabX[i]-8,TabTop,Tabs[i].Length*8.4f+16,TabHeight);
    }

    static void Centered(Graphics g,Color ink,string text,float cx,float baseline,float em,bool bold=false)
    {
        using(var brush=new SolidBrush(ink))
        using(var path=TerminalText.Glyph(text,bold,em,0,baseline)) {
            RectangleF bounds=path.GetBounds();
            using(var m=new Matrix(1,0,0,1,cx-bounds.Left-bounds.Width/2,0)) path.Transform(m);
            g.FillPath(brush,path);
        }
    }

    static void ShellBackground(Graphics g,Color paper,bool dark,int height)
    {
        using(var shape=Rounded(.5f,.5f,ShellWidth-1,height-1,10))
        using(var body=new SolidBrush(paper))
        using(var strip=new LinearGradientBrush(new PointF(0,0),new PointF(0,HeaderHeight+1),
            Rgb(dark?0x303034:0xf4f3f2),Rgb(dark?0x29292d:0xecebe9)))
        using(var rim=new Pen(Color.FromArgb(dark?46:27,dark?Color.White:Color.Black),1)) {
            g.FillPath(body,shape);
            var saved=g.Save();
            g.SetClip(new RectangleF(0,0,ShellWidth,HeaderHeight));
            g.FillPath(strip,shape);
            g.Restore(saved);
            g.DrawPath(rim,shape);
        }
    }

    static string ShellStatus(Usage u) { return u.MsLeft==0?"Done":"Counting down…"; }

    static void Prompt(Graphics g,float x,float y,Color ink) {
        using(var b=new SolidBrush(ink))
            g.FillPolygon(b,new[]{new PointF(x,y-5.5f),new PointF(x+3.8f,y-5.5f),
                new PointF(x+8.5f,y),new PointF(x+3.8f,y+5.5f),
                new PointF(x,y+5.5f),new PointF(x+4.6f,y)});
    }

    static void Shell(Graphics g,Usage u,Color ink,Color soft,Color accent,
                      bool dark,bool clear,bool expanded,bool showStatus,string clockState,bool deferPanel)
    {
        int extra=expanded?ShellExtra:0;
        Color strong=dark?Rgb(0xfafafa):ink;
        Color rule=clear?Color.FromArgb(160,ink):Rgb(dark?0x515156:0xc9c8c5);
        Color orangeRule=clear?accent:Rgb(dark?0x995e49:0xc28266);

        var t=new Remaining(u.MsLeft);

        // The title strip and prompt are part of the same desktop surface.
        int[] colors={0xff5f57,0xfebc2e,0x28c840};
        for(int i=0;i<colors.Length;i++) {
            using(var b=new SolidBrush(Rgb(colors[i]))) g.FillEllipse(b,12+16*i,9,9,9);
        }
        TerminalText.Symbol(g,soft,"✳",67.6f,13.5f,12);
        TerminalText.Line(g,soft,"Terminal",78.4f,18,12);

        // Leave a gap in the top border for the title, including on transparent desktops.
        int bottom=161+extra;
        using(var edge=new Pen(orangeRule,1))
        using(var divider=new Pen(clear?orangeRule:Rgb(dark?0x59433a:0xdcc5b9),1))
        using(var frame=new GraphicsPath()) {
            frame.AddLine(27,41,14,41);
            frame.AddArc(10,41,8,8,270,-90);
            frame.AddArc(10,bottom-8,8,8,180,-90);
            frame.AddArc(ShellWidth-18,bottom-8,8,8,90,-90);
            frame.AddArc(ShellWidth-18,41,8,8,0,-90);
            frame.AddLine(ShellWidth-14,41,159,41);
            g.DrawPath(edge,frame);
            g.DrawLine(divider,SplitX,48,SplitX,bottom-7);
        }
        TerminalText.Line(g,accent,"Countdown",34,46,14);
        string year=u.TargetYear.ToString(CultureInfo.InvariantCulture);
        TerminalText.Line(g,soft,year,34+10*TerminalText.Cell(14),46,14);

        if(t.Arrived) {
            Centered(g,strong,NewYearShow.Greeting,83,65+extra/2,13,true);
            Centered(g,accent,year,83,146+extra/2,15,true);
            NewYearShow.Star(g,accent,53,141+extra/2,true);
            NewYearShow.Star(g,accent,113,141+extra/2,true);
        } else {
            Centered(g,strong,"Welcome back!",83,69+extra/2,14,true);
            string time=String.Format(CultureInfo.InvariantCulture,
                "{0:00}d {1:00}:{2:00}:{3:00}",t.Days,t.Hours,t.Minutes,t.Seconds);
            TerminalText.Line(g,ink,time,83-time.Length*TerminalText.Cell(14)/2,146+extra/2,14);
        }

        using(var pen=new Pen(rule)) {
            g.DrawLine(pen,9,173+extra,ShellWidth-9,173+extra);
            g.DrawLine(pen,9,202+extra,ShellWidth-9,202+extra);
        }
        Prompt(g,14,188+extra,strong);
        if(t.Arrived) TerminalText.Line(g,ink,ShellStatus(u),StatusRight,193+extra,StatusEm,right:true);
        if(!deferPanel) Panel(g,u,ink,soft,dark,expanded,showStatus,clockState);
    }

    static void Panel(Graphics g,Usage u,Color ink,Color soft,bool dark,bool expanded,
                      bool showStatus,string clockState)
    {
        var t=new Remaining(u.MsLeft);
        Color strong=dark?Rgb(0xfafafa):ink;
        Color violet=Rgb(dark?0xb1b9f9:0x5059aa);
        TerminalText.Line(g,violet,"Settings:",ColumnX,69,14,true);
        for(int i=0;i<Tabs.Length;i++) {
            bool selected=i==(showStatus?0:2);
            if(selected) using(var b=new SolidBrush(violet)) g.FillRectangle(b,TabBox(i));
            TerminalText.Line(g,selected?(dark?Rgb(0x0b0b10):Color.White):strong,
                      Tabs[i],TabX[i],69,14,selected);
        }
        int offset=Math.Abs(u.TargetOffsetMinutes);
        string zone=String.Format(CultureInfo.InvariantCulture,"UTC{0}{1:00}:{2:00}",
            u.TargetOffsetMinutes>=0?"+":"-",offset/60,offset%60);
        string year=u.CalendarYear.ToString(CultureInfo.InvariantCulture);
        string target=u.TargetYear.ToString(CultureInfo.InvariantCulture);
        if(showStatus) {
            TerminalText.Line(g,strong,t.Arrived?"Countdown complete":"Countdown to "+target,ColumnX,103,14,true);
            TerminalText.Line(g,ink,"Target   Jan 1, "+target+" 00:00 ("+zone+")",ColumnX,124,13);
            TerminalText.Line(g,soft,"Clock    "+clockState,ColumnX,145,13);
        } else {
            UsageRow(g,103,t.Arrived?year+" complete":"Current year ("+year+")",t.Arrived?0:1-u.Annual,
                (t.Arrived?"Ended":"Resets")+" Jan 1, "+target+" at 00:00 ("+zone+")",strong,soft,violet,dark);
        }
        if(expanded && !showStatus) {
            var date=t.Arrived?new DateTime(u.CalendarYear,12,31):new DateTime(u.Year,u.Month,u.Day);
            var monthEnd=new DateTime(date.Year,date.Month,1).AddMonths(1);
            var dayEnd=date.AddDays(1);
            string prefix=t.Arrived?"Ended ":"Resets ";
            UsageRow(g,175,t.Arrived?"December "+year:"Current month ("+date.ToString("MMMM",CultureInfo.InvariantCulture)+")",
                t.Arrived?0:1-u.Monthly,prefix+monthEnd.ToString("MMM d",CultureInfo.InvariantCulture)+" at 00:00",
                strong,soft,violet,dark);
            UsageRow(g,247,t.Arrived?"Dec 31, "+year:"Current day ("+date.ToString("MMM d",CultureInfo.InvariantCulture)+")",
                t.Arrived?0:1-u.Daily,prefix+dayEnd.ToString("MMM d",CultureInfo.InvariantCulture)+" at 00:00",
                strong,soft,violet,dark);
        }

        TerminalText.Line(g,strong,Command(showStatus),PromptX,193+(expanded?ShellExtra:0),PromptEm);
    }

    public static string LeftPercent(double fraction)
    {
        string number=(fraction*100).ToString("F2",CultureInfo.InvariantCulture);
        // Reserve zero for the target itself, including the last fraction of a second.
        if(fraction>0 && number=="0.00") return "<0.01%";
        if(fraction<1 && number=="100.00") return ">99.99%";
        return number+"%";
    }

    static void UsageRow(Graphics g,int baseline,string title,double left,string reset,Color ink,Color soft,
                         Color violet,bool dark)
    {
        TerminalText.Line(g,ink,title,ColumnX,baseline,14,true);
        int top=baseline+7;
        var state=g.Save();
        // Snap the ends in device pixels so the last sliver survives at all DPI settings.
        using(var transform=g.Transform)
        using(var track=new SolidBrush(Rgb(dark?0x505370:0xd8daf1)))
        using(var fill=new SolidBrush(violet))
        using(var seam=new SolidBrush(Color.FromArgb(44,track.Color))) {
            float scale=transform.Elements[0];
            g.ResetTransform();
            g.SmoothingMode=SmoothingMode.None;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            int x=(int)Math.Round(ColumnX*scale),y=(int)Math.Round(top*scale);
            int width=(int)Math.Round((ColumnX+TrackWidth)*scale)-x;
            int h=(int)Math.Round((top+15)*scale)-y;
            g.FillRectangle(track,x,y,width,h);
            if(left>0) {
                int lit=Math.Min(width,Math.Max(1,(int)Math.Round(width*left)));
                g.FillRectangle(fill,x,y,lit,h);
                // One faint join per terminal block, as in the original usage screen.
                for(int cell=8;cell<TrackWidth;cell+=8) {
                    int dx=(int)Math.Round(cell*scale);
                    if(dx>=lit) break;
                    g.FillRectangle(seam,x+dx,y,1,h);
                }
            }
        }
        g.Restore(state);
        // Anchor the unit to the same column across 100.00%, 1.00% and <0.01%.
        TerminalText.Line(g,ink,LeftPercent(left)+" left",PercentRight,baseline+19,13.5f,right:true);
        TerminalText.Line(g,soft,reset,ColumnX,baseline+42,13.3f);
    }
}
