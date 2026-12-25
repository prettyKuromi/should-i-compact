using System;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Threading.Tasks;
using System.IO;
using System.Threading;
using System.Runtime.InteropServices;

class Selection {
    string current;
    public string Current {get{return current;}}
    public int Version {get;private set;}
    // Invalidate outstanding work even if the same title is selected again later.
    public bool Change(string title){
        if(title==current)return false;
        current=title;Version++;return true;
    }
}
partial class PanelWindow:Form {
    readonly Catalog catalog=new Catalog();
    readonly NotifyIcon tray=new NotifyIcon();
    const string Product="Should I Compact?";

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);

    // Draw a simple cache gauge; clone the icon before freeing its native handle.
    static Icon Gauge(){
        using(var bitmap=new Bitmap(32,32)){
            using(var g=Graphics.FromImage(bitmap)){
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.Teal,0,0,31,31);
                using(var pen=new Pen(Color.White,3)){
                    g.DrawArc(pen,6,7,19,19,155,230);g.DrawLine(pen,15,18,21,11);
                }
            }
            IntPtr h=bitmap.GetHicon();
            try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
        }
    }
    readonly System.Windows.Forms.Timer follow=new System.Windows.Forms.Timer{Interval=250};
    IntPtr foreground, target;
    bool busy, reading, sampled, enabled=true;
    readonly Selection selection=new Selection();
    const string Loading="···";
    [StructLayout(LayoutKind.Sequential)] struct InputTime {public uint size,tick;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputTime time);
    uint lastInput;
    long nextScan;
    long nextRead;
    const string Empty="—";
    string actual=Empty, predicted=Empty;
    Advice currentAdvice;
    const int DurationMs=240;
    readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer{Interval=16};
    readonly Stopwatch transition=new Stopwatch();
    string oldFirst,oldNext;
    float scale;
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Blend {public byte op,flags,alpha,format;}
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,out bool enabled,uint flags);
    const uint GetClientAreaAnimation=0x1042;
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Rect rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point p);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dest,ref Point pt,ref Size size,IntPtr src,ref Point origin,int key,ref Blend blend,int flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

    // Layered, click-through, non-activating tool window; keep Codex keyboard focus.
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams;cp.ExStyle|=0x80000|0x08000000|0x80;if(options==null || !options.Movable)cp.ExStyle|=Transparent;return cp;}
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    // Preserve per-pixel alpha, including rounded corners and clear space between cards.
    void PaintMetrics(){
        float progress=1;
        if(transition.IsRunning){
            progress=Meter.Progress(transition.Elapsed.TotalMilliseconds/DurationMs);
            if(progress>=1)StopTransition();
        }
        using(var image=Meter.Render(options,scale,actual,predicted,oldFirst,oldNext,progress,currentAdvice)){
            var dc=CreateCompatibleDC(IntPtr.Zero);
            var bitmap=image.GetHbitmap(Color.FromArgb(0));
            var previous=SelectObject(dc,bitmap);
            try{
                var point=Location;var origin=Point.Empty;var size=image.Size;
                var blend=new Blend{alpha=255,format=1};
                UpdateLayeredWindow(Handle,IntPtr.Zero,ref point,ref size,dc,ref origin,0,ref blend,2);
            } finally {SelectObject(dc,previous);DeleteObject(bitmap);DeleteDC(dc);}
        }
    }
    // Check the packaged client only when the active window changes.
    static bool IsCodex(IntPtr hwnd){
        int pid;
        if(GetWindowThreadProcessId(hwnd,out pid)==0)return false;
        try{
            using(var p=Process.GetProcessById(pid))
                return p.ProcessName=="ChatGPT" && p.MainModule.FileName.Contains("OpenAI.Codex");
        }catch(ArgumentException){return false;}
        catch(InvalidOperationException){return false;}
        catch(System.ComponentModel.Win32Exception){return false;}
    }
    // Desktop mode keeps the last selected chat when Codex loses focus.
    void FollowWindow(){
        if(dragging || !enabled)return;
        var hwnd=GetForegroundWindow();
        if(foreground!=hwnd){
            foreground=hwnd;
            var active=IsCodex(hwnd)?hwnd:IntPtr.Zero;
            // Keep the last selection while the tray menu temporarily owns focus.
            if(active!=IntPtr.Zero){
                if(target!=active || !Visible){
                    Hide();selection.Change(null);actual=predicted=Loading;currentAdvice=new Advice();tray.Text=Product;nextRead=0;
                }
                target=active;nextScan=0;
            }
        }
        bool inClient=target!=IntPtr.Zero && target==hwnd;
        if(!PlaceOverlay(inClient))return;
        UpdateSelection(inClient);
    }
    // Resize around the saved anchor before showing an extra line of guidance.
    bool PlaceOverlay(bool inClient){
        Rectangle area;
        float dpi;
        if(options.Desktop){
            var monitor=DesktopScreen();
            area=monitor.WorkingArea;
            dpi=MonitorScale(monitor);
        }else{
            Rect rect;var pos=Point.Empty;
            if(!inClient || !GetClientRect(target,out rect)||!ClientToScreen(target,ref pos)){Hide();return false;}
            dpi=GetDpiForWindow(target)/96f;
            area=new Rectangle(pos,new Size(rect.right,rect.bottom));
        }
        float factor=dpi*options.Zoom/100f;
        var size=Meter.Measure(factor,options,currentAdvice.OfferNew);
        int inset=(int)Math.Round(8*dpi);
        area.Inflate(-inset,-inset);
        if(dpi<=0 || area.Width<size.Width || area.Height<size.Height){Hide();return false;}
        area.Width-=size.Width;area.Height-=size.Height;travel=area;
        var position=options.Position(area);
        if(Location!=position)Location=position;
        if(!Visible || scale!=factor){scale=factor;PaintMetrics();if(!Visible)Show();}
        return true;
    }
    // Track selection independently of layout changes.
    void UpdateSelection(bool inClient){
        if(!inClient){
            if(selection.Current==null)Display(Empty,Empty);
            else if(!busy && Stopwatch.GetTimestamp()>=nextRead)RefreshData(target,selection.Current,selection.Version);
            return;
        }
        // Respond on the next tick after input, keeping idle scans infrequent.
        var input=new InputTime{size=8};
        GetLastInputInfo(ref input);
        if(!reading && (lastInput!=input.tick || Stopwatch.GetTimestamp()>=nextScan)){
            bool userInput=lastInput!=input.tick;
            lastInput=input.tick;Scan(target,userInput);
        }
    }
    // Stop frame production while hidden or idle.
    void StopTransition(){
        frames.Stop();transition.Reset();oldFirst=oldNext=null;
    }
    // Refresh the tooltip even if the underlying readings have not changed.
    void UpdateHint(string first,Advice advice){
        string hint=advice.Available?advice.Hint(options.Chinese):
            (first==Loading?Local("Reading chat","正在读取会话"):Local("No forecast available","暂无可用预测"));
        if(hint.Length>63)hint=hint.Substring(0,62)+"…";
        if(tray.Text!=hint)tray.Text=hint;
    }
    // A loading or unknown state never borrows an arc from the previous chat.
    void Display(string first,string next,Advice advice=default(Advice)){
        UpdateHint(first,advice);
        if(first==actual && next==predicted && currentAdvice.Equals(advice))return;
        bool resized=currentAdvice.OfferNew!=advice.OfferNew;
        currentAdvice=advice;
        StopTransition();
        bool animate;
        if(Visible && (!SystemParametersInfo(GetClientAreaAnimation,0,out animate,0) || animate)){
            oldFirst=actual;oldNext=predicted;
            transition.Restart();frames.Start();
        }
        actual=first;predicted=next;
        if(resized && !dragging){
            scale=0;
            if(!PlaceOverlay(target!=IntPtr.Zero && target==GetForegroundWindow()))StopTransition();
        }
        else PaintMetrics();
    }
    // Selection detection must continue during history sampling and large reads.
    async void Scan(IntPtr hwnd,bool userInput){
        reading=true;
        int version=selection.Version;
        try{
            string name=await Task.Run(()=>FocusReader.Read(hwnd));
            if(!Visible || target!=hwnd || version!=selection.Version || hwnd!=GetForegroundWindow())return;
            // Recheck after input because the click can precede the ARIA update.
            nextScan=userInput?0:Stopwatch.GetTimestamp()+2*Stopwatch.Frequency;
            if(selection.Change(name)){
                Display(Loading,Loading);
                nextRead=nextScan=0;
                return;
            }
            if(name==null){Display(Empty,Empty);return;}
            if(!busy && Stopwatch.GetTimestamp()>=nextRead)RefreshData(hwnd,name,selection.Version);
        }catch(COMException){
            // A detached accessibility tree is transient during navigation.
            if(Visible && target==hwnd){selection.Change(null);Display(Loading,Loading);nextScan=0;}
        }finally{reading=false;}
    }
    // Only the still-selected thread may publish results.
    async void RefreshData(IntPtr hwnd,string name,int version){
        busy=true;
        string first=Empty,next=Empty;
        var advice=new Advice();
        try{
            await Task.Run(delegate{
                catalog.Refresh(!sampled);
                if(!sampled){catalog.Sample();sampled=true;}
                string id=catalog.Resolve(name);
                if(id==null)return;
                var s=catalog.Read(id);
                if(s.Total==null)return;
                if(s.First!=null)first=(Stats.Rate(s.First)*100).ToString("0.0")+"%";
                string detail;
                var rate=catalog.Predict(s.IdleMinutes(DateTime.UtcNow),out detail);
                if(rate.HasValue)next=(rate.Value*100).ToString("0.0")+"%";
                advice=Advice.Estimate(s.LastInput,s.ContextWindow,rate,catalog.FreshMedian);
            });
        }catch(IOException){}
        catch(UnauthorizedAccessException){}
        finally{
            busy=false;
            if(Visible && hwnd==target && (options.Desktop || hwnd==GetForegroundWindow()) && version==selection.Version){
                nextRead=Stopwatch.GetTimestamp()+Stopwatch.Frequency;
                if(nextScan!=0)nextScan=Stopwatch.GetTimestamp()+2*Stopwatch.Frequency;
                Display(first,next,advice);
            }else nextScan=0;
        }
    }
    // Keep the tray accessible even when the overlay is hidden.
    PanelWindow(){
        Text=Product;Icon=Gauge();ShowInTaskbar=false;TopMost=true;FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        tray.Icon=Icon;tray.Text=Product+Local(" · Click to show or hide"," · 点击隐藏或显示");
        tray.ContextMenuStrip=BuildMenu();
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Left)ToggleVisible();
        };
        frames.Tick+=delegate{PaintMetrics();};
        VisibleChanged+=delegate{if(!Visible)StopTransition();};
        follow.Tick+=delegate{FollowWindow();};
        Application.ApplicationExit+=delegate{tray.ContextMenuStrip.Dispose();tray.Dispose();frames.Dispose();follow.Dispose();};
        Cursor=options.Movable?Cursors.SizeAll:Cursors.Default;
        tray.Visible=true;follow.Start();
    }
    // The diagnostic render never starts a second tray instance.
    [STAThread] static int Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        if(args.Length==2 && (args[0]=="--test" || args[0]=="--self-test"))return Checks.Run(args[1],args[0]=="--test");
        if(args.Length==2 && args[0]=="--preview"){
            Preview(args[1]);
            return 0;
        }
        bool owner;
        using(var gate=new Mutex(true,@"Local\ShouldICompact",out owner)){
            if(!owner)return 0;
            using(var panel=new PanelWindow())Application.Run();
        }
        return 0;
    }
}
