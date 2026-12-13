using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    readonly Dictionary<(string Category, string Boss), (long Revision, TrendMath.AverageSource Source)> historyCache = new();
    TrendMath.AverageSource GraphHistory(string name)
    {
        if (historyCache.TryGetValue((d.Category, name), out var cache) && cache.Revision == revision)
            return cache.Source;
        var rows = activity.Where(a => a.BossName == name).ToArray();
        var times = new List<double>();
        var intervals = new List<(int Deaths, int Attempts)>();
        int deaths = 0, attempts = 0;
        foreach (var row in rows)
        {
            attempts++;
            if (row.IsDeath)
                deaths++;
            if (!row.IsDeath && row.Cleared)
            {
                times.Add(row.TimeSeconds);
                intervals.Add((deaths, attempts));
                deaths = attempts = 0;
            }
        }
        if (intervals.Count > 0 && attempts > 0)
        {
            var last = intervals[^1];
            intervals[^1] = (last.Deaths + deaths, last.Attempts + attempts);
        }
        var source = new TrendMath.AverageSource(times.ToArray(), intervals.ToArray());
        historyCache[(d.Category, name)] = (revision, source);
        return source;
    }
    static double[] Smooth(double[] values, int amount) => TrendMath.Average(values, Array.Empty<(int, int)>(), amount).Select(p => p.Time).ToArray();
}
