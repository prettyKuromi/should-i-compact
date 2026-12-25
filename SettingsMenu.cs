using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class PanelWindow {
    Preferences options=Preferences.Load();
    const int Transparent=0x20, ExtendedStyle=-20;
    bool dragging;
    Point grip;
    Rectangle travel;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    // Keep a pinned meter visible when its saved display is disconnected.
    Screen DesktopScreen(){
        foreach(var monitor in Screen.AllScreens)if(monitor.DeviceName==options.Monitor)return monitor;
        return Screen.PrimaryScreen;
    }
    // Use the monitor DPI even while the client is minimized.
    static float MonitorScale(Screen monitor){
        uint x,y;
        return GetDpiForMonitor(MonitorFromPoint(monitor.Bounds.Location,2),0,out x,out y)==0?x/96f:1;
    }
    // Resolve menu and notification text from the current preferences.
    string Local(string english,string chinese){
        return options.Chinese?chinese:english;
    }
    // WS_EX_TRANSPARENT passes mouse events through a layered window only when locked.
    void ApplyOptions(){
        int style=GetWindowLong(Handle,ExtendedStyle);
        SetWindowLong(Handle,ExtendedStyle,options.Movable?style&~Transparent:style|Transparent);
        Cursor=options.Movable?Cursors.SizeAll:Cursors.Default;
        scale=0;FollowWindow();
        if(!options.Save())tray.ShowBalloonTip(3000,Product,Local("Settings applied but could not be saved.","设置已应用，但未能保存到本机。"),ToolTipIcon.Warning);
    }
    // The cursor remains anchored to the grabbed pixel until release.
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(!options.Movable || e.Button!=MouseButtons.Left)return;
        dragging=true;grip=e.Location;Capture=true;
    }
    // Desktop placement can cross monitors, while client placement stays in the client.
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(!dragging)return;
        var point=Cursor.Position;
        if(options.Desktop){
            var screen=Screen.FromPoint(point);
            options.Monitor=screen.DeviceName;
            travel=screen.WorkingArea;
            int margin=(int)Math.Round(8*MonitorScale(screen));
            travel.Inflate(-margin,-margin);
            travel.Width=Math.Max(0,travel.Width-Width);travel.Height=Math.Max(0,travel.Height-Height);
        }
        point.Offset(-grip.X,-grip.Y);
        options.Move(travel,point);Location=options.Position(travel);
    }
    // Also end dragging after capture loss, for example when another app opens a dialog.
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(!dragging || Capture)return;
        dragging=false;ApplyOptions();
    }
    // Releasing capture commits placement exactly once.
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(dragging && e.Button==MouseButtons.Left)Capture=false;
    }
    // Left click and the menu use the same pause state.
    void ToggleVisible(){
        enabled=!enabled;follow.Enabled=enabled;
        if(!enabled){Hide();selection.Change(null);foreground=target=IntPtr.Zero;}
        else FollowWindow();
    }
    // Synchronize checkmarks on open so restoring defaults also refreshes submenus.
    static void Choice(ToolStripMenuItem parent,string label,Func<bool> active,Action change){
        var item=new ToolStripMenuItem(label);
        parent.DropDownItems.Add(item);
        parent.DropDownOpening+=delegate{item.Checked=active();};
        item.Click+=delegate{change();};
    }
    // Rebuild after the click finishes so the active menu can close normally.
    void SetLanguage(bool chinese){
        options.Chinese=chinese;
        UpdateHint(actual,currentAdvice);
        ApplyOptions();
        BeginInvoke((Action)delegate{
            var previous=tray.ContextMenuStrip;
            tray.ContextMenuStrip=BuildMenu();
            previous.Dispose();
        });
    }
    // All changes take effect immediately without a separate settings dialog.
    ContextMenuStrip BuildMenu(){
        var menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true};
        var visible=new ToolStripMenuItem();
        var pin=new ToolStripMenuItem(Local("Pin to desktop","桌面置顶"));
        var move=new ToolStripMenuItem(Local("Allow dragging","允许拖动"));
        var appearance=new ToolStripMenuItem(Local("Appearance","外观设置"));
        var zoom=new ToolStripMenuItem(Local("Size","显示大小"));
        var alpha=new ToolStripMenuItem(Local("Background opacity","背景不透明度"));
        var language=new ToolStripMenuItem(Local("Language","语言"));
        Choice(language,"English",()=>!options.Chinese,delegate{SetLanguage(false);});
        Choice(language,"简体中文",()=>options.Chinese,delegate{SetLanguage(true);});
        menu.Items.AddRange(new ToolStripItem[]{visible,new ToolStripSeparator(),pin,move,StartupOption(),appearance,zoom,alpha,language});
        menu.Opening+=delegate{
            visible.Text=enabled?Local("Hide overlay","隐藏浮窗"):Local("Show overlay","显示浮窗");
            pin.Checked=options.Desktop;move.Checked=options.Movable;
        };
        visible.Click+=delegate{ToggleVisible();};
        pin.Click+=delegate{
            options.Desktop=!options.Desktop;
            if(options.Desktop && options.Monitor==null)options.Monitor=Screen.FromControl(this).DeviceName;
            if(!options.Desktop)foreground=new IntPtr(-1);
            ApplyOptions();
        };
        move.Click+=delegate{options.Movable=!options.Movable;ApplyOptions();};
        Choice(appearance,Local("Follow-up advice","追问建议"),()=>!options.Compact,delegate{options.Compact=false;ApplyOptions();});
        Choice(appearance,Local("Compact view","单行精简"),()=>options.Compact,delegate{options.Compact=true;ApplyOptions();});
        appearance.DropDownItems.Add(new ToolStripSeparator());
        Choice(appearance,Local("Light","浅色"),()=>!options.Dark,delegate{options.Dark=false;ApplyOptions();});
        Choice(appearance,Local("Dark","深色"),()=>options.Dark,delegate{options.Dark=true;ApplyOptions();});
        foreach(int n in new[]{85,100,125,150}){
            int level=n;
            Choice(zoom,level+"%",()=>options.Zoom==level,delegate{options.Zoom=level;ApplyOptions();});
        }
        foreach(int n in new[]{60,75,92,100}){
            int level=n;
            Choice(alpha,level+"%",()=>options.Alpha==level,delegate{options.Alpha=level;ApplyOptions();});
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Local("Reset position","重置位置"),null,delegate{options.X=options.Y=1;options.Monitor=null;ApplyOptions();});
        menu.Items.Add(Local("Restore defaults","恢复默认设置"),null,delegate{options=new Preferences();foreground=new IntPtr(-1);SetLanguage(false);});
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Local("Exit","退出"),null,delegate{Application.Exit();});
        return menu;
    }
    // Render the documented decisions with fixed examples, without reading personal chats.
    static void Preview(string path){
        const int column=416,height=288;
        using(var image=new Bitmap(3*column,height))
        using(var g=Graphics.FromImage(image))
        using(var title=new Font("Segoe UI Semibold",20,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            string[] labels={"Keep going","Compact","Start fresh"};
            int[] tokens={180000,218000,180000};
            double[] rates={0.98,0.98,0.06};
            g.Clear(Color.FromArgb(24,27,33));
            for(int i=0;i<labels.Length;i++){
                var advice=Advice.Estimate(tokens[i],258400,rates[i],12500);
                var p=new Preferences{Dark=true};
                float x=column*(i+0.5f);
                g.DrawString(labels[i],title,Brushes.White,new PointF(x,43),format);
                using(var meter=Meter.Render(p,1.88f,"94%",(rates[i]*100).ToString()+"%",advice:advice))
                    g.DrawImageUnscaled(meter,(int)x-meter.Width/2,158-meter.Height/2);
            }
            image.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
