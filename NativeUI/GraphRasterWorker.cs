using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    readonly record struct GraphGeometry(RectangleF Clip, float Left, float Right, float Top, float Bottom, double Start, double Span, double Low, double High)
    {
        internal float X(double value) => Left + (float)((value - Start) / Span) * (Right - Left);
        internal float Y(double value) => Bottom - (float)((value - Low) / (High - Low)) * (Bottom - Top);
    }
    sealed record GraphStroke(TrendSample[] Points, Color Color, float Width, bool Average = false, bool Death = false);
    sealed record GraphRasterJob(Bitmap Surface, GraphFrame Frame, RectangleF Bounds, GraphGeometry Geometry, float Zoom, GraphStroke[] Strokes, long Epoch, double Created = 0);

    // This routine receives only immutable geometry/style snapshots. No control,
    // timer, font cache, database, or mutable form state is accessed by the worker.
    static void PaintOverallStroke(Graphics graphics, GraphStroke stroke, GraphGeometry geometry)
    {
        var points = stroke.Death ? stroke.Points : SimplifyStroke(stroke.Points,
            (geometry.Right - geometry.Left) / geometry.Span, (geometry.Bottom - geometry.Top) / (geometry.High - geometry.Low));
        if (points.Length < 2)
            return;
        int first = 0, last = points.Length - 1;
        if (!stroke.Death)
        {
            while (first < last && points[first + 1].X < geometry.Start)
                first++;
            while (last > first && points[last - 1].X > geometry.Start + geometry.Span)
                last--;
        }
        if (last <= first)
            return;
        var vertices = new PointF[last - first + 1];
        for (int i = 0; i < vertices.Length; i++)
        {
            var p = points[first + i];
            vertices[i] = new PointF(geometry.X(p.X), stroke.Death
                ? geometry.Bottom - (float)p.Death / 100 * (geometry.Bottom - geometry.Top) : geometry.Y(p.Time));
        }
        using var pen = new Pen(stroke.Color, stroke.Width) { LineJoin = LineJoin.Round };
        if (stroke.Death)
            pen.DashPattern = new[] { 7f / 2.2f, 4f / 2.2f };
        else
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            if (stroke.Average)
                pen.DashStyle = DashStyle.Dash;
        }
        graphics.DrawLines(pen, vertices);
    }

    sealed class GraphRasterWorker : IDisposable
    {
        readonly object gate = new();
        readonly AutoResetEvent wake = new(false);
        readonly Thread thread;
        readonly Action completed;
        readonly Action<Exception> failed;
        readonly List<Bitmap> surfaces = new();
        GraphRasterJob pending, ready;
        bool stopped, busy, notified;
        long epoch = 1;
        internal long Epoch
        {
            get
            {
                lock (gate)
                    return epoch;
            }
        }
        internal bool IsIdle
        {
            get
            {
                lock (gate)
                    return pending == null && !busy;
            }
        }

        internal GraphRasterWorker(Action completed, Action<Exception> failed = null)
        {
            this.completed = completed;
            this.failed = failed;
            thread = new Thread(Run) { IsBackground = true, Name = "Cuphead graph raster" };
            thread.Start();
        }
        internal Bitmap Acquire(int width, int height)
        {
            lock (gate)
            {
                // Reuse a superseded pending surface before allocating another.
                if (pending != null)
                {
                    RecycleLocked(pending.Surface);
                    pending = null;
                }
                for (int i = surfaces.Count - 1; i >= 0; i--)
                {
                    var surface = surfaces[i];
                    surfaces.RemoveAt(i);
                    if (surface.Width == width && surface.Height == height)
                        return surface;
                    surface.Dispose();
                }
            }
            return new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        }
        internal void Submit(GraphRasterJob job)
        {
            lock (gate)
            {
                if (stopped || job.Epoch != epoch)
                {
                    job.Surface.Dispose();
                    return;
                }
                if (pending != null)
                    RecycleLocked(pending.Surface);
                pending = job;
            }
            wake.Set();
        }
        internal GraphRasterJob TakeCompleted()
        {
            lock (gate)
            {
                var result = ready;
                ready = null;
                notified = false;
                return result;
            }
        }
        internal void Recycle(Bitmap surface)
        {
            if (surface != null)
                lock (gate)
                    RecycleLocked(surface);
        }
        void RecycleLocked(Bitmap surface)
        {
            if (stopped || surfaces.Count >= 3)
                surface.Dispose();
            else
                surfaces.Add(surface);
        }
        internal void Reset()
        {
            lock (gate)
            {
                epoch++;
                notified = false;
                if (pending != null)
                {
                    RecycleLocked(pending.Surface);
                    pending = null;
                }
                if (ready != null)
                {
                    RecycleLocked(ready.Surface);
                    ready = null;
                }
            }
        }
        void Run()
        {
            while (true)
            {
                wake.WaitOne();
                while (true)
                {
                    GraphRasterJob job;
                    lock (gate)
                    {
                        if (stopped)
                            return;
                        job = pending;
                        pending = null;
                        busy = job != null;
                    }
                    if (job == null)
                        break;
                    Exception error = null;
                    try
                    {
                        using (var graphics = Graphics.FromImage(job.Surface))
                        {
                            graphics.SmoothingMode = SmoothingMode.AntiAlias;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.ScaleTransform(job.Zoom, job.Zoom);
                            graphics.TranslateTransform(-job.Bounds.X, -job.Bounds.Y);
                            graphics.SetClip(job.Geometry.Clip);
                            foreach (var stroke in job.Strokes)
                                PaintOverallStroke(graphics, stroke, job.Geometry);
                        }
                    }
                    catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.Runtime.InteropServices.ExternalException) { error = e; }
                    bool publish, notify = false;
                    lock (gate)
                    {
                        busy = false;
                        publish = error == null && !stopped && job.Epoch == epoch;
                        if (publish)
                        {
                            if (ready != null)
                                RecycleLocked(ready.Surface);
                            ready = job;
                            if (!notified)
                            {
                                notified = true;
                                notify = true;
                            }
                        }
                        else
                            RecycleLocked(job.Surface);
                    }
                    if (notify)
                        completed();
                    if (error != null)
                        failed?.Invoke(error);
                }
            }
        }
        public void Dispose()
        {
            lock (gate)
            {
                if (stopped)
                    return;
                stopped = true;
            }
            wake.Set();
            thread.Join();
            lock (gate)
            {
                pending?.Surface.Dispose();
                ready?.Surface.Dispose();
                foreach (var surface in surfaces)
                    surface.Dispose();
                pending = ready = null;
                surfaces.Clear();
            }
            wake.Dispose();
        }
    }
}
