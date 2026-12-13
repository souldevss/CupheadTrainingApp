using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    static int checkCount;
    static void Check(bool value, string message)
    {
        if (!value)
            throw new InvalidOperationException(message);
        checkCount++;
    }
    void VerifyReferenceMath()
    {
        var cases = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "graph-parity-cases.json"))).AsArray();
        foreach (var test in cases)
        {
            var seconds = test["seconds"].AsArray().Select(n => n.GetValue<double>()).ToArray();
            var intervals = test["intervals"].AsArray().Select(n => (Deaths: n["deaths"].GetValue<int>(), Attempts: n["attempts"].GetValue<int>())).ToArray();
            var actual = TrendMath.Average(seconds, intervals, test["strength"].GetValue<int>());
            var expected = test["expected"].AsArray();
            Check(actual.Length == expected.Count, "Smoothing point count differs from original");
            for (int i = 0; i < actual.Length; i++)
            {
                var p = actual[i];
                var e = expected[i];
                Check(Math.Abs(p.Time - e["timeSeconds"].GetValue<double>()) < 1e-8, "Average time differs from original");
                Check(Math.Abs(p.Death - e["deathRate"].GetValue<double>()) < 1e-8, "Death rate differs from original");
                Check(p.First == e["runStart"].GetValue<int>() && p.Last == e["runEnd"].GetValue<int>(), "Average run window differs from original");
            }
        }
        foreach (var sizes in new[] { (0, 2), (1, 1), (2, 3), (65, 33), (1000, 751) })
        {
            TrendSample[] Make(int count, double offset) => Enumerable.Range(0, count).Select(i => new TrendSample(offset + i / (double)Math.Max(1, count - 1), Math.Sin(i) * 30, Math.Cos(i) * 10, i, i + 1)).ToArray();
            var source = Make(sizes.Item1, -.2);
            var target = Make(sizes.Item2, 0);
            var xs = source.Select(p => p.X).Concat(target.Select(p => p.X)).Distinct().Order().ToArray();
            var aligned = TrendMath.Align(source, target);
            Check(aligned.From.Length == xs.Length && aligned.To.Length == xs.Length, "Curve alignment must preserve every source/target position");
            for (int i = 0; i < xs.Length; i++)
            {
                Check(aligned.From[i] == TrendMath.Sample(source, xs[i]), "Aligned source interpolation changed");
                Check(aligned.To[i] == TrendMath.Sample(target, xs[i]), "Aligned target interpolation changed");
            }
            var from = new TrendSample[source.Length + target.Length];
            var to = new TrendSample[from.Length];
            int length = TrendMath.AlignInto(source, target, from, to);
            Check(length == xs.Length, "Pooled curve alignment count changed");
            foreach (double t in new[] { 0d, .25, .7, 1 })
            {
                var expected = TrendMath.Decimate(aligned.To.Select((p, i) => p with { Time = aligned.From[i].Time + (p.Time - aligned.From[i].Time) * t, Death = aligned.From[i].Death + (p.Death - aligned.From[i].Death) * t }).ToArray(), 1000);
                Check(expected.SequenceEqual(TrendMath.Interpolate(from, to, length, t)), "Allocation-free interpolation changed the curve or death samples");
            }
        }
        var curves = new[] { new GraphCurve("a", new JsonObject(), Enumerable.Range(0, 751).Select(i => new TrendSample(i / 750d, Math.Sin(i) * 10, i % 30)).ToArray()), new GraphCurve("b", new JsonObject(), new[] { new TrendSample(0, 5, 12), new TrendSample(1, -5, 25) }) };
        var mean = TrendMath.MeanCurve(curves);
        foreach (var p in mean)
        {
            Check(Math.Abs(p.Time - curves.Average(c => TrendMath.Sample(c.Points, p.X).Time)) < 1e-10, "Shared mean curve changed improvement values");
            Check(Math.Abs(p.Death - curves.Average(c => TrendMath.Sample(c.Points, p.X).Death)) < 1e-10, "Shared mean curve changed death percentages");
        }
    }
    void VerifyHoverAndMotion()
    {
        Check(!Controls.OfType<ScrollBar>().Any(), "Native scrollbar controls must not occupy blank space");
        Check(VerticalMaximum == 0, $"Boss page should fit; client={ClientSize}, content={contentHeight}, zoom={zoom}, maximum={scroll.Maximum}, large={scroll.LargeChange}, vertical={VerticalMaximum}");
        var back = hits.First(h => h.Box.Width >= 100 && h.Box.Top > 180 && h.Box.Top < 230);
        Check(back.Tip == null, "Ordinary buttons must not generate floating tooltips");
        var atTop = new Point((int)graphBox.X + 100, (int)graphBox.Y + 10);
        var atBottom = new Point(atTop.X, (int)graphBox.Bottom - 10);
        string label = GraphTooltip(atTop);
        Check(label != null && label == GraphTooltip(atBottom), "Graph hovering must depend only on horizontal position");
        Check(hits.Any(h => h.Caption), "Sidebar names need anchored hover captions");
        OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, atTop.X, atTop.Y, 0));
        using (var image = CaptureClient())
        {
        }
        int cached = sceneBuilds;
        OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, atTop.X + 10, atTop.Y + 20, 0));
        using (var image = CaptureClient())
        {
        }
        Check(sceneBuilds == cached, "Pointer-only hovering should reuse the rendered frame");
        // Retarget twice while moving; the second transition must start at the visible curve.
        smoothing = 20;
        chartKey = null;
        Invalidate();
        using (var image = CaptureClient())
        {
        }
        Check(AdvanceGraphMotion(), "Slider changes need visible animation");
        graphStarted = Clock - .1;
        var interrupted = CurrentGraph(Clock);
        double before = TrendMath.Sample(interrupted.Curves[0].Points, .5).Time;
        graphFrom = interrupted;
        graphTarget = graphTarget with
        {
            Curves = new[] { graphTarget.Curves[0] with { Points = TrendMath.Average(activeRaw.Times, activeRaw.Intervals, 30) } }
        };
        graphStarted = Clock;
        double after = TrendMath.Sample(CurrentGraph(graphStarted).Curves[0].Points, .5).Time;
        Check(Math.Abs(after - before) < 1e-8, "Interrupted smoothing must not jump");
        var fromRange = graphFrom;
        var mid = CurrentGraph(graphStarted + .13);
        Check(mid.Low >= Math.Min(fromRange.Low, graphTarget.Low) && mid.Low <= Math.Max(fromRange.Low, graphTarget.Low), "Axis range interpolation");
        smoothing = 10;
        chartKey = null;
        graphIdentity = null;
        animation.Stop();
        Invalidate();
        mouse = new Point(-100, -100);
    }
}
