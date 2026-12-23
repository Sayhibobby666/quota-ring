using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Offline UI test. Only the fixture, never the user's files, supplies the screen data.
static class DialChecks {
    static readonly DateTimeOffset now=new DateTimeOffset(2026,12,23,23,59,59,TimeSpan.FromHours(8));
    static void Assert(bool p,string why) {if(!p) throw new InvalidDataException(why);}
    enum Hue { Neutral, Indigo, Yellow, Red }
    static Hue HueOf(byte[] a,int offset) {
        int b=a[offset], g=a[offset+1], r=a[offset+2];
        if(a[offset+3]<200) return Hue.Neutral;
        if(b>r+45 && b>g+30 && b>135) return Hue.Indigo;
        if(r>b+45 && g>b+40 && r>=g-20) return Hue.Yellow;
        if(r>g+45 && r>b+45) return Hue.Red;
        return Hue.Neutral;
    }
    static byte[] Render(double s,double? weekly,bool expired=false,bool afterMidnight=false,double? five=null) {
        var stamp=now.AddSeconds(afterMidnight?2:0);
        var r=new Report(stamp) {Files=1,FiveHours=afterMidnight?974:93};
        r.Today.Tokens=afterMidnight?1:39881756;
        var quota=new Quota {At=now,
            Week=weekly.HasValue?new WindowLimit {Left=weekly.Value,Reset=expired?now:now.AddDays(3)}:null,
            Five=five.HasValue?new WindowLimit {Left=five.Value, Reset=now.AddHours(1)}:null};
        var face=new Face {Clock=stamp,Limits=quota,Stats=r,Small=true};
        Assert(face.W==76 && face.H==76,"Compact WPF size is not 76 x 76");
        using(var stream=new MemoryStream(face.RenderPng(s))) {
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            int n=(int)(76*s);
            Assert(frame.PixelWidth==n && frame.PixelHeight==n,"Unexpected output dimensions");
            var bitmap=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
            byte[] pixels=new byte[n*n*4];
            bitmap.CopyPixels(pixels,4*n,0);
            Assert(pixels[3]==0 && pixels[4*n-1]==0 && pixels[pixels.Length-1]==0,"Expected transparent circular corners");
            return pixels;
        }
    }
    static double Ring(byte[] pixels,double s,double pct) {
        int n=(int)(76*s), active=0, errors=0, wrongHue=0, iconPixels=0;
        Hue target=pct<10?Hue.Red:pct<20?Hue.Yellow:Hue.Indigo;
        // Mark 720 evenly spaced centers of the track, beginning at 12 o'clock.
        for(int i=0;i<720;i++) {
            double f=(i+0.5)/720.0,t=f*2*Math.PI;
            int x=(int)((38+33.6*Math.Sin(t))*s),y=(int)((38-33.6*Math.Cos(t))*s);
            Hue color=HueOf(pixels,4*(n*y+x));
            bool on=color!=Hue.Neutral;
            if(on) {active++;if(color!=target) wrongHue++;}
            // Skip 2% on either side of the segment endpoint and its circular cap.
            if(f>.02 && f<.98 && Math.Abs(f-pct/100)>.02 && on!=(f<pct/100)) errors++;
        }
        for(int y=(int)(9*s);y<26*s;y++)
            for(int x=(int)(28*s);x<48*s;x++)
                if(HueOf(pixels,4*(y*n+x))==Hue.Indigo) iconPixels++;
        double painted=active*100.0/720;
        Assert(iconPixels>30*s*s,"No visible Codex blue icon");
        Assert(Math.Abs(painted-pct)<=0.9,"Unexpected arc length "+painted+" expected "+pct);
        Assert(errors==0,"Wrong arc origin, sweep or gaps at "+pct+"% ("+errors+")");
        Assert(wrongHue<=2,"Wrong arc hue at "+pct+"% ("+wrongHue+" pixels)");
        if(pct==0) Assert(active==0,"Nonzero arc on a zero or unavailable value");
        return painted;
    }
    static int RedDigits(byte[] image,double s) {
        int n=(int)(76*s), count=0;
        for(int y=(int)(29*s);y<(int)(49*s);y++)
            for(int x=(int)(18*s);x<(int)(58*s);x++)
                if(HueOf(image,4*(y*n+x))==Hue.Red) count++;
        return count;
    }
    [STAThread] static int Main() {
        try {
            foreach(double s in new double[]{1,1.25,1.5,2}) {
                Console.Write("Scale {0} visible sweep including caps",s);
                foreach(double q in new double[]{0,1,2,3,9,10,15,19,20,50,51,67,68,98,99,100}) {
                    var image=Render(s,q);
                    Console.Write(" {0}={1:0.0}% ",q,Ring(image,s,q));
                    if(q<10) Assert(RedDigits(image,s)>15,"Missing red central digits at "+q);
                }
                var normal=Render(s,68);
                Assert(normal.SequenceEqual(Render(s,68,false,true)),"Date rollover or token total changes badge");
                Assert(normal.SequenceEqual(Render(s,68,false,false,1)),"Five-hour value changes badge");
                Assert(normal.SequenceEqual(Render(s,68,false,false,100)),"Full five-hour value changes badge");
                foreach(var inactive in new[]{Render(s,null),Render(s,68,true),Render(s,null,false,false,99)}) {
                    Ring(inactive,s,0);
                    Assert(!inactive.SequenceEqual(Render(s,0)),"Unavailable and exhausted values are identical");
                }
                Console.WriteLine("PASS");
            }
            return 0;
        } catch(Exception err) { Console.Error.WriteLine(err);return 1; }
    }
}
