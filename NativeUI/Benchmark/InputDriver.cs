using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace CupheadTrainingApp.Benchmark;
// Model high-frequency mouse/slider input independently of WinForms animation timers.
// At most one unserviced input is queued, so a slow renderer cannot accumulate work.
internal sealed class InputDriver : IDisposable
{
    readonly SafeWaitHandle timer;readonly Task thread;volatile bool stopped;int queued;
    internal InputDriver(Form form,Action input)
    {
        timer=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x1F0003);
        if(timer.IsInvalid)throw new System.ComponentModel.Win32Exception();
        long due=-10000;if(!SetWaitableTimer(timer,ref due,16,IntPtr.Zero,IntPtr.Zero,false))throw new System.ComponentModel.Win32Exception();
        thread=Task.Factory.StartNew(()=>{while(!stopped){if(WaitForSingleObject(timer,100)!=0)continue;if(stopped)break;if(Interlocked.CompareExchange(ref queued,1,0)!=0)continue;form.BeginInvoke(()=>{try{if(!stopped)input();}finally{Volatile.Write(ref queued,0);}});}},TaskCreationOptions.LongRunning);
    }
    public void Dispose(){if(stopped)return;stopped=true;thread.GetAwaiter().GetResult();timer.Dispose();}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeWaitHandle CreateWaitableTimerEx(IntPtr attributes,string name,uint flags,uint access);
    [DllImport("kernel32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int period,IntPtr routine,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(SafeWaitHandle handle,uint milliseconds);
}
