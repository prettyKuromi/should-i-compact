using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class Meter {
    const int Samples=3, Width=184, Height=76, MiniWidth=166, MiniHeight=42;
    const int GuidanceHeight=21, EnglishExtra=24;
    const string ChineseFont="Microsoft YaHei UI", EnglishFont="Segoe UI";
    const string Loading="···";
    static readonly Color Paper=Color.FromArgb(253,253,252), Charcoal=Color.FromArgb(34,35,38);
    // The outer four pixels are transparent and contain the drop shadow.
    public static Size Measure(float scale,Preferences p,bool guidance=false){
        bool compact=p.Compact;
        int width=(compact?MiniWidth:Width)+(p.Chinese?0:EnglishExtra);
        return new Size((int)Math.Ceiling(width*scale),(int)Math.Ceiling(((compact?MiniHeight:Height)+(guidance?GuidanceHeight:0))*scale));
    }
    // Interpolate opacity and vertical offset only, never a fictional reading.
    public static float Progress(double fraction){
        double remaining=1-Math.Max(0,Math.Min(1,fraction));
        return (float)(1-remaining*remaining*remaining);
    }
    // Different corner radii keep both sizes rectangular.
    static GraphicsPath Outline(float width,float height,float radius,float offset){
        var path=new GraphicsPath();
        float d=2*radius;
        float right=width-4-d, bottom=height-4-d+offset;
        path.AddArc(4,4+offset,d,d,180,90);
        path.AddArc(right,4+offset,d,d,270,90);
        path.AddArc(right,bottom,d,d,0,90);
        path.AddArc(4,bottom,d,d,90,90);
        path.CloseFigure();return path;
    }
    // Draw a restrained edge to maintain contrast over arbitrary editor backgrounds.
    static void Surface(Graphics g,Preferences p,bool guidance){
        Size size=Measure(1,p,guidance);
        float radius=p.Compact?10:13;
        using(var shadow=new SolidBrush(Color.FromArgb(10,0,0,0))){
            for(int i=1;i<=3;i++)using(var path=Outline(size.Width,size.Height,radius,i))g.FillPath(shadow,path);
        }
        using(var shape=Outline(size.Width,size.Height,radius,0))
        using(var fill=new SolidBrush(Color.FromArgb(p.Alpha*255/100,p.Dark?Charcoal:Paper)))
        using(var edge=new Pen(p.Dark?Color.FromArgb(51,255,255,255):Color.FromArgb(39,14,18,24),0.8f)){
            g.FillPath(fill,shape);g.DrawPath(edge,shape);
        }
    }
    // Each state has its own silhouette, with a neutral dashed circle while loading.
    static void Mark(Graphics g,bool dark,Signal light,float x,float y,bool loading,bool recommend){
        Color accent;
        switch(light){
            case Signal.Green:accent=dark?Color.FromArgb(92,215,165):Color.FromArgb(14,137,96);break;
            case Signal.Yellow:accent=dark?Color.FromArgb(252,192,83):Color.FromArgb(178,105,0);break;
            case Signal.Orange:accent=dark?Color.FromArgb(255,164,86):Color.FromArgb(207,91,10);break;
            case Signal.Red:accent=dark?Color.FromArgb(255,133,120):Color.FromArgb(208,64,51);break;
            default:accent=Color.FromArgb(137,144,151);break;
        }
        using(var ink=new Pen(accent,1.65f))
        using(var tint=new SolidBrush(Color.FromArgb(dark?39:26,accent))){
            ink.StartCap=ink.EndCap=LineCap.Round;ink.LineJoin=LineJoin.Round;
            g.FillEllipse(tint,x-9,y-9,18,18);
            if(loading)g.DrawArc(ink,x-4,y-4,8,8,-110,235);
            else if(recommend){
                g.DrawLine(ink,x-3.5f,y+3.5f,x+3.5f,y-3.5f);
                g.DrawLines(ink,new[]{new PointF(x-2,y-3.5f),new PointF(x+3.5f,y-3.5f),new PointF(x+3.5f,y+2)});
            }
            else if(light==Signal.Green)g.DrawLines(ink,new[]{new PointF(x-4,y),new PointF(x-1.3f,y+2.7f),new PointF(x+4,y-3)});
            else if(light==Signal.Yellow){
                g.DrawLine(ink,x,y-4,x,y+1);g.DrawLine(ink,x,y+4,x,y+4.1f);
            }else if(light==Signal.Red){
                g.DrawLines(ink,new[]{new PointF(x-1,y-4),new PointF(x-1,y-1),new PointF(x-4,y-1)});
                g.DrawLines(ink,new[]{new PointF(x+1,y+4),new PointF(x+1,y+1),new PointF(x+4,y+1)});
                g.DrawLine(ink,x-4,y-4,x-1,y-1);g.DrawLine(ink,x+4,y+4,x+1,y+1);
            }else g.DrawLine(ink,x-3,y,x+3,y);
        }
    }
    // Use fixed anchors so columns never shift as the percentage changes.
    static void Text(Graphics g,string text,Color color,string family,float px,float x,float y,bool right=false,bool bold=false){
        using(var font=new Font(family,px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=right?StringAlignment.Far:StringAlignment.Near,LineAlignment=StringAlignment.Center})
            g.DrawString(text,font,brush,new PointF(x,y),fmt);
    }
    // Keep the displayed value consistent with the rounded whole percentages.
    static string Label(string value){
        double number;
        return value!=null && double.TryParse(value.TrimEnd('%'),out number)?Math.Round(number,MidpointRounding.AwayFromZero)+"%":value;
    }
    // Do not animate unchanged readings or carry stale numerals across chats.
    static void Metric(Graphics g,Preferences p,bool forecast,string value,string previous,float progress,Color ink,Color muted){
        bool mini=p.Compact;
        string text=Label(value);
        if(previous==null || Label(previous)==text)progress=1;
        float y=mini?21:51;
        float x=mini?(forecast?103:37):(forecast?101:17);
        if(forecast && !p.Chinese)x+=EnglishExtra/2;
        string label=p.Chinese?(forecast?"预测":"实测"):(forecast?"Next":"Last");
        Text(g,label,muted,p.Chinese?ChineseFont:EnglishFont,mini?10:11,x,y);
        Text(g,text,Color.FromArgb((int)(255*progress),ink),"Segoe UI Semibold",mini?13:18,x+(mini?23:27)+(p.Chinese?0:4),y-0.6f+3*(1-progress));
    }
    // The short estimate is intentionally distinct from the precise tray tooltip.
    static string Estimate(long tokens){
        return tokens<1000?tokens.ToString():(tokens/1000.0).ToString(tokens>=100000?"0":"0.#")+"k";
    }
    // The recommendation is the first line; only the icon uses a semantic color.
    static void Content(Graphics g,Preferences p,string first,string next,string oldFirst,string oldNext,float progress,Advice advice){
        var ink=p.Dark?Color.FromArgb(245,245,246):Color.FromArgb(29,31,35);
        var muted=p.Dark?Color.FromArgb(177,180,187):Color.FromArgb(98,103,113);
        bool loading=first==Loading;
        Mark(g,p.Dark,advice.Light,p.Compact?21:25,p.Compact?21:23,loading,advice.RecommendNew);
        bool zh=p.Chinese,crowded=advice.ContextPercent.HasValue;
        string font=zh?ChineseFont:EnglishFont;
        string caption=loading?(zh?"读取中":"Loading"):advice.Caption(zh);
        string same=zh?(crowded?"续做先压缩":"续做直接问"):(crowded?"Or compact first":"Or keep going");
        if(!p.Compact){
            Text(g,caption,ink,font,11.5f,39,23,false,true);
            string note=null;
            if(advice.RecommendNew)note=same;
            else if(crowded)note=(zh?"上下文约 ":"Context ")+advice.ContextPercent+"%";
            else if(advice.HasEstimate)note=(zh?"未缓存 ≈":"Uncached ~")+Estimate(advice.Uncached);
            if(note!=null)Text(g,note,muted,font,10,166+(zh?0:EnglishExtra),23,true);
        }
        if(advice.OfferNew){
            string guidance=zh?"续做先压缩 · 换任务新开会话":"Compact · New chat for new tasks";
            if(advice.RecommendNew){
                if(p.Compact)guidance=caption+" · "+(zh && !crowded?"续做可直接问":same);
                else guidance=(zh?"未缓存  续聊 ":"Uncached: here ")+Estimate(advice.Uncached)+
                    (zh?"  /  新开 ":" / new ")+Estimate(advice.FreshMedian.Value);
            }
            Text(g,guidance,ink,font,p.Compact?10:10.5f,p.Compact?12:17,p.Compact?45:77);
        }
        Metric(g,p,false,first,oldFirst,progress,ink,muted);
        Metric(g,p,true,next,oldNext,progress,ink,muted);
    }
    // Supersample the complete surface once for both live rendering and previews.
    public static Bitmap Render(Preferences p,float scale,string first,string next,string oldFirst=null,string oldNext=null,float progress=1,Advice advice=default(Advice)){
        var size=Measure(scale,p,advice.OfferNew);
        var output=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(var big=new Bitmap(size.Width*Samples,size.Height*Samples,PixelFormat.Format32bppPArgb)){
            using(var g=Graphics.FromImage(big)){
                g.ScaleTransform(scale*Samples,scale*Samples);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
                Surface(g,p,advice.OfferNew);
                Content(g,p,first,next,oldFirst,oldNext,progress,advice);
            }
            using(var g=Graphics.FromImage(output)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(big,new Rectangle(Point.Empty,size));
            }
        }
        return output;
    }
}
