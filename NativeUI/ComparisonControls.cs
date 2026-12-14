using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    Dictionary<string, double> personalBests = new();
    void ComparisonControls(Graphics g, float x, float y, float w)
    {
        string label = d.T("training.comparison"), pb = d.T("training.pb"), average = d.T("training.average-of");
        float Width(string text) => (float)Math.Ceiling(g.MeasureString(text, FontAt(13), PointF.Empty, StringFormat.GenericTypographic).Width);
        float labelWidth = Width(label), pbWidth = Width(pb), averageWidth = Width(average);
        const float inputWidth = 52;
        float totalWidth = labelWidth + 10 + 18 + pbWidth + 16 + 18 + averageWidth + 6 + inputWidth;
        float start = x + (w - totalWidth) / 2;
        TextAt(g, label, start, y, labelWidth, 13, d.Muted);
        void Radio(float xx, string text, bool selected, Action action)
        {
            using var pen = new Pen(d.Border);
            g.DrawEllipse(pen, xx, y + 7, 12, 12);
            if (selected)
            {
                using var brush = new SolidBrush(d.Selection);
                g.FillEllipse(brush, xx + 3, y + 10, 6, 6);
            }
            float textWidth = Width(text);
            TextAt(g, text, xx + 18, y, textWidth, 13);
            if (!selected)
                Hit(new RectangleF(xx, y, 18 + textWidth, 28), action);
        }
        float pbX = start + labelWidth + 10;
        float averageX = pbX + 18 + pbWidth + 16;
        Radio(pbX, pb, !averageComparison, () => { averageComparison = false; Invalidate(); });
        Radio(averageX, average, averageComparison, () => { averageComparison = true; Invalidate(); });
        var input = new RectangleF(averageX + 18 + averageWidth + 6, y, inputWidth, 26);
        Fill(g, d.Deep, input);
        using (var pen = new Pen(editingCount ? d.Selection : d.Border))
            g.DrawRectangle(pen, input.X, input.Y, input.Width, input.Height);
        TextAt(g, editingCount ? countEditText : comparisonCount.ToString(), input.X + 6, input.Y + 2, input.Width - 12, 13);
        Hit(input, () => { editingCount = true; countEditText = comparisonCount.ToString(); countReplace = true; Invalidate(); });
    }

    double? Comparison(string name)
    {
        if (!averageComparison)
        {
            double? recorded = Stat(name).BestClearSeconds;
            return personalBests.TryGetValue(name, out double manual) ? Math.Min(manual, recorded ?? manual) : recorded;
        }
        return RecentClearAverage(activity, name, comparisonCount);
    }

    void ApplyComparisonCount()
    {
        if (int.TryParse(countEditText, out int count) && count is > 0 and <= 10000)
        {
            comparisonCount = count;
            averageComparison = true;
        }
    }

    static double? RecentClearAverage(IEnumerable<RunDatabase.ActivityRow> history, string boss, int count)
    {
        // GetCategoryActivity returns recorded_at, kind, id in ascending order.
        var clears = history.Where(a => a.BossName == boss && !a.IsDeath && a.Cleared).TakeLast(count).ToArray();
        return clears.Length == count ? clears.Average(a => a.TimeSeconds) : null;
    }

}
