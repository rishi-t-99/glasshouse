using System;
using System.Drawing;
using System.Drawing.Imaging;
using Glasshouse.Rendering;

// Off-screen checks only. This entry point does not open the application,
// register a tray icon, load a user's wallpaper or read countdown files.
static class Verify {
    static void Require(bool pass,string check){
        if(!pass)throw new InvalidOperationException(check);
    }
    static void Slide(){
        Require(PageMotion.Duration==550,"Duration");
        foreach(int width in new[]{180,336,540}){
            var next=new PageMotion(width);
            var previous=new PageMotion(width);
            next.Step(1,0);previous.Step(-1,0);
            for(int i=1;i<=550;i++){
                Require(Math.Abs(next.At(i)+previous.At(i))<1e-7,"mirrored slide");
                if(i<=396)Require(next.At(i)>next.At(i-1),"continuous slide");
            }
            Require(Math.Abs((next.At(396)-1)*width-8)<.0001,"overshoot");
            Require(Math.Abs((next.At(489.5)-1)*width+1.2)<.0001,"recoil");
            Require(next.Finished(550) && next.At(550)==1 && next.Press(550)==0,"settling");
            Require(Math.Abs(next.Press(115.5)-1)<.0001,"compression");
            double position=next.At(211),velocity=(position-next.At(210.99))*100;
            next.Step(-1,211);
            Require(next.At(211)==position && Math.Abs((next.At(211.01)-position)*100-velocity)<.0001,"retargeting");
        }
    }
    static void Profiles(){
        string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Glasshouse-"+Guid.NewGuid().ToString("N"));
        string current=System.IO.Path.Combine(root,"Glasshouse"),old=System.IO.Path.Combine(root,"Luma");
        try{
            Require(Store.Profile(root)==current,"fresh profile");
            string file=System.IO.Path.Combine(old,"countdowns.json");
            var store=new Store(file);
            var sample=Settings.Sample();
            sample.items[0].title="Saved event";
            store.Save(sample);
            System.IO.File.WriteAllText(System.IO.Path.Combine(old,"settings.txt"),"v1|1|32|125|1|60|0|1|1");
            var reopened=new Store(System.IO.Path.Combine(Store.Profile(root),"countdowns.json"));
            Require(reopened.Load().Current().title=="Saved event","existing event");
            Require(Preferences.Read(System.IO.Path.Combine(reopened.Folder,"glass.txt")).Style.Percent==125,"existing settings");
            new Store(System.IO.Path.Combine(current,"countdowns.json")).Save(Settings.Sample());
            Require(Store.Profile(root)==current,"current profile wins");
            Recovery(System.IO.Path.Combine(root,"Recovery"));
        }finally{
            if(System.IO.Directory.Exists(root))System.IO.Directory.Delete(root,true);
        }
    }
    static void Cycles(TypeKit fonts){
        var p=Preferences.Default;
        Require(!p.AutoCycle && p.IdleMinutes==3 && p.SwitchSeconds==30 && p.RotateLabel,"cycle defaults");
        var timer=new CyclePlan();
        long utc=Countdown.Now;
        foreach(int count in new[]{1,2,3,10}){
            var data=Settings.Sample();
            data.Current().target=utc+Countdown.Day*4;
            while(data.items.Count<count)data.items.Add(new Countdown{target=utc+Countdown.Day*2});
            p.AutoCycle=false;
            Require(timer.Wait(p,data,0,utc,false)<0,"off by default");
            p.AutoCycle=true;
            timer.Reset(p,100);
            if(count==1){Require(timer.Wait(p,data,999999,utc,false)<0,"single event");continue;}
            Require(timer.Wait(p,data,100,utc,false)==180000 && timer.Wait(p,data,180099,utc-Countdown.Day,false)==1,"idle, backwards clock");
            double now=180100;
            for(int i=1;i<=count*2;i++){
                Require(timer.Wait(p,data,now,utc+Countdown.Day,false)==0,"forward clock");
                data.Step(1);timer.Advanced(p,now,data.index);
                Require(data.index==i%count && timer.Wait(p,data,now,utc,false)==30000,"ordered loop");
                now+=30000;
            }
            Require(timer.Wait(p,data,now,utc,true)<0,"suspended interaction");
            timer.Reset(p,now);
            Require(timer.Wait(p,data,now+1,utc,false)==179999,"full delay after interaction");
            p.ReturnFirst=true;timer.Advanced(p,now,0);
            Require(timer.Wait(p,data,now,utc,false)==180000,"first page hold");
            p.ReturnFirst=false;p.PinUrgent=true;data.Current().target=utc+Countdown.Day;
            Require(timer.Wait(p,data,now+180000,utc,false)==Countdown.Day,"pin exactly 24 hours");
            Require(timer.Wait(p,data,now+180000,utc-1,false)==0,"moved outside pin window");
            Require(timer.Wait(p,data,now+180000,utc+Countdown.Day,false)==0,"expired unpins");
            p.PinUrgent=false;p.Reduced=true;
            Require(timer.Wait(p,data,now+180000,utc,false)<0,"reduced motion sleeps");p.Reduced=false;
        }
        string root=System.IO.Path.Combine(Environment.CurrentDirectory,"rotation-"+Guid.NewGuid().ToString("N"));
        string file=System.IO.Path.Combine(root,"glass.txt");
        try{
            System.IO.Directory.CreateDirectory(root);
            System.IO.File.WriteAllText(Preferences.FileName(file),"v1|2|34|125|2|60|0|1|0|1|1|1|1");
            p=Preferences.Read(file);
            Require(p.HideEmpty && p.ShowLabel && p.RotateLabel && !p.AutoCycle && p.Style.Percent==125,"legacy settings");
            p.AutoCycle=p.ReturnFirst=p.PinUrgent=true;p.RotateLabel=false;
            foreach(int idle in Preferences.IdleChoices)foreach(int period in Preferences.SwitchChoices){
                p.IdleMinutes=idle;p.SwitchSeconds=period;p.Write(file);
                Require(Preferences.Read(file).Equals(p),"round trip");
            }
        }finally{
            System.IO.File.Delete(Preferences.FileName(file));System.IO.Directory.Delete(root);
        }
        using(var map=new Frost())
        using(var panel=new GlassOptions(Preferences.Default,1,delegate{},fonts,map,Color.Blue)){
            map.SetTestScreen(System.Windows.Forms.Screen.PrimaryScreen.Bounds,new Bitmap(64,64));
            panel.HandleKey(System.Windows.Forms.Keys.Control|System.Windows.Forms.Keys.Tab);
            using(var shot=panel.Snapshot())shot.Save("cycle-motion.png",ImageFormat.Png);
            for(int i=0;i<7;i++)panel.HandleKey(System.Windows.Forms.Keys.Tab);
            panel.HandleKey(System.Windows.Forms.Keys.Space);
            Require(panel.Choices.AutoCycle,"keyboard auto cycle");
            panel.HandleKey(System.Windows.Forms.Keys.Tab);panel.HandleKey(System.Windows.Forms.Keys.End);
            Require(panel.Choices.IdleMinutes==10,"keyboard start after");
            panel.HandleKey(System.Windows.Forms.Keys.Tab);panel.HandleKey(System.Windows.Forms.Keys.End);
            Require(panel.Choices.SwitchSeconds==60,"keyboard switch every");
            panel.HandleKey(System.Windows.Forms.Keys.Tab);panel.HandleKey(System.Windows.Forms.Keys.Space);
            panel.HandleKey(System.Windows.Forms.Keys.Tab);panel.HandleKey(System.Windows.Forms.Keys.Space);
            Require(panel.Choices.ReturnFirst && panel.Choices.PinUrgent,"keyboard cycle toggles");
            for(int i=0;i<2;i++)panel.HandleKey(System.Windows.Forms.Keys.Control|System.Windows.Forms.Keys.Tab);
            using(var shot=panel.Snapshot())shot.Save("cycle-widgets.png",ImageFormat.Png);
            for(int i=0;i<8;i++)panel.HandleKey(System.Windows.Forms.Keys.Tab);
            panel.HandleKey(System.Windows.Forms.Keys.Space);
            Require(!panel.Choices.RotateLabel,"keyboard rotation");
        }
        Console.WriteLine("1/2/3/10 countdowns, loop, urgency, clock changes, settings migration and all 12 intervals passed.");
    }
    internal static void Recovery(string folder){
        string file=System.IO.Path.Combine(folder,"countdowns.json"),notice;
        Func<string[]> kept=delegate{return System.IO.Directory.GetFiles(folder,"countdowns.json.damaged-*");};
        var store=new Store(file);
        var s=store.LoadOrRecover(out notice);
        Require(notice==null && s.items.Count==1 && !System.IO.File.Exists(file),"fresh list needs no recovery");
        s.items[0].title="First";store.Save(s);
        s.items[0].title="Second";store.Save(s);
        s.items[0].title="Third";store.Save(s);
        Require(new Store(file).LoadOrRecover(out notice).Current().title=="Third" && notice==null,"healthy list");
        // Truncated, empty, zero-filled, wrong shape and an impossible date.
        foreach(string bad in new[]{"{\"items\":[{\"ti","",new string('\0',64),"{}","{\"items\":[{\"title\":\"x\",\"target\":9223372036854775807}]}"}){
            foreach(var old in kept())System.IO.File.Delete(old);
            System.IO.File.WriteAllText(file,bad);
            store=new Store(file);
            s=store.LoadOrRecover(out notice);
            Require(notice!=null && s.Current().title=="Second","restore last backup");
            Require(kept().Length==1 && System.IO.File.ReadAllText(kept()[0])==bad,"keep damaged file");
            Require(new Store(file).Load().Current().title=="Second","recovered list is saved");
        }
        s.items[0].title="After";store.Save(s);
        Require(new Store(file).Load().Current().title=="After","save after recovery");
        foreach(var old in System.IO.Directory.GetFiles(folder))System.IO.File.Delete(old);
        System.IO.File.WriteAllText(file,"broken");
        store=new Store(file);s=store.LoadOrRecover(out notice);
        Require(notice!=null && s.items.Count==1 && new Store(file).Load().items.Count==1,"start fresh without backup");
        System.IO.File.WriteAllText(file,System.IO.File.ReadAllText(file)+" ");
        bool blocked=false;
        s.items[0].title="Lost";
        try{store.Save(s);}catch(System.IO.IOException){blocked=true;}
        Require(blocked,"outside changes are still protected");
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==1 && args[0]=="--cycle-input"){
            Desktop.SetProcessDpiAwarenessContext(new IntPtr(-4));
            using(var fonts=new TypeKit())
            using(var w=new Widget(Settings.Sample(),new Store(System.IO.Path.Combine(Environment.CurrentDirectory,"mock","synthetic.json")),fonts,true))
                w.CycleInputChecks();
            return;
        }
        if(args.Length==1 && args[0]=="--rotation"){
            Slide();
            using(var fonts=new TypeKit()){Cycles(fonts);MusicChecks.FooterTests(fonts);}
            return;
        }
        if(args.Length==1 && args[0]=="--search"){SearchTests.Run();return;}
        if(args.Length==1 && args[0]=="--labels"){MusicChecks.Labels();return;}
        if(args.Length==1 && args[0]=="--music-style"){
            using(var fonts=new TypeKit())MusicChecks.MusicStyle(fonts);
            return;
        }
        Profiles();
        Desktop.SetProcessDpiAwarenessContext(new IntPtr(-4));
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1 && args[0]=="--music-benchmark"){Widget.MeasureMusic();return;}
        if(args.Length==1 && args[0]=="--empty-idle"){Widget.MeasureEmpty();return;}
        if(args.Length==1 && args[0]=="--panels"){
            using(var fonts=new TypeKit())
            using(var w=new Widget(Settings.Sample(),new Store(System.IO.Path.Combine(Environment.CurrentDirectory,"mock","test.json")),fonts,true)){
                w.Show();System.Windows.Forms.Application.DoEvents();
                w.CheckGlassControls();w.CheckMenu();w.CheckManager();
                w.CheckMusicBinding();w.Close();
            }
            Console.WriteLine("Settings, keyboard, persisted options and glass menus passed.");
            return;
        }
        Slide();
        using(var fonts=new TypeKit()){
            CardComparisons.Capture(fonts);
            MusicChecks.Run(fonts);
            Tests.CompareFrames(fonts);
            Tests.CheckGlass(fonts);
            ContrastTests.Run(fonts);
            using(var card=new Face(fonts,1.25f))
            using(var strip=new PagePixels(card.Frame.Size))
            using(var panel=new Bitmap(card.Frame.Width,card.Frame.Height,PixelFormat.Format32bppPArgb))
            {
                var sample=Settings.Sample();
                card.Glass(null,Rectangle.Empty,Point.Empty,sample.Current());
                card.Draw(sample,Countdown.Now,false);
                var motion=new PageMotion(Face.W);
                motion.Step(1,0);
                for(int i=0;i<=550;i+=5){
                    card.PressGlass(panel,1-.015f*(float)motion.Press(i));
                    using(var g=Graphics.FromImage(panel))
                        strip.DrawSlide(g,motion,i,card.PageWidth,delegate{return card.Content;});
                }
                for(int x=0;x<panel.Width;x+=3)for(int y=0;y<panel.Height;y+=3)
                    if(panel.GetPixel(x,y)!=card.Frame.GetPixel(x,y))
                        throw new InvalidOperationException("Settled frame "+x+","+y+" "+panel.GetPixel(x,y)+" vs "+card.Frame.GetPixel(x,y));
            }
        }
        Preview.Make();
        Console.WriteLine("Profile compatibility, 550 ms motion, layer rendering, partial redraws, cached glass and contrast passed.");
    }
}
