using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    Bitmap presentFrame;
    bool graphDirty;
    Action<Graphics> graphPanelPaint;
    RectangleF graphPanelWorld, graphPlotWorld, graphSliderWorld; Action<Graphics> graphPlotPaint, graphSliderPaint, graphDataPaint; (long Revision, int Smoothing, float Zoom, float Offset, bool Average, string Focus)? paintedGraphUi;
    (long Revision, float Zoom, float Offset, bool Average, string Focus)? paintedGraphFixedUi;
    (long, int, float, float, bool, string) GraphUiKey => (revision, smoothing, chartZoom, chartOffset, averageLine, focusedOverallBoss);
    (long, float, float, bool, string) GraphFixedUiKey => (revision, chartZoom, chartOffset, averageLine, focusedOverallBoss);
    int graphBuilds; double rasterMs, resolveMs, plotMs, plotBlitMs, graphMathMs, graphStrokeMs, graphSimplifyMs;
    void InvalidateGraph()
    {
        if (graphPanelPaint == null || sceneFrame == null)
        {
            Invalidate();
            return;
        }
        graphDirty = true;
        base.Invalidate();
    }
    void RenderGraphPanel()
    {
        bool plotOnly = graphPlotPaint != null && paintedGraphUi == GraphUiKey;
        rasterMs = resolveMs = 0;
        if (!plotOnly && view == "overall" && graphDataPaint != null && graphSliderPaint != null && paintedGraphFixedUi == GraphFixedUiKey)
        {
            // Smoothing changes only the slider and plot. Preserve the cached title,
            // checkbox, buttons, portraits and their hit targets between those regions.
            PaintGraphRegion(graphSliderWorld, graphSliderPaint, true);
            PaintGraphRegion(graphPlotWorld, graphDataPaint, true);
        }
        else
        {
            var world = plotOnly ? graphPlotWorld : graphPanelWorld;
            float inflate = plotOnly ? 0 : view == "overall" ? -3 : 4;
            PaintGraphRegion(world, plotOnly ? graphPlotPaint : graphPanelPaint, plotOnly || view != "overall", inflate, !plotOnly);
        }
        graphBuilds++;
        RestoreWatcherOverlay(Rectangle.Intersect(Rectangle.Ceiling(new RectangleF(graphPanelWorld.X * zoom, graphPanelWorld.Y * zoom - scroll.Value, graphPanelWorld.Width * zoom, graphPanelWorld.Height * zoom)), ClientRectangle));
    }
    void PaintGraphRegion(RectangleF world, Action<Graphics> paint, bool clear, float inflate = 0, bool refreshHits = false)
    {
        var screen = new RectangleF(world.X * zoom, world.Y * zoom - scroll.Value, world.Width * zoom, world.Height * zoom);
        screen.Inflate(inflate, inflate);
        var dirty = Rectangle.Intersect(Rectangle.FromLTRB((int)Math.Floor(screen.Left), (int)Math.Floor(screen.Top), (int)Math.Ceiling(screen.Right), (int)Math.Ceiling(screen.Bottom)), ClientRectangle);
        if (dirty.IsEmpty)
            return;
        if (refreshHits)
            hits.RemoveAll(h => dirty.Contains(Point.Round(new PointF(h.Box.X + h.Box.Width / 2, h.Box.Y + h.Box.Height / 2))));
        bool deferredPlot = UseAsyncGraph && world == graphPlotWorld;
        double started = Clock;
        using (var g = Graphics.FromImage(sceneFrame))
        {
            g.SetClip(new Rectangle(dirty.X * 2, dirty.Y * 2, dirty.Width * 2, dirty.Height * 2));
            ConfigureSceneGraphics(g);
            g.ScaleTransform(RenderScale * zoom, RenderScale * zoom);
            g.TranslateTransform(0, -scroll.Value / zoom);
            if (clear && !deferredPlot)
                Fill(g, d.Panel, new RectangleF(dirty.X / zoom, (dirty.Y + scroll.Value) / zoom, dirty.Width / zoom, dirty.Height / zoom));
            bool previous = deferGraphPresentation;
            deferGraphPresentation = deferredPlot;
            try
            {
                paint(g);
            }
            finally { deferGraphPresentation = previous; }
        }
        rasterMs += (Clock - started) * 1000;
        if (!deferredPlot)
        {
            started = Clock;
            ResolvePixels(dirty);
            resolveMs += (Clock - started) * 1000;
        }
    }
    static void ConfigureSceneGraphics(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }
    // Resolve the 2x antialiased surface with a four-pixel box filter. GDI+'s
    // full-window bicubic resampling was consuming the frame budget by itself.
    unsafe void ResolvePixels(Rectangle rect)
    {
        if (rect.IsEmpty)
            return;
        var srcRect = new Rectangle(rect.X * 2, rect.Y * 2, rect.Width * 2, rect.Height * 2);
        var source = sceneFrame.LockBits(srcRect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var destination = presentFrame.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < rect.Height; y++)
            {
                uint* a = (uint*)((byte*)source.Scan0 + y * 2 * source.Stride);
                uint* b = (uint*)((byte*)source.Scan0 + (y * 2 + 1) * source.Stride);
                uint* target = (uint*)((byte*)destination.Scan0 + y * destination.Stride);
                for (int x = 0; x < rect.Width; x++)
                {
                    int i = x * 2;
                    uint p = a[i], q = a[i + 1], r = b[i], s = b[i + 1];
                    uint rb = (((p & 0x00ff00ff) + (q & 0x00ff00ff) + (r & 0x00ff00ff) + (s & 0x00ff00ff) + 0x00020002) >> 2) & 0x00ff00ff;
                    uint sumAG = ((p >> 8) & 0x00ff00ff) + ((q >> 8) & 0x00ff00ff) + ((r >> 8) & 0x00ff00ff) + ((s >> 8) & 0x00ff00ff) + 0x00020002;
                    uint ag = (sumAG >> 2) & 0x00ff00ff;
                    target[x] = rb | (ag << 8);
                }
            }
        }
        finally { sceneFrame.UnlockBits(source); presentFrame.UnlockBits(destination); }
        directBackgroundDirty = directBackgroundDirty.IsEmpty ? rect : Rectangle.Union(directBackgroundDirty, rect);
    }
}
