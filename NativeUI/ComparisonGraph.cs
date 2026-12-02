using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;
internal sealed partial class NativeForm
{
    void ComparisonGraph(Graphics g, float x, float y, float w)
    {
        Box(g, new RectangleF(x, y, w, 385));
        TextAt(g, d.T("autolog.comparison-title"), x + 14, y + 8, w - 28, 22, d.Heading);
        float left = x + 70, right = x + w - 55, top = y + 95, bottom = y + 330;
        Fill(g, d.Heading, new RectangleF(left, y + 56, 12, 16));
        TextAt(g, d.T("autolog.playtime"), left + 20, y + 50, 170, 14, d.Heading);
        using (var keyPen = new Pen(d.Heading, 1.5f)) g.DrawRectangle(keyPen, right - 95, y + 56, 12, 16);
        TextAt(g, d.T("autolog.clears-label"), right - 75, y + 50, 120, 14, d.Heading);
        var bosses = d.Bosses.ToArray();
        double peakTime = bosses.Max(b => Stat(Design.S(b, "name")).TotalPlaytimeSeconds);
        double[] timeSteps = { 1, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400, 28800 };
        double timeStep = timeSteps.FirstOrDefault(step => step >= peakTime / 4);
        if (timeStep == 0) timeStep = Math.Ceiling(peakTime / 4 / 3600) * 3600;
        double maxTime = timeStep * 4;
        int peakClears = Math.Max(1, bosses.Max(b => Stat(Design.S(b, "name")).Clears));
        double clearScale = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, peakClears / 4d))));
        int clearStep = Math.Max(1, (int)(Math.Ceiling(peakClears / 4d / clearScale) * clearScale));
        double maxClears = clearStep * 4;
        string AxisTime(double seconds) => seconds >= 3600 ? (seconds / 3600).ToString("0.#") + "h" : seconds >= 60 ? (seconds / 60).ToString("0.#") + "m" : seconds.ToString("0.#") + "s";
        for (int i = 0; i < 5; i++)
        {
            float yy = bottom - (bottom - top) * i / 4;
            Line(g, Blend(d.Border, d.Panel, .4f), left, yy, right, yy);
            TextAt(g, AxisTime(maxTime * i / 4), x + 8, yy - 10, 58, 12, d.Muted);
            TextAt(g, (clearStep * i).ToString(), right + 8, yy - 10, 42, 12, d.Muted);
        }
        float stepWidth = (right - left) / bosses.Length;
        foreach (var (boss, i) in bosses.Select((boss, i) => (boss, i)))
        {
            string name = Design.S(boss, "name"); var stats = Stat(name);
            float xx = left + (i + .5f) * stepWidth, bw = Math.Min(14, stepWidth * .3f);
            float timeHeight = (float)(stats.TotalPlaytimeSeconds / maxTime) * (bottom - top);
            float clearHeight = (float)(stats.Clears / maxClears) * (bottom - top);
            Color color = Design.C(Design.S(boss, "background"));
            Fill(g, color, new RectangleF(xx - bw - 2, bottom - timeHeight, bw, timeHeight));
            var clears = new RectangleF(xx + 2, bottom - clearHeight, bw, clearHeight);
            Fill(g, Blend(color, d.Panel, .15f), clears);
            using (var pen = new Pen(color, 1.5f)) g.DrawRectangle(pen, clears.X, clears.Y, clears.Width, clears.Height);
            ImageAt(g, d.Portrait(name), new RectangleF(xx - 13, bottom + 10, 26, 26));
            Hit(new RectangleF(xx - stepWidth / 2, top, stepWidth, bottom - top + 38),
                () => { bossName = name; view = "bosses"; chartKey = ""; Invalidate(); },
                $"{d.Name(name)} · {d.T("autolog.playtime")}: {Design.Duration(stats.TotalPlaytimeSeconds)} · {d.T("autolog.clears-label")}: {stats.Clears}");
        }
        contentHeight = y + 420;
    }
}
