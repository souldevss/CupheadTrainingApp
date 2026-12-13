using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    Bitmap graphPixels;
    void DrawTrendGraph(Graphics target, RectangleF bounds, GraphCurve[] curves, bool percent)
    {
        // Graph geometry is antialiased at display resolution, like the SVG viewport.
        // Static interface surfaces retain their 2x text/image rasterization.
        graphPlotWorld = new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height + 21);
        graphPlotPaint = gg => DrawTrendGraph(gg, bounds, curves, percent);
        paintedGraphUi = GraphUiKey;
        paintedGraphFixedUi = GraphFixedUiKey;
        int width = Math.Max(1, (int)Math.Ceiling(bounds.Width * zoom)), height = Math.Max(1, (int)Math.Ceiling(bounds.Height * zoom));
        if (percent && UseDirectGraph)
        {
            if (graphPixels == null || graphPixels.Width != width || graphPixels.Height != height)
            {
                graphPixels?.Dispose();
                graphPixels = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            }
            double prepareStarted = Clock;
            using (var plot = Graphics.FromImage(graphPixels))
            {
                plot.Clear(d.Panel);
                plot.SmoothingMode = SmoothingMode.AntiAlias;
                plot.PixelOffsetMode = PixelOffsetMode.HighQuality;
                plot.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                plot.ScaleTransform(zoom, zoom);
                plot.TranslateTransform(-bounds.X, -bounds.Y);
                PrepareDirectGraph(plot, bounds, curves);
            }
            plotMs = (Clock - prepareStarted) * 1000;
            BlitGraphPixels(target, bounds);
            PaintGraphFooter(target, bounds, true);
            return;
        }
        if (percent && UseAsyncGraph)
        {
            EnsureGraphWorker();
            var candidate = graphWorker.Acquire(width, height);
            var strokes = new List<GraphStroke>();
            double prepareStarted = Clock;
            try
            {
                using (var plot = Graphics.FromImage(candidate))
                {
                    plot.Clear(d.Panel);
                    plot.SmoothingMode = SmoothingMode.AntiAlias;
                    plot.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    plot.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                    plot.ScaleTransform(zoom, zoom);
                    plot.TranslateTransform(-bounds.X, -bounds.Y);
                    DrawTrendGraphCore(plot, bounds, curves, true, strokes);
                }
                var frame = graphDisplayed;
                var geometry = new GraphGeometry(plotBounds, plotBounds.Left, plotBounds.Right, plotBounds.Top, plotBounds.Bottom, frame?.Start ?? 0, frame?.Span ?? 1, frame?.Low ?? 0, frame?.High ?? 1);
                graphWorker.Submit(new GraphRasterJob(candidate, frame, bounds, geometry, zoom, strokes.ToArray(), graphWorker.Epoch, prepareStarted));
            }
            catch { graphWorker.Recycle(candidate); throw; }
            plotMs = (Clock - prepareStarted) * 1000;
            if (!deferGraphPresentation && graphPresented != null && graphPixels != null && graphPresentedBounds == bounds)
            {
                BlitGraphPixels(target, bounds);
                PaintGraphFooter(target, bounds, true, graphPresented);
            }
            return;
        }
        if (graphPixels == null || graphPixels.Width != width || graphPixels.Height != height)
        {
            graphPixels?.Dispose();
            graphPixels = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        }
        double started = Clock;
        using (var plot = Graphics.FromImage(graphPixels))
        {
            plot.Clear(d.Panel);
            plot.SmoothingMode = SmoothingMode.AntiAlias;
            plot.PixelOffsetMode = PixelOffsetMode.HighQuality;
            plot.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            plot.ScaleTransform(zoom, zoom);
            plot.TranslateTransform(-bounds.X, -bounds.Y);
            DrawTrendGraphCore(plot, bounds, curves, percent);
        }
        plotMs = (Clock - started) * 1000;
        started = Clock;
        var state = target.Save();
        target.CompositingMode = CompositingMode.SourceCopy;
        target.InterpolationMode = InterpolationMode.NearestNeighbor;
        target.PixelOffsetMode = PixelOffsetMode.Half;
        target.DrawImage(graphPixels, new RectangleF(bounds.X, bounds.Y, width / zoom, height / zoom), new RectangleF(0, 0, width, height), GraphicsUnit.Pixel);
        target.Restore(state);
        PaintGraphFooter(target, bounds, percent);
        plotBlitMs = (Clock - started) * 1000;
    }
}
