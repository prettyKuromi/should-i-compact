using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

class Usage {
    public long input_tokens, cached_input_tokens;

}
class Info {
    public long model_context_window {get;set;}
    public Usage last_token_usage, total_token_usage;
}
class Payload {
    public string type;
    public Info info;
}
class EventLine {
    public DateTime timestamp;
    public Payload payload;
}
class Entry {
    public string id {get;set;} public string thread_name {get;set;}
}
enum Signal { Unknown, Green, Yellow, Orange, Red }

struct Advice {
    public Signal Light;
    public double? ContextPercent;
    public long? FreshMedian;
    public bool Available;
    public long Uncached;
    public bool RecommendNew;
    public bool HasEstimate,OfferNew;
    const double ColdRate=0.20;
    const long HighCost=50000;
    const int WarnAt=80, CriticalAt=90;
    // Compare short follow-ups with observed first requests, not a hypothetical free reset.
    public static Advice Estimate(long input,long window,double? hitRate,long? fresh=null){
        if(input<=0)return new Advice();
        double used=window>0?100.0*input/window:0;
        bool crowded=used>=WarnAt, critical=used>=CriticalAt;
        long uncached=hitRate.HasValue?(long)Math.Round(input*(1-hitRate.Value)):0;
        bool expensive=uncached>=HighCost;
        // Require enough headroom for a new prompt. Rebuilding the project context costs extra.
        bool recommend=expensive && hitRate<=ColdRate && fresh.HasValue && uncached>=2*fresh.Value;
        var light=critical?Signal.Red:recommend?Signal.Orange:crowded || expensive?Signal.Yellow:hitRate.HasValue?Signal.Green:Signal.Unknown;
        return new Advice{Available=true,Light=light,Uncached=uncached,HasEstimate=hitRate.HasValue,OfferNew=crowded || recommend,
            RecommendNew=recommend,FreshMedian=fresh,ContextPercent=crowded?(double?)Math.Floor(used):null};
    }
    // Format on the UI thread so a language change also updates pending readings.
    public string Caption(bool zh){
        bool urgent=Light==Signal.Red;
        if(RecommendNew)return zh?(urgent?"优先新建会话":"建议新建会话"):(urgent?"New chat now":"Start fresh");
        if(ContextPercent.HasValue)return zh?(urgent?"优先压缩":"建议压缩"):(urgent?"Compact now":"Compact");
        if(Uncached>=HighCost)return zh?"开销偏高":"High cost";
        if(HasEstimate)return zh?"继续追问":"Keep going";
        return zh?"暂无预测":"No forecast";
    }
    // Keep the token comparison short enough for the Windows tray.
    public string Hint(bool zh){
        string cost=HasEstimate?String.Format(zh?"未缓存：续聊约 {0:N0}":"Uncached ~{0:N0}",Uncached):(zh?"续聊估算不足":"No estimate");
        string baseline=FreshMedian.HasValue?String.Format(zh?"新开中位数 {0:N0}":"New ~{0:N0}",FreshMedian.Value):(zh?"新开样本不足":"No baseline");
        string same=ContextPercent.HasValue?(zh?"续做先 /compact":"/compact"):(zh?"续做可直接问":"Continue");
        return (RecommendNew?Caption(zh)+" · ":"")+cost+" · "+baseline+" · "+same;
    }
}
class Stats {
    public long LastInput,ContextWindow;
    public long? FirstUncached;
    public Usage Total,First;
    public DateTime Last;
    // Only a new billed input snapshot advances the cache clock.
    public double IdleMinutes(DateTime now){return (now-Last).TotalMinutes;}
    public long Offset;
    bool waiting;
    DateTime start;
    public readonly List<Tuple<double,double>> Samples=new List<Tuple<double,double>>();
    // A repeated usage snapshot (e.g. rate-limit refresh) does not start a new request.
    public void Apply(EventLine line){
        var p=line.payload;
        var time=line.timestamp.ToUniversalTime();
        if(p.type=="task_started"){start=time;waiting=true;return;}
        if(p.type=="task_complete"){waiting=false;return;}
        if(p.info==null)return;
        var total=p.info.total_token_usage;
        var last=p.info.last_token_usage;
        if(total==null || last==null || last.input_tokens<=0 || last.cached_input_tokens<0 ||
           last.cached_input_tokens>last.input_tokens || (Total!=null && total.input_tokens<=Total.input_tokens))return;
        if(waiting){
            // Ignore truncated sessions where the first visible request already has prior usage.
            if(Total==null && total.input_tokens==last.input_tokens)FirstUncached=last.input_tokens-last.cached_input_tokens;
            First=last;
            if(Total!=null && start>=Last && total.input_tokens-Total.input_tokens==last.input_tokens)
                Samples.Add(Tuple.Create(IdleMinutes(start),Rate(last)));
            waiting=false;
        }
        LastInput=last.input_tokens;ContextWindow=p.info.model_context_window;
        Total=total; Last=time;
    }
    // Ratios use the complete input count, including cache reads.
    public static double Rate(Usage u){return (double)u.cached_input_tokens/u.input_tokens;}
    // Read only complete lines. Keep the offset at the beginning of a pending append.
    public void Update(string path){
        var json=new JavaScriptSerializer();
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            stream.Position=Offset;
            byte[] buffer=new byte[65536];
            var row=new MemoryStream();
            int size;
            while((size=stream.Read(buffer,0,buffer.Length))>0){
                int from=0;
                for(int i=0;i<size;i++){
                    if(buffer[i]!=10)continue;
                    row.Write(buffer,from,i-from);
                    Offset=stream.Position-size+i+1;from=i+1;
                    var bytes=row.GetBuffer();
                    string head=Encoding.UTF8.GetString(bytes,0,(int)Math.Min(180,row.Length));
                    if(head.Contains("\"type\":\"event_msg\",\"payload\":{\"type\":\"") &&
                       (head.Contains("\"task_started\"") || head.Contains("\"task_complete\"") || head.Contains("\"token_count\""))){
                        try{

                            var raw=Encoding.UTF8.GetString(bytes,0,(int)row.Length);
                            var line=json.Deserialize<EventLine>(raw);
                            if(line!=null && line.payload!=null)Apply(line);
                        }catch(ArgumentException){}catch(InvalidOperationException){}
                    }
                    row.SetLength(0);
                }
                row.Write(buffer,from,size-from);
            }
        }
    }
}
class Catalog {
    readonly string home=Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
    readonly Dictionary<string,Stats> stats=new Dictionary<string,Stats>();
    readonly Dictionary<string,string> titles=new Dictionary<string,string>();
    public Dictionary<string,string> Files=new Dictionary<string,string>();
    public List<string> Recent=new List<string>();
    DateTime indexTime;
    // Resolve exact titles only. Never guess between duplicate titles.
    public string Resolve(string name){
        var ids=titles.Where(x=>x.Value==name).Select(x=>x.Key).Take(2).ToArray();
        return ids.Length==1 && Files.ContainsKey(ids[0])?ids[0]:null;
    }
    // Report ambiguous sidebar titles without logging any conversation text.
    public int MatchCount(string name){return titles.Count(x=>x.Value==name);}
    // Refresh paths when opening the tray panel or when a new index entry appears.
    public void Refresh(bool force){
        string index=Path.Combine(home,"session_index.jsonl");
        var modified=File.GetLastWriteTimeUtc(index);
        if(!force && modified==indexTime)return;
        var json=new JavaScriptSerializer();
        using(var fs=new FileStream(index,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(fs)){
            string line;
            while((line=reader.ReadLine())!=null){
                try{
                    var e=json.Deserialize<Entry>(line);
                    if(e!=null && e.id!=null && !String.IsNullOrEmpty(e.thread_name))titles[e.id]=e.thread_name;
                }catch(ArgumentException){}
            }
        }
        var files=new DirectoryInfo(Path.Combine(home,"sessions")).EnumerateFiles("rollout-*.jsonl",SearchOption.AllDirectories)
            .Where(f=>f.Name.Length>=42).OrderByDescending(f=>f.LastWriteTimeUtc);
        Files.Clear(); Recent.Clear();
        foreach(var file in files){
            string id=file.Name.Substring(file.Name.Length-42,36);
            Guid key;
            if(!Guid.TryParse(id,out key)||Files.ContainsKey(id))continue;
            Files[id]=file.FullName;Recent.Add(id);
        }
        indexTime=modified;
    }
    // Only parse new bytes after the initial read.
    public Stats Read(string id){
        Stats s;
        string path=Files[id];
        var size=new FileInfo(path).Length;
        if(!stats.TryGetValue(id,out s)||size<s.Offset)stats[id]=s=new Stats();
        if(size>s.Offset)s.Update(path);
        return s;
    }
    // Limit one-time history sampling to recent indexed chats and a bounded disk budget.
    public void Sample(){
        long budget=256L*1024*1024;
        foreach(var id in Recent.Where(titles.ContainsKey).Take(260)){
            try{
                var length=new FileInfo(Files[id]).Length;
                if(length>budget || length>10000000)continue;
                Read(id);budget-=length;
            }catch(IOException){}
        }
        FreshMedian=Median(stats.Values.Where(s=>s.FirstUncached.HasValue).Select(s=>s.FirstUncached.Value));
    }
    public long? FreshMedian {get;private set;}
    // Use the same bounded snapshot as the prediction. Do not mix later turns into this baseline.
    public static long? Median(IEnumerable<long> data){
        var list=data.OrderBy(x=>x).ToArray();
        int n=list.Length;
        if(n<10)return null;
        return (list[(n-1)/2]+list[n/2])/2;
    }
    // Estimate expected cached fraction including cold starts, which a median can hide.
    public double? Predict(double minutes,out string detail){
        var limits=new double[]{5,15,30,60,120,240,1440};
        var labels=new[]{"< 5 分钟","5–15 分钟","15–30 分钟","30–60 分钟","1–2 小时","2–4 小时","4–24 小时","≥ 24 小时"};
        int bucket=limits.Count(v=>minutes>=v);
        var values=stats.Values.SelectMany(s=>s.Samples).Where(x=>limits.Count(v=>x.Item1>=v)==bucket).Select(x=>x.Item2).ToList();
        int n=values.Count;
        detail=labels[bucket]+"  ·  "+n+" 次追问"+(n<3?"，样本不足":n<10?"，仅供参考":"，取平均值");
        return n<3?(double?)null:values.Average();
    }
}
