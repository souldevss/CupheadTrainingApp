using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void Log(Graphics g, float x, float y, float w)
    {
        TextAt(g, d.T("autolog.title"), x, y, w, 28, d.Heading);
        float titleWidth = g.MeasureString(d.T("autolog.title"), FontAt(28), PointF.Empty, StringFormat.GenericTypographic).Width;
        TextAt(g, "| " + d.T("autolog.playtime") + ": " + Design.Duration(db.GetTotalPlaytimeSeconds()), x + titleWidth + 5, y + 10, w - titleWidth - 5, 15, d.Ink);
        y += 59;
        if (view != "bosses" || bossName != null)
        {
            Button(g, d.T("autolog.back"), new RectangleF(x, y, 130, 36), () => Navigate("log"));
            y += 48;
        }
        if (view is "overall" or "comparison")
        {
            float tabsX = x + 140, tabsY = y - 48;
            Button(g, d.T("autolog.progress"), new RectangleF(tabsX, tabsY, 95, 36), view == "overall" ? null : () => SelectOverallView("overall"), view == "overall" ? d.Selection : d.Deep);
            Button(g, d.T("autolog.comparison-title"), new RectangleF(tabsX + 100, tabsY, 180, 36), view == "comparison" ? null : () => SelectOverallView("comparison"), view == "comparison" ? d.Selection : d.Deep);
        }
        if (view == "comparison")
        {
            ComparisonGraph(g, x, y, w);
            return;
        }
        if (view == "overall")
        {
            Overall(g, x, y, w);
            return;
        }
        if (bossName != null)
        {
            Boss(g, x, y, w);
            return;
        }
        int columns = Math.Max(2, (int)(w / 235)), i = 0;
        float cardW = (w - (columns - 1) * 12) / columns;
        foreach (var b in d.Bosses)
        {
            float cx = x + (i % columns) * (cardW + 12), cy = y + (i / columns) * 176;
            Card(g, b, new RectangleF(cx, cy, cardW, 164));
            i++;
        }
        y += (int)Math.Ceiling(i / (float)columns) * 176 + 8;
        TextAt(g, d.T("autolog.recent"), x, y, w - 180, 20, d.Heading);
        Button(g, d.T("autolog.clear-all"), new RectangleF(x + w - 175, y, 175, 30), ClearAll);
        y += 42;
        Recent(g, activity, x, y, w, false);
    }
    void PaintBossCard(Graphics g, JsonObject b, RectangleF r)
    {
        string name = Design.S(b, "name");
        var stats = Stat(name);
        Color ink = Design.C("#211c14");
        var frame = Asset("Assets/backgrounds/boss card.png");
        Fill(g, Design.C("#ddd0b6"), r);
        if (frame != null)
            NineSlice(g, frame, r);
        var nameBox = new RectangleF(r.X + 18, r.Y + 18, r.Width - 36, 32);
        Fill(g, Blend(Design.C(Design.S(b, "background")), Design.C("#ddd0b6"), .45f), nameBox);
        TextAt(g, d.Name(name), nameBox.X + 5, nameBox.Y + 2, nameBox.Width - 10, 18, ink, true);
        float infoWidth = r.Width - 98;
        TextAt(g, d.T("autolog.clears-label"), r.X + 19, r.Y + 56, infoWidth - 28, 14, ink);
        TextAt(g, stats.Clears.ToString(), r.X + 19 + infoWidth - 30, r.Y + 51, 30, 19, ink, true);
        TextAt(g, d.T("autolog.total-deaths"), r.X + 19, r.Y + 84, infoWidth - 28, 14, ink);
        TextAt(g, stats.Deaths.ToString(), r.X + 19 + infoWidth - 30, r.Y + 79, 30, 19, ink, true);
        ImageAt(g, d.Portrait(name), new RectangleF(r.Right - 77, r.Y + 57, 58, 58));
        string label = d.T("autolog.playtime");
        TextAt(g, label, r.X + 19, r.Y + 118, r.Width - 38, 14, ink);
        float labelWidth = g.MeasureString(label, FontAt(14)).Width + 5;
        TextAt(g, Design.Duration(stats.TotalPlaytimeSeconds), r.X + 19 + labelWidth, r.Y + 117, r.Width - 38 - labelWidth, 15, ink);

    }
    void NineSlice(Graphics g, Image im, RectangleF r)
    {
        float[] sx = { 0, 45, im.Width - 45, im.Width }, sy = { 0, 45, im.Height - 70, im.Height }, dx = { r.Left, r.Left + 12, r.Right - 12, r.Right }, dy = { r.Top, r.Top + 12, r.Bottom - 19, r.Bottom };
        for (int iy = 0; iy < 3; iy++)
            for (int ix = 0; ix < 3; ix++)
                g.DrawImage(im, new RectangleF(dx[ix], dy[iy], dx[ix + 1] - dx[ix], dy[iy + 1] - dy[iy]), new RectangleF(sx[ix], sy[iy], sx[ix + 1] - sx[ix], sy[iy + 1] - sy[iy]), GraphicsUnit.Pixel);
    }
    static Color Blend(Color a, Color b, float t) => Color.FromArgb((int)(a.R * t + b.R * (1 - t)), (int)(a.G * t + b.G * (1 - t)), (int)(a.B * t + b.B * (1 - t)));
    void SelectOverallView(string next)
    {
        view = next;
        bossName = null;
        scroll.Value = 0;
        chartKey = null;
        graphBox = sliderBox = RectangleF.Empty;
        Invalidate();
    }
    void Sidebar(Graphics g, float h)
    {
        float top = Math.Max(0, 132 - scroll.Value / zoom);
        var bosses = d.Bosses.ToArray();
        float bh = Math.Min(40, (h - top - 6) / (bosses.Length + 1)) - 1;
        for (int i = 0; i <= bosses.Length; i++)
        {
            var b = i > 0 ? bosses[i - 1] : null;
            var r = new RectangleF(12, top + i * (bh + 1), 42, bh);
            Fill(g, b == null ? Design.C("#756080") : Design.C(Design.S(b, "background")), r);
            if (b != null)
                ImageAt(g, d.Portrait(Design.S(b, "name")), new RectangleF(r.X + 8, r.Y + Math.Max(0, (r.Height - 28) / 2), 26, Math.Min(30, r.Height)));
            else
                ImageAt(g, "Assets/icons/overall-progress.png", new RectangleF(r.X + 7, r.Y + 2, 28, r.Height - 4));
            if (b == null ? view == "overall" : bossName == Design.S(b, "name"))
                continue;
            Hit(r, () => { if (b != null) { OpenBoss(Design.S(b, "name")); return; } chartZoom = 1; chartOffset = 0; SelectOverallView("overall"); }, b == null ? d.T("autolog.overall-title") : d.Name(Design.S(b, "name")), true, true);
        }
    }
    void Recent(Graphics g, IEnumerable<RunDatabase.ActivityRow> source, float x, float y, float w, bool single)
    {
        int limit = single ? bossLimit : recentLimit;
        var rows = source.OrderByDescending(a => a.RecordedAtUtc).ThenByDescending(a => a.Id).Take(limit).ToArray();
        int cols = Math.Max(1, (int)(w / 260));
        float cw = (w - 8 * (cols - 1)) / cols;
        for (int i = 0; i < rows.Length; i++)
        {
            var a = rows[i];
            float cx = x + i % cols * (cw + 8), cy = y + i / cols * 88;
            if (cy + 80 < scroll.Value / zoom || cy > (scroll.Value + ClientSize.Height) / zoom)
                continue;
            Box(g, new RectangleF(cx, cy, cw, 80));
            TextAt(g, single ? a.RecordedAtUtc.ToLocalTime().ToString("g") : d.Name(a.BossName), cx + 8, cy + 3, cw - 16, 14);
            TextAt(g, a.IsDeath ? d.T("result.death") : a.Cleared ? d.T("result.clear") : d.T("result.fail"), cx + 8, cy + 28, cw / 2, 13, a.IsDeath ? Color.IndianRed : d.Heading);
            if (!single)
            {
                Hit(new RectangleF(cx + 6, cy + 2, cw - 12, 24), () => OpenBoss(a.BossName));
                TextAt(g, a.RecordedAtUtc.ToLocalTime().ToString("g"), cx + 8, cy + 52, cw - 84, 12, d.Muted);
            }
            if (!a.IsDeath)
                TextAt(g, Design.Time(a.TimeSeconds), cx + cw / 2, cy + 28, cw / 2 - 8, 14);
            Button(g, d.T("autolog.delete"), new RectangleF(cx + cw - 70, cy + 53, 62, 23), () => { if (MessageBox.Show(d.T(a.IsDeath ? "autolog.delete-death-confirm" : "autolog.delete-attempt-confirm"), Text, MessageBoxButtons.YesNo) == DialogResult.Yes) { if (a.IsDeath) db.DeleteDeath(a.Id); else db.DeleteAttempt(a.Id); RefreshStats(); } });
        }
        float end = y + (float)Math.Ceiling(rows.Length / (double)cols) * 88;
        if (source.Count() > limit)
            Button(g, d.T("autolog.load-more"), new RectangleF(x + w / 2 - 75, end + 8, 150, 30), () => { if (single) bossLimit += AttemptPageSize; else recentLimit += AttemptPageSize; Invalidate(); });
        contentHeight = end + 65;
    }

}
