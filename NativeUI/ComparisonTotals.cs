using System.Text.Json.Nodes;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    enum TotalKind
    {
        Island, Residual, Overall
    }
    sealed record ComparisonTotal(TotalKind Kind, string Name, Color Background, Color Ink, double? Time, double[] Targets);

    ComparisonTotal[] ComparisonTotals()
    {
        var rows = new List<ComparisonTotal>();
        foreach (var isle in d.Isles)
        {
            var levels = isle["levels"].AsArray().Select(b => b.AsObject()).ToArray();
            var values = levels.Select(b => Comparison(Design.S(b, "name"))).ToArray();
            double? time = values.All(value => value.HasValue) ? values.Sum(value => value.Value) : null;
            var targets = Enumerable.Range(0, d.Ranks.Length).Select(rank => levels.Sum(b => d.Times(b)[rank])).ToArray();
            rows.Add(new(TotalKind.Island, Design.S(isle, "name"), Design.C(Design.S(isle, "color")), Design.C("#20124d"), time, targets));
        }
        double? overall = rows.All(row => row.Time.HasValue) ? rows.Sum(row => row.Time.Value) : null;
        if (d.Route["residual"] is JsonObject residual)
        {
            var ranks = TrainingRanks().Select(entry => entry.Rank).ToArray();
            int averageRank = ranks.Length == 0 ? 0 : (int)Math.Round(ranks.Average(), MidpointRounding.AwayFromZero);
            var targets = d.Times(residual);
            double estimate = targets[averageRank];
            rows.Add(new(TotalKind.Residual, "Residual", Color.Gray, Design.C("#20124d"), estimate, targets));
            overall += estimate;
        }
        var sums = Enumerable.Range(0, d.Ranks.Length).Select(rank =>
            Math.Round(rows.Sum(row => row.Targets[rank]), 2, MidpointRounding.AwayFromZero)).ToArray();
        rows.Add(new(TotalKind.Overall, "Sob", Design.C("#1d595e"), Design.C("#faeb69"), overall, sums));
        return rows.ToArray();
    }

    string TotalLabel(ComparisonTotal total) => total.Kind switch
    {
        TotalKind.Residual => d.T("header.residual"),
        TotalKind.Overall => d.T("header.sob"),
        _ => d.Name(total.Name)
    };
}
