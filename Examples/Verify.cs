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
        }finally{
            if(System.IO.Directory.Exists(root))System.IO.Directory.Delete(root,true);
        }
    }
    [STAThread] static void Main(string[] args){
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
                w.CheckGlassControls();w.CheckMenu();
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
