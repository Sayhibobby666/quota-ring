using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

internal static class Config {
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName="QuotaRing";
    static string Exe {get {return "\""+Assembly.GetExecutingAssembly().Location+"\"";}}
    static string FilePath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),RunName,"window.txt");}}
    public static bool AtLogin {
        get {
            try {using(var k=Registry.CurrentUser.OpenSubKey(RunKey))
                return k!=null && String.Equals(k.GetValue(RunName) as string,Exe,StringComparison.OrdinalIgnoreCase);}
            catch {return false;}
        }
        set {
            using(var k=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(value) k.SetValue(RunName,Exe,RegistryValueKind.String);
                else if(String.Equals(k.GetValue(RunName) as string,Exe,StringComparison.OrdinalIgnoreCase)) k.DeleteValue(RunName,false);
            }
        }
    }
    public static void Load(ref double x,ref double y,ref bool top) {
        try {
            var p=File.ReadAllLines(FilePath);
            int a,b;
            if(p.Length==3 && Int32.TryParse(p[0],out a) && Int32.TryParse(p[1],out b)) {
                x=a;y=b;top=p[2]!="0";
            }
        } catch {}
    }
    public static bool Save(double x,double y,bool top) {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath,new[]{Math.Round(x).ToString(),Math.Round(y).ToString(),top?"1":"0"});
            return true;
        } catch {return false;}
    }
}

internal class PanelWindow : Window {
    private readonly Face face=new Face();
    private readonly Reader data=new Reader(Reader.DefaultHome);
    private readonly DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    private readonly ToolTip tip=new ToolTip();
    private DateTimeOffset localDue=DateTimeOffset.MinValue, directDue=DateTimeOffset.MinValue, lastTry=DateTimeOffset.MinValue;
    private bool localBusy,closed,moving,pressed;
    private Point down;
    private double startX,startY,anchorX,anchorY;
    private Face.Hit action;
    private DateTimeOffset flashEnd;
    private int lastHover=-2;
    private readonly bool testing;
    private readonly double dpi;
    internal Face Display {get{return face;}}
    public PanelWindow(bool verify=false) {
        testing=verify;
        Title="QuotaRing";
        WindowStyle=WindowStyle.None; AllowsTransparency=true;
        Background=Brushes.Transparent;
        ShowInTaskbar=false; ShowActivated=false;
        ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Icon=Face.GetImage();
        UseLayoutRounding=true;
        Content=face;
        dpi=VisualTreeHelper.GetDpi(face).DpiScaleX;
        var area=SystemParameters.WorkArea;
        anchorX=area.Right-16; anchorY=area.Bottom-16;
        bool pin=true;
        if(!testing) Config.Load(ref anchorX,ref anchorY,ref pin);
        Topmost=pin;
        face.Cursor=Cursors.Hand;
        tip.Background=Face.ColorOf(Face.Surface);tip.Foreground=Face.ColorOf(Face.TextInk);tip.BorderBrush=Face.ColorOf(Face.Edge);
        tip.FontFamily=new FontFamily("Microsoft YaHei UI");tip.Padding=new Thickness(10,6,10,6);
        ToolTipService.SetInitialShowDelay(face,550);ToolTipService.SetShowDuration(face,10000);
        face.MouseLeftButtonDown+=StartMove;
        face.MouseLeftButtonUp+=StopMove;
        face.MouseMove+=Hover;
        face.MouseLeave+=delegate {
            if(!pressed) {face.Hot=Face.Hit.Body;face.Hovered=-1;face.InvalidateVisual();}
        };
        face.LostMouseCapture+=delegate {pressed=false;};
        face.MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e) {ShowMenu();e.Handled=true;};
        PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
            switch(e.Key) {
                case Key.Escape: if(!face.Small) Toggle();break;
                case Key.F5: RefreshAll();break;
                case Key.Return: Toggle();break;
                case Key.Left: if(!face.Small) SelectDay(Math.Max(0,face.Selected-1));break;
                case Key.Right: if(!face.Small) SelectDay(Math.Min(6,face.Selected+1));break;
                case Key.Home: SelectDay(6);break;
                case Key.Apps: ShowMenu();break;
                default:return;
            } e.Handled=true;
        };
        SizeAndPlace();
        Closed+=delegate {closed=true;pulse.Stop();};
        Loaded+=delegate {
            SizeAndPlace();
            if(!testing) {
                pulse.Tick+=delegate {Tick();};
                pulse.Start(); Tick();
            }
        };
    }
    Rect Bounds(double x,double y) {
        var point=new System.Drawing.Point((int)Math.Round(x*dpi),(int)Math.Round(y*dpi));
        var box=Forms.Screen.FromPoint(point).WorkingArea;
        return new Rect(box.Left/dpi,box.Top/dpi,box.Width/dpi,box.Height/dpi);
    }
    static double Clamp(double v,double l,double h) {return Math.Max(l,Math.Min(h,v));}
    private void SizeAndPlace() {
        Width=face.W; Height=face.H;
        var b=Bounds(anchorX-5,anchorY-5);
        Left=Clamp(anchorX-Width,b.Left,b.Right-Width);
        Top=Clamp(anchorY-Height,b.Top,b.Bottom-Height);
        Paint();
    }
    public void BringBack() {
        if(closed) return;
        if(WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
        if(face.Small) Toggle();
        SizeAndPlace();
        Activate();
    }
    internal void Toggle() {
        face.Small=!face.Small;
        ShowInTaskbar=!face.Small;
        face.Hovered=-1; face.Selected=6;
        face.Hot=Face.Hit.Body;
        tip.IsOpen=false;
        SizeAndPlace();
        if(!face.Small && !testing) {
            UpdateStats();
            if((DateTimeOffset.Now-lastTry).TotalSeconds>=90) Query();
        }
    }
    private void Remember() {
        if(!testing && !Config.Save(anchorX,anchorY,Topmost)) Flash("位置未能保存");
    }
    void StartMove(object sender,MouseButtonEventArgs e) {
        down=face.PointToScreen(e.GetPosition(face));startX=Left;startY=Top;
        action=face.Target(e.GetPosition(face));
        pressed=true;moving=false;tip.IsOpen=false;
        face.CaptureMouse();e.Handled=true;
    }
    private void Hover(object sender,MouseEventArgs e) {
        var loc=e.GetPosition(face);
        if(pressed && e.LeftButton==MouseButtonState.Pressed) {
            Point cur=face.PointToScreen(loc);
            double dx=(cur.X-down.X)/dpi,dy=(cur.Y-down.Y)/dpi;
            if(action==Face.Hit.Body && (moving || Math.Abs(dx)+Math.Abs(dy)>4)) {
                moving=true;
                var b=Bounds(cur.X/dpi,cur.Y/dpi);
                Left=Clamp(startX+dx,b.Left,b.Right-Width);
                Top=Clamp(startY+dy,b.Top,b.Bottom-Height);
            }
            return;
        }
        Face.Hit h=face.Target(loc);
        int day=h==Face.Hit.Graph?face.Bar(loc):-1;
        if(face.Hot!=h || face.Hovered!=day || lastHover==-2) {
            face.Hot=h;face.Hovered=day;lastHover=day;
            Paint();
        }
    }
    private void StopMove(object sender,MouseButtonEventArgs e) {
        if(!pressed) return;
        var pos=e.GetPosition(face);
        pressed=false;face.ReleaseMouseCapture();
        if(moving) {
            anchorX=Left+Width;anchorY=Top+Height;
            Remember();moving=false;
        } else if(action==face.Target(pos)) {
            if(face.Small || action==Face.Hit.Fold) Toggle();
            else if(action==Face.Hit.Sync) RefreshAll();
            else if(action==Face.Hit.Menu) ShowMenu();
            else if(action==Face.Hit.Graph) SelectDay(face.Bar(pos));
            else if(pos.Y<54) Toggle();
        }
        e.Handled=true;
    }
    internal void SelectDay(int n) {face.Selected=n;face.Hovered=-1;Paint();}
    private void Flash(string s) {face.Status=s;flashEnd=DateTimeOffset.Now.AddSeconds(4);Paint();}
    private void Paint() {
        if(closed) return;
        string msg="";
        string info="QuotaRing · Codex 用量";
        if(face.Valid(face.Week)) info+="\n每周剩余 "+face.Week.Percent+"，"+face.ResetLabel(face.Week);
        else info+="\n"+face.QuotaHint;
        if(face.Valid(face.Five)) info+="\n5 小时剩余 "+face.Five.Percent+"，"+face.ResetLabel(face.Five);
        if(!face.NoData) info+="\n今日本机 "+Face.Number(face.Stats.Today.Tokens)+" Token（含缓存输入）";
        else if(!localBusy) info+="\n请先在本机使用 Codex，再刷新统计";
        if(face.Issue && !face.NoData) info+="\n部分本机记录读取失败";
        if(face.Limits!=null) info+="\n"+(face.Limits.Direct?"账号更新于 ":"本机额度记录于 ")+face.Limits.At.LocalDateTime.ToString("M/d HH:mm");
        if(face.Failed && face.Valid(face.Week)) info+="，账号刷新失败";
        if(face.Small) msg=info+"\n单击展开，拖动换位置，右键设置";
        else if(face.Hot==Face.Hit.Sync) msg="刷新账号额度和本机用量  F5";
        else if(face.Hot==Face.Hit.Fold) msg="收起  Esc";
        else if(face.Hot==Face.Hit.Menu) msg="置顶、开机自启与退出";
        else if(face.Hot==Face.Hit.Graph && !face.NoData) {
            var r=face.Stats;
            msg="点击日期可固定查看，再点今天返回\n近 7 天合计 "+Face.Number(r.Total)+" Token";
        }
        if(!Object.Equals(tip.Content,msg)) {tip.IsOpen=false;tip.Content=msg;face.ToolTip=msg.Length==0?null:tip;}
        string shortTitle="QuotaRing";
        if(face.Valid(face.Week)) shortTitle+=" · 周剩余 "+face.Week.Percent;
        if(!face.NoData) shortTitle+=" · 本机今日 "+Face.Number(face.Stats.Today.Tokens)+" Token";
        if(face.Stats!=null) shortTitle+=" · "+face.Stats.Now.LocalDateTime.ToString("HH:mm:ss");
        if(Title!=shortTitle) Title=shortTitle;
        AutomationProperties.SetName(face,info);
        face.Cursor=face.Small || face.Hot!=Face.Hit.Body?Cursors.Hand:Cursors.Arrow;
        face.InvalidateVisual();
    }
    private MenuItem Choice(string title,Action onClick,bool? check=null) {
        var m=new MenuItem {Header=title,Foreground=Face.ColorOf(Face.TextInk),Background=Face.ColorOf(Face.Surface)};
        if(check.HasValue) {m.IsCheckable=true;m.IsChecked=check.Value;}
        var box=new FrameworkElementFactory(typeof(Border));
        box.Name="item";
        box.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));
        box.SetValue(Border.PaddingProperty,new Thickness(11,6,11,6));
        box.SetValue(Border.BackgroundProperty,Face.ColorOf(Face.Surface));
        var caption=new FrameworkElementFactory(typeof(TextBlock));
        caption.Name="caption";
        caption.SetValue(TextBlock.ForegroundProperty,Face.ColorOf(Face.TextInk));
        caption.SetValue(TextBlock.TextProperty,title);
        caption.SetValue(TextBlock.MinWidthProperty,124.0);
        var row=new FrameworkElementFactory(typeof(Grid));
        row.AppendChild(caption);
        box.AppendChild(row);
        if(check.HasValue) {
            var mark=new FrameworkElementFactory(typeof(TextBlock));
            mark.SetValue(TextBlock.TextProperty,check.Value?"✓":"○");
            mark.SetValue(TextBlock.FontFamilyProperty,new FontFamily("Segoe UI Symbol"));
            mark.SetValue(TextBlock.HorizontalAlignmentProperty,HorizontalAlignment.Right);
            mark.SetValue(TextBlock.ForegroundProperty,Face.ColorOf(check.Value?Face.Accent:Face.Dim));
            row.AppendChild(mark);
        }
        var template=new ControlTemplate(typeof(MenuItem)){VisualTree=box};
        var highlight=new Trigger { Property=MenuItem.IsHighlightedProperty,Value=true };
        highlight.Setters.Add(new Setter(Border.BackgroundProperty,Face.ColorOf(Face.Highlight),"item"));
        highlight.Setters.Add(new Setter(TextBlock.ForegroundProperty,Face.ColorOf(Face.Accent),"caption"));
        template.Triggers.Add(highlight);
        m.Template=template;
        m.Click+=delegate {onClick();};
        return m;
    }
    private void ShowMenu() {
        tip.IsOpen=false;
        var menu=new ContextMenu {PlacementTarget=face,Placement=PlacementMode.MousePoint,
            Background=Face.ColorOf(Face.Surface),BorderBrush=Face.ColorOf(Face.Edge),Foreground=Face.ColorOf(Face.TextInk),
            FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13,Padding=new Thickness(3,5,3,5)};
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        frame.SetValue(Border.BorderBrushProperty,Face.ColorOf(Face.Edge));
        frame.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        frame.SetValue(Border.PaddingProperty,new Thickness(5));
        frame.SetValue(Border.BackgroundProperty,Face.ColorOf(Face.Surface));
        frame.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        menu.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=frame};
        menu.Items.Add(Choice(face.Small?"展开用量":"收起小窗",Toggle));
        menu.Items.Add(Choice("立即刷新",RefreshAll));
        menu.Items.Add(Choice("始终置顶",delegate {Topmost=!Topmost;Remember();},Topmost));
        menu.Items.Add(Choice("开机自启",delegate {
            try { Config.AtLogin=!Config.AtLogin; Flash(Config.AtLogin?"已开启开机自启":"已关闭开机自启"); }
            catch {MessageBox.Show(this,"未能修改当前用户的开机启动设置。","QuotaRing");}
        },Config.AtLogin));
        menu.Items.Add(Choice("统计说明",ShowNotes));
        menu.Items.Add(Choice("退出小窗",Close));
        menu.IsOpen=true;
    }
    private void ShowNotes() {
        MessageBox.Show(this,
            "QuotaRing 是独立开发的第三方小工具，与 OpenAI 无隶属关系。"+
            "\n\n看不到数字？\n打开 Windows 版 Codex，登录后使用一次，再点右上角的刷新按钮。横线表示缺少有效数据。"+
            "\n\n账号额度\n小窗通过已安装的 Codex 查询额度，也会读取近期本机记录。共享账号在其他设备的使用可能影响余额。账号没有提供的窗口不会估算。"+
            "超过 15 分钟未更新或到了重置时间，旧数字会隐藏。"+
            "\n\n本机 Token\n按本机零点分日，汇总当前 Codex 目录下的会话和归档，并去除重复计数。不同账号共用此目录时会合并统计。"+
            "输入包含缓存，输出包含推理。删除记录会影响结果。近 5 小时按当前时间向前滚动计算。"+
            "\n\nK = 千，M = 百万，B = 十亿。Token 数不能直接换算成额度。"+
            "\n\n点击小窗展开，悬停或点击日期可看明细。右键可设置置顶、开机自启和退出。",
            "QuotaRing · 统计说明",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    private void Tick() {
        var now=DateTimeOffset.Now;
        bool weekOk=face.Valid(face.Week),fiveOk=face.Valid(face.Five);
        bool needsPaint=face.Clock.Minute!=now.Minute;
        face.Clock=now;
        needsPaint|=weekOk!=face.Valid(face.Week) || fiveOk!=face.Valid(face.Five);
        if(face.Status!=null && now>=flashEnd) {face.Status=null;needsPaint=true;}
        if(now>=localDue || now.AddMinutes(1)<localDue) UpdateStats();
        bool expired=(face.Week!=null && !face.Valid(face.Week)) || (face.Five!=null && !face.Valid(face.Five));
        if(expired && (now-lastTry).TotalMinutes>=2) Query();
        else if(now>=directDue || now.AddMinutes(12)<directDue) {
            // Recent Codex events already include quota. Avoid starting a second client during active use.
            if(face.Limits==null || (now-face.Limits.At).TotalMinutes>4 || lastTry==DateTimeOffset.MinValue) Query();
            else directDue=now.AddMinutes(4);
        }
        if(needsPaint) Paint();
    }
    internal void ApplyStats(Report r) {
        if(face.Stats!=null && r.Today.Date!=face.Stats.Today.Date) face.Selected=6;
        face.Stats=r;face.LocalFailed=false;
        face.Limits=Quota.Latest(face.Limits,r.Local);
        if(r.Local!=null && r.Local.At>lastTry && !face.MissingApp) face.Failed=false;
        if(Width!=face.W) SizeAndPlace(); else Paint();
    }
    private async void UpdateStats() {
        if(localBusy || testing) return;
        localBusy=true;
        try {
            var r=await Task.Run(()=>data.Scan(DateTimeOffset.Now));
            if(!closed) ApplyStats(r);
        } catch {face.LocalFailed=true;Paint();}
        finally {localBusy=false;localDue=DateTimeOffset.Now.AddSeconds(15);}
    }
    private async void Query() {
        if(testing || face.Syncing || closed) return;
        face.Syncing=true;lastTry=DateTimeOffset.Now;Paint();
        try {
            bool available=false;
            var q=await Task.Run(()=>Quota.FromReply(LiveQuota.Read(out available),DateTimeOffset.Now));
            face.MissingApp=!available;
            face.Failed=q==null;
            face.Limits=Quota.Latest(face.Limits,q);
        } catch {face.Failed=true;}
        finally {
            face.Syncing=false;
            directDue=DateTimeOffset.Now.AddMinutes(face.Failed?5:10);
            if(!closed) { if(Width!=face.W) SizeAndPlace(); else Paint(); }
        }
    }
    void RefreshAll() {
        UpdateStats();
        if(!face.Syncing && (DateTimeOffset.Now-lastTry).TotalSeconds>=5) Query();
        else if(!face.Syncing) Flash("刚刚已刷新");
    }
}

internal class Entry {
    // Scope notifications to this copy of QuotaRing, this Windows user and session.
    // The name is a fixed-length identifier, even for long Unicode paths.
    private static string InstanceName() {
        string path=Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
        using(var user=WindowsIdentity.GetCurrent())
        using(var hash=SHA256.Create()) {
            var bytes=Encoding.UTF8.GetBytes(user.User.Value+"\n"+path.ToUpperInvariant());
            return @"Local\QuotaRing."+BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
        }
    }

    private static bool Acquire(Mutex gate,int timeout) {
        try {return gate.WaitOne(timeout);}
        catch(AbandonedMutexException) {return true;}
    }

    [STAThread]
    static int Main(string[] args) {
        bool quit=Array.IndexOf(args,"--quit")>=0;
        try {
            string id=InstanceName();
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,id+".Show"))
            using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,id+".Quit"))
            using(var gate=new Mutex(false,id+".Owner")) {
                if(!Acquire(gate,0)) {
                    if(!quit) {show.Set();return 0;}
                    stop.Set();
                    if(!Acquire(gate,5000)) return 1;
                }
                try {
                    // --quit never starts a window, queries Codex or scans user files.
                    if(quit) return 0;
                    var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                    var win=new PanelWindow();
                    if(Array.IndexOf(args,"--expanded")>=0)
                        win.Loaded+=delegate {if(win.Display.Small) win.Toggle();};
                    var expand=Listen(app,show,win.BringBack);
                    var close=Listen(app,stop,win.Close);
                    try {return app.Run(win);}
                    finally {expand.Unregister(null);close.Unregister(null);}
                }
                finally {gate.ReleaseMutex();}
            }
        } catch(Exception) {
            if(!quit) MessageBox.Show("无法启动小窗。请确认使用 Windows、已安装 .NET Framework 4.8，并从完整的发布包中运行 QuotaRing。","QuotaRing");
            return 1;
        }
    }
    private static RegisteredWaitHandle Listen(Application app,WaitHandle signal,Action handler) {
        return ThreadPool.RegisterWaitForSingleObject(signal,delegate(object state,bool timed) {
            if(!timed && !app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke(handler);
        },null,Timeout.Infinite,false);
    }
}
