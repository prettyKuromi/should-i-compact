using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Text;

static class Checks {
    // Exercise real event boundaries without modifying any session file.
    public static int Run(string path,bool integration){
        var report=new StringBuilder();
        try{
            var cold=Advice.Estimate(120000,200000,0.05,12000);
            var full=Advice.Estimate(180000,200000,0.06,12500);
            if(full.Caption(true)!="优先新建会话" || full.Light!=Signal.Red || full.Uncached!=169200 ||
               Advice.Estimate(180000,258400,0.06,12500).Caption(true)!="建议新建会话" ||
               Advice.Estimate(100000,200000,0.2,40000).Caption(true)!="建议新建会话" ||
               Advice.Estimate(100000,200000,0.21,12000).RecommendNew ||
               Advice.Estimate(180000,200000,0.98,12500).RecommendNew ||
               cold.Caption(true)!="建议新建会话" || cold.Light!=Signal.Orange || !cold.OfferNew || cold.Uncached!=114000 ||
               Advice.Estimate(10000,200000,0.05,1000).OfferNew ||
               Advice.Estimate(120000,200000,0.05,80000).OfferNew ||
               Advice.Estimate(120000,200000,0.05).OfferNew ||
               Advice.Estimate(160000,200000,0.99).Caption(true)!="建议压缩" ||
               Advice.Estimate(180000,200000,null).Light!=Signal.Red ||
               Advice.Estimate(50000,200000,null).Light!=Signal.Unknown ||
               Catalog.Median(Enumerable.Range(1,10).Select(n=>(long)n*100))!=550 ||
               Catalog.Median(new long[]{1,2})!=null)throw new Exception("follow-up guidance");
            if(full.Caption(false)!="New chat now" || cold.Caption(false)!="Start fresh" ||
               !cold.Hint(false).Contains("Uncached") || !cold.Hint(true).Contains("未缓存") ||
               new Advice().Caption(false)!="No forecast")throw new Exception("localized guidance");
            report.AppendLine("PASS cost comparison, context pressure, missing samples");
            if(Meter.Progress(0)!=0 || Meter.Progress(0.5)!=0.875f || Meter.Progress(1.2)!=1)
                throw new Exception("transition timing");
            using(var a=Meter.Render(new Preferences(),1,"···","···","99%","87%",0.5f))
            using(var b=Meter.Render(new Preferences(),1,"···","···","0%","0%",0.5f)){
                for(int x=0;x<a.Width;x++)for(int y=0;y<a.Height;y++)
                    if(a.GetPixel(x,y)!=b.GetPixel(x,y))throw new Exception("previous chat leaked into loading");
            }
            report.AppendLine("PASS transition timing and loading isolation");
            var prefs=new Preferences{Chinese=true,Movable=true,Desktop=true,Compact=true,Dark=true,Zoom=125,Alpha=75};
            var legacy=Preferences.Decode("{\"Rings\": true}");
            if(new Preferences().Chinese || legacy.Chinese || !legacy.Compact)throw new Exception("old layout preferences");
            var bounds=new System.Drawing.Rectangle(-1000,40,800,700);
            prefs.Move(bounds,new System.Drawing.Point(-800,390));
            var stored=Preferences.Decode(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(prefs));
            if(!stored.Chinese || !stored.Movable || !stored.Desktop || !stored.Dark || !stored.Compact || stored.Zoom!=125 || stored.Alpha!=75 ||
                stored.Position(bounds)!=new System.Drawing.Point(-800,390))throw new Exception("settings round trip");
            stored.Move(bounds,new System.Drawing.Point(500,-200));
            if(stored.Position(bounds)!=new System.Drawing.Point(-200,40))throw new Exception("drag bounds");
            if(Preferences.Decode("{\"Zoom\":0}").Zoom!=100)throw new Exception("invalid scale");
            foreach(bool chinese in new[]{false,true})
            foreach(float factor in new[]{0.85f,1f,1.25f,1.5f})
            foreach(bool compact in new[]{false,true})foreach(bool dark in new[]{false,true}){
                prefs.Chinese=chinese;prefs.Compact=compact;prefs.Dark=dark;
                using(var image=Meter.Render(prefs,factor,"100.0%","0%",advice:Advice.Estimate(258400,258400,0)))
                    if(image.Size!=Meter.Measure(factor,prefs,true) || image.GetPixel(0,0).A!=0)throw new Exception("overlay geometry");
            }
            report.AppendLine("PASS appearance, placement, preference round trip");
            var s=new Stats();
            var t=DateTime.UtcNow;
            var sample=new Payload{type="token_count",info=new Info{last_token_usage=new Usage{input_tokens=100,cached_input_tokens=50},total_token_usage=new Usage{input_tokens=100}}};
            s.Apply(new EventLine{timestamp=t,payload=new Payload{type="task_started"}});
            s.Apply(new EventLine{timestamp=t,payload=sample});
            s.Apply(new EventLine{timestamp=t,payload=new Payload{type="task_complete"}});
            s.Apply(new EventLine{timestamp=t.AddHours(25),payload=new Payload{type="task_started"}});
            s.Apply(new EventLine{timestamp=t.AddHours(25),payload=sample});
            sample.info.last_token_usage=new Usage{input_tokens=200,cached_input_tokens=0};
            sample.info.total_token_usage=new Usage{input_tokens=300};
            s.Apply(new EventLine{timestamp=t.AddHours(25),payload=sample});
            if(s.Samples.Count!=1||s.Samples[0].Item1!=1500||Stats.Rate(s.First)!=0)throw new Exception("turn boundary");
            report.AppendLine("PASS duplicate, overnight, zero");
            // A repeated completion on resume must not warm up a day-old request.
            s.Apply(new EventLine{timestamp=t.AddHours(25),payload=new Payload{type="task_complete"}});
            s.Apply(new EventLine{timestamp=t.AddHours(50),payload=new Payload{type="task_complete"}});
            if(s.IdleMinutes(t.AddHours(50))!=1500)throw new Exception("resume incorrectly resets idle time");
            var selection=new Selection();
            selection.Change("A");int request=selection.Version;
            if(!selection.Change("B") || selection.Version==request || selection.Change("B"))throw new Exception("switch invalidation");
            selection.Change("A");
            if(selection.Version==request)throw new Exception("stale A after A-B-A");
            report.AppendLine("PASS idle time and rapid switch invalidation");
            if(!integration){File.WriteAllText(path,report.ToString());return 0;}
            var c=new Catalog();c.Refresh(true);
            try{FocusReader.Read();}catch(System.Runtime.InteropServices.COMException){}Thread.Sleep(800);
            var sw=System.Diagnostics.Stopwatch.StartNew();var name=FocusReader.Read();var id=c.Resolve(name);report.AppendLine("UIA ms="+sw.ElapsedMilliseconds);
            report.AppendLine("title length="+(name??"").Length+" matches="+c.MatchCount(name)+" matched="+(id!=null));
            c.Sample();
            report.AppendLine("fresh median="+c.FreshMedian);
            foreach(int minutes in new[]{0,5,15,30,60,120,240,1440}){
                string detail;report.AppendLine(c.Predict(minutes,out detail)+" "+detail);
            }
            var old=c.Recent.Where(key=>new FileInfo(c.Files[key]).Length<10000000).Select(key=>c.Read(key)).FirstOrDefault(item=>item.Total!=null && item.IdleMinutes(t)>=2880);
            string info;
            if(old!=null)report.AppendLine("old "+old.Last.ToString("o")+" "+c.Predict(old.IdleMinutes(t),out info));
            if(id==null)throw new Exception("no unique selection");
            var live=c.Read(id);
            if(live.First==null)throw new Exception("missing first request");
            var advice=Advice.Estimate(live.LastInput,live.ContextWindow,c.Predict(live.IdleMinutes(t),out info),c.FreshMedian);
            report.AppendLine(advice.Light+" "+live.LastInput+"/"+live.ContextWindow+" "+advice.Hint(false));
            var count=live.Samples.Count;var offset=live.Offset;
            c.Read(id);
            if(live.Offset==offset && live.Samples.Count!=count)throw new Exception("duplicate samples");
            report.AppendLine("PASS first "+live.First.cached_input_tokens+"/"+live.First.input_tokens+" last="+live.Last.ToString("o"));
            File.WriteAllText(path,report.ToString());return 0;
        }catch(Exception e){File.WriteAllText(path,report.ToString()+e);return 1;}
    }
}
