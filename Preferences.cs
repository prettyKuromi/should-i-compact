using System;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;

// Only language, appearance and placement are stored. No thread identifiers or metrics.
class Preferences {
    public bool Desktop, Movable, Dark, Compact, Chinese;
    // Accept the previous saved layout key without writing it to new settings.
    public bool Rings {set{Compact=value;}}
    public string Monitor;
    public int Zoom=100, Alpha=92;
    public double X=1,Y=1;
    static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShouldICompact","settings.json");
    // A missing, incomplete or incompatible settings file falls back to usable defaults.
    public static Preferences Load(){
        try{
            if(File.Exists(FileName))return Decode(File.ReadAllText(FileName));
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return new Preferences();
    }
    // Reject out-of-range values before calculating native window dimensions.
    public static Preferences Decode(string text){
        try{
            var p=new JavaScriptSerializer().Deserialize<Preferences>(text);
            if(p!=null && p.Zoom>=80 && p.Zoom<=150 && p.Alpha>=60 && p.Alpha<=100 &&
               p.X>=0 && p.X<=1 && p.Y>=0 && p.Y<=1)return p;
        }catch(ArgumentException){}catch(InvalidOperationException){}
        return new Preferences();
    }
    // Commit settings after a menu choice or drag, never on the polling timer.
    public bool Save(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllText(FileName,new JavaScriptSerializer().Serialize(this));return true;
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    // Available travel excludes the overlay itself, so right and bottom remain visible.
    public Point Position(Rectangle bounds){
        return new Point(bounds.Left+(int)Math.Round(bounds.Width*X),bounds.Top+(int)Math.Round(bounds.Height*Y));
    }
    // Retain relative placement across client resizes.
    public void Move(Rectangle bounds,Point location){
        X=Math.Min(1,Math.Max(0,(location.X-bounds.Left)/(double)Math.Max(1,bounds.Width)));
        Y=Math.Min(1,Math.Max(0,(location.Y-bounds.Top)/(double)Math.Max(1,bounds.Height)));
    }
}
