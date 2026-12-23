using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.IO;

internal class Face : FrameworkElement {
    internal const double FullW=348,FullH=472,MiniW=76,MiniH=76;
    internal const int Accent=0x4655CD, Surface=0xFCFDFF, TextInk=0x1B223B, Hint=0x4D5774, Dim=0x636D88,
        Divider=0xE2E6F1, Edge=0xCAD1E4, Track=0xE4E9F6, Highlight=0xE9EDFF;
    private const int Good=0x278267, Warn=0xE6AA20, Low=0xE8554D;
    internal enum Hit { Body, Sync, Menu, Fold, Graph }
    public bool Small=true,Syncing,Failed,LocalFailed,MissingApp;
    public Report Stats;
    public Quota Limits;
    public DateTimeOffset Clock=DateTimeOffset.Now;
    public int Selected=6,Hovered=-1;
    public Hit Hot;
    public string Status;
    static readonly CultureInfo CN=CultureInfo.GetCultureInfo("zh-CN");
    static readonly Typeface Regular=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    static readonly Typeface Strong=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
    static readonly Typeface Digits=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static readonly Typeface Compact=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
    static readonly BitmapSource Logo=GetImage();
    public Face() {
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
    }
    static readonly Dictionary<int,SolidColorBrush> brushes=new Dictionary<int,SolidColorBrush>();
    internal static BitmapSource GetImage() {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("quotaring.png")) {
            var b=new BitmapImage();
            b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.StreamSource=s; b.EndInit(); b.Freeze();
            return b;
        }
    }
    internal static SolidColorBrush ColorOf(int rgb) {
        SolidColorBrush v;
        if(!brushes.TryGetValue(rgb,out v)) {
            v=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
            v.Freeze(); brushes.Add(rgb,v);
        }
        return v;
    }
    static Pen PenOf(int rgb,double width) {
        return new Pen(ColorOf(rgb),width) {StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
    }
    public static string Short(long n) {
        if(n>=1000000000L) return (n/1000000000.0).ToString("0.##",CN)+"B";
        if(n>=1000000) return (n/1000000.0).ToString(n>=100000000?"0.#":"0.##",CN)+"M";
        if(n>=1000) return (n/1000.0).ToString("0.#",CN)+"K";
        return n.ToString(CN);
    }
    public static string Number(long n) {return n.ToString("N0",CN);}
    public bool Valid(WindowLimit w) {
        if(w==null || Limits==null || w.Expired(Clock)) return false;
        // A failed read should never make an old or future snapshot look current.
        var age=(Clock-Limits.At).TotalMinutes;
        return age>=-1 && age<15;
    }
    public string QuotaHint {
        get {
            if(Syncing) return "正在查询账号额度…";
            if(MissingApp) return "未找到受支持的 Codex 桌面版";
            if(Week!=null && Week.Expired(Clock)) return "已到重置时间，等待更新";
            if(Failed) return "未能获取账号额度";
            if(Week!=null) return "旧额度已隐藏，请刷新";
            return Limits==null?"尚未获取额度":"账号未提供每周额度";
        }
    }
    private string NextStep {
        get {
            if(Syncing) return "请稍候";
            if(MissingApp) return "请安装并登录后刷新";
            if(Failed || Limits==null) return "检查网络及 Codex 登录后刷新";
            return Week==null?"可在下方查看本机用量":"点击右上角刷新";
        }
    }
    public static int Signal(double n) {return n<10 ? Low : n<20 ? Warn : Accent;}
    private static int PercentInk(double n) {return n<10 ? 0xC83832 : n<20 ? 0x966000 : TextInk;}
    public WindowLimit Week {get{return Limits==null ? null : Limits.Week;}}
    public WindowLimit Five {get{return Limits==null ? null : Limits.Five;}}
    public bool NoData { get{return Stats==null || (Stats.Files==0 && Stats.Total==0);} }
    public bool Issue {get{return LocalFailed || (Stats!=null && Stats.Errors!=0);}}
    public double W {get{return Small ? MiniW : FullW;}}
    public double H {get{return Small ? MiniH : FullH;}}
    public Hit Target(Point p) {
        if(Small) return Hit.Body;
        if(p.Y>=9 && p.Y<49) {
            if(p.X>=297) return Hit.Fold;
            if(p.X>=260) return Hit.Menu;
            if(p.X>=221) return Hit.Sync;
        }
        if(p.Y>=292 && p.Y<=384 && p.X>=20 && p.X<328) return Hit.Graph;
        return Hit.Body;
    }
    public int Bar(Point p) {return Math.Max(0,Math.Min(6,(int)((p.X-20)/44)));}
    public string ResetLabel(WindowLimit w) {
        if(!Valid(w)) return "等待更新";
        if(!w.Reset.HasValue) return "重置时间未提供";
        DateTime dt=w.Reset.Value.LocalDateTime;
        string day=dt.Date==Clock.LocalDateTime.Date?"今天":dt.Date==Clock.LocalDateTime.Date.AddDays(1)?"明天":dt.ToString("M 月 d 日",CN);
        return day+" "+dt.ToString("HH:mm",CN)+" 重置";
    }
    public string Countdown(WindowLimit w) {
        if(w==null || !w.Reset.HasValue || !Valid(w)) return "";
        var t=w.Reset.Value-Clock;
        if(t.TotalMinutes<1) return "不到 1 分钟";
        if(t.Days>0) return "还有 "+t.Days+" 天 "+t.Hours+" 小时";
        if(t.Hours>0) return "还有 "+t.Hours+" 小时 "+t.Minutes+" 分钟";
        return "还有 "+t.Minutes+" 分钟";
    }
    private DrawingContext d;
    private void Txt(string content,double x,double y,double size,int color,Typeface type=null,int align=0,double max=1000) {
        if(String.IsNullOrEmpty(content)) return;
        double scale=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var text=new FormattedText(content,CN,FlowDirection.LeftToRight,type??Regular,size,ColorOf(color),scale);
        if(text.Width>max) {text.SetFontSize(size*max/text.Width);}
        var pos=x-(align==2?text.Width:align==1?text.Width/2:0);
        d.DrawText(text,new Point(Math.Round(pos*scale)/scale,Math.Round((y-text.Height/2)*scale)/scale));
    }
    void Line(double x,double y,double xx,double yy,int col,double sw=1) {
        d.DrawLine(PenOf(col,sw),new Point(x,y),new Point(xx,yy));
    }
    void Box(double x,double y,double w,double h,double radius,int bg,int stroke=0,double width=1) {
        if(w<=0 || h<=0) return;
        d.DrawRoundedRectangle(ColorOf(bg),stroke==0?null:PenOf(stroke,width),new Rect(x,y,w,h),radius,radius);
    }
    void Ring(double x,double y,double r,double value,int col,double width) {
        d.DrawEllipse(null,PenOf(Track,width),new Point(x,y),r,r);
        if(value<=0.0) return;
        var progress=PenOf(col,width);
        if(col==Accent) {
            // Keep the gradient fixed on the dial as the arc changes length.
            progress.Brush=new LinearGradientBrush(ColorOf(0x4963F5).Color,ColorOf(0x8E83FF).Color,
                new Point(x-r,y+r),new Point(x+r,y-r)) {MappingMode=BrushMappingMode.Absolute};
        }
        if(value>=100.0) {d.DrawEllipse(null,progress,new Point(x,y),r,r);return;}
        // Round ends extend beyond the centre line. Inset both ends so the
        // visible sweep matches the percentage, including at 98% and 99%.
        double sweep=value*Math.PI/50;
        double inset=Math.Asin(width/(2*r));
        if(sweep<=inset*2) {
            inset=0;
            progress.StartLineCap=progress.EndLineCap=PenLineCap.Flat;
        }
        double end=sweep-inset;
        var shape=new StreamGeometry();
        using(var g=shape.Open()) {
            g.BeginFigure(new Point(x+r*Math.Sin(inset),y-r*Math.Cos(inset)),false,false);
            g.ArcTo(new Point(x+r*Math.Sin(end),y-r*Math.Cos(end)),new Size(r,r),0,end-inset>Math.PI,SweepDirection.Clockwise,true,false);
        }
        d.DrawGeometry(null,progress,shape);
    }
    private void Chevron(double x,double y,bool down) {
        int h=down?3:-3;
        Line(x-5,y-h,x,y+h,Hint,1.6); Line(x,y+h,x+5,y-h,Hint,1.6);
    }
    void DrawMini() {
        // The badge always shows the weekly window, even when other quotas change.
        var wk=Week;
        bool known=Valid(wk);
        var paper=new LinearGradientBrush(Colors.White,ColorOf(0xF8FAFF).Color,new Point(.25,0),new Point(.75,1));
        d.DrawEllipse(paper,PenOf(Edge,.8),new Point(38,38),37.55,37.55);
        Ring(38,38,33.6,known?wk.Left:0,known?Signal(wk.Left):Dim,4.4);
        d.DrawImage(Logo,new Rect(27.5,7.4,21,21));
        Txt(known?wk.Percent:"—",38,38,22,known?PercentInk(wk.Left):Dim,Compact,1,54);
        Txt("周剩余",38,57.2,10,Hint,Strong,1);
    }
    void DrawHeader() {
        d.DrawImage(Logo,new Rect(17,8,36,36));
        Txt("QuotaRing",61,27,18,TextInk,Digits);
        if(Hot==Hit.Fold || Hot==Hit.Menu || Hot==Hit.Sync) {
            Box((Hot==Hit.Fold?312:Hot==Hit.Menu?276:239)-15,12,30,30,8,Highlight);
        }
        int color=Syncing ? Accent : Hint;
        var shape=new StreamGeometry();
        using(var s=shape.Open()) {
            s.BeginFigure(new Point(245.2,30.4),false,false);
            s.ArcTo(new Point(244.9,23.6),new Size(7.1,7.1),0,true,SweepDirection.Clockwise,true,false);
        }
        d.DrawGeometry(null,PenOf(color,1.5),shape);
        Line(245.3,19,245.3,24.5,color,1.5); Line(240.1,24.5,245.3,24.5,color,1.5);
        for(int i=-1;i<=1;i++) d.DrawEllipse(ColorOf(Hint),null,new Point(276+5*i,27),1.45,1.45);
        Chevron(312,27,true);
        Line(20,54.5,328,54.5,Divider);
    }
    void DrawQuota() {
        var wk=Week;var f=Five;
        var ok=Valid(wk);
        var col=ok?Signal(wk.Left):Dim;
        Ring(69,118,41,ok?wk.Left:0,col,6);
        Txt(ok?wk.Percent:"—",69,116,26,ok?PercentInk(wk.Left):Dim,Digits,1,66);
        Txt("每周剩余",135,88,16,Accent,Strong);
        Txt(ok?ResetLabel(wk):QuotaHint,135,117,14,TextInk,Regular,0,193);
        Txt(ok?Countdown(wk):NextStep,135,144,12,Hint,Regular,0,193);
        Box(20,176,308,57,11,0xEFF2FD);
        if(f==null) {
            Txt("5 小时额度",33,191.5,13,TextInk);
            Txt(Limits!=null?"账号未提供":Syncing?"正在查询…":"暂无数据",315,191.5,12,Hint,Regular,2);
            Txt("近 5 小时本机用量",33,215.5,12,Hint);
            Txt(NoData?"—":Number(Stats.FiveHours)+" Token",315,215.5,13,TextInk,Digits,2,156);
        } else {
            Txt("5 小时剩余",33,194,13,TextInk);
            Txt(Valid(f)?f.Percent:"—",112,193.5,16,Valid(f)?PercentInk(f.Left):Hint,Digits,0,55);
            Txt(ResetLabel(f),315,194,12,Hint,Regular,2,139);
            Box(33,214,282,5,2.5,0xD7DDF3);
            if(Valid(f)) Box(33,214,282*f.Left/100,5,2.5,Signal(f.Left));
        }
    }
    void DrawStats() {
        int j=Hovered>=0 ? Hovered:Selected;
        var r=Stats??new Report(Clock);var row=r.Days[j];
        string label=(j==6?"今日":row.Date.ToString("M/d",CN)+" ")+"本机 Token";
        Txt(label,22,254,12,Hint,Regular);
        Txt("近 7 天合计",326,254,12,Hint,Regular,2);
        Txt(NoData?"—":Number(row.Tokens),20,277,26,TextInk,Digits,0,197);
        Txt(NoData?"—":Short(r.Total),326,278,18,Accent,Digits,2,96);
        long peak=Math.Max(1,r.Days.Max(v=>v.Tokens));
        for(int i=0;i<7;i++) {
            var day=r.Days[i];
            double x=42+i*44, h=day.Tokens>0?Math.Max(4,Math.Round(55.0*day.Tokens/peak)):2;
            bool chosen=(i==j);
            Box(x-11,355-h,22,h,Math.Min(5,h/2),chosen ? Accent : 0xB0BBEF);
            Txt(i==6?"今天":day.Date.ToString("M/d",CN),x,371,11,chosen?Accent:Hint,chosen ? Strong : Regular,1);
        }
        Txt("输入",22,396,12,Hint);
        Txt(NoData?"—":Number(row.Input),57,396,13,TextInk,Digits,0,116);
        Txt("输出",193,396,12,Hint);
        Txt(NoData?"—":Number(row.Output),326,396,13,TextInk,Digits,2,94);
        Txt("其中缓存输入",22,417,12,Hint);
        Txt(NoData?"—":Number(row.Cached),105,417,12,Hint,Digits);
        Txt("已含在输入内",326,417,11,Dim,Regular,2);
    }
    void DrawFoot() {
        Line(20,435.5,328,435.5,Divider);
        bool stale=Limits==null || (Week!=null && !Valid(Week)) || (Five!=null && !Valid(Five));
        bool problem=Failed || stale || Issue;
        string source=Limits==null?"":(Limits.Direct?"账号":"本机额度记录")+" "+
            Limits.At.LocalDateTime.ToString(Limits.At.LocalDateTime.Date==Clock.LocalDateTime.Date?"HH:mm":"M/d HH:mm",CN);
        string text=Status??(Syncing?"正在刷新账号额度…":
            LocalFailed?"本机统计失败，请稍后刷新":
            NoData && Stats!=null?"暂无记录，请先使用 Codex":
            Issue?"部分本机记录读取失败":
            Limits==null?"额度暂不可用":
            Failed?"上次额度 "+Limits.At.LocalDateTime.ToString("M/d HH:mm",CN):source);
        d.DrawEllipse(ColorOf(problem?Warn:Good),null,new Point(26,453),3,3);
        Txt(text,37,453,11,Hint,Regular,0,186);
        Txt(Stats==null?"正在统计…":"本机 "+Stats.Now.LocalDateTime.ToString("HH:mm:ss",CN),326,453,11,Hint,Regular,2,105);
    }
    protected override void OnRender(DrawingContext context) {
        base.OnRender(context);d=context;
        if(Small) DrawMini();
        else {
            Box(1,1,W-2,H-2,19,Surface,Edge,1.4);
            DrawHeader(); DrawQuota(); DrawStats(); DrawFoot();
        }
        d=null;
    }
    public byte[] RenderPng(double factor) {
        Measure(new Size(W,H)); Arrange(new Rect(0,0,W,H));UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(W*factor),(int)Math.Ceiling(H*factor),96*factor,96*factor,PixelFormats.Pbgra32);
        bitmap.Render(this);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var mem=new MemoryStream()) {encoder.Save(mem);return mem.ToArray();}
    }
}
