namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void ComparisonGraph(Graphics g, float x, float y, float w)
    {
        var rows = d.Bosses.Select(boss =>
        {
            var name = Design.S(boss, "name");
            return (Name: name, Color: Design.C(Design.S(boss, "background")), Stats: Stat(name));
        }).ToArray();
        const float rowHeight = 22;
        float top = y + 66, height = 76 + rows.Length * rowHeight;
        Box(g, new RectangleF(x, y, w, height));
        TextAt(g, d.T("autolog.comparison-title"), x + 14, y + 5, w - 28, 22, d.Heading);
        const float valueWidth = 86, portraitSize = 22, centerGap = 14;
        float middle = x + w / 2, left = x + valueWidth;
        float half = middle - centerGap - left;
        TextAt(g, d.T("autolog.clears-label"), left, y + 39, half, 14, d.Heading, true);
        TextAt(g, d.T("autolog.playtime"), middle + centerGap, y + 39, half, 14, d.Heading, true);
        int maxClears = Math.Max(1, rows.Select(row => row.Stats.Clears).DefaultIfEmpty().Max());
        double maxTime = Math.Max(1, rows.Select(row => row.Stats.TotalPlaytimeSeconds).DefaultIfEmpty().Max());
        foreach (var row in rows)
        {
            float clears = MathF.Round(half * row.Stats.Clears / maxClears);
            float time = MathF.Round((float)(half * row.Stats.TotalPlaytimeSeconds / maxTime));
            float clearTip = middle - centerGap - clears, timeTip = middle + centerGap + time;
            string count = row.Stats.Clears.ToString();
            float countWidth = MathF.Ceiling(g.MeasureString(count, FontAt(12), PointF.Empty, StringFormat.GenericTypographic).Width) + 1;
            TextAt(g, count, clearTip - 4 - countWidth, top, countWidth, 12, d.Muted);
            Fill(g, row.Color, new RectangleF(clearTip, top + 5, clears, 12));
            Fill(g, row.Color, new RectangleF(middle + centerGap, top + 5, time, 12));
            ImageAt(g, d.Portrait(row.Name), new RectangleF(middle - portraitSize / 2, top, portraitSize, portraitSize));
            TextAt(g, Design.Duration(row.Stats.TotalPlaytimeSeconds), timeTip + 4, top, x + w - timeTip - 8, 12, d.Muted);
            Hit(new RectangleF(x + 6, top, w - 12, rowHeight), () => OpenBoss(row.Name));
            top += rowHeight;
        }

        contentHeight = y + height + 6;
    }
}