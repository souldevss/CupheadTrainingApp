using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    readonly record struct TableRank(int Index, string Time);

    static TableRank? TableRankFor(double? time, double[] targets) => time is double seconds
        ? new(Design.Rank(targets, seconds), Design.Time(seconds)) : null;

    void Table(Graphics g, float x, float y, float w)
    {
        ComparisonControls(g, x, y, w);
        y += 42;
        const float isleWidth = 115, bossWidth = 260, labelWidth = isleWidth + bossWidth, rowHeight = 32;
        float cell = Math.Max(80, (w - labelWidth) / d.Ranks.Length);
        float fullWidth = labelWidth + d.Ranks.Length * cell;
        horizontal.LargeChange = Math.Max(1, (int)(w * zoom));
        horizontal.Maximum = Math.Max(horizontal.LargeChange - 1, (int)(fullWidth * zoom) - 1);
        horizontal.Value = Math.Min(horizontal.Value, HorizontalMaximum);
        void Cell(float xx, float yy, float width, float height, Color bg, string text, Color ink, int font = 16)
        {
            Fill(g, bg, new RectangleF(xx, yy, width, height));
            using var pen = new Pen(Blend(ink, bg, .22f), 1);
            g.DrawRectangle(pen, xx, yy, width, height);
            TextAt(g, text, xx + 4, yy + 3, width - 8, font, ink, true);
        }
        void RankBadge(float yy, TableRank? current)
        {
            if (current is not TableRank rank)
                return;
            var badge = new RectangleF(x + labelWidth - 43, yy + 4, 32, 24);
            Cell(badge.X, badge.Y, badge.Width, badge.Height, d.RankBg(rank.Index), d.Ranks[rank.Index], d.RankInk(rank.Index), 12);
            Hit(badge, null, rank.Time);
        }
        void RankCells(float yy, double[] values = null, string url = null, TableRank? currentRank = null)
        {
            var viewport = new RectangleF(x + labelWidth, yy, Math.Max(0, w - labelWidth), rowHeight);
            var clip = g.Save();
            g.SetClip(viewport);
            for (int rank = 0; rank < d.Ranks.Length; rank++)
            {
                float xx = viewport.Left + rank * cell - horizontal.Value / zoom;
                var visible = RectangleF.Intersect(new RectangleF(xx, yy, cell, rowHeight), viewport);
                if (visible.Width <= 0)
                    continue;
                string text = values == null ? d.Ranks[rank] : Design.Time(values[rank]);
                bool current = rank == currentRank?.Index;
                Cell(xx, yy, cell, rowHeight, d.RankBg(rank), current ? "" : text, d.RankInk(rank));
                if (current)
                {
                    float width = Math.Min(cell - 10, g.MeasureString(text, FontAt(16), PointF.Empty, StringFormat.GenericTypographic).Width + 16);
                    var capsule = new RectangleF(xx + (cell - width) / 2, yy + 4, width, 24);
                    using var path = new GraphicsPath();
                    path.AddArc(capsule.Left, capsule.Top, capsule.Height, capsule.Height, 90, 180);
                    path.AddArc(capsule.Right - capsule.Height, capsule.Top, capsule.Height, capsule.Height, 270, 180);
                    path.CloseFigure();
                    using var fill = new SolidBrush(Blend(Design.C("#221b30"), d.RankBg(rank), .8f));
                    g.FillPath(fill, path);
                    TextAt(g, text, capsule.X + 4, yy + 3, capsule.Width - 8, 16, Color.White, true);
                }
                Action openReference = rank == 0 && url?.StartsWith("https://") == true
                    ? () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }) : null;
                if (openReference != null)
                {
                    float textWidth = Math.Min(cell - 16, g.MeasureString(text, FontAt(16), PointF.Empty, StringFormat.GenericTypographic).Width);
                    Line(g, current ? Color.White : d.RankInk(rank), xx + (cell - textWidth) / 2, yy + 25, xx + (cell + textWidth) / 2, yy + 25);
                }
                if (current || openReference != null)
                    Hit(visible, openReference, current ? currentRank.Value.Time : null);
            }
            g.Restore(clip);
            if (values != null)
                Fill(g, d.Light ? Design.C("#88719e") : Design.C("#745180"), new RectangleF(x + labelWidth - 7, yy, 7, rowHeight));
        }
        void HeaderRow(float yy, bool total)
        {
            Cell(x, yy, total ? labelWidth : isleWidth, rowHeight, d.Accent, d.T(total ? "header.isle-times" : "header.islands"), d.Ink);
            if (!total)
                Cell(x + isleWidth, yy, bossWidth, rowHeight, d.Accent, d.T("header.levels"), d.Ink);
            RankCells(yy);
        }
        HeaderRow(y, false);
        y += rowHeight;
        foreach (var isle in d.Isles)
        {
            var bosses = isle["levels"].AsArray().Select(n => n.AsObject()).ToArray();
            float blockH = bosses.Length * rowHeight;
            var r = new RectangleF(x, y, isleWidth, blockH);
            IsleTone(g, Design.S(isle, "name"), r, Design.C(Design.S(isle, "color")));
            using (var ink = new SolidBrush(Design.C(Design.S(isle, "textcolor", "#20124d"))))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(d.Name(Design.S(isle, "name")), FontAt(16), ink, new RectangleF(x + 6, y, isleWidth - 12, blockH), format);
            Line(g, d.Border, x, y, x + w, y, 3);
            foreach (var boss in bosses)
            {
                string name = Design.S(boss, "name");
                Color bg = Design.C(Design.S(boss, "background")), ink = Design.C(Design.S(boss, "color"));
                var currentRank = TableRankFor(Comparison(name), d.Times(boss));
                Fill(g, bg, new RectangleF(x + isleWidth, y, bossWidth, rowHeight));
                ImageAt(g, d.Portrait(name), new RectangleF(x + isleWidth + 5, y + 2, 28, 28));
                TextAt(g, d.Name(name), x + isleWidth + 39, y + 3, bossWidth - (currentRank.HasValue ? 89 : 45), 16, ink);
                RankBadge(y, currentRank);
                RankCells(y, d.Times(boss), Design.S(boss, "wrUrl"), currentRank);
                y += rowHeight;
            }
        }
        y += 14;
        HeaderRow(y, true);
        y += rowHeight;
        foreach (var total in ComparisonTotals().Where(total => total.Kind != TotalKind.Residual))
        {
            var currentRank = TableRankFor(total.Time, total.Targets);
            if (total.Kind == TotalKind.Island)
                IsleTone(g, total.Name, new RectangleF(x, y, labelWidth, rowHeight), total.Background);
            else
                Cell(x, y, labelWidth, rowHeight, total.Background, "", total.Ink);
            TextAt(g, TotalLabel(total), x + 6, y + 3, labelWidth - (currentRank.HasValue ? 55 : 12), 16, total.Ink);
            RankBadge(y, currentRank);
            RankCells(y, total.Targets, currentRank: currentRank);
            y += rowHeight;
        }
        contentHeight = y + 10;
    }
}
