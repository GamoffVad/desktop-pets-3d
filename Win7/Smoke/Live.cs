using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
namespace Dvadtsatka;

internal static class Live
{
    [STAThread]
    public static int Main(string[] args)
    {
        string dir=Path.GetFullPath(args[0]);
        Directory.CreateDirectory(dir);
        Chime.Mute=Sounds.Mute=Board.Apart=true;
        string settings=Path.Combine(dir,"settings.json");
        Environment.SetEnvironmentVariable("PET_SETTINGS",settings);
        Environment.SetEnvironmentVariable("PET_SERIES",Path.Combine(dir,"series"));
        File.WriteAllText(settings,"{\"Snow\":2,\"Sounds\":false,\"Typing\":false,\"Wander\":false,\"Follow\":false,\"Together\":false,\"Top\":false}");
        using var log=new StreamWriter(Path.Combine(dir,"summary.txt")) {AutoFlush=true};
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        using var zoo=new Zoo(Path.Combine(dir,"stats.txt"));
        var watch=Stopwatch.StartNew();
        int status=1;
        zoo.Ended+=e=> { if (e!=null) {log.WriteLine(e);status=1;} app.Shutdown(status); };
        var pets=zoo.Pets.ToArray();
        log.WriteLine($"Windows {Environment.OSVersion.Version}, CLR {Environment.Version}, pets {pets.Length}");
        if(pets.Length!=3) throw new InvalidOperationException("Expected 3 pets");
        foreach (var (_,p) in pets) p.Trace=[];
        double ready=-1,ask=-1,start=-1,report=-1;
        bool play=false;
        int gc=-1;
        string what=args[1];
        var t=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(35)};
        t.Tick+=(_,_)=>{
            double now=watch.Elapsed.TotalSeconds;
            if(GC.CollectionCount(0)!=gc){gc=GC.CollectionCount(0);log.WriteLine($"GC {now:0.00}s {gc}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}");}
            if(now-report>1){
                log.WriteLine($"{now:0.0}s {zoo.Crew.Now?.Kind} {zoo.Sky.State} {zoo.Sky.Fps:0}fps {zoo.Sky.Ms:0.0}ms {zoo.Sky.Bad} "+LegacySystem.Join(" ",pets.Select(x=>$"{x.Key} {x.Value.Fps:0}")));
                report=now;
            }
            if (now>200 || !Company.Layer) { log.WriteLine("Timeout or no layer");t.Stop();zoo.Quit();return; }
            if (ready<0 && pets.All(k=>k.Value.Fps>0) && zoo.Sky.Frames>4) {ready=now; log.WriteLine("Starting size slider");}
            if(ready<0)return;
            if (now-ready<4)
            {
                double pct=(now-ready)%2/2;
                int size=640-(int)(pct*96)*5;
                foreach (var (id,p) in pets) { zoo.Of(id).Size=size; p.Grow(null); }
                return;
            }
            if(ask<0){
                ask=now;
                foreach(var (id,p) in pets) { zoo.Of(id).Size=id=="robot"?300:330;p.Grow(null); }
                return;
            }
            if(!play && now-ask>=2) {play=true;zoo.Play(what);log.WriteLine("Asked for "+what);}
            if(start<0 && zoo.Crew.Now?.T0!=null) {
                start=now; log.WriteLine("Playing "+what);
                foreach(var (_,p) in pets) { lock(p.Trace!) p.Trace!.Clear(); }
            }
            if(start<0||zoo.Crew.Now!=null)return;
            t.Stop();status=now-start<(what=="Feast"?96:30)?1:0;
            log.WriteLine($"Elapsed {now-start:0.00}s, snow frames {zoo.Sky.Frames}, failure {zoo.Sky.Bad}");
            foreach(var(id,p) in pets){
                (double T,int X,int Y)[] a;
                lock(p.Trace!) a=[..p.Trace!];
                var gaps=a.Zip(a.Skip(1),(x,y)=>(y.T-x.T)*1000).Order().ToArray();
                var skips=a.Zip(a.Skip(1),(x,y)=>(When:y.T-a[0].T+start,Gap:(y.T-x.T)*1000)).Where(x=>x.Gap>40).ToArray();
                File.WriteAllLines(Path.Combine(dir,id+".gaps.txt"),skips.Select(g=>$"{g.When:0.000} {g.Gap:0.00}ms").ToArray());
                if(gaps.Length<5){log.WriteLine("FAIL "+id);status=1;continue;}
                log.WriteLine($"{id}: {a.Length} frames {a.Length/(now-start):0.0} fps, median {gaps[gaps.Length/2]:0.0}ms, p95 {gaps[(int)(gaps.Length*.95)]:0.0}, p99 {gaps[(int)(gaps.Length*.99)]:0.0}, max {gaps[^1]:0.0}, over 50ms {gaps.Count(x=>x>50)}");
            }
            if (zoo.Sky.Bad!=null)status=1;
            log.WriteLine(status==0?"OK":"FAIL");
            zoo.Quit();
        };
        t.Start();app.Run();
        return status;
    }
}
