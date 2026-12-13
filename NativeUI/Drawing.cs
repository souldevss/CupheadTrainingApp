using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    Font FontAt(int size)
    {
        if (!fontCache.TryGetValue(size, out var f))
            fontCache[size] = f = new Font(fonts.Families[0], size, FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    }
    Image Asset(string path)
    {
        if (string.IsNullOrEmpty(path) || path.StartsWith("http"))
            return null;
        path = Path.Combine(AppContext.BaseDirectory, Uri.UnescapeDataString(path));
        if (!images.TryGetValue(path, out var im))
        {
            try
            {
                using var source = Image.FromFile(path);
                im = new Bitmap(source);
            }
            catch (ArgumentException) { im = null; }
            catch (FileNotFoundException) { im = null; }
            images[path] = im;
        }
        return im;
    }
    void TextAt(Graphics g, string text, float x, float y, float width, int size, Color? color = null, bool center = false)
    {
        while (size > 11 && g.MeasureString(text, FontAt(size), PointF.Empty, StringFormat.GenericTypographic).Width > width)
            size--;
        using var b = new SolidBrush(color ?? d.Ink);
        using var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = center ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, FontAt(size), b, new RectangleF(x, y, width, size * 1.7f), format);
    }
    void Fill(Graphics g, Color color, RectangleF r)
    {
        using var b = new SolidBrush(color);
        g.FillRectangle(b, r);
    }
    void Line(Graphics g, Color color, float x, float y, float x2, float y2, float width = 1)
    {
        using var p = new Pen(color, width);
        g.DrawLine(p, x, y, x2, y2);
    }
    void Box(Graphics g, RectangleF r, Color? color = null, float borderWidth = 1, float shadow = 3)
    {
        Fill(g, d.Shadow, new RectangleF(r.X + shadow, r.Y + shadow, r.Width, r.Height));
        Fill(g, color ?? d.Panel, r);
        using var p = new Pen(d.Light ? Design.C("#665579") : Design.C("#09070c"), borderWidth);
        g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
    }
    void Hit(RectangleF r, Action action, string label = null, bool fixedPosition = false, bool caption = false)
    {
        hits.Add((new RectangleF(r.X * zoom, (r.Y - (fixedPosition ? 0 : scroll.Value / zoom)) * zoom, r.Width * zoom, r.Height * zoom), action, label, caption));
    }
    void Button(Graphics g, string label, RectangleF box, Action action, Color? color = null, string icon = null, bool fixedPosition = false)
    {
        void Draw(Graphics target, RectangleF area)
        {
            Color bg = color ?? d.Deep;
            Fill(target, bg, area);
            bool selected = bg.ToArgb() == d.Selection.ToArgb();
            Color ink = selected ? (d.Light ? d.Heading : Design.C("#45494d")) : d.Ink;
            if (icon != null)
            {
                float side = area.Height - 12;
                ImageAt(target, icon, new RectangleF(area.X + 6, area.Y + 4, side, side));
            }
            if (label.Length > 0)
            {
                float inset = icon == null ? 3 : 43;
                TextAt(target, label, area.X + inset, area.Y + (area.Height - 26) / 2, area.Width - inset - 3, 14, ink, icon == null);
            }
        }
        Draw(g, box);
        if (action == null)
            return;
        Hit(box, action, null, fixedPosition);
        RegisterButtonArt(Draw);
    }

}
