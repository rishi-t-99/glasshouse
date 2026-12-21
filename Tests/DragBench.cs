using Glasshouse.Rendering;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

sealed partial class Widget {
    static void LogDrag(string s){File.AppendAllText("drag.txt",s+Environment.NewLine);}
    static void Memory(string label){
        var p=Process.GetCurrentProcess();p.Refresh();
        LogDrag(String.Format("{0}: {1:F2} MiB working set, {2:F2} MiB private",label,p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0));
    }
    static double Triangle(double t){return 1-Math.Abs(t%2-1);}
    Point Track(double elapsed,int speed){
        int span=Screen.PrimaryScreen.WorkingArea.Width-Width-80;
        return new Point(40+(int)(Triangle(elapsed*speed/span)*span),60+(int)(Triangle(elapsed*speed/700)*175));
    }
    void Play(int rate,int speed){
        var sw=new Stopwatch();
        var times=new System.Collections.Generic.List<double>();
        int misses=0,ticks=0;
        int blurs=frost.Blurs,reads=frost.Captures;
        dragProbe=delegate{ticks++;return Track(sw.Elapsed.TotalSeconds,speed);};
        recordDrag=delegate(double cost){
            if(Location!=glassAt || PointToScreen(Point.Empty)!=glassAt){
                if(misses==0)LogDrag("Native "+PointToScreen(Point.Empty)+" managed "+Location+" glass "+glassAt);
                misses++;
            }
            times.Add(cost);
        };
        Location=Track(0,speed);Rebuild();
        sw.Start();
        int cap=Desktop.Limit;
        Desktop.Limit=rate==DragClock.Rate(Screen.PrimaryScreen)?0:rate;
        BeginMove(Point.Empty);
        AwaitChange(delegate{return sw.Elapsed.TotalSeconds>=3;},"drag");
        double secs=sw.Elapsed.TotalSeconds;
        int callbacks=ticks;
        recordDrag=null;EndMove();dragProbe=null;Desktop.Limit=cap;
        int expected=(int)Math.Round(secs*Math.Min(rate,DragClock.Rate(Screen.PrimaryScreen)));
        double work=0;foreach(double t in times)work+=t;
        times.Sort();
        LogDrag(String.Format("{0}Hz {1}px/s: {2:F2}s {3} frames {4:F2} fps {5}/{6} missed, {7:F2}ms work, {8:F2}ms interval, p95 {9:F2} ms, {10} misaligned, {11} reblurs, {12} reloads, {13} unchanged positions",
            rate,speed,secs,times.Count,times.Count/secs,Math.Max(0,expected-callbacks),expected,work/Math.Max(1,times.Count),secs*1000/Math.Max(1,times.Count),
            times[(int)(times.Count*.95)],misses,frost.Blurs-blurs,frost.Captures-reads,callbacks-times.Count));
        VerifyMotion(misses==0 && frost.Blurs==blurs && frost.Captures==reads,"position or cache changed");
    }
    internal static void BenchDrag(){
        File.WriteAllText("drag.txt","");
        using(var fonts=new TypeKit())
        using(var w=new Widget(Settings.Sample(),null,fonts,true)){
            w.Shown+=delegate{w.BeginInvoke((MethodInvoker)delegate{
                try{
                    LogDrag("Displays "+Screen.AllScreens.Length+" primary "+Screen.PrimaryScreen.Bounds+" Hz "+DragClock.Rate(Screen.PrimaryScreen)+" size "+w.Size);
                    w.hover=true;w.Redraw(false);
                    Memory("Rest");
                    foreach(int rate in new[]{30,60,Math.Min(90,DragClock.Rate(Screen.PrimaryScreen)),DragClock.Rate(Screen.PrimaryScreen)})
                        foreach(int speed in new[]{220,1950})w.Play(rate,speed);
                    Memory("End");
                    w.Play(DragClock.Rate(Screen.PrimaryScreen),110);
                }catch(Exception ex){LogDrag(ex.ToString());throw;}
                w.Close();
            });};
            Application.Run(w);
        }
    }
}