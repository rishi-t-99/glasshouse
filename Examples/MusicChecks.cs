using System;
using System.Drawing;
using Glasshouse.Rendering;
using Glasshouse.Music;

static class MusicChecks {
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException("Music "+label);
    }
    static Bitmap Solid(Color color){
        var b=new Bitmap(192,192);
        using(var g=Graphics.FromImage(b))g.Clear(color);
        return b;
    }
    public static void Run(TypeKit fonts){
        var state=new Playback{Start=10,Position=40,Duration=60,Min=15,Max=67,Seek=true,Next=true,Toggle=true};
        Check(state.Fraction==.5 && state.Ticks(.5)==TimeSpan.FromSeconds(40).Ticks,"timeline");
        Check(state.Ticks(0)==TimeSpan.FromSeconds(15).Ticks && state.Ticks(1)==TimeSpan.FromSeconds(67).Ticks,"seek limits");
        using(var view=new MusicCard()){
            Check(view.Current.Title=="Nothing playing","empty state");
            view.Set(new Track("A"),1,0,true);
            Check(Math.Abs((view.Offset(396)-1)*MusicCard.Width-8)<.01,"overshoot");
            view.Finish(550);
            view.Set(new Track("B"),-1,600,true);
            Check(view.Offset(700)<0,"previous");
            double before=view.Offset(800);
            view.Set(new Track("C"),1,800,true);
            Check(Math.Abs(view.Offset(800)-before)<.0001,"retarget");
            view.Set(new Track("D"),1,900,false);
            Check(!view.Sliding && view.Current.Title=="D","reduced motion");
            for(int i=0;i<100;i++){
                view.Set(new Track("Skip "+i),1,1000+i*120,true);
                Check(view.Buffered<=8,"bounded artwork");
            }
            view.Finish(14000);
            Check(view.Buffered==1 && view.Current.Title=="Skip 99","release artwork");
        }
        var screen=new Rectangle(0,0,1280,720);
        int count=0;
        foreach(int percent in new[]{75,100,150})
        foreach(int mode in new[]{0,1,2})
        foreach(bool bright in new[]{false,true})
        foreach(bool white in new[]{false,true})
        using(var frost=new Frost())
        using(var view=new MusicCard())
        using(var card=new GlassCard(fonts,percent/100f,MusicCard.Width,MusicCard.Height,28)){
            frost.SetTestScreen(screen,Solid(bright?Color.White:Color.Black));
            var style=new GlassStyle(mode==1,60,percent,mode==0);
            var art=white?Color.Ivory:Color.MidnightBlue;
            view.Set(new Track("A long title that should extend well past the right edge of this card","Artist",Solid(art)),1,0,false);
            card.RenderGlass(frost,screen,new Point(70,70),view.Tint(0),style);
            Check(card.Light==(mode==0?bright:mode==1),"appearance");
            Check(view.Draw(card,2000,state,.5,1,true,-1,1,2000),"scroll");
            var cover=card.Frame.GetPixel(card.Px(74),card.Px(74));
            Check(Math.Abs(cover.R-art.R)<3,"cover");
            view.Draw(card,0,state,.5,0,false,-1,-1,-1);
            for(int x=126;x<308;x+=8)for(int y=18;y<57;y+=4){
                var bg=card.Back.GetPixel(card.Px(x+10),card.Px(y+10));
                Check(Contrast.For(card.Light,false).Needed(bg.R,bg.G,bg.B)<=3,"ink contrast");
            }
            view.Set(new Track("No art","Artist"),1,0,false);
            view.Draw(card,0,state,.5,0,true,1,-1,-1);
            count++;
        }
        Console.WriteLine("Music checks passed for {0} combinations.",count);
    }
}

// Only compiled into the verification harness. No real sessions or profile.
namespace Glasshouse.Music {
    sealed partial class MusicWindow {
        internal bool synthetic;
        internal int presentations;
        internal void AnimateForMeasurement(){
            // The hosted Windows desktop usually disables system animations.
            // Override only this synthetic form after collecting idle metrics.
            if(synthetic)animate=true;
        }
        internal void Simulate(bool playing,string name){
            var image=new Bitmap(192,192);
            using(var g=Graphics.FromImage(image))g.Clear(playing?Color.RoyalBlue:Color.Orange);
            UpdateState(new Playback{Duration=180,Position=30,Playing=playing,Toggle=true,Next=true,Previous=true});
            ChangeTrack(new Track(name,"Test artist",image),1);
        }
    }
}

sealed partial class Widget {
    internal static void MeasureMusic(){
        WindowsSession.Probe();
        var sample=Settings.Sample();
        sample.Current().detail=true;sample.Current().target=Countdown.Now+Countdown.Day;
        using(var type=new TypeKit())
        using(var host=new Widget(sample,new Store("unused.json"),type,true))
        using(var music=new MusicWindow(type,host.frost,delegate{},delegate{},delegate{}){synthetic=true})
        using(var timer=new System.Windows.Forms.Timer{Interval=1500})
        using(var process=System.Diagnostics.Process.GetCurrentProcess()){
            int phase=0,frames=0;
            var watch=new System.Diagnostics.Stopwatch();
            TimeSpan cpu=TimeSpan.Zero;
            Action begin=delegate{
                process.Refresh();cpu=process.TotalProcessorTime;
                frames=music.presentations;watch.Restart();timer.Interval=10000;
            };
            Action<string> report=delegate(string label){
                double elapsed=watch.Elapsed.TotalSeconds;
                process.Refresh();
                Console.WriteLine("{0} with live countdown | {1:F3}% of one core | {2:F2} MiB private | {3:F1} Music frames/s",
                    label,(process.TotalProcessorTime-cpu).TotalSeconds*100/elapsed,
                    process.PrivateMemorySize64/1048576.0,(music.presentations-frames)/elapsed);
            };
            host.Shown+=delegate{
                music.Open(new Point(host.Left,host.Bottom),host.prefs);
                music.Simulate(true,"Playing");timer.Start();
            };
            timer.Tick+=delegate{
                switch(phase++){
                    case 0:begin();break;
                    case 1:report("Synthetic playing");music.Simulate(false,"Playing");timer.Interval=1250;break;
                    case 2:begin();break;
                    case 3:
                        report("Synthetic paused");
                        Console.WriteLine("System motion {0}, monitor {1} Hz, cap {2}. Enabling animation in test form only.",
                            Desktop.Animations,DragClock.Rate(System.Windows.Forms.Screen.FromControl(music)),Desktop.Limit);
                        music.AnimateForMeasurement();
                        begin();timer.Interval=500;music.Simulate(false,"Track 1");break;
                    default:
                        if(phase<14)music.Simulate(false,"Track "+phase);
                        else{
                            report("Continuous skips");
                            timer.Stop();music.Dispose();host.Close();
                        }
                        break;
                }
            };
            System.Windows.Forms.Application.Run(host);
        }
    }
}
