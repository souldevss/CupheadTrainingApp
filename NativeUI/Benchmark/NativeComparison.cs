using System.Diagnostics;
using System.Runtime.InteropServices;
using CupheadTrainingApp.Benchmark;
namespace CupheadTrainingApp.Native;
internal sealed partial class NativeForm
{
    Timing benchmarkPaints,benchmarkGraph;int previousBuild;bool measuring;List<double> rasterAges;
    [DllImport("user32.dll")]static extern nint GetForegroundWindow();
    partial void SeedComparison(string path)=>Fixture.Seed(path);
    int PresentedGraphCount=>UseDirectGraph?directGraphUpdates:UseAsyncGraph?graphRasterPresented:sceneBuilds+graphBuilds;
    partial void RecordComparisonPaint(){if(!measuring)return;benchmarkPaints.Mark();int build=PresentedGraphCount;if(build!=previousBuild){benchmarkGraph.Mark();if(UseAsyncGraph)rasterAges.Add(graphLatestRasterAgeMs);previousBuild=build;}}
    partial void BeforeDirectPresentation(){if(Program.Config.Renderer=="direct2d-fail")throw new COMException("Injected Direct2D initialization failure",unchecked((int)0x80004005));}
    partial void RegisterComparison(string[] args){direct2DRequested=Program.Config.Renderer.StartsWith("direct2d",StringComparison.Ordinal);Text="Renderer benchmark — C#";Shown+=async(_,_)=>{if(Program.Config.Mode=="profile"){synchronousGraph=true;averageLine=true;await BenchmarkRenderer();}else await RunComparison();};}
    async Task RunComparison()
    {
        poll.Stop();backup.Stop();var results=new List<object>();bool gated=false;
        foreach(string stage in Program.Config.Stages??new[]{"idle","boss-smoothing","boss-hover","boss-navigation","overall-smoothing","overall-hover"}){
            ClientSize=new Size(1366,850);d.Light=false;
            page="log";view=stage.StartsWith("overall")?"overall":"bosses";bossName=view=="overall"?null:Design.S(d.Bosses.First(),"name");
            chartZoom=1;chartOffset=0;bossSmoothing=10;overallSmoothing=1;averageLine=view=="overall";chartKey="";graphIdentity=null;scroll.Value=0;Invalidate();await Task.Delay(1500);
            if(!UseDirectGraph)using(var capture=CaptureClient())capture.Save(Path.Combine(Program.Output,Program.Config.Run+"-"+stage+".png"));
            if(!gated){await Program.Gate(this);gated=true;}
            benchmarkPaints=new();benchmarkGraph=new();rasterAges=new();var heartbeat=new Timing();int actions=0;previousBuild=PresentedGraphCount;
            int foregroundMisses=0,validationStep=-1;var watch=Stopwatch.StartNew();
            using var resources=new Resources(()=>new[]{Environment.ProcessId});measuring=true;
            using var driver=new InputDriver(this,()=>{heartbeat.Mark();if(GetForegroundWindow()!=Handle)foregroundMisses++;double t=watch.Elapsed.TotalSeconds;float u=(float)(.5-.5*Math.Cos(t*Math.PI*2/1.4));
                if(stage.EndsWith("smoothing")){SetSmoothing((int)(sliderBox.Left+u*sliderBox.Width*.98));actions++;}
                else if(stage.EndsWith("hover")){OnMouseMove(new MouseEventArgs(MouseButtons.None,0,(int)(graphBox.Left+(0.1+.8*u)*graphBox.Width),(int)(graphBox.Top+graphBox.Height*.4),0));actions++;}
                else if(stage.EndsWith("navigation")){chartZoom=1+4*u;chartOffset=(1-1/chartZoom)*(.5f+.5f*(float)Math.Sin(t*2));chartKey="";InvalidateGraph();actions++;}
                else if(stage.EndsWith("resize")){var next=(int)t%2==0?new Size(900,600):new Size(1366,850);if(ClientSize!=next)ClientSize=next;SetSmoothing((int)(sliderBox.Left+u*sliderBox.Width*.98));actions++;}
                else if(stage.EndsWith("recreate")){int step=(int)t;if(step!=validationStep){validationStep=step;directRenderer?.DiscardTarget();InvalidateGraph();}SetSmoothing((int)(sliderBox.Left+u*sliderBox.Width*.98));actions++;}
                else if(stage.EndsWith("theme")){int step=(int)t;if(step!=validationStep){validationStep=step;d.Light=step%2==1;Invalidate();}actions++;}
            });await Task.Delay(Program.Config.Seconds*1000);driver.Dispose();measuring=false;if(stage.EndsWith("resize")||stage.EndsWith("recreate")||stage.EndsWith("theme"))await Task.Delay(200);watch.Stop();double seconds=watch.Elapsed.TotalSeconds;
            rasterAges.Sort();results.Add(new{stage,seconds,actions,resources=resources.Finish(seconds),heartbeat=heartbeat.Result(seconds),paints=benchmarkPaints.Result(seconds),graphUpdates=benchmarkGraph.Result(seconds),rasterAgeMeanMs=rasterAges.Count==0?0:rasterAges.Average(),rasterAgeP95Ms=rasterAges.Count==0?0:rasterAges[(int)Math.Floor((rasterAges.Count-1)*.95)],rasterError=graphRasterError,rendererRequested=Program.Config.Renderer,rendererUsed=UseDirectGraph?"direct2d":UseAsyncGraph?"gdi-worker":"gdi",hardware=UseDirectGraph&&directRenderer?.Hardware==true,presentationLimitHz=UseDirectGraph?directRefreshHz:0,directError=direct2DError,foregroundMisses,focused=foregroundMisses==0,focusAtEnd=GetForegroundWindow()==Handle,clientSize=new{ClientSize.Width,ClientSize.Height}});
        }
        Program.Save(new{mode="native",clearsPerBoss=Program.Config.Clears,bosses=stats.Count,dataset=Fixture.Describe(db),logicalProcessors=Environment.ProcessorCount,results});Close();
    }
}
