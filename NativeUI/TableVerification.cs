namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void VerifyTableComparison()
    {
        bool savedAverage = averageComparison;
        int savedCount = comparisonCount, savedHorizontal = horizontal.Value, savedScroll = scroll.Value;
        var boss = d.Bosses.First();
        string name = Design.S(boss, "name");
        void RenderTable()
        {
            Invalidate();
            using var image = CaptureClient();
        }
        void ClickControl(bool input)
        {
            float y = 148 * zoom - scroll.Value;
            var controls = hits.Where(h => h.Box.Top <= y && h.Box.Bottom > y).OrderBy(h => h.Box.Left).ToArray();
            Check(controls.Length == 2, "Comparison controls must have one alternate radio and one count input");
            Check(controls[0].Box.Right < controls[1].Box.Left, "Comparison controls must not overlap");
            var hit = controls.Single(h => Math.Abs(h.Box.Height - (input ? 26 : 28) * zoom) < .1f);
            Check(hit.Click != null, "Comparison control must be clickable on the table");
            hit.Click();
        }
        void CheckRankIndicator(double seconds, double[] targets, float worldY)
        {
            int rank = Design.Rank(targets, seconds);
            float rowTop = worldY * zoom - scroll.Value;
            var badgeColor = presentFrame.GetPixel((int)(346 * zoom), (int)(rowTop + 16 * zoom));
            Check(badgeColor.ToArgb() == d.RankBg(rank).ToArgb(), "The fixed badge must show the actual comparison rank");
            float cellWidth = Math.Max(80, (ViewWidth - 24 - 375) / d.Ranks.Length);
            float left = (387 + rank * cellWidth) * zoom - horizontal.Value;
            if (left >= 387 * zoom && left + cellWidth * zoom <= ClientSize.Width - 12 * zoom)
            {
                var edge = presentFrame.GetPixel((int)(left + cellWidth * zoom / 2), (int)(rowTop + 2 * zoom));
                Check(edge.ToArgb() == d.RankBg(rank).ToArgb(), "The current cell must retain its rank color without a border");
                var capsule = presentFrame.GetPixel((int)(left + cellWidth * zoom / 2), (int)(rowTop + 5 * zoom));
                var tint = Blend(Design.C("#221b30"), d.RankBg(rank), .8f);
                Check(capsule.ToArgb() == tint.ToArgb(), "The current time must use the darker capsule fill");
            }
            Check(hits.Where(hit => hit.Box.Top >= rowTop && hit.Box.Bottom <= rowTop + 32 * zoom)
                .All(hit => hit.Tip == null || hit.Tip == Design.Time(seconds)),
                "Rank hover text must contain only the comparison time");
        }
        void CheckReferenceUnderline()
        {
            float width = Math.Max(80, (ViewWidth - 24 - 375) / d.Ranks.Length);
            int x = (int)((387 + width / 2) * zoom), y = (int)(235 * zoom - scroll.Value);
            var pixel = presentFrame.GetPixel(x, y);
            bool selected = d.Rank(boss, Comparison(name).Value) == 0;
            var ink = selected ? Color.White : d.RankInk(0);
            var background = selected ? Blend(Design.C("#221b30"), d.RankBg(0), .8f) : d.RankBg(0);
            static int Distance(Color first, Color second) => Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B);
            Check(Distance(pixel, ink) < Distance(background, ink) * .8,
                "WR reference times must be underlined with and without a rank capsule");
        }
        void CheckTotals()
        {
            int previousScroll = scroll.Value, previousHorizontal = horizontal.Value;
            try
            {
                scroll.Value = VerticalMaximum;
                horizontal.Value = 0;
                RenderTable();
                var totals = ComparisonTotals();
                var visible = totals.Where(total => total.Kind != TotalKind.Residual).ToArray();
                float firstRow = 210 + d.Bosses.Count() * 32 + 14 + 32;
                Check(contentHeight == firstRow + visible.Length * 32 + 10, "Total times must not contain a Residual row");
                var overall = totals.Single(total => total.Kind == TotalKind.Overall);
                var parts = totals.Where(total => total.Kind != TotalKind.Overall).ToArray();
                double? expectedTime = parts.All(total => total.Time.HasValue) ? parts.Sum(total => total.Time.Value) : null;
                Check(overall.Time == expectedTime, "Hiding Residual must not remove it from the comparison total");
                for (int rank = 0; rank < d.Ranks.Length; rank++)
                    Check(overall.Targets[rank] == Math.Round(parts.Sum(total => total.Targets[rank]), 2, MidpointRounding.AwayFromZero),
                        "Sum of best targets must retain the hidden residual");
                for (int index = 0; index < visible.Length; index++)
                    if (visible[index].Time is double time)
                        CheckRankIndicator(time, visible[index].Targets, firstRow + index * 32);
                using var image = CaptureClient();
                image.Save(Path.Combine(smokeDir, $"{d.Language}-{(d.Light ? "light" : "dark")}-table-totals-{(averageComparison ? "average" : "pb")}.png"));
            }
            finally
            {
                scroll.Value = previousScroll;
                horizontal.Value = previousHorizontal;
                RenderTable();
            }
        }
        try
        {
            scroll.Value = horizontal.Value = 0;
            comparisonCount = 65;
            averageComparison = false;
            RenderTable();
            double best = Stat(name).BestClearSeconds.Value;
            CheckReferenceUnderline();
            CheckRankIndicator(best, d.Times(boss), 210);
            CheckTotals();
            Check(hits.Count(hit => hit.Tip == Design.Time(best)) >= 2,
                "The table must mark the PB rank in both the fixed badge and its rank cell");
            if (d.Rank(boss, best) == 0)
                Check(hits.Any(hit => hit.Tip == Design.Time(best) && hit.Click != null),
                    "A current WR rank must retain its reference-video link");

            ClickControl(input: false);
            Check(averageComparison, "The table can select the shared average comparison");
            RenderTable();
            double average = activity.Where(row => row.BossName == name && row.Cleared && !row.IsDeath)
                .TakeLast(65).Average(row => row.TimeSeconds);
            CheckReferenceUnderline();
            CheckRankIndicator(average, d.Times(boss), 210);
            CheckTotals();
            Check(Comparison(name) == average && hits.Any(hit => hit.Tip == Design.Time(average)),
                "The table indicator follows the recent-clear average");
            using (var image = CaptureClient())
                image.Save(Path.Combine(smokeDir, $"{d.Language}-{(d.Light ? "light" : "dark")}-table-average.png"));

            Navigate("training");
            using (var image = CaptureClient())
            {
            }
            Check(averageComparison && comparisonCount == 65 && Comparison(name) == average,
                "Training must reuse the comparison chosen on the table");
            Navigate("table");
            RenderTable();
            ClickControl(input: true);
            OnKeyPress(new KeyPressEventArgs('2'));
            Check(comparisonCount == 2 && averageComparison, "The shared clear-count editor works on the table");
            RenderTable();
            double lastTwo = activity.Where(row => row.BossName == name && row.Cleared && !row.IsDeath)
                .TakeLast(2).Average(row => row.TimeSeconds);
            CheckRankIndicator(lastTwo, d.Times(boss), 210);
            Check(hits.Any(hit => hit.Tip == Design.Time(lastTwo)), "Editing the clear count updates the table indicator");

            countReplace = true;
            foreach (char digit in "99999")
                OnKeyPress(new KeyPressEventArgs(digit));
            Check(comparisonCount == 9999, "Counts above 10000 must keep the last valid comparison");
            OnKeyDown(new KeyEventArgs(Keys.Back));
            Check(comparisonCount == 9999, "Backspace must apply a valid count");
            countReplace = true;
            OnKeyPress(new KeyPressEventArgs('0'));
            Check(comparisonCount == 9999, "Zero must keep the last valid comparison");
            countReplace = true;
            foreach (char digit in "10000")
                OnKeyPress(new KeyPressEventArgs(digit));
            Check(comparisonCount == 10000, "The count editor must accept its upper limit");
            comparisonCount = 2;
            editingCount = false;
            RenderTable();

            horizontal.Value = HorizontalMaximum;
            RenderTable();
            CheckRankIndicator(lastTwo, d.Times(boss), 210);
            Check(hits.Any(hit => hit.Tip == Design.Time(lastTwo) && hit.Box.Right < 387 * zoom),
                "The fixed rank badge stays visible after horizontal scrolling");

            comparisonCount = 10000;
            RenderTable();
            Check(Comparison(name) == null && !hits.Any(hit => hit.Tip != null && hit.Box.Top >= 210 * zoom - scroll.Value),
                "Incomplete averages must not invent rank indicators");
            Check(ComparisonTotals().Where(total => total.Kind != TotalKind.Residual).All(total => total.Time == null),
                "Incomplete averages must not invent island or overall ranks");
        }
        finally
        {
            Navigate("table");
            averageComparison = savedAverage;
            comparisonCount = savedCount;
            editingCount = false;
            horizontal.Value = savedHorizontal;
            scroll.Value = savedScroll;
            RenderTable();
        }
    }
}
