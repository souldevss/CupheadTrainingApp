using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    sealed record GraphFrame(GraphCurve[] Curves, double Low, double High, double Start, double Span);
    GraphFrame graphTarget, graphFrom, graphDisplayed;
    (string Category, string Boss, bool Percent)? graphIdentity;
    readonly record struct GraphRenderKey((string Category, string Boss, bool Percent) Identity, long Revision, int Smoothing, float Zoom, float Offset, bool Average, string Focus, RectangleF Bounds);
    double graphStarted;
    RectangleF plotBounds;
    int graphClearCount;
    string focusedOverallBoss;
    TrendMath.AverageSource activeRaw;
    static double Ease(double elapsed)
    {
        double t = Math.Clamp(elapsed / .26, 0, 1);
        return 1 - Math.Pow(1 - t, 3);
    }
    bool AdvanceGraphMotion() => graphTarget != null && graphFrom != null && Clock - graphStarted < .26;
    sealed record CurveTween(GraphCurve Target, TrendSample[] From, TrendSample[] To, int Count, bool Pooled = false);
    GraphCurve[] tweenSource, tweenDestination; CurveTween[] curveTweens;
    void ReleaseCurveTweens()
    {
        if (curveTweens == null)
            return;
        foreach (var tween in curveTweens)
            if (tween.Pooled)
            {
                System.Buffers.ArrayPool<TrendSample>.Shared.Return(tween.From);
                System.Buffers.ArrayPool<TrendSample>.Shared.Return(tween.To);
            }
        curveTweens = null;
    }
    GraphFrame CurrentGraph(double now)
    {
        if (graphTarget == null)
            return null;
        if (graphFrom != null && now <= graphStarted)
            return graphFrom;
        double t = graphFrom == null ? 1 : Ease(now - graphStarted);
        if (t >= 1)
            return graphTarget;
        if (tweenSource != graphFrom.Curves || tweenDestination != graphTarget.Curves)
        {
            ReleaseCurveTweens();
            tweenSource = graphFrom.Curves;
            tweenDestination = graphTarget.Curves;
            var from = tweenSource.ToDictionary(c => c.Key);
            curveTweens = tweenDestination.Select(target =>
            {
                if (!from.TryGetValue(target.Key, out var source))
                    return new CurveTween(target, target.Points, target.Points, target.Points.Length);
                int maximum = source.Points.Length + target.Points.Length;
                var a = System.Buffers.ArrayPool<TrendSample>.Shared.Rent(maximum);
                var b = System.Buffers.ArrayPool<TrendSample>.Shared.Rent(maximum);
                int count = TrendMath.AlignInto(source.Points, target.Points, a, b);
                return new CurveTween(target, a, b, count, true);
            }).ToArray();
        }
        var curves = curveTweens.Select(tween => tween.Target with { Points = TrendMath.Interpolate(tween.From, tween.To, tween.Count, t) }).ToArray();
        return new(curves, graphFrom.Low + (graphTarget.Low - graphFrom.Low) * t, graphFrom.High + (graphTarget.High - graphFrom.High) * t, graphFrom.Start + (graphTarget.Start - graphFrom.Start) * t, graphFrom.Span + (graphTarget.Span - graphFrom.Span) * t);
    }
    void DrawTrendGraphCore(Graphics g, RectangleF bounds, GraphCurve[] curves, bool percent, List<GraphStroke> queued = null)
    {
        double calculationStarted = Clock;
        graphPercent = percent;
        float left = bounds.X + (percent ? 62 : 32), right = bounds.Right - (percent ? 25 : 48), top = bounds.Y + 14, bottom = bounds.Bottom - 18;
        plotBounds = RectangleF.FromLTRB(left, top, right, bottom);
        graphBox = new RectangleF(left * zoom, top * zoom - scroll.Value, (right - left) * zoom, (bottom - top) * zoom);
        if (curves.Length == 0 || curves.All(c => c.Points.Length == 0))
        {
            graphTarget = null;
            graphDisplayed = null;
            animation.Stop();
            TextAt(g, d.T("autolog.no-clear-times"), bounds.X, bounds.Y + 70, bounds.Width, 15, d.Muted, true);
            return;
        }
        double span = 1 / Math.Max(1, chartZoom), start = Math.Clamp(chartOffset, 0, 1 - span), low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (var curve in curves.Where(c => c.Points.Length > 0))
        {
            var a = TrendMath.Sample(curve.Points, start);
            var b = TrendMath.Sample(curve.Points, start + span);
            low = Math.Min(low, Math.Min(a.Time, b.Time));
            high = Math.Max(high, Math.Max(a.Time, b.Time));
            foreach (var point in curve.Points)
                if (point.X >= start && point.X <= start + span)
                {
                    low = Math.Min(low, point.Time);
                    high = Math.Max(high, point.Time);
                }
        }
        double? liveValue = null;
        var live = tracker.LiveAttempt;
        if (watching && !percent && live != null && live.BossName == bossName && (live.CategoryKey == d.Category || live.CategoryKey == "DLC:shared" && d.Category.StartsWith("DLC")) && Stat(bossName).BestClearSeconds is double best && live.Seconds >= best)
        {
            liveValue = liveSeconds + Math.Clamp(Clock - liveStamp, 0, .2);
            low = Math.Min(low, liveValue.Value);
            high = Math.Max(high, liveValue.Value);
        }
        if (percent)
        {
            low = Math.Min(0, low);
            high = Math.Max(0, high);
        }
        double padding = Math.Max(percent ? 1 : .25, (high - low) * .1);
        low = percent ? low - padding : Math.Max(0, low - padding);
        high += padding;
        var identity = (d.Category, bossName, percent);
        var key = new GraphRenderKey(identity, revision, smoothing, chartZoom, chartOffset, averageLine, focusedOverallBoss, bounds);
        var target = new GraphFrame(curves, low, high, start, span);
        double now = Clock;
        if (identity != graphIdentity)
        {
            graphIdentity = identity;
            graphTarget = target;
            graphFrom = null;
            graphStarted = now;
            chartKey = key;
            animation.Stop();
        }
        else if (chartKey != key)
        {
            graphFrom = CurrentGraph(now);
            graphTarget = target;
            graphStarted = now;
            chartKey = key;
            animation.Start();
        }
        else if (liveValue.HasValue)
        {
            graphTarget = graphTarget with
            {
                Low = low,
                High = high
            };
        }
        graphDisplayed = CurrentGraph(now);
        var frame = graphDisplayed;
        graphMathMs = (Clock - calculationStarted) * 1000;
        float X(double position) => left + (float)((position - frame.Start) / frame.Span) * (right - left);
        float Y(double value) => bottom - (float)((value - frame.Low) / (frame.High - frame.Low)) * (bottom - top);
        if (percent)
        {
            for (int i = 0; i < 5; i++)
            {
                double v = frame.Low + (frame.High - frame.Low) * i / 4;
                float yy = Y(v);
                Line(g, Color.FromArgb(65, d.Border), left, yy, right, yy);
                if (Math.Abs(v) * (bottom - top) / (frame.High - frame.Low) > 12)
                    TextAt(g, d.Percent(v), bounds.X, yy - 10, 54, 12, d.Muted);
            }
            float zero = Y(0);
            using var reference = new Pen(d.Border, 1) { DashPattern = new[] { 4f, 3f } };
            g.DrawLine(reference, left, zero, right, zero);
            TextAt(g, "0%", bounds.X, zero - 10, 54, 12, d.Ink);
        }
        else
            foreach (double tick in TrendMath.AxisTicks(frame.Low, frame.High))
            {
                float yy = Y(tick);
                using (var grid = new Pen(Color.FromArgb(76, d.Border), .5f) { DashPattern = new[] { 1f, 1f } })
                    g.DrawLine(grid, left, yy, right, yy);
                TextAt(g, Design.Time(tick), right + 4, yy - 9, 44, 12, d.Ink, true);
            }
        var clip = g.Save();
        g.SetClip(plotBounds);
        if (!percent && activeRaw.Times?.Length > 0)
        {
            int n = activeRaw.Times.Length, step = Math.Max(1, (int)Math.Ceiling(n / Math.Max(40d, plotBounds.Width / 4)));
            for (int i = 0; i < n; i += step)
            {
                double pos = n <= 1 ? .5 : i / (n - 1d);
                if (pos < frame.Start || pos > frame.Start + frame.Span)
                    continue;
                double time = activeRaw.Times[i];
                using var brush = new SolidBrush(Color.FromArgb(59, d.RankBg(d.Rank(curves[0].Art, time))));
                g.FillEllipse(brush, X(pos) - 1.8f, Y(time) - 1.8f, 3.6f, 3.6f);
            }
        }
        double strokeStarted = Clock;
        graphSimplifyMs = 0;
        foreach (var curve in frame.Curves)
        {
            if (curve.Points.Length < 1)
                continue;
            bool isAverage = curve.Key == "average";
            bool selected = focusedOverallBoss == null || curve.Key == focusedOverallBoss || isAverage;
            float alpha = percent ? (focusedOverallBoss != null && !selected ? .08f : averageLine && !isAverage ? .5f : 1) : 1;
            if (percent)
            {
                Color color = isAverage ? d.Heading : Design.C(Design.S(curve.Art, "background", "#b8a3be"));
                var stroke = new GraphStroke(curve.Points, Color.FromArgb((int)(alpha * 255), color), 2.8f, isAverage);
                if (queued != null)
                    queued.Add(stroke);
                else
                    PaintOverallStroke(g, stroke, new GraphGeometry(plotBounds, left, right, top, bottom, frame.Start, frame.Span, frame.Low, frame.High));
                continue;
            }
            var renderPoints = curve.Points;
            var paths = new Dictionary<int, GraphicsPath>();
            int? previousColor = null;
            for (int i = 1; i < renderPoints.Length; i++)
            {
                var a = renderPoints[i - 1];
                var b = renderPoints[i];
                if (b.X < frame.Start || a.X > frame.Start + frame.Span)
                    continue;
                Color color = d.RankBg(d.Rank(curve.Art, (a.Time + b.Time) / 2));
                int argb = color.ToArgb();
                if (!paths.TryGetValue(argb, out var path))
                    paths[argb] = path = new GraphicsPath();
                if (previousColor != argb)
                    path.StartFigure();
                path.AddLine(X(a.X), Y(a.Time), X(b.X), Y(b.Time));
                previousColor = argb;
            }
            foreach (var pair in paths)
            {
                using var path = pair.Value;
                using var pen = new Pen(Color.FromArgb((int)(alpha * 255), Color.FromArgb(pair.Key)), percent ? 2.8f : 3.5f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
                if (isAverage)
                    pen.DashStyle = DashStyle.Dash;
                g.DrawPath(pen, path);
            }
        }
        graphStrokeMs = (Clock - strokeStarted) * 1000;
        var deathSource = percent ? SelectOverallCurve(frame) : frame.Curves[0];
        if (deathSource != null && deathSource.Points.Length > 1)
        {
            var color = d.Light ? Design.C("#bc3333") : percent ? Design.C("#e05454") : Design.C("#bb7b85");
            if (queued != null)
                queued.Add(new GraphStroke(deathSource.Points, color, 2.2f, Death: true));
            else
            {
                using var path = new GraphicsPath();
                var points = deathSource.Points.Select(p => new PointF(X(p.X), bottom - (float)p.Death / 100 * (bottom - top))).ToArray();
                path.AddLines(points);
                using var pen = new Pen(color, 2.2f) { DashPattern = new[] { 7f / 2.2f, 4f / 2.2f }, LineJoin = LineJoin.Round };
                g.DrawPath(pen, path);
            }
        }
        g.Restore(clip);
        if (liveValue.HasValue)
        {
            using var point = new SolidBrush(Color.FromArgb(170, d.RankBg(d.Rank(curves[0].Art, liveValue.Value))));
            g.FillEllipse(point, right + 4, Y(liveValue.Value) - 3, 6, 6);
        }

    }
    void PaintGraphFooter(Graphics g, RectangleF bounds, bool percent, GraphFrame presented = null)
    {
        var frame = presented ?? graphDisplayed;
        if (frame == null)
            return;
        string leftLabel = percent ? d.Percent(frame.Start * 100) : ((int)Math.Floor(frame.Start * (graphClearCount - 1)) + 1).ToString();
        string rightLabel = percent ? d.Percent((frame.Start + frame.Span) * 100) : Math.Min(graphClearCount, (int)Math.Ceiling((frame.Start + frame.Span) * (graphClearCount - 1)) + 1).ToString();
        TextAt(g, leftLabel, bounds.X, bounds.Bottom + 3, bounds.Width / 2, 10, d.Muted);
        using var format = new StringFormat { Alignment = StringAlignment.Far };
        using var ink = new SolidBrush(d.Muted);
        g.DrawString(rightLabel, FontAt(10), ink, new RectangleF(bounds.X + bounds.Width / 2, bounds.Bottom + 10, bounds.Width / 2, 15), format);
    }
    GraphCurve SelectOverallCurve(GraphFrame frame)
    {
        if (focusedOverallBoss != null)
        {
            var focus = frame.Curves.FirstOrDefault(c => c.Key == focusedOverallBoss);
            if (focus != null)
                return focus;
        }
        var average = frame.Curves.FirstOrDefault(c => c.Key == "average");
        if (average != null)
            return average;
        var bosses = frame.Curves.Where(c => c.Points.Length > 0).ToArray();
        if (bosses.Length == 0)
            return null;
        return new("hover-average", new JsonObject(), TrendMath.MeanCurve(bosses));
    }
    string GraphTooltip(Point pointer)
    {
        var frame = HoverGraph;
        if (!graphBox.Contains(pointer) || frame == null || page != "log" || view == "comparison" || bossName == null && view != "overall")
            return null;
        double pos = frame.Start + (pointer.X - graphBox.X) / graphBox.Width * frame.Span;
        var curve = graphPercent ? SelectOverallCurve(frame) : frame.Curves.FirstOrDefault();
        if (curve == null || curve.Points.Length == 0)
            return null;
        var point = graphPercent ? TrendMath.Sample(curve.Points, pos) : TrendMath.Nearest(curve.Points, pos);
        string death = d.T("autolog.overall-deaths-percent").Replace("{percent}", d.Percent(point.Death));
        if (graphPercent)
            return d.T(Math.Abs(point.Time) < .05 ? "autolog.overall-no-change" : point.Time < 0 ? "autolog.overall-faster" : "autolog.overall-slower").Replace("{percent}", d.Percent(Math.Abs(point.Time))) + " · " + death;
        return Design.Time(point.Time) + " · " + d.T("autolog.clears-range").Replace("{start}", point.First.ToString()).Replace("{end}", point.Last.ToString()) + " · " + death;
    }
    void PaintHoverMarker(Graphics g, Point pointer)
    {
        var frame = HoverGraph;
        if (!graphPercent || !graphBox.Contains(pointer) || frame == null)
            return;
        var curve = SelectOverallCurve(frame);
        if (curve == null)
            return;
        double pos = frame.Start + (pointer.X - graphBox.X) / graphBox.Width * frame.Span, value = TrendMath.Sample(curve.Points, pos).Time;
        float yy = plotBounds.Bottom - (float)((value - frame.Low) / (frame.High - frame.Low)) * plotBounds.Height - scroll.Value / zoom, xx = pointer.X / zoom;
        if (yy < plotBounds.Top - scroll.Value / zoom || yy > plotBounds.Bottom - scroll.Value / zoom)
            return;
        using var fill = new SolidBrush(d.Heading);
        g.FillEllipse(fill, xx - 3, yy - 3, 6, 6);
        MarkDirectOverlay(new RectangleF(xx - 4, yy - 4, 8, 8));
    }
}
