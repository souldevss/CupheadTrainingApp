using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    readonly Dictionary<(string Path, int Width, int Height), Bitmap> scaledImages = new();
    readonly Dictionary<(string Boss, int Clears, int Deaths, double Playtime, SizeF Size, float Scale, string Language), Bitmap> cardRasters = new();
    void DisposeRasterCaches()
    {
        foreach (var image in scaledImages.Values)
            image.Dispose();
        scaledImages.Clear();
        foreach (var image in cardRasters.Values)
            image.Dispose();
        cardRasters.Clear();
    }
    static float DeviceScale(Graphics g)
    {
        using var transform = g.Transform;
        return Math.Abs(transform.Elements[0]);
    }
    static void BlitRaster(Graphics g, Bitmap image, float x, float y, bool opaque = false)
    {
        PointF[] origin = { new(x, y) };
        using (var transform = g.Transform)
            transform.TransformPoints(origin);
        var state = g.Save();
        g.ResetTransform();
        if (opaque)
            g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImageUnscaled(image, (int)Math.Round(origin[0].X), (int)Math.Round(origin[0].Y));
        g.Restore(state);
    }
    void ImageAt(Graphics g, string file, RectangleF box)
    {
        var source = Asset(file);
        if (source == null)
            return;
        float fit = Math.Min(box.Width / source.Width, box.Height / source.Height), scale = DeviceScale(g), w = source.Width * fit, h = source.Height * fit;
        int width = Math.Max(1, (int)Math.Round(w * scale)), height = Math.Max(1, (int)Math.Round(h * scale));
        var key = (file, width, height);
        if (!scaledImages.TryGetValue(key, out var image))
        {
            if (scaledImages.Count >= 192)
            {
                foreach (var old in scaledImages.Values)
                    old.Dispose();
                scaledImages.Clear();
            }
            image = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            using (var raster = Graphics.FromImage(image))
            {
                raster.InterpolationMode = InterpolationMode.HighQualityBicubic;
                raster.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using var attr = new ImageAttributes();
                attr.SetWrapMode(WrapMode.TileFlipXY);
                raster.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attr);
            }
            scaledImages[key] = image;
        }
        BlitRaster(g, image, box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2);
    }
    void Card(Graphics g, JsonObject boss, RectangleF rect)
    {
        if (rect.Bottom < scroll.Value / zoom || rect.Top > (scroll.Value + ClientSize.Height) / zoom)
            return;
        string name = Design.S(boss, "name");
        var stats = Stat(name);
        float scale = DeviceScale(g);
        var key = (name, stats.Clears, stats.Deaths, stats.TotalPlaytimeSeconds, rect.Size, scale, d.Language);
        if (!cardRasters.TryGetValue(key, out var raster))
        {
            if (cardRasters.Count >= 80)
            {
                foreach (var old in cardRasters.Values)
                    old.Dispose();
                cardRasters.Clear();
            }
            raster = new Bitmap(Math.Max(1, (int)Math.Ceiling(rect.Width * scale)), Math.Max(1, (int)Math.Ceiling(rect.Height * scale)), PixelFormat.Format32bppPArgb);
            using (var target = Graphics.FromImage(raster))
            {
                target.Clear(Design.C("#ddd0b6"));
                ConfigureSceneGraphics(target);
                target.ScaleTransform(scale, scale);
                PaintBossCard(target, boss, new RectangleF(0, 0, rect.Width, rect.Height));
            }
            cardRasters[key] = raster;
        }
        BlitRaster(g, raster, rect.X, rect.Y, true);
        var pointer = new PointF(mouse.X / zoom, mouse.Y / zoom + scroll.Value / zoom);
        if (rect.Contains(pointer))
        {
            using var pen = new Pen(d.Selection, 2);
            g.DrawRectangle(pen, rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2);
        }
        Hit(rect, () => OpenBoss(name));
    }
}
