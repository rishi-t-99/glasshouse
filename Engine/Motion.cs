using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

public static class VerticalRoll {
    public const double Duration=390;
    public static double At(double elapsed){
        double t=elapsed/Duration;
        if(t>=1)return 1;
        if(t<=0)return 0;
        return 1-Math.Exp(-5.9*t)*(Math.Cos(6.3*t)+5.9/6.3*Math.Sin(6.3*t))*(1-t*t);
    }
}

// One outstanding request at most. Wait for the compositor away from the UI
// thread, then post one presentation. No polling or timer resolution changes.
public sealed class DisplayFrames {
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    public const int Pulse=0x8144;
    readonly Control owner;
    readonly Action callback;
    bool pending;
    long next;
    int lastLimit=-1;
    public static int Target(int cap,int hz){return cap>0?Math.Min(cap,hz):hz;}
    public DisplayFrames(Control control,Action present){owner=control;callback=present;}
    public void Request(){
        if(pending)return;
        pending=true;
        var handle=owner.Handle;
        long now=Stopwatch.GetTimestamp();
        int limit=Desktop.Limit;
        // Uncapped presentation uses exactly one compositor wait per frame.
        // For lower caps keep a phase deadline across fractional refresh ratios.
        if(lastLimit!=limit){next=0;lastLimit=limit;}
        long period=limit==0?0:Stopwatch.Frequency/limit;
        next=next==0 || next<now-period ? now+period : next+period;
        long due=next;
        ThreadPool.QueueUserWorkItem(delegate{
            long before=Stopwatch.GetTimestamp();
            while(true){
                int hr=DwmFlush();
                long stamp=Stopwatch.GetTimestamp();
                if(hr!=0 || stamp-before<Stopwatch.Frequency/2000){
                    Thread.Sleep(limit==0?8:Math.Max(1,(int)((due-stamp)*1000/Stopwatch.Frequency)));
                    break;
                }
                if(stamp>=due-Stopwatch.Frequency/1600)break;
                before=stamp;
            }
            PostMessage(handle,Pulse,IntPtr.Zero,IntPtr.Zero);
        });
    }
    public void Dispatch(){if(pending){pending=false;callback();}}
    public void Reset(){next=0;}
}

// Logical pages are unwrapped. At the ends of the list only page lookup wraps,
// so reversing direction or clicking past the last event cannot jump the track.
public sealed class PageMotion {
    public const double Duration=550;
    readonly double width;
    public PageMotion(double pageWidth){
        if(pageWidth<=0)throw new ArgumentOutOfRangeException("pageWidth");
        width=pageWidth;
    }
    public int Target{get;private set;}
    public bool Active{get;private set;}
    double start,origin,tangent,compression,carry;
    static double Unit(double t){return Math.Max(0,Math.Min(1,t));}
    static double Smooth(double t){return t*t*(3-2*t);}
    double Phase(double ms){return Unit((ms-start)/Duration);}
    // One continuous trajectory. The first arc accelerates gradually and meets
    // the rebound at zero velocity. The two extrema are in logical pixels,
    // independent of how many events a burst of clicks traverses.
    public static float Spring(float phase){
        // Normalized trajectory for a short reveal that can reverse in place.
        return (float)Travel(phase,8.0/336);
    }
    static double Travel(double t,double peak){
        if(t<.72){
            double x=t/.72;
            return (1+peak)*x*x*(1.15+x*(1.7-1.85*x));
        }
        return 1+peak*(t<.89?1-1.15*Smooth((t-.72)/.17):-.15*(1-Smooth((t-.89)/.11)));
    }
    public double At(double ms){
        if(!Active)return Target;
        double t=Phase(ms),delta=Target-origin;
        double u=Math.Max(0,1-t/.72);
        return origin+(delta==0?0:delta*Travel(t,8/(width*Math.Abs(delta))))+tangent*t*u*u*u;
    }
    public float Zoom(double ms){return 1-.04f*(float)Press(ms);}
    public float GlassZoom(double ms){return 1-.015f*(float)Press(ms);}
    public double Press(double ms){
        if(!Active)return 0;
        double t=Phase(ms);
        if(t>=.21)return 1-Smooth((t-.21)/.79);
        double x=t/.21,u=1-x;
        return Unit(compression+(1-compression)*Smooth(x)+carry*t*u*u);
    }
    public void Step(int dir,double ms){
        double current=At(ms),size=Press(ms);
        double velocity=Active?(At(ms+.25)-At(ms-.25))*2*Duration:0;
        carry=Active?(Press(ms+.25)-Press(ms-.25))*2*Duration:0;
        compression=size;tangent=velocity;
        origin=current;start=ms;Target+=dir;Active=true;
    }
    public bool Finished(double ms){return ms-start>=Duration;}
    public void Reset(){Target=0;origin=tangent=0;Active=false;}
}
}
