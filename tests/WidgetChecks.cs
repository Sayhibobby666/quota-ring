using System;
using System.Windows;
class WidgetChecks {
    static void Check(bool value,string label) { if(!value) throw new Exception(label); }
    [STAThread] static void Main() {
        var w=new PanelWindow(true);
        var f=w.Display;
        var now=DateTimeOffset.Now;
        var r=new Report(now){Files=1,Local=new Quota{At=now,Week=new WindowLimit{Left=53,Reset=now.AddDays(2)}}};
        w.ApplyStats(r);
        Check(f.Small && w.Topmost && !w.ShowInTaskbar && w.Width==76 && w.Height==76,"badge");
        var x=w.Left; var y=w.Top;
        w.Toggle();
        Check(!f.Small && w.Height==Face.FullH && w.Width==Face.FullW,"details");
        for(int i=0;i<7;i++) {
            var p=new Point(42+44*i,350); w.SelectDay(i);
            Check(f.Target(p)==Face.Hit.Graph && f.Bar(p)==i && f.Selected==i,"day");
        }
        Check(f.Target(new Point(238,27))==Face.Hit.Sync && f.Target(new Point(276,27))==Face.Hit.Menu && f.Target(new Point(311,26))==Face.Hit.Fold,"buttons");
        w.Toggle();
        Check(f.Small && w.Left==x && w.Top==y && f.Selected==6,"collapse");
        Check(f.Valid(f.Week) && !f.Valid(f.Five),"weekly only");
        f.Clock=now.AddMinutes(16);
        Check(!f.Valid(f.Week),"stale");
        f.Clock=now; f.Limits=null; f.MissingApp=true;
        Check(!f.Valid(f.Week) && !String.IsNullOrWhiteSpace(f.QuotaHint),"unavailable app");
        Console.WriteLine("PASS badge, details, seven days, placement, unavailable and stale data");
    }
}
