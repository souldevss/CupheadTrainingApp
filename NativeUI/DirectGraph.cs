using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    bool direct2DRequested, direct2DFailed, direct2DActive;
    string direct2DError;
    Direct2DRenderer directRenderer;
    Bitmap directOverlay;
    Bitmap directWatcher;
    Rectangle directBackgroundDirty, directOverlayBounds, directWatcherBounds;
    object directWatcherKey;
    (RectangleF Box, Action Click, string Tip, bool Caption) directWatcherHit;
    object directFrameKey;
    GraphFrame directFrame;
    GraphGeometry directGeometry;
    IReadOnlyList<(PointF[] Points, Color Color, float Width, bool Average, bool Death)> directStrokes = Array.Empty<(PointF[], Color, float, bool, bool)>();
    int directGraphUpdates;
    object directLastPresentedKey;
    PresentationClock directClock; double directFrameStarted; string directDisplay; int directRefreshHz = 60;
    bool UseDirectGraph => direct2DRequested && !direct2DFailed && !synchronousGraph && page == "log" && view == "overall" && bossName == null;

    void ConfigureDirectPresentation()
    {
        bool desired = UseDirectGraph;
        if (desired)
        {
            var display = Screen.FromControl(this).DeviceName;
            if (display != directDisplay)
            {
                directDisplay = display;
                directRefreshHz = DisplayRefresh.Read(display);
            }
        }
        if (desired == direct2DActive)
            return;
        direct2DActive = desired;
        DoubleBuffered = !desired;
        SetStyle(ControlStyles.Opaque, desired);
        base.Invalidate();
        directFrameStarted = 0;
        if (!desired)
        {
            directClock?.Dispose();
            directClock = null;
            directRenderer?.Dispose();
            directRenderer = null;
            directFrame = null;
            directFrameKey = null;
        }
    }
    bool DeferDirectFrame()
    {
        if (!UseDirectGraph)
            return false;
        double now = Clock, deadline = directFrameStarted + 1d / directRefreshHz;
        if (directFrameStarted > 0 && now < deadline)
        {
            try
            {
                directClock ??= new PresentationClock(() => PostGraphUpdate(() => base.Invalidate()));
                directClock.Request(deadline);
                return true;
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                FallBackFromDirectRendering(error);
                return false;
            }
        }
        directFrameStarted = now;
        return false;
    }
    void PrepareDirectGraph(Graphics graphics, RectangleF bounds, GraphCurve[] curves)
    {
        var strokes = new List<GraphStroke>();
        DrawTrendGraphCore(graphics, bounds, curves, true, strokes);
        directFrame = graphDisplayed;
        directGeometry = new GraphGeometry(plotBounds, plotBounds.Left, plotBounds.Right, plotBounds.Top, plotBounds.Bottom, directFrame?.Start ?? 0, directFrame?.Span ?? 1, directFrame?.Low ?? 0, directFrame?.High ?? 1);
        var paths = new List<(PointF[], Color, float, bool, bool)>();
        foreach (var stroke in strokes)
        {
            var points = stroke.Points;
            if (points.Length < 2)
                continue;
            int first = 0, last = points.Length - 1;
            if (!stroke.Death)
            {
                while (first < last && points[first + 1].X < directGeometry.Start)
                    first++;
                while (last > first && points[last - 1].X > directGeometry.Start + directGeometry.Span)
                    last--;
            }
            if (last <= first)
                continue;
            var vertices = new PointF[last - first + 1];
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = points[first + i];
                vertices[i] = new PointF(directGeometry.X(p.X), stroke.Death ? directGeometry.Bottom - (float)p.Death / 100 * (directGeometry.Bottom - directGeometry.Top) : directGeometry.Y(p.Time));
            }
            paths.Add((vertices, stroke.Color, stroke.Width, stroke.Average, stroke.Death));
        }
        directStrokes = paths;
        directFrameKey = new object();
    }
    bool PaintDirectPresentation()
    {
        if (!UseDirectGraph)
            return false;
        try
        {
            directRenderer ??= new Direct2DRenderer();
            if (directOverlay == null || directOverlay.Size != ClientSize)
            {
                directOverlay?.Dispose();
                directOverlay = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
                directOverlayBounds = ClientRectangle;
                directWatcherKey = null;
            }
            var previousBounds = directOverlayBounds;
            directOverlayBounds = Rectangle.Empty;
            using (var graphics = Graphics.FromImage(directOverlay))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                using (var clear = new SolidBrush(Color.Transparent))
                    graphics.FillRectangle(clear, previousBounds);
                graphics.CompositingMode = CompositingMode.SourceOver;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                hits.RemoveAll(h => h.Box == watcherButtonBounds);
                object key = (status, watching, d.Language, d.Light, ClientSize, zoom);
                if (directWatcher == null || !Equals(key, directWatcherKey))
                {
                    graphics.ScaleTransform(zoom, zoom);
                    PaintWatcher(graphics, ViewWidth, ViewHeight);
                    graphics.ResetTransform();
                    directWatcherBounds = Rectangle.Intersect(Rectangle.Ceiling(watcherScreenBounds), ClientRectangle);
                    directWatcher?.Dispose();
                    directWatcher = directOverlay.Clone(directWatcherBounds, PixelFormat.Format32bppPArgb);
                    directWatcherKey = key;
                    directWatcherHit = hits.Last();
                }
                else
                {
                    graphics.DrawImageUnscaled(directWatcher, directWatcherBounds.Location);
                    hits.Add(directWatcherHit);
                }
                MarkDirectOverlayPixels(directWatcherBounds);
                graphics.ScaleTransform(zoom, zoom);
                PaintOverlays(graphics);
            }
            directRenderer.SetGeometry(directFrameKey, directStrokes);
            var overlayDirty = previousBounds.IsEmpty ? directOverlayBounds : directOverlayBounds.IsEmpty ? previousBounds : Rectangle.Union(previousBounds, directOverlayBounds);
            if (!directRenderer.Render(Handle, presentFrame, directOverlay, directBackgroundDirty, overlayDirty, directGeometry.Clip, zoom, scroll.Value))
            {
                base.Invalidate();
                return true;
            }
            directBackgroundDirty = Rectangle.Empty;
            if (!ReferenceEquals(directFrameKey, directLastPresentedKey))
            {
                directGraphUpdates++;
                directLastPresentedKey = directFrameKey;
            }
            return true;
        }
        catch (Exception error) when (error is System.Runtime.InteropServices.COMException or DllNotFoundException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            FallBackFromDirectRendering(error);
            return false;
        }
    }

    void FallBackFromDirectRendering(Exception error)
    {
        direct2DError = error.ToString();
        direct2DFailed = true;
        ConfigureDirectPresentation();
        Invalidate();
    }
    void MarkDirectOverlay(RectangleF world)
    {
        if (!UseDirectGraph)
            return;
        MarkDirectOverlayPixels(Rectangle.Ceiling(new RectangleF(world.X * zoom, world.Y * zoom, world.Width * zoom, world.Height * zoom)));
    }
    void MarkDirectOverlayPixels(Rectangle area)
    {
        if (!UseDirectGraph)
            return;
        area.Inflate(3, 3);
        area = Rectangle.Intersect(area, ClientRectangle);
        if (!area.IsEmpty)
            directOverlayBounds = directOverlayBounds.IsEmpty ? area : Rectangle.Union(directOverlayBounds, area);
    }
}
