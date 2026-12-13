using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void Boss(Graphics g, float x, float y, float w)
    {
        var boss = d.Bosses.FirstOrDefault(b => Design.S(b, "name") == bossName);
        if (boss == null)
            return;
        var stats = Stat(bossName);
        activeRaw = GraphHistory(bossName);
        graphClearCount = activeRaw.Times.Length;
        bossSmoothing = Math.Clamp(bossSmoothing, 1, TrendMath.MaxSmoothing(graphClearCount));
        float chartX = x + 12, chartY = y + 94, chartW = w - 224, asideX = x + w - 202, asideW = 190, chartH = 459;
        Box(g, new RectangleF(x, y, w, 565), borderWidth: 2, shadow: 4);
        Fill(g, Design.C(Design.S(boss, "background")), new RectangleF(x + 12, y + 12, w - 170, 38));
        TextAt(g, d.Name(bossName), x + 20, y + 15, w - 235, 18, Design.C(Design.S(boss, "color")));
        ImageAt(g, d.Portrait(bossName), new RectangleF(x + w - 197, y + 16, 28, 28));
        Button(g, d.T("autolog.progress"), new RectangleF(x + w - 148, y + 15, 70, 30), !attempts ? null : () => { attempts = false; Invalidate(); }, !attempts ? d.Selection : d.Deep);
        Button(g, d.T("autolog.attempts"), new RectangleF(x + w - 74, y + 15, 62, 30), attempts ? null : () => { attempts = true; Invalidate(); }, attempts ? d.Selection : d.Deep);
        TextAt(g, $"{d.T("autolog.clears-label")}: {stats.Clears}     {d.T("autolog.total-deaths")}: {stats.Deaths}", x + 12, y + 56, w - 24, 12, d.Muted);
        Line(g, d.Border, x + 12, y + 82, x + w - 12, y + 82);
        if (attempts)
        {
            graphTarget = graphDisplayed = null;
            animation.Stop();
            Recent(g, activity.Where(a => a.BossName == bossName), x + 12, y + 95, w - 24, true);
            return;
        }
        graphPanelWorld = new RectangleF(chartX, chartY, chartW, chartH);
        graphPanelPaint = gg => PaintBossGraphPanel(gg, chartX, chartY, chartW, chartH, boss);
        graphPanelPaint(g);
        var play = new RectangleF(asideX, chartY, asideW, 55);
        Box(g, play, Blend(Design.C("#586db9"), d.Deep, .17f));
        Fill(g, Design.C("#8baeea"), new RectangleF(play.X, play.Y, 3, play.Height));
        TextAt(g, d.T("autolog.total-playtime"), asideX + 9, chartY + 5, asideW - 18, 12, d.Muted);
        TextAt(g, Design.Duration(stats.TotalPlaytimeSeconds), asideX + 9, chartY + 23, asideW - 18, 16, Design.C(d.Light ? "#385f9e" : "#bfd7ff"));
        var best = new RectangleF(asideX, chartY + 62, asideW, 55);
        Box(g, best, Blend(Design.C("#dcb254"), d.Deep, .12f));
        Fill(g, Design.C("#dcb254"), new RectangleF(best.X, best.Y, 3, best.Height));
        TextAt(g, d.T("autolog.best-clear"), asideX + 9, chartY + 67, asideW - 18, 12, d.Muted);
        TextAt(g, stats.BestClearSeconds.HasValue ? Design.Time(stats.BestClearSeconds.Value) : "—", asideX + 9, chartY + 85, asideW - 18, 16, Design.C(d.Light ? "#855719" : "#f4d48c"));
        var windows = new List<(int Count, bool Total)>();
        foreach (int n in new[] { 10, 20, 50, 100, 200 })
            if (n <= graphClearCount)
                windows.Add((n, false));
        if (graphClearCount > 0)
            windows.Add((graphClearCount, true));
        float avgY = chartY + 124;
        Box(g, new RectangleF(asideX, avgY, asideW, 64 + windows.Count * 31), d.Deep);
        TextAt(g, d.T("autolog.averages"), asideX + 8, avgY + 6, asideW - 16, 14);
        TextAt(g, d.T("autolog.clears-label"), asideX + 5, avgY + 30, 80, 11, d.Muted, true);
        TextAt(g, d.T("autolog.average-time"), asideX + 88, avgY + 30, asideW - 96, 11, d.Muted, true);
        for (int row = 0; row < windows.Count; row++)
        {
            var item = windows[row];
            double average = activeRaw.Times.TakeLast(item.Count).Average();
            int rank = d.Rank(boss, average);
            float yy = avgY + 54 + row * 31;
            TextAt(g, item.Total ? $"{item.Count} ({d.T("header.total")})" : item.Count.ToString(), asideX + 4, yy + 1, 80, 14, d.Ink, true);
            Fill(g, d.RankBg(rank), new RectangleF(asideX + 88, yy, asideW - 97, 25));
            TextAt(g, Design.Time(average), asideX + 88, yy, asideW - 97, 16, d.RankInk(rank), true);
        }
        contentHeight = y + 565;
    }
    void PaintBossGraphPanel(Graphics g, float chartX, float chartY, float chartW, float chartH, JsonObject boss)
    {
        Box(g, new RectangleF(chartX, chartY, chartW, chartH), shadow: 2);
        Slider(g, chartX + 12, chartY + 10, chartW - 24, TrendMath.MaxSmoothing(graphClearCount));
        var points = activeRaw.Average(Math.Clamp(smoothing, 1, Math.Max(1, graphClearCount)));
        DrawTrendGraph(g, new RectangleF(chartX + 9, chartY + 55, chartW - 18, chartH - 80), points.Length > 0 ? new[] { new GraphCurve(bossName, boss, TrendMath.Decimate(points)) } : Array.Empty<GraphCurve>(), false);
    }
    void Slider(Graphics g, float x, float y, float w, int max)
    {
        int value = Math.Min(max, smoothing);
        string label = bossName == null ? d.T("autolog.overall-smoothing") : d.T("autolog.average-window");
        TextAt(g, label, x, y, w - 80, 12, d.Muted);
        float offset = Math.Min(w - 45, g.MeasureString(label, FontAt(12)).Width + 8);
        TextAt(g, bossName == null ? $"{value - 1}%" : value.ToString(), x + offset, y, 50, 12, d.Heading);
        Line(g, d.Heading, x + offset, y + 22, x + offset + 26, y + 22);
        Fill(g, Blend(d.Muted, d.Panel, .22f), new RectangleF(x, y + 25, w, 5));
        float px = x + w * (value - 1) / Math.Max(1, max - 1);
        using var brush = new SolidBrush(Design.C("#d7c4a5"));
        var thumb = new RectangleF(px - 6, y + 21, 12, 12);
        g.FillEllipse(brush, thumb);
        using var outline = new Pen(Design.C("#746278"), 1);
        g.DrawEllipse(outline, thumb);
        sliderBox = new RectangleF(x * zoom, (y + 16) * zoom - scroll.Value, w * zoom, 25 * zoom);
    }
    void Overall(Graphics g, float x, float y, float w)
    {
        graphPanelWorld = new RectangleF(x, y, w, 490);
        graphPanelPaint = gg => Overall(gg, x, y, w);
        graphSliderWorld = new RectangleF(x + 8, y + 52, w - 16, 46);
        graphSliderPaint = gg => Slider(gg, x + 16, y + 56, w - 32, 101);
        graphDataPaint = gg => OverallData(gg, x, y, w);
        Box(g, new RectangleF(x, y, w, 490), borderWidth: 2, shadow: 4);
        TextAt(g, d.T("autolog.overall-title"), x + 12, y + 8, w - 24, 24, d.Heading);
        Slider(g, x + 16, y + 56, w - 32, 101);
        var check = new RectangleF(x + 16, y + 112, 14, 14);
        Fill(g, d.Deep, check);
        using (var pen = new Pen(d.Border))
            g.DrawRectangle(pen, check.X, check.Y, check.Width, check.Height);
        if (averageLine)
        {
            Line(g, d.Heading, check.X + 2, check.Y + 7, check.X + 6, check.Y + 11, 2);
            Line(g, d.Heading, check.X + 6, check.Y + 11, check.X + 12, check.Y + 3, 2);
        }
        string averageLabel = d.T("autolog.average");
        float labelWidth = g.MeasureString(averageLabel, FontAt(12)).Width + 4;
        TextAt(g, averageLabel, x + 38, y + 108, labelWidth, 12, d.Muted);
        Hit(new RectangleF(x + 16, y + 108, 22 + labelWidth, 24), () => { averageLine = !averageLine; chartKey = null; Invalidate(); });
        OverallData(g, x, y, w);
        float ix = x + 16, iy = y + 455;
        foreach (var boss in d.Bosses)
        {
            string name = Design.S(boss, "name");
            var r = new RectangleF(ix, iy, 34, 34);
            Fill(g, Design.C(Design.S(boss, "background")), r);
            ImageAt(g, d.Portrait(name), r);
            if (focusedOverallBoss == name)
            {
                using var pen = new Pen(d.Border, 2);
                g.DrawRectangle(pen, r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4);
            }
            Hit(r, () => { focusedOverallBoss = focusedOverallBoss == name ? null : name; chartKey = null; Invalidate(); }, d.Name(name));
            ix += 40;
            if (ix + 34 > x + w)
            {
                ix = x + 16;
                iy += 40;
            }
        }
        contentHeight = Math.Max(y + 500, iy + 40);
    }
    sealed record OverallSeries(GraphCurve[] Bosses, GraphCurve[] WithAverage, int ClearCount);
    readonly Dictionary<int, OverallSeries> overallSeriesCache = new(); (string Category, long Revision)? overallSeriesEpoch;
    void OverallData(Graphics g, float x, float y, float w)
    {
        var epoch = (d.Category, revision);
        if (overallSeriesEpoch != epoch)
        {
            overallSeriesCache.Clear();
            overallSeriesEpoch = epoch;
        }
        int window = Math.Clamp(smoothing, 1, 101);
        if (!overallSeriesCache.TryGetValue(window, out var cached))
        {
            var series = new List<GraphCurve>();
            graphClearCount = 0;
            foreach (var boss in d.Bosses)
            {
                string name = Design.S(boss, "name");
                var history = GraphHistory(name);
                int count = history.Times.Length;
                if (count == 0)
                    continue;
                graphClearCount = Math.Max(graphClearCount, count);
                int strength = (int)Math.Round(1 + (TrendMath.MaxSmoothing(count) - 1) * (smoothing - 1) / 100d, MidpointRounding.AwayFromZero);
                var points = history.Average(strength);
                double initial = points[0].Time, mean = Math.Max(.01, history.Mean);
                for (int i = 0; i < points.Length; i++)
                    points[i] = points[i] with
                    {
                        Time = (points[i].Time - initial) / mean * 100
                    };
                series.Add(new(name, boss, TrendMath.Decimate(points)));
            }
            var bosses = series.ToArray();
            if (series.Count > 0)
                series.Add(new("average", new JsonObject(), TrendMath.MeanCurve(series)));
            cached = new OverallSeries(bosses, series.ToArray(), graphClearCount);
            overallSeriesCache[window] = cached;
        }
        graphClearCount = cached.ClearCount;
        DrawTrendGraph(g, new RectangleF(x + 16, y + 142, w - 32, 285), averageLine ? cached.WithAverage : cached.Bosses, true);
    }
}
