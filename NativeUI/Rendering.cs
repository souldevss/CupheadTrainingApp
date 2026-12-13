using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    Bitmap sceneFrame;
    RectangleF watcherScreenBounds, watcherButtonBounds;
    bool sceneDirty = true; int sceneBuilds;
    const float RenderScale = 2f;
    public new void Invalidate()
    {
        sceneDirty = true;
        base.Invalidate();
    }
    float ViewWidth => ClientSize.Width / zoom;
    float ViewHeight => ClientSize.Height / zoom;
    int VerticalMaximum => Math.Max(0, scroll.Maximum - scroll.LargeChange + 1);
    int HorizontalMaximum => page == "table" ? Math.Max(0, horizontal.Maximum - horizontal.LargeChange + 1) : 0;
    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width < 1 || ClientSize.Height < 1)
            return;
        ConfigureDirectPresentation();
        if (DeferDirectFrame())
            return;
        SyncGraphRasterScope();
        if (sceneFrame == null || sceneFrame.Width != (int)(ClientSize.Width * RenderScale) || sceneFrame.Height != (int)(ClientSize.Height * RenderScale))
        {
            sceneFrame?.Dispose();
            presentFrame?.Dispose();
            sceneFrame = new Bitmap((int)(ClientSize.Width * RenderScale), (int)(ClientSize.Height * RenderScale), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            presentFrame = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            sceneDirty = true;
        }
        if (sceneDirty)
        {
            sceneDirty = false;
            graphDirty = false;
            using (var surface = Graphics.FromImage(sceneFrame))
                RenderScene(surface);
            ResolvePixels(ClientRectangle);
        }
        else if (graphDirty)
        {
            graphDirty = false;
            RenderGraphPanel();
        }
        PresentCompletedGraph();
        if (PaintDirectPresentation())
            return;
        var screenState = e.Graphics.Save();
        e.Graphics.CompositingMode = CompositingMode.SourceCopy;
        e.Graphics.DrawImageUnscaled(presentFrame, 0, 0);
        e.Graphics.Restore(screenState);
        e.Graphics.ScaleTransform(zoom, zoom);
        e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        PaintOverlays(e.Graphics);
    }
    void PaintOverlays(Graphics g)
    {
        if (page == "fun")
        {
            if (pianoOpen)
                PaintHeldPianoKeys(g);
            else if (wheelTimer.Enabled)
                PaintWheel(g);
        }
        PaintAnimatedIcons(g);
        PaintHover(g);
        PaintScrollbars(g);
        PaintWeaponMenu(g);
    }
    void RenderScene(Graphics g)
    {
        sceneBuilds++;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(RenderScale * zoom, RenderScale * zoom);
        float w = ViewWidth, h = ViewHeight;
        hits.Clear();
        buttonArt.Clear();
        weaponMenuBounds = RectangleF.Empty;
        graphBox = sliderBox = RectangleF.Empty;
        graphPanelPaint = null;
        graphPlotPaint = null;
        graphSliderPaint = graphDataPaint = null;
        graphPanelWorld = RectangleF.Empty;
        contentHeight = 0;
        DrawCachedBackground(g, w, h);
        g.TranslateTransform(0, -scroll.Value / zoom);
        Header(g, w);
        float left = page == "log" ? 78 : Math.Max(12, (w - 1180) / 2), width = Math.Min(1180, w - left - 12), y = page == "log" ? 132 : 136;
        if (page == "training")
            Training(g, left, y, width);
        else if (page == "table")
            Table(g, 12, y, w - 24);
        else if (page == "log")
            Log(g, left, y, width);
        else if (page == "backups")
            Backups(g, left, y, width);
        else if (page == "fun")
            Fun(g, left, y, width);
        else
            Info(g, left, y, width);
        // Body padding reserves the watcher, but only real content creates overflow.
        int viewport = Math.Max(1, ClientSize.Height);
        scroll.LargeChange = viewport;
        scroll.Maximum = Math.Max(viewport - 1, (int)Math.Ceiling(contentHeight * zoom + 43) - 1);
        scroll.Value = Math.Min(scroll.Value, VerticalMaximum);
        g.ResetTransform();
        g.ScaleTransform(RenderScale * zoom, RenderScale * zoom);
        if (page == "log")
            Sidebar(g, h);
        if (!UseDirectGraph)
            PaintWatcher(g, w, h);
    }
    void PaintWatcher(Graphics g, float w, float h)
    {
        string text = (watching ? "● " : "○ ") + (watching ? status : d.T("host.paused"));
        float sw = Math.Clamp(g.MeasureString(text, FontAt(13)).Width + 120, 300, Math.Min(900, w - 32));
        float x = (w - sw) / 2, y = h - 43;
        watcherScreenBounds = new RectangleF((x - 1) * zoom, (y - 1) * zoom, (sw + 5) * zoom, 36 * zoom);
        watcherButtonBounds = new RectangleF((x + sw - 85) * zoom, (y + 3) * zoom, 78 * zoom, 25 * zoom);
        Box(g, new RectangleF(x, y, sw, 31), d.Deep);
        TextAt(g, text, x + 10, y + 5, sw - 104, 13);
        Button(g, d.T(watching ? "host.pause" : "host.resume"), new RectangleF(x + sw - 85, y + 3, 78, 25), ToggleWatching, fixedPosition: true);
    }
    void RestoreWatcherOverlay(Rectangle dirty)
    {
        if (UseDirectGraph || !watcherScreenBounds.IntersectsWith(dirty))
            return;
        hits.RemoveAll(h => h.Box == watcherButtonBounds);
        using (var graphics = Graphics.FromImage(sceneFrame))
        {
            ConfigureSceneGraphics(graphics);
            graphics.ScaleTransform(RenderScale * zoom, RenderScale * zoom);
            PaintWatcher(graphics, ViewWidth, ViewHeight);
        }
        ResolvePixels(Rectangle.Intersect(Rectangle.Ceiling(watcherScreenBounds), ClientRectangle));
    }
    void PaintHover(Graphics g)
    {
        if (pointerDrag is DragKind.Graph or DragKind.Smoothing || !ClientRectangle.Contains(mouse))
            return;
        var hit = hits.LastOrDefault(h => h.Box.Contains(mouse));
        if (hit.Caption && hit.Tip != null)
        {
            float width = Math.Min(ViewWidth - 80, g.MeasureString(hit.Tip, FontAt(14)).Width + 20), yy = hit.Box.Top / zoom + (hit.Box.Height / zoom - 32) / 2;
            var r = new RectangleF(hit.Box.Right / zoom + 12, Math.Clamp(yy, 2, ViewHeight - 36), width, 32);
            MarkDirectOverlay(r);
            Fill(g, d.Deep, r);
            using var p = new Pen(d.Border);
            g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
            TextAt(g, hit.Tip, r.X + 8, r.Y + 4, r.Width - 16, 14);
            return;
        }
        string label = GraphTooltip(mouse) ?? hit.Tip;
        if (string.IsNullOrWhiteSpace(label))
            return;
        float tw = Math.Min(420, g.MeasureString(label, FontAt(12)).Width + 20), tx = Math.Clamp(mouse.X / zoom + 8, 4, Math.Max(4, ViewWidth - tw - 4)), ty = Math.Max(4, mouse.Y / zoom - 37);
        var rect = new RectangleF(tx, ty, tw, 30);
        Fill(g, d.Deep, rect);
        using var border = new Pen(d.Border);
        g.DrawRectangle(border, rect.X, rect.Y, rect.Width, rect.Height);
        TextAt(g, label, tx + 8, ty + 4, tw - 16, 12);
        MarkDirectOverlay(rect);
        PaintHoverMarker(g, mouse);
    }
    RectangleF VerticalThumb()
    {
        float h = ViewHeight;
        float length = Math.Max(36, h * ClientSize.Height / Math.Max(ClientSize.Height, scroll.Maximum + 1));
        return new RectangleF(ViewWidth - 7, (h - length) * scroll.Value / Math.Max(1, VerticalMaximum), 5, length);
    }
    RectangleF HorizontalThumb()
    {
        float width = ViewWidth - 24;
        float length = Math.Max(40, width * horizontal.LargeChange / Math.Max(horizontal.LargeChange, horizontal.Maximum + 1));
        return new RectangleF(12 + (width - length) * horizontal.Value / Math.Max(1, HorizontalMaximum), ViewHeight - 7, length, 5);
    }
    void PaintScrollbars(Graphics g)
    {
        if (VerticalMaximum > 0)
        {
            var r = VerticalThumb();
            Fill(g, Design.C("#667789"), r);
            MarkDirectOverlay(r);
        }
        if (HorizontalMaximum > 0)
        {
            var r = HorizontalThumb();
            Fill(g, Design.C("#667789"), r);
            MarkDirectOverlay(r);
        }
    }
    Bitmap CaptureClient()
    {
        var image = new Bitmap(ClientSize.Width, ClientSize.Height);
        using var g = Graphics.FromImage(image);
        OnPaint(new PaintEventArgs(g, new Rectangle(Point.Empty, ClientSize)));
        return image;
    }
}
