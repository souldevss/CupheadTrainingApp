using System.Diagnostics;
using System.Text.Json;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    async Task BenchmarkRenderer()
    {
        try
        {
            await Task.Delay(150);
            poll.Stop();
            animation.Stop();
            livePaint.Stop();
            scrollMotion.Stop();
            iconTimer.Stop();
            var results = new List<object>();
            foreach (var size in new[] { new Size(1366, 850), new Size(1920, 1080) })
            {
                ClientSize = size;
                foreach (string mode in new[] { "detail", "overall", "cards" })
                {
                    page = "log";
                    view = mode == "overall" ? "overall" : "bosses";
                    bossName = mode == "detail" ? Design.S(d.Bosses.First(), "name") : null;
                    scroll.Value = 0;
                    chartZoom = 1;
                    chartOffset = 0;
                    graphIdentity = null;
                    Invalidate();
                    using var surface = new Bitmap(size.Width, size.Height);
                    using var g = Graphics.FromImage(surface);
                    void Paint()
                    {
                        var state = g.Save();
                        OnPaint(new PaintEventArgs(g, ClientRectangle));
                        g.Restore(state);
                    }
                    Paint();
                    Paint();
                    var frames = new List<double>();
                    var phases = new List<(double Raster, double Resolve, double Plot, double Blit, double Math, double Strokes, double Simplify)>();
                    long allocated = GC.GetAllocatedBytesForCurrentThread();
                    int gen0 = GC.CollectionCount(0), gen2 = GC.CollectionCount(2);
                    for (int i = 0; i < 40; i++)
                    {
                        if (mode != "cards")
                        {
                            smoothing = mode == "overall" ? 1 + (i * 7) % 101 : 1 + (i * 2) % 33;
                            chartKey = null;
                        }
                        mouse = new Point(200 + i * 7, 280);
                        if (mode == "cards")
                            Invalidate();
                        else
                            InvalidateGraph();
                        var watch = Stopwatch.StartNew();
                        Paint();
                        frames.Add(watch.Elapsed.TotalMilliseconds);
                        phases.Add((rasterMs, resolveMs, plotMs, plotBlitMs, graphMathMs, graphStrokeMs, graphSimplifyMs));
                        animation.Stop();
                    }
                    double allocatedPerFrame = (GC.GetAllocatedBytesForCurrentThread() - allocated) / 40d;
                    int gen0Collections = GC.CollectionCount(0) - gen0, gen2Collections = GC.CollectionCount(2) - gen2;
                    var animated = new List<double>();
                    if (mode != "cards")
                    {
                        smoothing = mode == "overall" ? 70 : 20;
                        chartKey = null;
                        InvalidateGraph();
                        Paint();
                        for (int i = 0; i < 20; i++)
                        {
                            graphStarted = Clock - i / 20d * .26;
                            InvalidateGraph();
                            var watch = Stopwatch.StartNew();
                            Paint();
                            animated.Add(watch.Elapsed.TotalMilliseconds);
                            animation.Stop();
                        }
                    }
                    var hover = new List<double>();
                    for (int i = 0; i < 40; i++)
                    {
                        mouse = new Point(220 + i * 5, 600);
                        var watch = Stopwatch.StartNew();
                        Paint();
                        hover.Add(watch.Elapsed.TotalMilliseconds);
                    }
                    frames.Sort();
                    hover.Sort();
                    results.Add(new
                    {
                        width = size.Width,
                        height = size.Height,
                        mode,
                        renderMeanMs = frames.Average(),
                        renderMedianMs = frames[20],
                        renderP95Ms = frames[37],
                        cachedHoverMeanMs = hover.Average(),
                        animationMeanMs = animated.Count > 0 ? animated.Average() : 0,
                        allocatedPerFrame,
                        gen0Collections,
                        gen2Collections,
                        raster = mode == "cards" ? (double?)null : phases.Average(p => p.Raster),
                        resolve = mode == "cards" ? (double?)null : phases.Average(p => p.Resolve),
                        plot = mode == "cards" ? (double?)null : phases.Average(p => p.Plot),
                        blit = mode == "cards" ? (double?)null : phases.Average(p => p.Blit),
                        math = mode == "cards" ? (double?)null : phases.Average(p => p.Math),
                        strokes = mode == "cards" ? (double?)null : phases.Average(p => p.Strokes),
                        simplify = mode == "cards" ? (double?)null : phases.Average(p => p.Simplify)
                    });
                }
            }
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "benchmark.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
            Close();
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "benchmark-error.txt"), e.ToString()); Environment.ExitCode = 1; Close(); }
    }
}
