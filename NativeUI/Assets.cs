using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void IsleTone(Graphics g, string name, RectangleF box, Color tone)
    {
        string file = name switch
        {
            "Inkwell Isle I" or "Inkwell Isle 1" => "isle-one.png",
            "Inkwell Isle II" => "isle-two.jpg",
            "Inkwell Isle III" => "isle-three.jpg",
            "Inkwell Hell" => "hell.jpg",
            _ => null
        };
        var image = Asset(file == null ? null : "Assets/Isles/" + file);
        if (image != null)
        {
            float aspect = box.Width / box.Height, sourceAspect = image.Width / (float)image.Height;
            RectangleF crop = sourceAspect > aspect ? new RectangleF((image.Width - image.Height * aspect) / 2, 0, image.Height * aspect, image.Height) : new RectangleF(0, (image.Height - image.Width / aspect) / 2, image.Width, image.Width / aspect);
            g.DrawImage(image, box, crop, GraphicsUnit.Pixel);
            Fill(g, Color.FromArgb(184, tone), box);
        }
        else
            Fill(g, tone, box);
    }
}
