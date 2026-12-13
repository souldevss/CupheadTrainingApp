namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    // Preserve the logical curve for exact retargeting and hovering; omit only
    // stroke vertices whose maximum screen-space error is within 1.5 logical pixels.
    static TrendSample[] SimplifyStroke(TrendSample[] points, double sx, double sy)
    {
        if (points.Length < 4)
            return points;
        var keep = new bool[points.Length];
        keep[0] = keep[^1] = true;
        var work = new Stack<(int Start, int End)>();
        work.Push((0, points.Length - 1));
        while (work.TryPop(out var range))
        {
            var a = points[range.Start];
            var b = points[range.End];
            double dx = (b.X - a.X) * sx, dy = (b.Time - a.Time) * sy, length = dx * dx + dy * dy, max = 1.5 * 1.5;
            int selected = -1;
            for (int i = range.Start + 1; i < range.End; i++)
            {
                double px = (points[i].X - a.X) * sx, py = (points[i].Time - a.Time) * sy, t = length > 0 ? Math.Clamp((px * dx + py * dy) / length, 0, 1) : 0, ex = px - t * dx, ey = py - t * dy, error = ex * ex + ey * ey;
                if (error > max)
                {
                    max = error;
                    selected = i;
                }
            }
            if (selected >= 0)
            {
                keep[selected] = true;
                work.Push((range.Start, selected));
                work.Push((selected, range.End));
            }
        }
        return points.Where((_, i) => keep[i]).ToArray();
    }
}
