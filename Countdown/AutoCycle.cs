using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Glasshouse.Rendering;

// Deadlines for idle and dwell use the monotonic display clock. Only the
// urgency check depends on wall time, which can jump in either direction.
sealed class CyclePlan {
    internal double Due {get;private set;}
    internal void Reset(Preferences p,double now){Due=now+60000.0*p.IdleMinutes;}
    internal void Advanced(Preferences p,double now,int index){
        if(p.ReturnFirst && index==0)Reset(p,now);
        else Due=now+1000.0*p.SwitchSeconds;
    }
    internal int Wait(Preferences p,Settings data,double now,long utc,bool blocked){
        if(blocked || !p.AutoCycle || p.Reduced || data.items.Count<2)return -1;
        double wait=Due-now;
        long left=data.Current().Left(utc);
        if(p.PinUrgent && left>0 && left<=Countdown.Day)wait=Math.Max(wait,left);
        return (int)Math.Max(0,Math.Ceiling(wait));
    }
}

sealed partial class Widget {
    readonly Timer cycleTimer=new Timer();
    readonly CyclePlan cycle=new CyclePlan();
    [DllImport("user32")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32")]static extern IntPtr GetShellWindow();
    [DllImport("user32")]static extern bool GetWindowRect(IntPtr h,out NativeBounds bounds);
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);
    [StructLayout(LayoutKind.Sequential)]struct NativeBounds {public int Left,Top,Right,Bottom;}
    bool Covered(){
        int cloaked;
        if(DwmGetWindowAttribute(Handle,14,out cloaked,4)==0 && cloaked!=0)return true;
        var window=GetForegroundWindow();
        if(window==IntPtr.Zero || window==Handle || window==GetShellWindow())return false;
        NativeBounds b;
        if(!GetWindowRect(window,out b))return false;
        var r=Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom);
        if(!r.Contains(Screen.FromControl(this).Bounds))return false;
        var name=new StringBuilder(64);GetClassName(window,name,name.Capacity);
        return name.ToString()!="WorkerW" && name.ToString()!="Progman";
    }
    bool CycleBlocked {
        get{return !ready || closing || !Visible || WindowState==FormWindowState.Minimized ||
            !animateEnabled || hover || dragging || menu!=null || editor!=null || sizeAnchor.HasValue;}
    }
    void RestartCycle(){
        if(!ready || closing)return;
        cycle.Reset(prefs,Clock);
        ScheduleCycle(false);
    }
    void ScheduleCycle(bool wake){
        cycleTimer.Stop();
        int wait=cycle.Wait(prefs,state,Clock,Countdown.Now,CycleBlocked);
        if(wait<0)return;
        if(wait==0 && wake){
            AdvanceCycle(Desktop.Animations,Covered());
            return;
        }
        cycleTimer.Interval=Math.Max(1,wait);cycleTimer.Start();
    }
    void AdvanceCycle(bool motion,bool covered){
        if(!motion){MotionPreference(false);return;}
        if(covered || pages.Active){
            cycleTimer.Interval=prefs.SwitchSeconds*1000;
            cycleTimer.Start();
            return;
        }
        Navigate(1,false);
        cycle.Advanced(prefs,Clock,state.index);
        ScheduleCycle(false);
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);RestartCycle();
    }
    protected override void OnMouseEnter(EventArgs e){
        base.OnMouseEnter(e);
        EnterCountdown();
    }
    void EnterCountdown(){
        if(ready && !closing && !hover){
            hover=true;cycleTimer.Stop();
            if(prefs.Marquee==1)titleAt=Clock;
            ClearPages();Redraw(false);
        }
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        RestartCycle();base.OnMouseWheel(e);
    }
    protected override void OnResize(EventArgs e){
        base.OnResize(e);RestartCycle();
    }
    List<MenuEntry> CycleMenu(){
        var list=new List<MenuEntry>{
            shell.Switch("Auto cycle",delegate{return prefs.AutoCycle;},delegate(ref Preferences p){p.AutoCycle=!p.AutoCycle;}),
            new MenuEntry{Title="Start after",Kind=MenuKind.Caption}
        };
        foreach(int minutes in Preferences.IdleChoices){
            int choice=minutes;
            list.Add(shell.Choice(choice+(choice==1?" minute":" minutes"),delegate{return prefs.IdleMinutes==choice;},
                delegate(ref Preferences p){p.IdleMinutes=choice;}));
        }
        list.Add(new MenuEntry{Title="Switch every",Kind=MenuKind.Caption});
        foreach(int seconds in Preferences.SwitchChoices){
            int choice=seconds;
            list.Add(shell.Choice(choice+" seconds",delegate{return prefs.SwitchSeconds==choice;},
                delegate(ref Preferences p){p.SwitchSeconds=choice;}));
        }
        list.Add(new MenuEntry());
        list.Add(shell.Switch("Return to first after each loop",delegate{return prefs.ReturnFirst;},
            delegate(ref Preferences p){p.ReturnFirst=!p.ReturnFirst;}));
        list.Add(shell.Switch("Stay on events due within 24 hours",delegate{return prefs.PinUrgent;},
            delegate(ref Preferences p){p.PinUrgent=!p.PinUrgent;}));
        return list;
    }
}
