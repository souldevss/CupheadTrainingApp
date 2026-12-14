namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    RectangleF hotBox;
    enum DragKind
    {
        None, Graph, Smoothing, Vertical, Horizontal, Piano
    }
    DragKind pointerDrag;
    bool editingCount, countReplace; string countEditText = "";
    Point scrollbarAnchor;
    int scrollbarStart;
    readonly System.Windows.Forms.Timer scrollMotion = new() { Interval = 16 };
    double scrollStarted;
    int scrollFrom, scrollTarget;
    static double Clock => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
    void InitInteraction()
    {
        InitIconMotion();
        MouseCaptureChanged += (_, _) => { if (!Capture) EndPointerDrag(); };
        scrollMotion.Tick += (_, _) => { double t = Math.Clamp((Clock - scrollStarted) / .14, 0, 1), ease = 1 - Math.Pow(1 - t, 3); scroll.Value = Math.Clamp((int)Math.Round(scrollFrom + (scrollTarget - scrollFrom) * ease), 0, VerticalMaximum); Invalidate(); if (t >= 1) scrollMotion.Stop(); };
        FormClosed += (_, _) => scrollMotion.Dispose();
    }
    void EndPointerDrag()
    {
        if (pointerDrag == DragKind.Piano)
            SetMousePianoKey(-1);
        pointerDrag = DragKind.None;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        mouse = e.Location;
        if (pointerDrag == DragKind.Piano)
        {
            SetMousePianoKey(PianoKeyUnderMouse(e.Location));
            return;
        }
        if (pointerDrag is DragKind.Vertical or DragKind.Horizontal)
        {
            if (pointerDrag == DragKind.Vertical)
            {
                var thumb = VerticalThumb();
                float travel = Math.Max(1, ViewHeight - thumb.Height);
                scroll.Value = Math.Clamp(scrollbarStart + (int)((e.Y - scrollbarAnchor.Y) / zoom / travel * VerticalMaximum), 0, VerticalMaximum);
            }
            else
            {
                var thumb = HorizontalThumb();
                float travel = Math.Max(1, ViewWidth - 24 - thumb.Width);
                horizontal.Value = Math.Clamp(scrollbarStart + (int)((e.X - scrollbarAnchor.X) / zoom / travel * HorizontalMaximum), 0, HorizontalMaximum);
            }
            Invalidate();
            return;
        }
        if (pointerDrag == DragKind.Smoothing)
        {
            SetSmoothing(e.X);
            return;
        }
        if (pointerDrag == DragKind.Graph)
        {
            if (Math.Abs(e.X - dragStart.X) > 2 && chartZoom > 1)
            {
                chartOffset = Math.Clamp(panStart - (e.X - dragStart.X) / (float)Math.Max(1, graphBox.Width), 0, Math.Max(0, 1 - 1 / chartZoom));
                chartKey = null;
                InvalidateGraph();
            }
            return;
        }
        var hit = hits.LastOrDefault(h => h.Box.Contains(mouse));
        Cursor = hit.Click != null ? Cursors.Hand : graphBox.Contains(mouse) && chartZoom > 1 ? Cursors.SizeWE : sliderBox.Contains(mouse) ? Cursors.Hand : Cursors.Default;
        if (hotBox != hit.Box)
        {
            hotBox = hit.Box;
            Invalidate();
        }
        else
            base.Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        mouse = new Point(-100, -100);
        hotBox = RectangleF.Empty;
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (personalBestEditor?.Visible == true) Focus();
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        var logical = new PointF(e.X / zoom, e.Y / zoom);
        scrollMotion.Stop();
        if (VerticalMaximum > 0 && e.X >= ClientSize.Width - 10)
        {
            pointerDrag = DragKind.Vertical;
            scrollbarStart = scroll.Value;
            scrollbarAnchor = e.Location;
            Capture = true;
            if (!VerticalThumb().Contains(logical))
            {
                scroll.Value = Math.Clamp((int)(logical.Y / ViewHeight * VerticalMaximum), 0, VerticalMaximum);
                scrollbarStart = scroll.Value;
                Invalidate();
            }
            return;
        }
        if (HorizontalMaximum > 0 && e.Y >= ClientSize.Height - 10)
        {
            pointerDrag = DragKind.Horizontal;
            scrollbarStart = horizontal.Value;
            scrollbarAnchor = e.Location;
            Capture = true;
            return;
        }
        if (page == "fun" && pianoOpen)
        {
            int key = PianoKeyUnderMouse(e.Location);
            if (key >= 0)
            {
                pointerDrag = DragKind.Piano;
                Capture = true;
                SetMousePianoKey(key);
                return;
            }
        }
        if (sliderBox.Contains(e.Location))
        {
            pointerDrag = DragKind.Smoothing;
            Capture = true;
            SetSmoothing(e.X);
        }
        else if (graphBox.Contains(e.Location) && chartZoom > 1)
        {
            pointerDrag = DragKind.Graph;
            Capture = true;
            dragStart = e.Location;
            panStart = chartOffset;
        }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            base.OnMouseUp(e);
            return;
        }
        bool was = pointerDrag != DragKind.None;
        EndPointerDrag();
        Capture = false;
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && !was)
        {
            var hit = hits.LastOrDefault(h => h.Box.Contains(e.Location));
            if (hit.Click != null)
            {
                editingCount = false;
                try
                {
                    if (!smoke)
                        clickSound.Play();
                }
                catch (InvalidOperationException) { }
                hit.Click();
                if (!sceneDirty && !graphDirty)
                    Invalidate();
                else
                    base.Invalidate();
            }
        }
        base.Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        FinishPersonalBestEdit();
        if ((ModifierKeys & Keys.Control) != 0)
        {
            zoom = Math.Clamp(zoom + (e.Delta > 0 ? .1f : -.1f), .65f, 1.6f);
            Invalidate();
            return;
        }
        if (graphBox.Contains(e.Location))
        {
            ZoomGraph(e.Delta > 0 ? 1.2f : 1 / 1.2f, (e.X - graphBox.Left) / graphBox.Width);
            return;
        }
        if ((ModifierKeys & Keys.Shift) != 0 && HorizontalMaximum > 0)
        {
            horizontal.Value = Math.Clamp(horizontal.Value - e.Delta, 0, HorizontalMaximum);
            Invalidate();
            return;
        }
        if (VerticalMaximum == 0)
            return;
        scrollFrom = scroll.Value;
        scrollTarget = Math.Clamp((scrollMotion.Enabled ? scrollTarget : scroll.Value) - e.Delta * 3 / 4, 0, VerticalMaximum);
        scrollStarted = Clock;
        scrollMotion.Start();
    }
    void ZoomGraph(float factor, float anchor = .5f)
    {
        float before = 1 / chartZoom;
        chartZoom = Math.Clamp(chartZoom * factor, 1, Math.Max(1, graphClearCount - 1));
        chartOffset = Math.Clamp(chartOffset + anchor * (before - 1 / chartZoom), 0, Math.Max(0, 1 - 1 / chartZoom));
        chartKey = null;
        InvalidateGraph();
    }
    void SetSmoothing(int x)
    {
        int max = bossName == null ? 101 : Math.Max(1, activity.Count(a => a.BossName == bossName && a.Cleared && !a.IsDeath) / 2 + 1);
        int next = Math.Clamp(1 + (int)Math.Round((x - sliderBox.Left) / sliderBox.Width * (max - 1)), 1, max);
        if (next != smoothing)
        {
            smoothing = next;
            chartKey = null;
            if (next == max)
            {
                chartZoom = 1;
                chartOffset = 0;
            }
            InvalidateGraph();
        }
    }
    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (!editingCount)
            return;
        if (char.IsDigit(e.KeyChar))
        {
            countEditText = countReplace ? e.KeyChar.ToString() : (countEditText + e.KeyChar);
            countReplace = false;
            if (countEditText.Length > 5)
                countEditText = countEditText[..5];
            ApplyComparisonCount();
            e.Handled = true;
            Invalidate();
        }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!editingCount)
            return;
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape)
        {
            editingCount = false;
            e.Handled = true;
            Invalidate();
        }
        else if (e.KeyCode == Keys.Back)
        {
            countEditText = countReplace ? "" : countEditText.Length > 0 ? countEditText[..^1] : "";
            countReplace = false;
            ApplyComparisonCount();
            e.Handled = true;
            Invalidate();
        }
    }
}
