using Glasshouse.Rendering;
using System.Drawing.Imaging;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static class Tests {
    static void Check(bool ok,string what){if(!ok)throw new InvalidOperationException("Check failed: "+what);}
    static void Log(string message){File.AppendAllText("metrics.txt",message+Environment.NewLine);}
    internal static void CompareFrames(TypeKit fonts){
        var s=Settings.Sample();
        var e=s.Current();e.detail=true;
        long now=Countdown.Now;
        e.target=now+12*Countdown.Day+55000;
        foreach(float dpi in new[]{1f,1.25f,1.5f,1.75f,2f})
        foreach(float factor in new[]{.75f,1f,1.13f,1.5f})using(var face=new Face(fonts,dpi*factor)){
            float scale=dpi*factor;
            face.Glass(null,Rectangle.Empty,Point.Empty,e);
            face.Draw(s,now,false);
            face.Second(e,now+1000);
            using(var patch=face.Frame.Clone(face.SecondClip,face.Frame.PixelFormat)){
                face.Draw(s,now+1000,false);
                int errors=0;
                for(int x=0;x<patch.Width;x++)for(int y=0;y<patch.Height;y++)
                    if(patch.GetPixel(x,y)!=face.Frame.GetPixel(x+face.SecondClip.Left,y+face.SecondClip.Top))errors++;
                Check(errors==0,"Seconds patch differs by "+errors+" pixels at "+scale);
            }
        }
        Log("Seconds patch matches full render at 20 combinations of display and widget scales");
    }
    static Bitmap Solid(int w,int h,Color color){
        var b=new Bitmap(w,h);
        using(var g=Graphics.FromImage(b))g.Clear(color);
        return b;
    }
    internal static void CheckGlass(TypeKit fonts){
        var clear=new GlassStyle(false,0);var tinted=new GlassStyle(true,100);
        Check(clear.Radius==12 && GlassStyle.Default.Radius==24 && tinted.Radius==32,"blur endpoints");
        Check(Math.Abs(clear.Tint-.10)<.0001 && Math.Abs(tinted.Tint-.75)<.0001,"tint endpoints");
        float nx,ny;
        Check(Lens.Distance(4,80,Face.W,Face.H,31,out nx,out ny)==4 && nx==-1 && ny==0,"left normal");
        Check(Lens.Distance(332,80,Face.W,Face.H,31,out nx,out ny)==4 && nx==1 && ny==0,"right normal");
        Check(Lens.Distance(168,4,Face.W,Face.H,31,out nx,out ny)==4 && nx==0 && ny==-1,"top normal");
        Check(Lens.Distance(168,156,Face.W,Face.H,31,out nx,out ny)==4 && nx==0 && ny==1,"bottom normal");
        Lens.Distance(10,10,Face.W,Face.H,31,out nx,out ny);
        Check(Math.Abs(nx-ny)<.001 && Math.Abs(nx*nx+ny*ny-1)<.001,"normalized corner");
        var left=new Rectangle(-512,0,512,320);
        var right=new Rectangle(0,0,512,320);
        using(var f=new Frost())
        using(var face=new Face(fonts,1)){
            f.SetTestScreen(left,Solid(512,320,Color.FromArgb(160,44,38)));
            f.SetTestScreen(right,Solid(512,320,Color.FromArgb(27,61,180)));
            var r=left.Location;
            r.Offset(-10,-10);
            face.Glass(f,left,r,null,clear);
            Color red=face.Back.GetPixel(186,90);
            Check(red.R>red.B+60 && red.A==255,"negative-origin display");
            Check(face.Back.GetPixel(0,0).A==0 && face.Back.GetPixel(180,171).A>0,"corners and shadow");
            face.Glass(f,right,new Point(145,70),null,clear);
            Color blue=face.Back.GetPixel(186,90);
            Check(blue.B>blue.R+60,"separate wallpapers");
            face.Glass(f,left,r,null,clear);
            Check(f.Captures==2 && face.Back.GetPixel(186,90)==red,"reuse first crop");
            int passes=face.GlassPasses;
            face.Glass(f,left,r,null,new GlassStyle(true,0));
            Check(face.GlassPasses==passes && face.Back.GetPixel(186,90).G>red.G+60,"light mode");
            face.Glass(f,left,r,null,tinted);
            Check(face.GlassPasses==passes+1 && f.Captures==2,"reuse crop for new blur");
            face.Glass(f,left,new Point(-460,66),null,clear);
            Check(f.Captures==2,"no wallpaper decode after a move");
            f.Warm(clear.Radius,1);
            int total=f.Blurs;
            for(int x=-320;x<0;x+=7){
                face.Glass(f,x< -178?left:right,new Point(x,45),null,clear);
                if(x<=-50 && x>=-295){
                    var first=face.Back.GetPixel(35,90);var last=face.Back.GetPixel(319,90);
                    Check(first.R>first.B+60 && last.B>last.R+60,"straddling wallpapers "+x);
                }
            }
            Check(f.Blurs==total && f.Captures==2,"crossing monitors uses only cached pixels");
            var checker=Solid(512,320,Color.White);
            using(var g=Graphics.FromImage(checker)){
                for(int x=0;x<512;x+=4)g.FillRectangle(Brushes.Black,x,0,2,320);
            }
            f.SetTestMap(checker);
            face.Glass(f,right,new Point(77,60),null,GlassStyle.Default);
            int min=255,max=0;
            for(int x=40;x<305;x++){
                int v=face.Back.GetPixel(x,90).R; min=Math.Min(min,v);max=Math.Max(max,v);
            }
            Check(max-min<12 && min>20 && max<115,"busy wallpaper diffusion and dark contrast");
            face.Glass(f,right,new Point(77,60),null,new GlassStyle(true,60));
            Check(face.Back.GetPixel(143,90).R>150,"light contrast");
        }
        using(var source=Solid(40,20,Color.Red))
        using(var target=Solid(100,100,Color.Black))
        using(var g=Graphics.FromImage(target)){
            Rectangle dest=new Rectangle(0,0,100,100);
            foreach(Frost.Fit mode in Enum.GetValues(typeof(Frost.Fit))){
                g.Clear(Color.Black);
                Frost.Paint(g,source,mode,dest,dest);
                Check(target.GetPixel(50,50).R>245,"centre pixel "+mode);
                bool letterbox=mode==Frost.Fit.Fit || mode==Frost.Fit.Center;
                Check((target.GetPixel(5,5).R<5)==letterbox,"edge pixel "+mode);
            }
        }
        Log("Direct2D, contrast, glass endpoints, six wallpaper modes, simulated displays and crop reuse passed");
    }
    public static void Run(string data){
        File.WriteAllText("metrics.txt","Starting tests\r\n");
        var day=Countdown.Day;
        long now=Countdown.Now;
        var c=new Countdown{title="Live",start=now-day,target=now+day};
        Check(c.Next(now)==day&&c.Days(now)==1,"day rollover");
        Check(c.Next(now-5)==5&&c.Days(now-5)==2,"fractional days");
        c.detail=true;
        Check(c.Next(now)==1000&&c.Next(now-1)==1,"second boundaries");
        Check(c.Next(c.target)==0&&c.Progress(c.target)==1&&c.Progress(now)==.5,"end and progress");
        DateTime jan=new DateTime(2028,1,31);
        Check(Countdown.Estimate("months",0,0,1,jan)==new DateTime(2028,2,29,12,0,0),"month clamp");
        Check(Countdown.Estimate("summer",0,0,0,new DateTime(2027,6,1)).Year==2028,"summer");
        var existing=new Store(data).Load();
        Log("Existing events parsed read-only: "+existing.items.Count);
        var copy=new Store(Path.Combine(Environment.CurrentDirectory,"test-state.json"));
        copy.Load();var state=Settings.Sample();
        c.target=Countdown.Epoch(new DateTime(2027,1,15,12,0,0));c.note="One process";c.kind="mid";c.label="Mid January 2027";
        state.items.Add(c);
        copy.Save(state);state=copy.Load();
        Check(state.items[1].target==c.target && state.items[1].detail,"storage");
        state.Step(-1);Check(state.index==1,"pagination");state.Step(1);
        state.items[0].target=now+day*8+2700000;
        Log("Model checks passed");
        using(var fonts=new TypeKit())
        using(var w=new Widget(state,copy,fonts,true))
        using(var t=new Timer()){
            int phase=0,draws=0,frames=0,passes=0,crops=0;
            var process=Process.GetCurrentProcess();
            var clock=new Stopwatch();TimeSpan cpu=TimeSpan.Zero;
            Action start=delegate{draws=w.Draws;frames=w.Frames;passes=w.GlassPasses;crops=w.CropCount;process.Refresh();cpu=process.TotalProcessorTime;clock.Restart();t.Interval=phase==1?10100:20100;};
            Action<string> end=delegate(string label){
                double dt=clock.Elapsed.TotalMilliseconds;
                process.Refresh();double used=(process.TotalProcessorTime-cpu).TotalMilliseconds;
                process.Refresh();
                Log(String.Format("{0}: {1:F0} ms elapsed, {2:F2} ms CPU, {3:F3}% of one core, {4:F2} MiB working set, {5:F2} MiB private, {6} renders, {7} presentations",label,dt,used,100*used/dt,process.WorkingSet64/1048576.0,process.PrivateMemorySize64/1048576.0,w.Draws-draws,w.Frames-frames));
                Log("Glass passes "+(w.GlassPasses-passes)+", new wallpaper decodes "+(w.CropCount-crops));
                Check(w.GlassPasses==passes && w.CropCount==crops,"stable glass during "+label);
            };
            t.Tick+=delegate{
                try{
                    switch(phase++){
                    case 0:
                        Log("Window size "+w.PixelSize+", wallpaper loaded "+w.Sampled+", animation preference "+Desktop.Animations+", next alarm "+w.Interval+" ms");
                        Log("Glass: "+w.Renderer+", per-monitor shell service: "+w.PerMonitor+", theme watcher: "+w.WatchingWallpaper);
                        Check(w.CropCount>0 && w.GlassPasses>0 && w.Renderer.StartsWith("Direct2D"),"Direct2D renderer");
                        Check(w.Interval>10000,"idle timer");start();break;
                    case 1:
                        end("Day");Check(w.Draws==draws&&w.Frames==frames,"idle redraws");w.Toggle();t.Interval=1200;break;
                    case 2:
                        Check(w.Interval>0&&w.Interval<=1000,"live timer");start();break;
                    case 3:
                        end("Live");Check(w.Draws-draws>=4,"seconds advancing");
                        if(w.AnimTicks>0)Log("Mean active animation rate: "+((double)w.AnimSteps*Stopwatch.Frequency/w.AnimTicks).ToString("F1")+" frames/s");
                        t.Stop();w.Step(1);w.Step(-1);
                        w.CheckMotion();
                        w.CheckMenu();w.CheckManager();w.CheckLayers();
                        Check(w.GlassPasses==passes && w.CropCount==crops,"switch events and layers without reblurring");
                        CompareFrames(fonts);
                        CheckGlass(fonts);
                        ContrastTests.Run(fonts);
                        w.CheckGlassControls();w.CheckSizes();w.CheckAdaptive();
                        w.CheckWallpaperChanges();
                        Log("Moving, missed notifications, unlabelled broadcast, slideshow and same-path wallpaper replacement passed");
                        w.CheckEditor();
                        Log("UI checks passed");t.Stop();w.Close();break;
                    }
                }catch(Exception ex){Log(ex.ToString());t.Stop();w.Close();}
            };
            t.Interval=1200;t.Start();Application.Run(w);
        }
        if(!File.ReadAllText("metrics.txt").Contains("UI checks passed"))throw new Exception("See metrics.txt.");
    }
}

// Exercise the same window, message pump, watcher and Direct2D layer as a normal
// session. Only temporary images are changed, never Windows personalization.
sealed partial class Widget {
    public bool WatchingWallpaper {get{return wallpaper.Active;}}
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr handles,uint timeout,uint mask,uint flags);
    static void AwaitChange(Func<bool> condition,string label){
        var wait=Stopwatch.StartNew();
        while(!condition() && wait.ElapsedMilliseconds<4500){
            Application.DoEvents();
            if(!condition())MsgWaitForMultipleObjectsEx(0,IntPtr.Zero,20,0x4ff,4);
        }
        if(!condition())throw new InvalidOperationException("Timed out waiting for "+label);
    }
    static void TestImage(string file,Color left,Color right){
        using(var b=new Bitmap(480,270))
        using(var g=Graphics.FromImage(b))
        using(var brush=new SolidBrush(right)){
            g.Clear(left);
            g.FillRectangle(brush,240,0,240,270);
            using(var stream=File.Create(file))b.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    Color CenterPixel(){return face.Back.GetPixel(face.Back.Width/2,face.Back.Height/2);}
    public void CheckWallpaperChanges(){
        if(!testing)return;
        string folder=Path.Combine(Environment.CurrentDirectory,"wallpaper-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string first=Path.Combine(folder,"first.png");
        string next=Path.Combine(folder,"next.png");
        string same=Path.Combine(folder,"TranscodedWallpaper");
        string slide=Path.Combine(folder,"slideshow.ini");
        string split=Path.Combine(folder,"split.png");
        TestImage(split,Color.Black,Color.White);
        TestImage(first,Color.Red,Color.Blue);
        TestImage(next,Color.Lime,Color.Lime);
        TestImage(same,Color.Red,Color.Red);
        string selected=first;
        try{
            if(Frost.SelectPath(first,next,true)!=next || Frost.SelectPath(first,next,false)!=first)
                throw new InvalidOperationException("Monitor selection failed");
            wallpaper.Watch(folder);
            if(!WatchingWallpaper)throw new InvalidOperationException("Test watcher unavailable");
            frost.TestPath=delegate{return selected;};
            frost.Reload();
            glassStyle=new GlassStyle(false,0);
            var screen=Screen.PrimaryScreen.Bounds;
            Location=new Point(screen.Left+10,screen.Top+30);
            Rebuild();
            if(CenterPixel().R<=CenterPixel().B)throw new InvalidOperationException("Wrong left crop");
            dragProbe=delegate{return new Point(screen.Right-Width-10,screen.Top+30);};
            BeginMove(Point.Empty);
            AwaitChange(delegate{return CenterPixel().B>CenterPixel().R;},"recrop during drag");
            EndMove();dragProbe=null;
            selected=next; // Simulate a switch with no shell or filesystem message.
            FinishMove();
            if(CenterPixel().G<=CenterPixel().B)throw new InvalidOperationException("Old sheet after move");
            int passes=GlassPasses;
            FinishMove();
            if(GlassPasses!=passes)throw new InvalidOperationException("Unchanged wallpaper re-rendered");
            selected=first;
            bool animateBefore=animateEnabled;
            MotionPreference(true);
            Message m=Message.Create(Handle,0x1a,IntPtr.Zero,IntPtr.Zero);
            WndProc(ref m);
            AwaitChange(delegate{return fading;},"fade started");
            using(var mid=LayerBitmap())
            using(var g=Graphics.FromImage(mid)){
                DrawBackground(g,fadeStart+FadeMs/2);
                var color=mid.GetPixel(mid.Width/2,mid.Height/2);
                var initial=oldGlass.GetPixel(mid.Width/2,mid.Height/2);
                var final=CenterPixel();
                File.AppendAllText("metrics.txt","Glass transition "+initial+" -> "+color+" -> "+final+Environment.NewLine);
                VerifyMotion(Math.Abs(initial.G-final.G)>10 && Math.Abs(color.G-(initial.G+final.G)/2f)<2 &&
                    Math.Abs(color.B-(initial.B+final.B)/2f)<2,"wallpaper midpoint");
            }
            AwaitChange(delegate{return CenterPixel().B>CenterPixel().G && !wallpaper.Pending && !Moving;},"WM_SETTINGCHANGE");
            MotionPreference(false);
            selected=same;
            File.WriteAllText(slide,"test");
            AwaitChange(delegate{return CenterPixel().R>CenterPixel().B && !wallpaper.Pending;},"slideshow");
            VerifyMotion(!Moving,"stationary wallpaper with motion off");
            MotionPreference(animateBefore);
            TestImage(same,Color.Lime,Color.Lime);
            AwaitChange(delegate{return CenterPixel().G>CenterPixel().R && !wallpaper.Pending;},"file replaced");
            selected=split;
            MotionPreference(true);
            ChangeGlass(Preferences.Default.Style);
            FinishMove();
            AwaitChange(delegate{return face.Light && !Moving;},"auto after wallpaper");
            int warmed=GlassPasses,decoded=CropCount;
            dragProbe=delegate{return new Point(screen.Left+15,screen.Top+25);};
            BeginMove(Point.Empty);
            AwaitChange(delegate{return !face.Light && !Moving;},"dark while dragging");
            dragProbe=delegate{return new Point(screen.Right-Width-15,screen.Top+25);};
            AwaitChange(delegate{return face.Light && !Moving;},"light while dragging");
            EndMove();dragProbe=null;
            VerifyMotion(warmed==GlassPasses && decoded==CropCount,"auto while dragging keeps cache");
            MotionPreference(animateBefore);
            File.AppendAllText("metrics.txt","Auto switched in both directions during drag without reload or reblur"+Environment.NewLine);
        }finally{
            wallpaper.Stop();
            foreach(string p in new[]{first,next,same,slide,split})File.Delete(p);
            Directory.Delete(folder);
        }
    }
}

sealed partial class Widget {
    static void VerifyMotion(bool ok,string name){
        if(!ok)throw new InvalidOperationException("Motion: "+name);
    }
    public void CheckMotion(){
        bool original=animateEnabled;
        StopAnimation();alarm.Stop();
        MotionPreference(true);
        var path=new PageMotion(Face.W);
        path.Step(1,0);
        VerifyMotion(path.At(80)<.1 && path.At(240)>.1 && path.At(PageMotion.Duration)==1,"ease and endpoint");
        VerifyMotion(Math.Abs((path.At(PageMotion.Duration*.72)-1)*Face.W-8)<.001 && path.At(PageMotion.Duration*.89)<1,"8 px peak, one recoil");
        VerifyMotion(Math.Abs(path.Press(PageMotion.Duration*.21)-1)<.0001 && path.Press(PageMotion.Duration)==0,"pressure envelope");
        var reverse=new PageMotion(Face.W);reverse.Step(-1,0);
        for(int i=1;i<=PageMotion.Duration;i++){
            VerifyMotion(Math.Abs(path.At(i)+reverse.At(i))<1e-6,"mirrored trajectory");
            if(i<=PageMotion.Duration*.72)VerifyMotion(path.At(i)>path.At(i-1),"continuous advance");
        }
        using(var scaled=LayerBitmap()){
            face.PressGlass(scaled,.985f);
            int mid=scaled.Width/2,h=scaled.Height/2;
            for(int x=mid-85;x<mid+85;x+=3)
                VerifyMotion(scaled.GetPixel(x,h)==face.Back.GetPixel(x,h),"stationary wallpaper");
            int edge=(int)Math.Ceiling(face.Scale*Face.P);
            VerifyMotion(scaled.GetPixel(edge,h).A<face.Back.GetPixel(edge,h).A,"glass edge moves");
        }
        double speed=(path.At(211)-path.At(210.99))*100,press=path.Press(211);
        double here=path.At(211);
        path.Step(1,211);
        VerifyMotion(Math.Abs(speed-(path.At(211.01)-path.At(211))*100)<.0001 && Math.Abs(press-path.Press(211))<1e-6,"carry velocity and size");
        VerifyMotion(Math.Abs(here-path.At(211))<.00001 && path.At(211+PageMotion.Duration)==2,"interrupted forward click");
        here=path.At(312);
        path.Step(-1,312);
        VerifyMotion(Math.Abs(here-path.At(312))<.00001 && path.At(312+PageMotion.Duration)==1,"interrupted reversal");
        var item=state.Current();
        long now=Countdown.Now,oldTarget=item.target;
        item.target=now+54000;
        face.Draw(state,now,hover);
        CaptureDigits();
        face.Second(item,now+1000);BeginRoll();
        VerifyMotion(changedCells.Count==1,"54 to 53 changes one cell");
        Rectangle cell=changedCells[0];
        var frame=CurrentPage(rollStart+62);
        int inside=0,outside=0;
        for(int y=0;y<frame.Height;y+=2)for(int x=0;x<frame.Width;x+=2){
            if(frame.GetPixel(x,y)==face.Content.GetPixel(x,y))continue;
            if(cell.Contains(x,y))inside++;else outside++;
        }
        VerifyMotion(inside>0 && outside==0,"roll clip");
        using(var patch=LayerBitmap())
        using(var g=Graphics.FromImage(patch)){
            CopyLayer(g,face.Frame);
            PaintCells(g,rollStart+62,false);
            g.ResetClip();
            int differences=0;
            for(int y=0;y<patch.Height;y+=3)for(int x=0;x<patch.Width;x+=3)
                if(!cell.Contains(x,y) && patch.GetPixel(x,y)!=face.Frame.GetPixel(x,y))differences++;
            VerifyMotion(differences==0,"stationary areas outside the rolling digit");
        }
        item.target=now+60000;
        face.Draw(state,now,hover);CaptureDigits();face.Draw(state,now+1000,hover);BeginRoll();
        VerifyMotion(changedCells.Count==3,"01:00 to 00:59");
        item.target=oldTarget;
        StopAnimation();Redraw(false);
        int index=state.index;
        slideTicks=slideSteps=0;
        for(int i=0;i<8;i++){
            Step(i%2==0?1:-1);
            AwaitChange(delegate{return !pages.Active;},"slide benchmark");
        }
        VerifyMotion(slideTicks>0 && slideSteps>0,"slide frames recorded");
        File.AppendAllText("metrics.txt",String.Format("8 slides: {0} compositor callbacks, {1:F1} ms active, {2:F1} frames/s, {3:F1} ms per slide at {4:P0} scaling",
            slideSteps,1000.0*slideTicks/Stopwatch.Frequency,(double)slideSteps*Stopwatch.Frequency/slideTicks,
            125.0*slideTicks/Stopwatch.Frequency,face.Scale)+Environment.NewLine);
        foreach(int cap in new[]{60,30,90}){
            Desktop.Limit=cap;
            slideTicks=slideSteps=0;
            for(int i=0;i<4;i++){
                Step(i%2==0?1:-1);
                AwaitChange(delegate{return !pages.Active;},"capped slides");
            }
            File.AppendAllText("metrics.txt",String.Format("Slide cap {0}: {1:F1} fps",cap,(double)slideSteps*Stopwatch.Frequency/slideTicks)+Environment.NewLine);
        }
        Desktop.Limit=prefs.Limit;
        Step(1);
        AwaitChange(delegate{return pages.At(Clock)>.14;},"slide progress");
        Step(1);Step(-1);
        AwaitChange(delegate{return !pages.Active;},"repeated clicks");
        VerifyMotion(state.index==(index+1)%state.items.Count,"repeated click destination");
        Step(-1);
        MotionPreference(false);
        VerifyMotion(!Moving && state.index==index,"stop when reduced motion turns on");
        Step(1);Step(-1);Redraw(true);
        VerifyMotion(!Moving && state.index==index,"reduced motion");
        MotionPreference(original);
        File.AppendAllText("metrics.txt","Slide timing, retargeting, wraparound, fixed cells, minute rollover and reduced motion passed"+Environment.NewLine);
    }
}
