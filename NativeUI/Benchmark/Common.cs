using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using CupheadTrainingApp.Services;
namespace CupheadTrainingApp.Benchmark;

internal sealed record Config(string Mode="native",int Clears=65,string Run="native-65-1",int Seconds=6,string[] Stages=null,string Variation="standard",string Renderer="gdi");
internal static class Program
{
    internal static Config Config;
    internal static readonly string Output=Path.Combine(AppContext.BaseDirectory,"results");
    [STAThread] static void Main()
    {
        ApplicationConfiguration.Initialize(); Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Directory.CreateDirectory(Output);
        try {
            Config=JsonSerializer.Deserialize<Config>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"benchmark-config.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
            using Form form=Config.Mode=="webview"?new WebHost():new Native.NativeForm(new[]{"--compare"});
            Application.Run(form); if(form is Native.NativeForm native)native.ReleaseGraphics();
        } catch(Exception ex){File.WriteAllText(Path.Combine(Output,(Config?.Run??"startup")+"-error.txt"),ex.ToString());Environment.ExitCode=1;}
    }
    internal static async Task Gate(Form form)
    {
        File.WriteAllText(Path.Combine(Output,"ready.json"),JsonSerializer.Serialize(new{run=Config.Run,pid=Environment.ProcessId,title=form.Text}));
        string start=Path.Combine(Output,Config.Run+".start");
        while(!File.Exists(start))await Task.Delay(200);
    }
    internal static void Save(object result)=>File.WriteAllText(Path.Combine(Output,Config.Run+".json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
}
internal static class Fixture
{
    internal static void Seed(string path)
    {
        var design=JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"design.json")));
        var bosses=design["categories"][0]["islands"].AsArray().SelectMany(i=>i["levels"].AsArray());
        using var connection=new SqliteConnection("Data Source="+path);connection.Open();using var transaction=connection.BeginTransaction();
        int tick=0,bossIndex=0;bool wild=Program.Config.Variation=="wild";var random=new Random(471903);
        foreach(var boss in bosses){
          int index=bossIndex++;int count=!wild||index==0?Program.Config.Clears:index switch{1=>2,2=>17,3=>65,4=>Program.Config.Clears*2,_=>Math.Max(2,(int)(Program.Config.Clears*(.35+(index*53%101)/100d*1.65)))};
          for(int i=0;i<count;i++){
            double fraction=i/(double)Math.Max(1,count-1);
            double seconds=boss["fRankTime"].GetValue<double>()*(.95-.20*fraction)+Math.Sin(i)*2;
            if(wild){double baseline=boss["fRankTime"].GetValue<double>();seconds=baseline*Math.Max(.20,.95-.20*fraction+(random.NextDouble()-.5)*.55+.20*Math.Sin(i*(.7+index*.11)));if(i%97==0)seconds*=2.5;else if(i%29==0)seconds*=.55;if(i/60%4==1)seconds*=1.2;}
            using var cmd=connection.CreateCommand();cmd.Transaction=transaction;
            cmd.CommandText="INSERT INTO attempts(boss_name,scene_id,cleared,time_seconds,deaths,recorded_at,category_key) VALUES($b,'benchmark',1,$t,0,$at,'1-1')";
            cmd.Parameters.AddWithValue("$b",boss["name"].GetValue<string>());cmd.Parameters.AddWithValue("$t",seconds);cmd.Parameters.AddWithValue("$at",new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(tick++).ToString("O"));cmd.ExecuteNonQuery();
            int deaths=wild?(i%97<8?random.Next(1,8):random.NextDouble()<.18?1:0):i%4==0?1:0;
            for(int death=0;death<deaths;death++){cmd.CommandText="INSERT INTO death_events(boss_name,scene_id,recorded_at,category_key) VALUES($b,'benchmark',$at,'1-1')";cmd.Parameters["$at"].Value=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(tick++).ToString("O");cmd.ExecuteNonQuery();}
          }
        }
        transaction.Commit();
    }
    internal static object Describe(RunDatabase db){var stats=db.GetCategoryStats("1-1");var times=db.GetCategoryActivity("1-1").Where(a=>!a.IsDeath&&a.Cleared).Select(a=>a.TimeSeconds).ToArray();return new{variation=Program.Config.Variation,totalClears=stats.Values.Sum(s=>s.Clears),totalDeaths=stats.Values.Sum(s=>s.Deaths),clearsByBoss=stats.ToDictionary(s=>s.Key,s=>s.Value.Clears),minimumClearSeconds=times.Min(),maximumClearSeconds=times.Max()};}
}
internal sealed class Resources : IDisposable
{
    readonly Func<IEnumerable<int>> ids; readonly CancellationTokenSource stop=new();readonly Task task;readonly DateTime startedAtUtc=DateTime.UtcNow;
    readonly List<(double Cpu,double Private,double Working)> samples=new();readonly Dictionary<int,double> cpu=new();
    internal Resources(Func<IEnumerable<int>> ids){this.ids=ids;Sample();task=Task.Run(async()=>{while(!stop.IsCancellationRequested){await Task.Delay(250);if(!stop.IsCancellationRequested)Sample();}});}
    void Sample(){double delta=0,priv=0,working=0;foreach(int id in ids().Distinct())try{using var p=Process.GetProcessById(id);double now=p.TotalProcessorTime.TotalMilliseconds;if(cpu.TryGetValue(id,out double prev))delta+=Math.Max(0,now-prev);cpu[id]=now;priv+=p.PrivateMemorySize64/1048576d;working+=p.WorkingSet64/1048576d;}catch(ArgumentException){}catch(InvalidOperationException){}lock(samples)samples.Add((delta,priv,working));}
    internal object Finish(double seconds){Sample();Dispose();lock(samples)return new{startedAtUtc,endedAtUtc=DateTime.UtcNow,processIds=ids().ToArray(),cpuOneCorePercent=samples.Skip(1).Sum(s=>s.Cpu)/seconds/10,cpuMachinePercent=samples.Skip(1).Sum(s=>s.Cpu)/seconds/10/Environment.ProcessorCount,privateMeanMiB=samples.Average(s=>s.Private),privatePeakMiB=samples.Max(s=>s.Private),workingSetPeakMiB=samples.Max(s=>s.Working),samples=samples.Count};}
    public void Dispose(){stop.Cancel();task.GetAwaiter().GetResult();}
}
internal sealed class Timing
{
    readonly List<double> stamps=new();internal void Mark()=>stamps.Add(Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency*1000);
    internal object Result(double seconds){var gaps=stamps.Zip(stamps.Skip(1),(a,b)=>b-a).Order().ToArray();return new{count=stamps.Count,perSecond=stamps.Count/seconds,p50GapMs=gaps.Length==0?0:gaps[gaps.Length/2],p95GapMs=gaps.Length==0?0:gaps[(int)Math.Floor((gaps.Length-1)*.95)],maxGapMs=gaps.Length==0?0:gaps[^1],gapsOver50ms=gaps.Count(g=>g>50)};}
}
