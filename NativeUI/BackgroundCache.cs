using System.Drawing.Drawing2D;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    Bitmap backgroundFrame; (Size Size, float Zoom, bool Light)? backgroundKey;
    void DrawCachedBackground(Graphics target, float w, float h)
    {
        var key = (ClientSize, zoom, d.Light);
        if (backgroundFrame == null || backgroundKey != key)
        {
            backgroundFrame?.Dispose();
            backgroundFrame = new Bitmap((int)(ClientSize.Width * RenderScale), (int)(ClientSize.Height * RenderScale), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            backgroundKey = key;
            using var g = Graphics.FromImage(backgroundFrame);
            g.Clear(d.Canvas);
            g.ScaleTransform(RenderScale * zoom, RenderScale * zoom);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var pattern = Asset("Assets/backgrounds/cuphead-pattern.png");
            if (pattern != null)
            {
                using var attr = new System.Drawing.Imaging.ImageAttributes();
                attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = d.Light ? .055f : .38f });
                for (int x = 0; x < w; x += 360)
                    for (int y = 0; y < h; y += 463)
                        g.DrawImage(pattern, new Rectangle(x, y, 360, 463), 0, 0, pattern.Width, pattern.Height, GraphicsUnit.Pixel, attr);
            }
        }
        var state = target.Save();
        target.ResetTransform();
        target.CompositingMode = CompositingMode.SourceCopy;
        target.DrawImageUnscaled(backgroundFrame, 0, 0);
        target.Restore(state);
    }
}
