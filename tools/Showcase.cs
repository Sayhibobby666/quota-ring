using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;

// Synthetic data only. This entry point never constructs the reader or the live client.
static class Showcase {
    [STAThread] static void Main(string[] args) {
        var date=new DateTimeOffset(new DateTime(2026,4,16,10,15,0));
        var r=new Report(date){Files=1,FiveHours=368520};
        var totals=new long[]{320850,1440920,825680,468890,1025470,510608,1248640};
        for(int i=0;i<7;i++){
            r.Days[i].Tokens=totals[i];r.Days[i].Output=totals[i]/20;
            r.Days[i].Input=totals[i]-r.Days[i].Output;r.Days[i].Cached=totals[i]/2;
        }
        var limit=new Quota{At=date,Direct=true,Week=new WindowLimit{Left=72,Reset=date.AddDays(3).AddHours(1)},
            Five=new WindowLimit{Left=53,Reset=date.AddHours(2)}};
        var badge=new Face{Small=true,Clock=date,Limits=limit,Stats=r};
        var details=new Face{Small=false,Clock=date,Limits=limit,Stats=r};
        Directory.CreateDirectory(args[0]);
        File.WriteAllBytes(Path.Combine(args[0],"ring.png"),badge.RenderPng(2));
        File.WriteAllBytes(Path.Combine(args[0],"details.png"),details.RenderPng(1.5));
    }
}
