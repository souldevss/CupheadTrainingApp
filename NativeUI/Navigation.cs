using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    static readonly (string Page, string Label, string Icon)[] MainNavigation =
    {
        ("log", "autolog.title", "boss-log.png"),
        ("training", "nav.training", "training.png"),
        ("table", "nav.time-table", "time-table.png"),
        ("backups", "nav.backups", "backups.png"),
        ("info", "ui.info-aria", "info.png")
    };
    void ChangeCategory(string category)
    {
        FinishPersonalBestEdit();
        if (d.Category == category)
            return;
        StartWeaponMenu(category.StartsWith("DLC", StringComparison.Ordinal));
        d.Category = category;
        recentLimit = bossLimit = AttemptPageSize;
        bossName = null;
        chartZoom = 1;
        chartOffset = 0;
        graphIdentity = null;
        focusedOverallBoss = null;
        RefreshStats();
    }

    void Header(Graphics g, float w)
    {
        float cx = w / 2;
        Button(g, d.T("ui.check-for-updates"), new RectangleF(12, 17, 139, 28), CheckUpdates);
        string[] keys = { "1-1", "legacy", "DLC:lobber" }, names = { "1.1+", "Legacy", "DLC" };
        float[] widths = { 45, 61, 47 };
        Color[] colors = { Design.C("#9370db"), Design.C("#20b2aa"), Design.C("#9fe2bf") };
        float bx = cx - 81;
        if (page is "training" or "log" or "table" or "fun")
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var r = new RectangleF(bx, 17, widths[i], 29);
                Fill(g, d.Shadow, new RectangleF(r.X + 3, r.Y + 3, r.Width, r.Height));
                bool active = d.Category.Split(':')[0] == keys[i].Split(':')[0];
                void DrawCategory(Graphics target, RectangleF area)
                {
                    Fill(target, colors[index], area);
                    if (active)
                    {
                        using var outline = new Pen(Color.White, 2);
                        target.DrawRectangle(outline, area.X + 1, area.Y + 1, area.Width - 2, area.Height - 2);
                    }
                    TextAt(target, names[index], area.X + 3, area.Y + (area.Height - 23) / 2, area.Width - 6, 13, index == 0 ? Color.White : Design.C("#173c30"), true);
                }
                DrawCategory(g, r);
                if (!active)
                {
                    Hit(r, () => ChangeCategory(keys[index]));
                    RegisterButtonArt(DrawCategory);
                }
                bx += widths[i] + 5;
            }
        LayoutWeaponMenu(cx);
        HeaderIcon(g, "Assets/icons/" + (d.Language == "en" ? "br flag.png" : "us flag.png"), new RectangleF(w - 84, 17, 34, 30), () => { d.Language = d.Language == "en" ? "pt-BR" : "en"; Text = d.T("page.title"); SetTrackingStatus(trackingStatus); Invalidate(); });
        HeaderIcon(g, "Assets/icons/" + (d.Light ? "dark mode.png" : "light mode.png"), new RectangleF(w - 44, 17, 30, 30), () => { d.Light = !d.Light; Invalidate(); });
        Button(g, "", new RectangleF(w - 52, 67, 40, 40), page == "fun" ? null : () => Navigate("fun"), page == "fun" ? d.Selection : d.Deep, d.Portrait("King Dice"));
        string[] labels = MainNavigation.Select(item => d.T(item.Label)).ToArray();
        bool named = w >= 1120;
        float[] navWidths = labels.Select((label, index) => named && index < 3
            ? MathF.Ceiling(g.MeasureString(label, FontAt(14), PointF.Empty, StringFormat.GenericTypographic).Width) + 50
            : 40f).ToArray();
        float total = navWidths.Sum() + 37, x = cx - total / 2;
        Box(g, new RectangleF(x, 62, total, 50), d.Deep, 2);
        x += 5;
        for (int i = 0; i < MainNavigation.Length; i++)
        {
            string target = MainNavigation[i].Page;
            if (i == 3)
            {
                Line(g, d.Border, x + 2, 67, x + 2, 105);
                x += 11;
            }
            var r = new RectangleF(x, 67, navWidths[i], 40);
            Button(g, named && i < 3 ? labels[i] : "", r, page == target ? null : () => Navigate(target), page == target ? d.Selection : d.Deep, "Assets/icons/" + MainNavigation[i].Icon);
            if (i >= 3 && page != target)
                Hit(r, () => Navigate(target), labels[i]);
            x += navWidths[i] + 4;
        }
        Line(g, d.Border, 12, 118, w - 12, 118, 2);
    }
    void HeaderIcon(Graphics g, string path, RectangleF rect, Action action)
    {
        ImageAt(g, path, rect);
        Hit(rect, action);
        RegisterButtonArt((target, area) => ImageAt(target, path, area));
    }

}
