using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace CupheadTrainingApp.Native;

// One sleeping deadline thread, armed only after a coalesced paint request.
// It posts an invalidation; it never draws, accesses controls, or spins.
internal sealed class PresentationClock : IDisposable
{
    readonly AutoResetEvent wake = new(false); readonly object gate = new(); readonly Thread thread;
    readonly SafeWaitHandle timer; readonly Action tick; bool stopped, pending; double deadline;
    internal PresentationClock(Action tick)
    {
        this.tick = tick;
        timer = CreateWaitableTimerEx(IntPtr.Zero, null, 2, 0x1F0003);
        if (timer.IsInvalid)
        {
            timer.Dispose();
            timer = CreateWaitableTimerEx(IntPtr.Zero, null, 0, 0x1F0003);
        }
        if (timer.IsInvalid)
        {
            timer.Dispose();
            wake.Dispose();
            throw new System.ComponentModel.Win32Exception();
        }
        thread = new Thread(Run) { IsBackground = true, Name = "Cuphead presentation deadline" };
        thread.Start();
    }
    internal void Request(double at)
    {
        lock (gate)
        {
            if (stopped || pending)
                return;
            pending = true;
            deadline = at;
        }
        wake.Set();
    }
    void Run()
    {
        while (true)
        {
            wake.WaitOne();
            double at;
            lock (gate)
            {
                if (stopped)
                    return;
                at = deadline;
            }
            double remaining = at - Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            if (remaining > 0)
            {
                long due = -Math.Max(1, (long)(remaining * 10000000));
                if (SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                    WaitForSingleObject(timer, 100);
            }
            lock (gate)
            {
                pending = false;
                if (stopped)
                    return;
            }
            tick();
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
        timer.Dispose();
        wake.Dispose();
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes, string name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, IntPtr routine, IntPtr arg, bool resume);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(SafeWaitHandle timer, uint timeout);
}

internal static class DisplayRefresh
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        public ushort Spec, Driver, Size, Extra; public uint Fields; public int X, Y; public uint Orientation, Fixed;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form;
        public ushort LogPixels; public uint Bits, Width, Height, Flags, Frequency, ICMMethod, ICMIntent, Media, Dither, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)][return: MarshalAs(UnmanagedType.Bool)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode settings);
    internal static int Read(string device)
    {
        var settings = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
        if (!EnumDisplaySettings(device, -1, ref settings) || settings.Frequency < 30 || settings.Frequency > 360)
            return 60;
        return settings.Frequency == 59 ? 60 : (int)settings.Frequency;
    }
}
