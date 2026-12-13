using System.Drawing.Drawing2D;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    const double WeaponDuration = .28;
    readonly System.Windows.Forms.Timer weaponTimer = new() { Interval = 16 };
    double weaponStarted;
    float weaponFrom;
    bool weaponTarget, weaponMoving;
    RectangleF weaponMenuBounds;

    void InitWeaponMenu()
    {
        weaponTimer.Tick += (_, _) =>
        {
            if (Clock - weaponStarted >= WeaponDuration)
            {
                weaponMoving = false;
                weaponTimer.Stop();
            }
            if (!weaponMenuBounds.IsEmpty)
                base.Invalidate(Rectangle.Ceiling(new RectangleF(weaponMenuBounds.X * zoom,
                    weaponMenuBounds.Y * zoom, weaponMenuBounds.Width * zoom, weaponMenuBounds.Height * zoom)));
        };
        FormClosed += (_, _) => weaponTimer.Dispose();
    }
    static float EaseOut(double value) => (float)(1 - Math.Pow(1 - Math.Clamp(value, 0, 1), 3));

    float WeaponMenuAmount() => weaponMoving
        ? weaponFrom + ((weaponTarget ? 1 : 0) - weaponFrom) * EaseOut((Clock - weaponStarted) / WeaponDuration)
        : d.Category.StartsWith("DLC") ? 1 : 0;

    void StartWeaponMenu(bool show)
    {
        if (show == d.Category.StartsWith("DLC"))
            return;
        weaponFrom = WeaponMenuAmount();
        weaponTarget = show;
        weaponStarted = Clock;
        weaponMoving = true;
        weaponTimer.Start();
    }

    void LayoutWeaponMenu(float center)
    {
        if (page is not ("training" or "log" or "table" or "fun"))
            return;
        weaponMenuBounds = new RectangleF(center + 95, 17 - scroll.Value / zoom, 64, 29);
        if (!d.Category.StartsWith("DLC"))
            return;
        for (int i = 0; i < 2; i++)
        {
            bool charge = i == 1;
            if (d.Category == (charge ? "DLC:charge" : "DLC:lobber"))
                continue;
            var hit = new RectangleF(center + 95 + 34 * i, 17, 30, 29);
            Hit(hit, () =>
            {
                ChangeCategory(charge ? "DLC:charge" : "DLC:lobber");
            });
        }
    }

    void PaintWeaponMenu(Graphics g)
    {
        float amount = WeaponMenuAmount();
        if (weaponMenuBounds.IsEmpty || amount <= 0)
            return;
        var state = g.Save();
        g.SetClip(weaponMenuBounds, CombineMode.Intersect);
        for (int i = 0; i < 2; i++)
        {
            bool charge = i == 1;
            var box = new RectangleF(weaponMenuBounds.X + i * 34 - (1 - amount) * weaponMenuBounds.Width,
                weaponMenuBounds.Y, 30, 29);
            Fill(g, Design.C(charge ? "#f4cb53" : "#9364d5"), box);

            if (d.Category == (charge ? "DLC:charge" : "DLC:lobber"))
            {
                using var border = new Pen(Color.White, 2);
                g.DrawRectangle(border, box.X + 1, box.Y + 1, 28, 27);
            }
            ImageAt(g, charge ? "Assets/icons/charge.png" : "Assets/icons/lobber.png", new RectangleF(box.X + 3.5f, box.Y + 3, 23, 23));
        }
        g.Restore(state);
        MarkDirectOverlay(weaponMenuBounds);
    }
}
