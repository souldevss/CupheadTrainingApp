using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void Training(Graphics g, float x, float y, float w)
    {
        ComparisonControls(g, x, y, w);
        y += 42;
        float board = w - 240, col = (board - 12) / 2;
        int idx = 0;
        float[] cy = { y, y };
        foreach (var isle in d.Isles)
        {
            int column = d.Category.StartsWith("DLC") ? 0 : Math.Min(idx, 2) % 2;
            if (idx == 3)
                column = 0;
            float ix = x + column * (col + 12);
            float iy = cy[column];
            Isle(g, isle, ix, iy, col);
            cy[column] += 26 + isle["levels"].AsArray().Count * 30 + 12;
            idx++;
        }
        float totalY = d.Category.StartsWith("DLC") ? y : cy[1];
        float tx = x + col + 12;
        Total(g, tx, totalY, col);
        Distribution(g, x + board + 12, y, 226);
        contentHeight = Math.Max(contentHeight, Math.Max(cy.Max() - 12, totalY + 30 + (d.Isles.Count() + 1) * 32));
    }
    void Isle(Graphics g, JsonObject isle, float x, float y, float w)
    {
        var bosses = isle["levels"].AsArray();
        Box(g, new RectangleF(x, y, w, 26 + bosses.Count * 30));
        IsleTone(g, Design.S(isle, "name"), new RectangleF(x, y, w, 26), Design.C(Design.S(isle, "color")));
        TextAt(g, d.Name(Design.S(isle, "name")), x, y + 3, w, 15, Design.C(Design.S(isle, "textcolor", "#000000")), true);
        y += 26;
        foreach (var entry in bosses)
        {
            var boss = entry.AsObject();
            string name = Design.S(boss, "name");
            var row = new RectangleF(x, y, w, 30);
            Hit(row, () => OpenBoss(name));
            bool hovered = hits[^1].Box == hotBox && hits[^1].Box.Contains(mouse);
            var nameColor = Design.C(Design.S(boss, "background"));
            var ink = Design.C(Design.S(boss, "color"));
            Fill(g, hovered ? Blend(ink, nameColor, .2f) : nameColor, new RectangleF(x, y, w - 120, 30));
            if (hovered)
                Fill(g, ink, new RectangleF(x, y + 2, 3, 26));
            float size = hovered ? 28 : 22;
            ImageAt(g, d.Portrait(name), new RectangleF(x + 17 - size / 2, y + 15 - size / 2, size, size));
            TextAt(g, d.Name(name), x + 34, y + 1, w - 158, 16, ink);
            double? time = Comparison(name);
            int rank = time.HasValue ? d.Rank(boss, time.Value) : 18;
            Fill(g, time.HasValue ? d.RankBg(rank) : d.Deep, new RectangleF(x + w - 120, y, 120, 30));
            TextAt(g, time.HasValue ? Design.Time(time.Value) : "—", x + w - 116, y + 1, 78, 16, time.HasValue ? d.RankInk(rank) : d.Muted);
            TextAt(g, time.HasValue ? d.Ranks[rank] : "—", x + w - 39, y + 1, 37, 14, time.HasValue ? d.RankInk(rank) : d.Muted);
            if (!averageComparison) {
                var input = new RectangleF(x+w-120,y,120,30);
                personalBestInputs[name] = input;
                PositionPersonalBestEditor(name,input);
                using var pen = new Pen(time.HasValue ? d.RankInk(rank) : d.Border);
                g.DrawLine(pen,input.Left+4,input.Bottom-3,input.Right-42,input.Bottom-3);
                Hit(input,()=>EditPersonalBest(name),d.T("training.pb-hint"));
            }
            y += 30;
        }
    }
    void Total(Graphics g, float x, float y, float w)
    {
        var rows = ComparisonTotals().Where(row => row.Kind != TotalKind.Residual).ToArray();
        Box(g, new RectangleF(x, y, w, 30 + rows.Length * 32));
        Fill(g, d.Accent, new RectangleF(x, y, w, 30));
        TextAt(g, d.T("header.total"), x, y + 3, w, 16, d.Heading, true);
        y += 30;
        foreach (var row in rows)
        {
            IsleTone(g, row.Name, new RectangleF(x, y, w * .55f, 32), row.Background);
            TextAt(g, TotalLabel(row), x + 5, y + 4, w * .55f - 10, 14, row.Ink);
            int rank = row.Time.HasValue ? Design.Rank(row.Targets, row.Time.Value) : 18;
            Fill(g, row.Time.HasValue ? d.RankBg(rank) : d.Deep, new RectangleF(x + w * .55f, y, w * .45f, 32));
            TextAt(g, row.Time.HasValue ? Design.Time(row.Time.Value) : "—", x + w * .55f + 4, y + 4, w * .45f - 34, 14, row.Time.HasValue ? d.RankInk(rank) : d.Muted);
            TextAt(g, row.Time.HasValue ? d.Ranks[rank] : "—", x + w - 32, y + 4, 29, 12, row.Time.HasValue ? d.RankInk(rank) : d.Muted, true);
            y += 32;
        }
    }
    IEnumerable<(string Name, int Rank)> TrainingRanks()
    {
        foreach (var boss in d.Bosses)
        {
            string name = Design.S(boss, "name");
            if (Comparison(name) is double time)
                yield return (name, d.Rank(boss, time));
        }
    }

    void Distribution(Graphics g, float x, float y, float w)
    {
        var groups = TrainingRanks().GroupBy(entry => entry.Rank).OrderBy(group => group.Key).ToArray();
        int total = groups.Sum(group => group.Count());
        if (total > 0)
        {
            float angle = -90;
            foreach (var group in groups)
            {
                float sweep = 360f * group.Count() / total;
                using var brush = new SolidBrush(d.RankBg(group.Key));
                g.FillPie(brush, x + (w - 136) / 2, y, 136, 136, angle, sweep);
                angle += sweep;
            }
            y += 150;
        }

        const int iconSize = 22, iconStep = 24;
        int iconsPerRow = Math.Max(1, (int)((w - 76) / iconStep));
        int RowHeight(int count) => ((count + iconsPerRow - 1) / iconsPerRow) * iconStep + 4;
        float height = Math.Max(140, 70 + groups.Sum(group => RowHeight(group.Count())));
        Box(g, new RectangleF(x, y, w, height));
        Fill(g, d.Accent, new RectangleF(x, y, w, 30));
        TextAt(g, d.T("personal.rank-distribution"), x + 8, y + 3, w - 16, 16, d.Heading);
        TextAt(g, total + " / " + d.Bosses.Count(), x + 8, y + 36, w - 16, 13, d.Muted);
        float rowY = y + 64;
        foreach (var group in groups)
        {
            Fill(g, d.RankBg(group.Key), new RectangleF(x + 8, rowY, 38, 21));
            TextAt(g, d.Ranks[group.Key], x + 8, rowY, 38, 12, d.RankInk(group.Key), true);
            TextAt(g, group.Count().ToString(), x + 48, rowY, 23, 12, center: true);
            int index = 0;
            foreach (var boss in group)
            {
                var icon = new RectangleF(x + 71 + index % iconsPerRow * iconStep,
                    rowY + index / iconsPerRow * iconStep, iconSize, iconSize);
                ImageAt(g, d.Portrait(boss.Name), icon);
                Hit(icon, () => OpenBoss(boss.Name), d.Name(boss.Name));
                index++;
            }
            rowY += RowHeight(index);
        }
        if (total == 0)
            TextAt(g, d.T("personal.no-times"), x + 10, y + 95, w - 20, 14, d.Muted, true);
        contentHeight = Math.Max(contentHeight, y + height + 6);
    }

}
