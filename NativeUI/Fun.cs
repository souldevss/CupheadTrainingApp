using System.Drawing.Drawing2D;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    readonly System.Windows.Forms.Timer wheelTimer = new() { Interval = 24 };
    readonly record struct WheelSlot(string Name, Color Color, string Portrait, double X, double Y);
    WheelSlot[] wheelSlots = [];
    string wheelCategory;
    RectangleF wheelBounds;
    int wheelPick = -1;
    double wheelAngle, wheelFrom, wheelTo, spinStart;
    const double spinSeconds = 2.2;

    void InitWheel()
    {
        RefreshWheelCategory();
        wheelTimer.Tick += (_, _) =>
        {
            double t = Math.Clamp((Clock - spinStart) / spinSeconds, 0, 1);
            wheelAngle = wheelFrom + (wheelTo - wheelFrom) * (1 - Math.Pow(1 - t, 3));
            if (t >= 1 || page != "fun")
            {
                wheelAngle = wheelTo % 360;
                wheelTimer.Stop();
                if (page == "fun")
                    Invalidate();
            }
            else
            {
                var r = wheelBounds;
                base.Invalidate(Rectangle.Ceiling(new RectangleF(r.X * zoom - 2, r.Y * zoom - scroll.Value - 2,
                    r.Width * zoom + 4, r.Height * zoom + 4)));
            }
        };
        FormClosed += (_, _) => wheelTimer.Dispose();
    }

    void RefreshWheelCategory()
    {
        if (wheelCategory == d.Category)
            return;
        var bosses = d.Bosses.Where(b => Design.S(b, "name") is not ("Forest Follies" or "Mausoleum")).ToArray();
        var slots = bosses.Select((boss, i) =>
        {
            string name = Design.S(boss, "name");
            double angle = ((i + .5) / bosses.Length * 2 - .5) * Math.PI;
            return new WheelSlot(name, Design.C(Design.S(boss, "background")), d.Portrait(name),
                Math.Cos(angle), Math.Sin(angle));
        }).ToArray();
        wheelTimer.Stop();
        wheelSlots = slots;
        wheelCategory = d.Category;
        wheelPick = -1;
        wheelAngle = 0;
    }

    void SpinWheel()
    {
        if (wheelTimer.Enabled || wheelSlots.Length == 0)
            return;
        wheelPick = Random.Shared.Next(wheelSlots.Length);
        // Segment zero starts at the pointer at twelve o'clock.
        double landing = 360 - (wheelPick + .5) * 360 / wheelSlots.Length;
        wheelFrom = wheelAngle;
        wheelTo = wheelFrom + 720 + (landing - wheelFrom + 360) % 360;
        spinStart = Clock;
        wheelTimer.Start();
        Invalidate();
    }

    void Fun(Graphics g, float x, float y, float w)
    {
        float width = Math.Min(w, 830), left = x + (w - width) / 2;
        void TabIcon(bool piano, float offset)
        {
            var rect = new RectangleF(left + width / 2 + offset, y, 38, 32);
            void Draw(Graphics target, RectangleF area)
            {
                Fill(target, pianoOpen == piano ? d.Selection : d.Deep, area);
                float cx = area.X + area.Width / 2, cy = area.Y + area.Height / 2;
                if (piano)
                {
                    target.FillRectangle(Brushes.Ivory, cx - 12, cy - 8, 24, 16);
                    for (int i = 1; i < 4; i++)
                    {
                        float boundary = cx - 12 + i * 6;
                        target.DrawLine(Pens.Black, boundary, cy - 8, boundary, cy + 8);
                        if (i < 3)
                            target.FillRectangle(Brushes.Black, boundary - 2, cy - 8, 4, 10);
                    }
                }
                else
                {
                    for (int i = 0; i < 6; i++)
                        target.FillPie(i % 2 == 0 ? Brushes.Goldenrod : Brushes.IndianRed, cx - 10, cy - 10, 20, 20, i * 60, 60);
                    target.FillPolygon(Brushes.Ivory, new PointF[] { new(cx - 3, cy - 13), new(cx + 3, cy - 13), new(cx, cy - 6) });
                }
            }
            Draw(g, rect);
            if (pianoOpen == piano)
                return;
            Hit(rect, () => SwitchPiano(piano), piano ? d.T("fun.piano") : d.T("fun.wheel"));
            RegisterButtonArt(Draw);
        }
        TabIcon(false, -40);
        TabIcon(true, 2);
        y += 42;
        if (pianoOpen)
        {
            DrawPiano(g, left, y, width);
            return;
        }
        float size = Math.Min(330, width - 32);
        Box(g, new RectangleF(left, y, width, size + 116), borderWidth: 2, shadow: 4);
        wheelBounds = new RectangleF(left + (width - size) / 2, y + 18, size, size);
        if (!wheelTimer.Enabled)
            PaintWheel(g, inScene: true);
        float spinY = wheelBounds.Bottom + 8;
        Button(g, d.T("fun.spin"), new RectangleF(wheelBounds.X, spinY, size, 34),
            wheelTimer.Enabled ? null : SpinWheel, d.Accent);
        if (wheelPick >= 0 && !wheelTimer.Enabled)
        {
            string boss = wheelSlots[wheelPick].Name;
            Button(g, d.Name(boss), new RectangleF(wheelBounds.X, spinY + 40, size, 34),
                () => OpenBoss(boss), icon: d.Portrait(boss));
        }
        contentHeight = y + size + 122;
    }

    void PaintWheel(Graphics g, bool inScene = false)
    {
        if (wheelSlots.Length == 0)
            return;
        var r = wheelBounds;
        if (!inScene)
            r.Offset(0, -scroll.Value / zoom);
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        var state = g.Save();
        if (!inScene)
            g.ExcludeClip(Rectangle.Ceiling(new RectangleF(watcherScreenBounds.X / zoom, watcherScreenBounds.Y / zoom,
            watcherScreenBounds.Width / zoom, watcherScreenBounds.Height / zoom)));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        // Only the pie angles change. Portraits use the same upright axes as the buttons.
        var disc = RectangleF.Inflate(r, -3, -3);
        float sweep = 360f / wheelSlots.Length;
        for (int i = 0; i < wheelSlots.Length; i++)
        {
            using var brush = new SolidBrush(wheelSlots[i].Color);
            g.FillPie(brush, disc.X, disc.Y, disc.Width, disc.Height, (float)wheelAngle - 90 + i * sweep, sweep);
        }
        using var rim = new Pen(Color.FromArgb(245, 212, 145), 3);
        g.DrawEllipse(rim, disc);
        float orbit = r.Width * 198 / 512, iconSize = r.Width * 48 / 512;
        var (sin, cos) = Math.SinCos(wheelAngle * Math.PI / 180);
        foreach (var slot in wheelSlots)
        {
            float x = cx + orbit * (float)(slot.X * cos - slot.Y * sin) - iconSize / 2;
            float y = cy + orbit * (float)(slot.X * sin + slot.Y * cos) - iconSize / 2;
            ImageAt(g, slot.Portrait, new RectangleF(x, y, iconSize, iconSize));
        }
        using var gold = new SolidBrush(Design.C("#f2cd80"));
        using var dark = new SolidBrush(Design.C("#35253a"));
        g.FillEllipse(dark, cx - 19, cy - 19, 38, 38);
        g.FillEllipse(gold, cx - 11, cy - 11, 22, 22);
        PointF[] pointer = { new(cx - 11, r.Top - 5), new(cx + 11, r.Top - 5), new(cx, r.Top + 15) };
        g.FillPolygon(gold, pointer);
        using var outline = new Pen(dark.Color, 2);
        g.DrawPolygon(outline, pointer);
        g.Restore(state);
    }
}
