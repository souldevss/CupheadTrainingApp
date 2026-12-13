using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace CupheadTrainingApp.Native;

// The small interop surface below follows Microsoft's d2d1.h vtables. All COM
// objects and HWND presentation stay on the UI thread; no GPU readback is used.
internal sealed unsafe class Direct2DRenderer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct SizeU
    {
        internal uint W, H; internal SizeU(int w, int h)
        {
            W = (uint)w;
            H = (uint)h;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PixelFormat
    {
        internal uint Format, Alpha; internal PixelFormat(uint alpha)
        {
            Format = 87;
            Alpha = alpha;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct TargetProperties
    {
        internal uint Type; internal PixelFormat Format; internal float DpiX, DpiY; internal uint Usage, Level;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct HwndProperties
    {
        internal nint Hwnd; internal SizeU Size; internal uint Options;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapProperties
    {
        internal PixelFormat Format; internal float DpiX, DpiY;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Matrix
    {
        internal float A, B, C, D, X, Y; internal static Matrix Identity => new() { A = 1, D = 1 };
    }
    [StructLayout(LayoutKind.Sequential)]
    struct RectF
    {
        internal float L, T, R, B; internal RectF(RectangleF r)
        {
            L = r.Left;
            T = r.Top;
            R = r.Right;
            B = r.Bottom;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct RectU
    {
        internal uint L, T, R, B; internal RectU(Rectangle r)
        {
            L = (uint)r.Left;
            T = (uint)r.Top;
            R = (uint)r.Right;
            B = (uint)r.Bottom;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ColorF
    {
        internal float R, G, B, A; internal ColorF(Color c)
        {
            R = c.R / 255f;
            G = c.G / 255f;
            B = c.B / 255f;
            A = c.A / 255f;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct StrokeProperties
    {
        internal uint Start, End, DashCap, Join; internal float Miter; internal uint DashStyle; internal float DashOffset;
    }
    nint factory, target, background, overlay, brush, roundStyle, averageStyle, deathStyle, targetWindow;
    Size size; object geometryKey; readonly List<(nint Path, Color Color, float Width, nint Style)> paths = new();
    internal int Presents
    {
        get; private set;
    }
    internal bool Hardware => target != 0;
    static void** V(nint instance) => (void**)*(nint*)instance;
    static void Check(int hr)
    {
        if (hr < 0)
            Marshal.ThrowExceptionForHR(hr);
    }
    static void Release(ref nint value)
    {
        if (value == 0)
            return;
        ((delegate* unmanaged[Stdcall]<nint, uint>)V(value)[2])(value);
        value = 0;
    }
    [DllImport("d2d1.dll", ExactSpelling = true)] static extern int D2D1CreateFactory(uint type, in Guid iid, nint options, out nint factory);

    internal Direct2DRenderer()
    {
        Check(D2D1CreateFactory(0, new Guid("06152247-6f50-465a-9245-118bfd3b6007"), 0, out factory));
        try
        {
            roundStyle = CreateStyle(false, false);
            averageStyle = CreateStyle(true, false);
            deathStyle = CreateStyle(false, true);
        }
        catch { Dispose(); throw; }
    }
    nint CreateStyle(bool average, bool death)
    {
        var properties = new StrokeProperties { Start = death ? 0u : 2u, End = death ? 0u : 2u, Join = 2, Miter = 10, DashStyle = average || death ? 5u : 0 };
        float* dashes = stackalloc float[2];
        dashes[0] = death ? 7f / 2.2f : 3;
        dashes[1] = death ? 4f / 2.2f : 1;
        nint result;
        Check(((delegate* unmanaged[Stdcall]<nint, StrokeProperties*, float*, uint, nint*, int>)V(factory)[11])(factory, &properties, average || death ? dashes : null, average || death ? 2u : 0, &result));
        return result;
    }
    void EnsureTarget(nint hwnd, Size desired)
    {
        if (target != 0 && targetWindow != hwnd)
            DiscardTarget();
        if (target != 0 && desired == size)
            return;
        if (target != 0)
        {
            var pixels = new SizeU(desired.Width, desired.Height);
            Check(((delegate* unmanaged[Stdcall]<nint, SizeU*, int>)V(target)[58])(target, &pixels));
            Release(ref background);
            Release(ref overlay);
            size = desired;
            return;
        }
        // Explicit HARDWARE prevents silently benchmarking a software/WARP target.
        var properties = new TargetProperties { Type = 2, Format = new PixelFormat(3), DpiX = 96, DpiY = 96 };
        var window = new HwndProperties { Hwnd = hwnd, Size = new SizeU(desired.Width, desired.Height), Options = 2 };
        nint created;
        Check(((delegate* unmanaged[Stdcall]<nint, TargetProperties*, HwndProperties*, nint*, int>)V(factory)[14])(factory, &properties, &window, &created));
        target = created;
        targetWindow = hwnd;
        size = desired;
        var color = new ColorF(Color.White);
        nint createdBrush;
        Check(((delegate* unmanaged[Stdcall]<nint, ColorF*, nint, nint*, int>)V(target)[8])(target, &color, 0, &createdBrush));
        brush = createdBrush;
    }
    void Upload(ref nint texture, Bitmap bitmap, Rectangle dirty)
    {
        if (texture != 0 && dirty.IsEmpty)
            return;
        var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            if (data.Stride <= 0)
                throw new NotSupportedException("Direct2D bitmap upload requires a positive stride.");
            if (texture == 0)
            {
                var properties = new BitmapProperties { Format = new PixelFormat(1), DpiX = 96, DpiY = 96 };
                nint created;
                Check(((delegate* unmanaged[Stdcall]<nint, SizeU, nint, uint, BitmapProperties*, nint*, int>)V(target)[4])(target, new SizeU(bitmap.Width, bitmap.Height), data.Scan0, (uint)data.Stride, &properties, &created));
                texture = created;
            }
            else
            {
                var area = Rectangle.Intersect(dirty, new Rectangle(Point.Empty, bitmap.Size));
                if (!area.IsEmpty)
                {
                    var rectangle = new RectU(area);
                    nint pixels = data.Scan0 + area.Y * data.Stride + area.X * 4;
                    Check(((delegate* unmanaged[Stdcall]<nint, RectU*, nint, uint, int>)V(texture)[10])(texture, &rectangle, pixels, (uint)data.Stride));
                }
            }
        }
        finally { bitmap.UnlockBits(data); }
    }
    internal void SetGeometry(object key, IReadOnlyList<(PointF[] Points, Color Color, float Width, bool Average, bool Death)> strokes)
    {
        if (ReferenceEquals(key, geometryKey))
            return;
        ClearGeometry();
        try
        {
            foreach (var stroke in strokes)
            {
                if (stroke.Points.Length < 2)
                    continue;
                nint path = 0, sink = 0;
                try
                {
                    Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)V(factory)[10])(factory, &path));
                    Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)V(path)[17])(path, &sink));
                    ((delegate* unmanaged[Stdcall]<nint, PointF, uint, void>)V(sink)[5])(sink, stroke.Points[0], 1);
                    fixed (PointF* points = stroke.Points)
                        ((delegate* unmanaged[Stdcall]<nint, PointF*, uint, void>)V(sink)[6])(sink, points + 1, (uint)stroke.Points.Length - 1);
                    ((delegate* unmanaged[Stdcall]<nint, uint, void>)V(sink)[8])(sink, 0);
                    Check(((delegate* unmanaged[Stdcall]<nint, int>)V(sink)[9])(sink));
                    paths.Add((path, stroke.Color, stroke.Width, stroke.Death ? deathStyle : stroke.Average ? averageStyle : roundStyle));
                    path = 0;
                }
                finally { Release(ref sink); Release(ref path); }
            }
            geometryKey = key;
        }
        catch { ClearGeometry(); throw; }
    }
    internal bool Render(nint hwnd, Bitmap ui, Bitmap foreground, Rectangle uiDirty, Rectangle overlayDirty, RectangleF clip, float zoom, int scroll)
    {
        EnsureTarget(hwnd, ui.Size);
        Upload(ref background, ui, uiDirty);
        Upload(ref overlay, foreground, overlayDirty);
        var identity = Matrix.Identity;
        var destination = new RectF(new RectangleF(0, 0, ui.Width, ui.Height));
        ((delegate* unmanaged[Stdcall]<nint, void>)V(target)[48])(target);
        ((delegate* unmanaged[Stdcall]<nint, Matrix*, void>)V(target)[30])(target, &identity);
        ((delegate* unmanaged[Stdcall]<nint, nint, RectF*, float, uint, nint, void>)V(target)[26])(target, background, &destination, 1, 0, 0);
        var transform = new Matrix { A = zoom, D = zoom, Y = -scroll };
        ((delegate* unmanaged[Stdcall]<nint, Matrix*, void>)V(target)[30])(target, &transform);
        var clipRect = new RectF(clip);
        ((delegate* unmanaged[Stdcall]<nint, RectF*, uint, void>)V(target)[45])(target, &clipRect, 0);
        foreach (var path in paths)
        {
            var color = new ColorF(path.Color);
            ((delegate* unmanaged[Stdcall]<nint, ColorF*, void>)V(brush)[8])(brush, &color);
            ((delegate* unmanaged[Stdcall]<nint, nint, nint, float, nint, void>)V(target)[22])(target, path.Path, brush, path.Width, path.Style);
        }
        ((delegate* unmanaged[Stdcall]<nint, void>)V(target)[46])(target);
        ((delegate* unmanaged[Stdcall]<nint, Matrix*, void>)V(target)[30])(target, &identity);
        ((delegate* unmanaged[Stdcall]<nint, nint, RectF*, float, uint, nint, void>)V(target)[26])(target, overlay, &destination, 1, 0, 0);
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, nint, int>)V(target)[49])(target, 0, 0);
        if (result == unchecked((int)0x8899000c))
        {
            DiscardTarget();
            return false;
        }
        Check(result);
        Presents++;
        return true;
    }
    void ClearGeometry()
    {
        foreach (var path in paths)
        {
            nint value = path.Path;
            Release(ref value);
        }
        paths.Clear();
        geometryKey = null;
    }
    internal void DiscardTarget()
    {
        Release(ref brush);
        Release(ref background);
        Release(ref overlay);
        Release(ref target);
        targetWindow = 0;
        size = Size.Empty;
    }
    public void Dispose()
    {
        ClearGeometry();
        DiscardTarget();
        Release(ref roundStyle);
        Release(ref averageStyle);
        Release(ref deathStyle);
        Release(ref factory);
    }
}
