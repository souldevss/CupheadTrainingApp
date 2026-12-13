using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal readonly record struct TrendSample(double X, double Time, double Death, int First = 0, int Last = 0);
internal sealed record GraphCurve(string Key, JsonObject Art, TrendSample[] Points);
internal static class TrendMath
{
    public static int MaxSmoothing(int count) => count <= 1 ? 1 : count / 2 + 1;
    static int Round(double v) => (int)Math.Floor(v + .5);
    public sealed class AverageSource
    {
        public readonly double[] Times; public readonly (int Deaths, int Attempts)[] Intervals; public readonly double Mean;
        readonly double[] sum; readonly long[] deaths, attempts;
        public AverageSource(double[] times, (int Deaths, int Attempts)[] intervals)
        {
            Times = times;
            Intervals = intervals;
            Mean = times.Length == 0 ? 0 : times.Average();
            sum = new double[times.Length + 1];
            deaths = new long[times.Length + 1];
            attempts = new long[times.Length + 1];
            for (int i = 0; i < times.Length; i++)
            {
                sum[i + 1] = sum[i] + times[i];
                deaths[i + 1] = deaths[i] + (i < intervals.Length ? intervals[i].Deaths : 0);
                attempts[i + 1] = attempts[i] + (i < intervals.Length ? intervals[i].Attempts : 0);
            }
        }
        public TrendSample[] Average(int strength)
        {
            int n = Times.Length;
            if (n == 0)
                return Array.Empty<TrendSample>();
            if (n == 1)
                return new[] { new TrendSample(0, Times[0], Intervals.Length > 0 ? 100d * Intervals[0].Deaths / Math.Max(1, Intervals[0].Attempts) : 0, 1, 1) };
            int width = Math.Min(strength, n), count = Math.Max(2, Round(n - (n - 2) * Math.Min(1, (strength - 1d) / (MaxSmoothing(n) - 1))));
            var result = new TrendSample[count];
            for (int i = 0; i < count; i++)
            {
                double pos = i * (n - 1d) / (count - 1);
                int first = Round(pos - (width - 1d) / 2), start = Math.Max(0, first), end = Math.Min(n, first + width);
                long total = attempts[end] - attempts[start];
                result[i] = new TrendSample(pos / (n - 1), (sum[end] - sum[start]) / (end - start), total > 0 ? 100d * (deaths[end] - deaths[start]) / total : 0, start + 1, end);
            }
            return result;
        }
    }
    public static TrendSample[] Average(double[] times, (int Deaths, int Attempts)[] intervals, int strength) => new AverageSource(times, intervals).Average(strength);
    public static TrendSample Sample(TrendSample[] points, double x)
    {
        if (points.Length == 0)
            return new(x, 0, 0);
        if (x <= points[0].X)
            return points[0] with
            {
                X = x
            };
        if (x >= points[^1].X)
            return points[^1] with
            {
                X = x
            };
        int lo = 0, hi = points.Length - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (points[mid].X <= x)
                lo = mid;
            else
                hi = mid;
        }
        var a = points[lo];
        var b = points[hi];
        double t = (x - a.X) / (b.X - a.X);
        return new(x, a.Time + (b.Time - a.Time) * t, a.Death + (b.Death - a.Death) * t, a.First, b.Last);
    }
    public static TrendSample Nearest(TrendSample[] points, double x)
    {
        int lo = 0, hi = points.Length - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (points[mid].X <= x)
                lo = mid;
            else
                hi = mid;
        }
        return Math.Abs(points[lo].X - x) <= Math.Abs(points[hi].X - x) ? points[lo] : points[hi];
    }
    public static (TrendSample[] From, TrendSample[] To) Align(TrendSample[] source, TrendSample[] target)
    {
        // Both curves are already sorted. Merge once and advance the interpolation
        // cursors instead of sorting and binary-searching every vertex on retarget.
        var positions = new double[source.Length + target.Length];
        int a = 0, b = 0, count = 0;
        while (a < source.Length || b < target.Length)
        {
            double x = b == target.Length || a < source.Length && source[a].X <= target[b].X ? source[a++].X : target[b++].X;
            if (count == 0 || positions[count - 1] != x)
                positions[count++] = x;
        }
        var from = new TrendSample[count];
        var to = new TrendSample[count];
        a = b = 0;
        for (int i = 0; i < count; i++)
        {
            from[i] = SampleForward(source, positions[i], ref a);
            to[i] = SampleForward(target, positions[i], ref b);
        }
        return (from, to);
    }
    public static int AlignInto(TrendSample[] source, TrendSample[] target, Span<TrendSample> from, Span<TrendSample> to)
    {
        int a = 0, b = 0, fa = 0, fb = 0, count = 0;
        double previous = double.NaN;
        while (a < source.Length || b < target.Length)
        {
            double x = b == target.Length || a < source.Length && source[a].X <= target[b].X ? source[a++].X : target[b++].X;
            if (count > 0 && x == previous)
                continue;
            previous = x;
            from[count] = SampleForward(source, x, ref fa);
            to[count] = SampleForward(target, x, ref fb);
            count++;
        }
        return count;
    }
    public static TrendSample[] Interpolate(TrendSample[] from, TrendSample[] to, int count, double t, int budget = 1000)
    {
        TrendSample At(int index)
        {
            var a = from[index];
            var b = to[index];
            return b with
            {
                Time = a.Time + (b.Time - a.Time) * t,
                Death = a.Death + (b.Death - a.Death) * t
            };
        }
        if (count <= budget)
        {
            var direct = new TrendSample[count];
            for (int i = 0; i < count; i++)
                direct[i] = At(i);
            return direct;
        }
        // Select extrema on the interpolated values before allocating the immutable
        // frame. This is exactly Decimate(Interpolate(...)), without the large scratch array.
        Span<int> selected = stackalloc int[budget + 2];
        int n = 0;
        selected[n++] = 0;
        int size = (int)Math.Ceiling(count / (budget / 2d));
        for (int start = 1; start < count - 1; start += size)
        {
            int low = start, high = start;
            double lo = At(start).Time, hi = lo;
            for (int i = start + 1; i < Math.Min(count - 1, start + size); i++)
            {
                double time = At(i).Time;
                if (time < lo)
                {
                    lo = time;
                    low = i;
                }
                if (time > hi)
                {
                    hi = time;
                    high = i;
                }
            }
            if (low > high)
                (low, high) = (high, low);
            selected[n++] = low;
            if (high != low)
                selected[n++] = high;
        }
        selected[n++] = count - 1;
        var result = new TrendSample[n];
        for (int i = 0; i < n; i++)
            result[i] = At(selected[i]);
        return result;
    }
    internal static TrendSample SampleForward(TrendSample[] points, double x, ref int index)
    {
        if (points.Length == 0)
            return new(x, 0, 0);
        if (x <= points[0].X)
            return points[0] with
            {
                X = x
            };
        if (x >= points[^1].X)
            return points[^1] with
            {
                X = x
            };
        while (index < points.Length - 2 && points[index + 1].X <= x)
            index++;
        var a = points[index];
        var b = points[index + 1];
        double t = (x - a.X) / (b.X - a.X);
        return new(x, a.Time + (b.Time - a.Time) * t, a.Death + (b.Death - a.Death) * t, a.First, b.Last);
    }
    public static TrendSample[] Decimate(TrendSample[] points, int budget = 500)
    {
        if (points.Length <= budget)
            return points;
        var result = new List<TrendSample> { points[0] };
        int size = (int)Math.Ceiling(points.Length / (budget / 2d));
        for (int start = 1; start < points.Length - 1; start += size)
        {
            int low = start, high = start;
            for (int i = start; i < Math.Min(points.Length - 1, start + size); i++)
            {
                if (points[i].Time < points[low].Time)
                    low = i;
                if (points[i].Time > points[high].Time)
                    high = i;
            }
            if (low > high)
                (low, high) = (high, low);
            result.Add(points[low]);
            if (high != low)
                result.Add(points[high]);
        }
        result.Add(points[^1]);
        return result.ToArray();
    }
    public static TrendSample[] MeanCurve(IReadOnlyList<GraphCurve> curves)
    {
        if (curves.Count == 0)
            return Array.Empty<TrendSample>();
        var result = new TrendSample[201];
        var cursors = new int[curves.Count];
        for (int i = 0; i < result.Length; i++)
        {
            double pos = i / 200d, time = 0, death = 0;
            for (int c = 0; c < curves.Count; c++)
            {
                var p = SampleForward(curves[c].Points, pos, ref cursors[c]);
                time += p.Time;
                death += p.Death;
            }
            result[i] = new(pos, time / curves.Count, death / curves.Count);
        }
        return result;
    }
    public static IEnumerable<double> AxisTicks(double low, double high)
    {
        double minimum = (high - low) / 5, magnitude = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, minimum)))), step = minimum <= .5 ? .5 : new[] { 1, 2, 5, 10 }.First(n => n * magnitude >= minimum) * magnitude;
        for (double n = Math.Ceiling(low / step) * step; n <= high; n += step)
            yield return n;
    }
}
