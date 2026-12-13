namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void Info(Graphics g, float x, float y, float w)
    {
        float width = Math.Min(w, 980);
        x += (w - width) / 2;
        float left = x + 16, inner = width - 32;
        var font = FontAt(15);
        using var ink = new SolidBrush(d.Ink);
        void Section(string title, string[] paragraphs, float extra, Action<float> drawExtra = null)
        {
            var heights = paragraphs.Select(p => (float)Math.Ceiling(g.MeasureString(p, font, new SizeF(inner, 10000)).Height)).ToArray();
            float height = 46 + heights.Sum() + paragraphs.Length * 5 + extra + 8;
            Box(g, new RectangleF(x, y, width, height));
            Fill(g, d.Accent, new RectangleF(x + 1, y + 1, width - 2, 34));
            TextAt(g, title, left, y + 3, inner, 18, d.Ink);
            float cursor = y + 42;
            for (int i = 0; i < paragraphs.Length; i++)
            {
                g.DrawString(paragraphs[i], font, ink, new RectangleF(left, cursor, inner, heights[i] + 2));
                cursor += heights[i] + 5;
            }
            drawExtra?.Invoke(cursor);
            y += height + 10;
        }

        Section(d.T("nav.how-it-works"), new[] { d.T("info.what-text") }, 0);
        Section(d.T("info.ranks-title"), new[] { d.T("info.ranks-intro"), d.T("info.ranks-text") }, 29, top =>
        {
            float step = inner / d.Ranks.Length;
            for (int i = 0; i < d.Ranks.Length; i++)
            {
                float xx = left + i * step;
                Fill(g, d.RankBg(i), new RectangleF(xx, top, step - 2, 25));
                TextAt(g, d.Ranks[i], xx, top + 2, step - 2, 13, d.RankInk(i), true);
            }
        });
        const float plotHeight = 136;
        Section(d.T("info.distribution-title"), new[] {
            d.T("info.distribution-text") + "   WR + (F − WR) × (i / 18)^1.35",
            d.T("info.distribution.explain-i"), d.T("info.distribution.linear-desc"),
            d.T("info.distribution.power-desc"), d.T("info.distribution.graph-desc")
        }, plotHeight + 37, top =>
        {
            float start = left + 50, end = left + inner - 16, bottom = top + 8 + plotHeight;
            for (int tick = 0; tick <= 4; tick++)
            {
                float yy = bottom - plotHeight * tick / 4;
                Line(g, d.Border, start, yy, end, yy);
                TextAt(g, (25 * tick) + "%", left, yy - 10, 46, 12, d.Muted);
            }
            Line(g, d.Muted, start, bottom, end, bottom - plotHeight);
            PointF previous = new(start, bottom);
            for (int i = 0; i < d.Ranks.Length; i++)
            {
                float t = i / (float)(d.Ranks.Length - 1);
                PointF point = new(start + (end - start) * t, bottom - plotHeight * (float)Math.Pow(t, 1.35));
                Line(g, d.Heading, previous.X, previous.Y, point.X, point.Y, 2);
                Fill(g, d.RankBg(i), new RectangleF(point.X - 3, point.Y - 3, 6, 6));
                if (i % 2 == 0)
                    TextAt(g, d.Ranks[i], point.X - 18, bottom + 4, 36, 12, d.Ink, true);
                previous = point;
            }
        });
        contentHeight = y;
    }
}