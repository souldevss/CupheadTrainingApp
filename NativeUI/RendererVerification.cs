using System.Drawing.Imaging;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void VerifyFastRenderer()
    {
        var originalScene = sceneFrame;
        var originalPresent = presentFrame;
        try
        {
            sceneFrame = new Bitmap(4, 4, PixelFormat.Format32bppPArgb);
            presentFrame = new Bitmap(2, 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(sceneFrame))
            {
                g.Clear(Color.Red);
                using var blue = new SolidBrush(Color.Blue);
                g.FillRectangle(blue, 2, 2, 2, 2);
            }
            using (var g = Graphics.FromImage(presentFrame))
                g.Clear(Color.Black);
            ResolvePixels(new Rectangle(1, 1, 1, 1));
            Check(presentFrame.GetPixel(1, 1).ToArgb() == Color.Blue.ToArgb() && presentFrame.GetPixel(0, 0).ToArgb() == Color.Black.ToArgb(), "Partial pixel resolve must use the correct source/destination rectangles");
            sceneFrame.SetPixel(0, 0, Color.Red);
            sceneFrame.SetPixel(1, 0, Color.Lime);
            sceneFrame.SetPixel(0, 1, Color.Blue);
            sceneFrame.SetPixel(1, 1, Color.White);
            ResolvePixels(new Rectangle(0, 0, 1, 1));
            var average = presentFrame.GetPixel(0, 0);
            Check(average.R == 128 && average.G == 128 && average.B == 128 && average.A == 255, "Antialias resolve must preserve channel values");
        }
        finally { sceneFrame.Dispose(); presentFrame.Dispose(); sceneFrame = originalScene; presentFrame = originalPresent; }
        smoothing = 10;
        chartZoom = 1;
        chartOffset = 0;
        graphIdentity = null;
        mouse = new Point(-100, -100);
        Invalidate();
        using (var prime = CaptureClient())
        {
        }
        int fullBuilds = sceneBuilds;
        ZoomGraph(1.2f);
        using (var moving = CaptureClient())
        {
        }
        Check(sceneBuilds == fullBuilds && graphBuilds > 0, "Graph navigation must not rebuild the full window");
        graphStarted = Clock - 1;
        animation.Stop();
        InvalidateGraph();
        using (var settled = CaptureClient())
        {
        }
        using var partial = (Bitmap)presentFrame.Clone();
        Invalidate();
        using (var full = CaptureClient())
        {
        }
        int differences = 0, maxDelta = 0;
        var bounds = Rectangle.Intersect(Rectangle.Ceiling(new RectangleF(graphPanelWorld.X * zoom, graphPanelWorld.Y * zoom - scroll.Value, graphPanelWorld.Width * zoom, graphPanelWorld.Height * zoom)), ClientRectangle);
        for (int y = bounds.Top + 4; y < bounds.Bottom - 4; y += 4)
            for (int x = bounds.Left + 4; x < bounds.Right - 4; x += 4)
            {
                var a = partial.GetPixel(x, y);
                var b = presentFrame.GetPixel(x, y);
                int delta = Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
                maxDelta = Math.Max(maxDelta, delta);
                if (delta > 2)
                    differences++;
            }
        if (differences > 0)
        {
            partial.Save(Path.Combine(AppContext.BaseDirectory, "partial-debug.png"));
            presentFrame.Save(Path.Combine(AppContext.BaseDirectory, "full-debug.png"));
        }
        Check(differences == 0, $"Partial graph rendering differs from full rendering: {differences} samples, maximum delta {maxDelta}");
        VerifyOverallSliderCache();
        VerifyGraphWorker();
        chartZoom = 1;
        chartOffset = 0;
        graphIdentity = null;
        animation.Stop();
        Invalidate();
    }
    void VerifyOverallSliderCache()
    {
        string savedView = view, savedBoss = bossName;
        bool savedAverage = averageLine;
        try
        {
            view = "overall";
            bossName = null;
            averageLine = true;
            overallSmoothing = 1;
            graphIdentity = null;
            Invalidate();
            using (var prime = CaptureClient())
            {
            }
            int builds = sceneBuilds;
            var originalHits = hits.Select(h => h.Box).ToArray();
            overallSmoothing = 37;
            InvalidateGraph();
            using (var moving = CaptureClient())
            {
            }
            Check(sceneBuilds == builds, "Overall slider should preserve the full-window cache");
            Check(originalHits.SequenceEqual(hits.Select(h => h.Box)), "Overall slider should preserve legend and button hit targets");
            graphStarted = Clock - 1;
            animation.Stop();
            InvalidateGraph();
            using (var settle = CaptureClient())
            {
            }
            using var partial = (Bitmap)presentFrame.Clone();
            Invalidate();
            using (var full = CaptureClient())
            {
            }
            int different = 0;
            var region = Rectangle.Intersect(Rectangle.Ceiling(new RectangleF(graphPanelWorld.X * zoom, graphPanelWorld.Y * zoom - scroll.Value, graphPanelWorld.Width * zoom, graphPanelWorld.Height * zoom)), ClientRectangle);
            for (int y = region.Top + 4; y < region.Bottom - 4; y += 3)
                for (int x = region.Left + 4; x < region.Right - 4; x += 3)
                {
                    var a = partial.GetPixel(x, y);
                    var b = presentFrame.GetPixel(x, y);
                    if (Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))) > 2)
                        different++;
                }
            if (different > 0)
            {
                partial.Save(Path.Combine(AppContext.BaseDirectory, "overall-partial-debug.png"));
                presentFrame.Save(Path.Combine(AppContext.BaseDirectory, "overall-full-debug.png"));
            }
            Check(different == 0, $"Overall slider partial/full rendering differs at {different} pixels");
        }
        finally { view = savedView; bossName = savedBoss; averageLine = savedAverage; overallSmoothing = 1; graphIdentity = null; animation.Stop(); Invalidate(); }
    }
    void VerifyGraphWorker()
    {
        var bounds = new RectangleF(10, 20, 160, 100);
        var geometry = new GraphGeometry(new RectangleF(15, 25, 150, 85), 15, 165, 25, 110, 0, 1, -10, 10);
        var points = Enumerable.Range(0, 501).Select(i => new TrendSample(i / 500d, Math.Sin(i * .035) * 8, 30 + Math.Cos(i * .01) * 20)).ToArray();
        var strokes = new[] { new GraphStroke(points, Color.FromArgb(128, Color.Cyan), 2.8f), new GraphStroke(points, Color.Gold, 2.8f, true), new GraphStroke(points, Color.Red, 2.2f, Death: true) };
        using var expected = new Bitmap(160, 100, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(expected))
        {
            g.Clear(Color.Purple);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.TranslateTransform(-bounds.X, -bounds.Y);
            g.SetClip(geometry.Clip);
            foreach (var stroke in strokes)
                PaintOverallStroke(g, stroke, geometry);
        }
        using var finished = new ManualResetEventSlim();
        using var worker = new GraphRasterWorker(() => finished.Set());
        var surface = worker.Acquire(160, 100);
        using (var g = Graphics.FromImage(surface))
            g.Clear(Color.Purple);
        worker.Submit(new GraphRasterJob(surface, null, bounds, geometry, 1, strokes, worker.Epoch));
        Check(finished.Wait(5000), "Graph worker did not complete");
        var result = worker.TakeCompleted();
        Check(result != null, "Graph worker lost its completed frame");
        for (int y = 0; y < 100; y++)
            for (int x = 0; x < 160; x++)
                Check(expected.GetPixel(x, y) == result.Surface.GetPixel(x, y), "Worker changed antialiasing, color, opacity or stroke geometry");
        worker.Recycle(result.Surface);
        for (int i = 0; i < 20; i++)
        {
            var next = worker.Acquire(160, 100);
            using (var g = Graphics.FromImage(next))
                g.Clear(Color.Purple);
            worker.Submit(new GraphRasterJob(next, null, bounds, geometry, 1, strokes, worker.Epoch));
        }
        worker.Reset();
        var deadline = System.Diagnostics.Stopwatch.StartNew();
        while (!worker.IsIdle && deadline.ElapsedMilliseconds < 5000)
            Thread.Sleep(1);
        Check(worker.IsIdle && worker.TakeCompleted() == null, "A graph from the previous page survived an epoch reset");
    }
}
