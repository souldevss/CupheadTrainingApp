using System.Drawing.Drawing2D;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    GraphRasterWorker graphWorker;
    GraphFrame graphPresented;
    RectangleF graphPresentedBounds;
    int graphRasterPresented;
    double graphLatestRasterAgeMs;
    bool synchronousGraph, deferGraphPresentation;
    string graphRasterError;
    (string Page, string View, string Boss, string Category, bool Light, Size Size, float Zoom, int Scroll, long Revision)? graphRasterScope;
    bool UseAsyncGraph => !UseDirectGraph && !synchronousGraph && page == "log" && view == "overall" && bossName == null;

    void SyncGraphRasterScope()
    {
        var scope = (page, view, bossName, d.Category, d.Light, ClientSize, zoom, scroll.Value, revision);
        if (graphRasterScope.HasValue && graphRasterScope.Value == scope)
            return;
        graphRasterScope = scope;
        graphWorker?.Reset();
        graphPresented = null;
    }
    void EnsureGraphWorker()
    {
        graphWorker ??= new GraphRasterWorker(() => PostGraphUpdate(() => base.Invalidate()), error => PostGraphUpdate(() => { graphRasterError = error.ToString(); synchronousGraph = true; graphWorker.Reset(); Invalidate(); }));
    }
    void PostGraphUpdate(Action update)
    {
        if (IsDisposed || Disposing)
            return;
        try
        {
            BeginInvoke(() => { if (!IsDisposed && !Disposing) update(); });
        }
        catch (InvalidOperationException) {/* The window closed during a render. */}
    }
    void PresentCompletedGraph()
    {
        if (graphWorker == null)
            return;
        var result = graphWorker.TakeCompleted();
        if (result == null)
            return;
        if (!UseAsyncGraph || result.Epoch != graphWorker.Epoch)
        {
            graphWorker.Recycle(result.Surface);
            return;
        }
        graphWorker.Recycle(graphPixels);
        graphPixels = result.Surface;
        graphPresented = result.Frame;
        graphPresentedBounds = result.Bounds;
        using (var graphics = Graphics.FromImage(sceneFrame))
        {
            ConfigureSceneGraphics(graphics);
            graphics.ScaleTransform(RenderScale * zoom, RenderScale * zoom);
            graphics.TranslateTransform(0, -scroll.Value / zoom);
            Fill(graphics, d.Panel, new RectangleF(result.Bounds.X, result.Bounds.Y, result.Bounds.Width, result.Bounds.Height + 21));
            BlitGraphPixels(graphics, result.Bounds);
            PaintGraphFooter(graphics, result.Bounds, true, result.Frame);
        }
        var screen = new RectangleF(result.Bounds.X * zoom, result.Bounds.Y * zoom - scroll.Value, result.Bounds.Width * zoom, (result.Bounds.Height + 21) * zoom);
        ResolvePixels(Rectangle.Intersect(Rectangle.Ceiling(screen), ClientRectangle));
        RestoreWatcherOverlay(Rectangle.Intersect(Rectangle.Ceiling(screen), ClientRectangle));
        graphLatestRasterAgeMs = result.Created > 0 ? (Clock - result.Created) * 1000 : 0;
        graphRasterPresented++;
    }
    void BlitGraphPixels(Graphics graphics, RectangleF bounds)
    {
        var state = graphics.Save();
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.DrawImage(graphPixels, new RectangleF(bounds.X, bounds.Y, graphPixels.Width / zoom, graphPixels.Height / zoom), new RectangleF(0, 0, graphPixels.Width, graphPixels.Height), GraphicsUnit.Pixel);
        graphics.Restore(state);
    }
    GraphFrame HoverGraph => UseAsyncGraph ? graphPresented : graphDisplayed;
}
