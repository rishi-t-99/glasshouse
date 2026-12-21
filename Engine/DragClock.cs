using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

// A single producer while the pointer is captured. Sample the latest pointer on
// the UI thread, so a delayed message never replays a queue of stale positions.
public sealed class DragClock:IDisposable {
    [DllImport("dwmapi")]static extern int DwmFlush();
    [DllImport("user32",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string name,int mode,[Out,In]byte[] device);
    public static int Rate(Screen screen){
        byte[] data=new byte[220];data[68]=220; // DEVMODEW.dmSize
        int hz=EnumDisplaySettings(screen.DeviceName,-1,data)?BitConverter.ToInt32(data,184):0;
        return hz>=24 && hz<=500?hz:60;
    }
    readonly Control owner;
    readonly MethodInvoker deliver;
    readonly int cap;
    volatile int hz;
    volatile bool stopped;
    int pending;
    public DragClock(Control control,Action render,int refresh,int limit){
        owner=control;hz=refresh;cap=limit;
        deliver=delegate{Interlocked.Exchange(ref pending,0);if(!stopped)render();};
        new Thread(Run){IsBackground=true,Name="Glasshouse drag frames"}.Start();
    }
    public void SetRate(int refresh){hz=refresh;}
    void Run(){
        long last=Stopwatch.GetTimestamp();
        double due=last;
        while(!stopped){
            int hr=DwmFlush();
            long stamp=Stopwatch.GetTimestamp();
            int refresh=hz;
            // Keep the UI responsive even on a remote desktop with no DWM clock.
            if(hr!=0 || stamp-last<Stopwatch.Frequency/1500){
                Thread.Sleep(Math.Max(1,1000/refresh));
                stamp=Stopwatch.GetTimestamp();
            }
            last=stamp;
            if(stopped)break;
            int target=DisplayFrames.Target(cap,refresh);
            if(target<refresh){
                if(stamp<due)continue;
                double period=(double)Stopwatch.Frequency/target;
                due=due<stamp-period?stamp+period:due+period;
            }
            if(Interlocked.Exchange(ref pending,1)!=0)continue;
            try{owner.BeginInvoke(deliver);}
            catch(InvalidOperationException){break;}
        }
    }
    public void Dispose(){stopped=true;}
}
}