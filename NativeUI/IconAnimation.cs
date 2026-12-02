namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    readonly Dictionary<RectangleF, (double From, double To, double Started)> buttonTweens = new();
    readonly System.Windows.Forms.Timer iconTimer = new() { Interval = 16 };
    RectangleF hoveredButton;

    void InitIconMotion()
    {
        iconTimer.Tick += (_, _) => base.Invalidate();
        InitWeaponMenu();
        FormClosed += (_, _) => iconTimer.Dispose();
    }

    static double HoverValue((double From, double To, double Started) tween, double now) =>
        tween.From + (tween.To - tween.From) * EaseOut((now - tween.Started) / .12);

    void PaintAnimatedIcons(Graphics g)
    {
        var now = Clock;
        var next = hits.LastOrDefault(hit => hit.Box.Contains(mouse)).Box;
        if (weaponMenuBounds.Contains(mouse.X / zoom, mouse.Y / zoom)) next = RectangleF.Empty;
        if (next != hoveredButton)
        {
            Retarget(hoveredButton, 0);
            Retarget(next, 1);
            hoveredButton = next;
        }

        bool moving = false;
        foreach (var box in buttonTweens.Keys.ToArray())
        {
            var tween = buttonTweens[box];
            if (!hits.Any(h => h.Box == box) || (tween.To == 0 && now - tween.Started >= .12))
            {
                buttonTweens.Remove(box);
                continue;
            }
            moving |= now - tween.Started < .12;
            float grow = .06f * (float)HoverValue(tween, now);
            var area = new RectangleF(box.X / zoom, box.Y / zoom, box.Width / zoom, box.Height / zoom);
            area.Inflate(area.Width * grow, area.Height * grow);
            var source = box;
            Bitmap frame = presentFrame;
            if (UseDirectGraph && box == directWatcherHit.Box && directWatcher != null)
            {
                frame = directWatcher;
                source.Offset(-directWatcherBounds.X, -directWatcherBounds.Y);
            }
            g.DrawImage(frame, area, source, GraphicsUnit.Pixel);
            MarkDirectOverlay(area);
        }
        iconTimer.Enabled = moving;

        void Retarget(RectangleF box, double target)
        {
            if (box.IsEmpty) return;
            buttonTweens.TryGetValue(box, out var previous);
            buttonTweens[box] = (HoverValue(previous, now), target, now);
        }
    }
}