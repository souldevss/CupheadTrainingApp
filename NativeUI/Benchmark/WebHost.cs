using System.Diagnostics;
using System.Text.Json;
using CupheadTrainingApp.Services;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace CupheadTrainingApp.Benchmark;
internal sealed class WebHost : Form
{
    readonly WebView2 web=new(){Dock=DockStyle.Fill};CoreWebView2Environment environment;
    readonly string temp=Path.Combine(Path.GetTempPath(),"cuphead-web-benchmark-"+Guid.NewGuid());
    readonly RunDatabase db;readonly string stats,overall;int bossCount;
    internal WebHost(){Directory.CreateDirectory(temp);string path=Path.Combine(temp,"training.db");db=new RunDatabase(path);Fixture.Seed(path);bossCount=db.GetCategoryStats("1-1").Count;stats=StatsReport.ToJson(db,true,true,"1-1");overall=StatsReport.OverallProgressJson(db,"1-1");Text="Renderer benchmark — WebView2";ClientSize=new Size(1366,850);StartPosition=FormStartPosition.CenterScreen;Controls.Add(web);Shown+=async(_,_)=>{try{await Run();}catch(Exception ex){File.WriteAllText(Path.Combine(Program.Output,Program.Config.Run+"-error.txt"),ex.ToString());Close();}};FormClosed+=(_,_)=>db.Dispose();}
    async Task<string> Frame(string script)=>await web.ExecuteScriptAsync("document.getElementById('attempt-log').contentWindow.eval("+JsonSerializer.Serialize(script)+")");
    async Task Run()
    {
        environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(temp,"profile"));await web.EnsureCoreWebView2Async(environment);
        // Match the native renderer's physical pixel layout on scaled Windows displays.
        web.ZoomFactor=96d/DeviceDpi;
        web.CoreWebView2.SetVirtualHostNameToFolderMapping("cuphead-training.local",Path.Combine(AppContext.BaseDirectory,"Web"),CoreWebView2HostResourceAccessKind.Allow);
        web.CoreWebView2.WebMessageReceived+=(_,e)=>{try{using var doc=JsonDocument.Parse(e.WebMessageAsJson);if(doc.RootElement.TryGetProperty("cmd",out var cmd)){if(cmd.GetString()=="getStats"){bool history=doc.RootElement.TryGetProperty("includeHistory",out var withHistory)&&withHistory.GetBoolean();web.CoreWebView2.PostWebMessageAsJson(history?stats:StatsReport.ToJson(db,false,false,"1-1"));}if(cmd.GetString()=="getOverallProgress")web.CoreWebView2.PostWebMessageAsJson(overall);}}catch(JsonException){}};
        var loaded=new TaskCompletionSource();web.CoreWebView2.NavigationCompleted+=(_,e)=>{if(e.IsSuccess)loaded.TrySetResult();else loaded.TrySetException(new Exception(e.WebErrorStatus.ToString()));};web.Source=new Uri("https://cuphead-training.local/app-shell.html");await loaded.Task;
        await web.ExecuteScriptAsync("window.postMessage({type:'switchPage',page:'attempt-log'},'*')");
        bool ready=false;for(int i=0;i<100&&!ready;i++){await Task.Delay(100);ready=await web.ExecuteScriptAsync("!!document.getElementById('attempt-log').contentWindow.renderAutologStats")=="true";}
        if(!ready)throw new Exception("Attempt Log did not load");
        // Use the real message path without embedding duplicate fixture literals in V8 scripts.
        web.CoreWebView2.PostWebMessageAsJson(stats);web.CoreWebView2.PostWebMessageAsJson(overall);
        for(int i=0;i<100;i++){if(await Frame("autologRows[0]?.clears === "+Program.Config.Clears)=="true")break;if(i==99)throw new Exception("Fixture was not received");await Task.Delay(100);}
        await Frame(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"workload.js")));await Task.Delay(3000);
        await Program.Gate(this);var results=new List<object>();
        foreach(string stage in Program.Config.Stages??new[]{"idle","boss-smoothing","boss-hover","boss-navigation","overall-smoothing","overall-hover"}){
            await Frame("bench.prepare("+JsonSerializer.Serialize(stage)+")");await Task.Delay(1500);
            using(var image=File.Create(Path.Combine(Program.Output,Program.Config.Run+"-"+stage+".png")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            var ids=environment.GetProcessInfos().Select(p=>p.ProcessId).Append(Environment.ProcessId).Distinct().ToArray();
            using var resources=new Resources(()=>ids);var watch=Stopwatch.StartNew();await Frame("bench.start("+JsonSerializer.Serialize(stage)+","+Program.Config.Seconds*1000+")");
            string raw="null";while(raw=="null"){await Task.Delay(250);raw=await Frame("bench.result");if(watch.Elapsed.TotalSeconds>Program.Config.Seconds+30)throw new Exception("Workload timeout: "+stage);}
            watch.Stop();var result=JsonSerializer.Deserialize<JsonElement>(raw);double seconds=result.GetProperty("seconds").GetDouble();
            results.Add(new{stage,seconds,resources=resources.Finish(watch.Elapsed.TotalSeconds),ui=result,processes=ids.Length,focused=ContainsFocus,clientSize=new{ClientSize.Width,ClientSize.Height}});
        }
        Program.Save(new{mode="webview",runtime=environment.BrowserVersionString,deviceDpi=DeviceDpi,webZoom=web.ZoomFactor,clearsPerBoss=Program.Config.Clears,bosses=bossCount,dataset=Fixture.Describe(db),logicalProcessors=Environment.ProcessorCount,results});Close();
    }
}
