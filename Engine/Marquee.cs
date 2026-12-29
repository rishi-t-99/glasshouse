using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace Glasshouse.Rendering {
    // One clock per visible card. Sleeping lines schedule one wake, never a frame loop.
    public sealed class Marquee : IDisposable {
        readonly Timer timer=new Timer();
        readonly StringFormat line=WidgetKit.Line();
        double age,delay;
        public bool Moving {get;private set;}
        public Marquee(Action wake=null){
            timer.Tick+=delegate{timer.Stop();if(wake!=null)wake();};
            if(wake==null)timer.Dispose();
            canWake=wake!=null;
        }
        readonly bool canWake;
        public void Begin(double ms){age=ms;Moving=false;delay=Double.MaxValue;}
        public void Sleep(){if(canWake)timer.Stop();Moving=false;}
        public void WakeAfter(double ms){if(ms>0)delay=Math.Min(delay,ms);}
        public void End(){
            if(!canWake)return;
            timer.Stop();
            if(Moving || delay==Double.MaxValue)return;
            timer.Interval=Math.Max(1,(int)Math.Ceiling(delay));timer.Start();
        }
        const float EdgeFade=8,GapEm=2;
        const double Speed=.024,Lead=1500,Tail=900;
        public double ReadTime(Graphics g,string text,Font font,float width,out double loop){
            loop=0;
            if(age<0 || String.IsNullOrEmpty(text))return 0;
            float excess=g.MeasureString(text,font,Int32.MaxValue,line).Width-width;
            if(excess>0)loop=Lead+(excess+width+font.Size*GapEm)/Speed+Tail;
            return excess>0?Lead+excess/Speed+Tail:0;
        }
        public void Draw(Graphics g,string text,Font font,Color ink,RectangleF box,bool right=false,float covered=0,double maxAge=Double.MaxValue,bool once=false){
            if(String.IsNullOrEmpty(text) || box.Width<=0)return;
            line.Alignment=right?StringAlignment.Far:StringAlignment.Near;
            float width=age<0?0:g.MeasureString(text,font,Int32.MaxValue,line).Width;
            var visible=box;
            visible.Width=Math.Max(1,box.Width-covered);
            if(width<=box.Width){
                using(var b=new SolidBrush(ink))g.DrawString(text,font,b,visible,line);
                return;
            }
            double distance=width+font.Size*GapEm,first=(width-box.Width)/Speed;
            double phase=Math.Min(age,maxAge);
            if(!once)phase%=Lead+distance/Speed+Tail;
            double run=phase-Lead;
            if(run<0){delay=Math.Min(delay,-run);run=0;}
            else if(once && run>=first)run=first;
            else if(run>=first && run<first+Tail){delay=Math.Min(delay,first+Tail-run);run=first;}
            else{Moving=true;if(run>=first+Tail)run-=Tail;}
            float shift=(float)(run*Speed);
            var state=g.Save();g.SetClip(visible,CombineMode.Intersect);
            using(var b=new LinearGradientBrush(visible,ink,ink,0f)){
                float f=Math.Min(.22f,EdgeFade/visible.Width);
                var clear=Color.FromArgb(0,ink);
                b.InterpolationColors=new ColorBlend{Colors=new[]{shift<1?ink:clear,ink,ink,covered==0 && Math.Abs(run-first)<1?ink:clear},Positions=new[]{0f,f,1-f,1f}};
                line.Alignment=StringAlignment.Near;
                line.Trimming=StringTrimming.None;
                var rect=new RectangleF(box.X-shift,box.Y,width+8,box.Height);
                g.DrawString(text,font,b,rect,line);
                rect.X+=(float)distance;
                if(rect.X<box.Right)g.DrawString(text,font,b,rect,line);
                line.Trimming=StringTrimming.EllipsisCharacter;
            }
            g.Restore(state);
        }
        public void Dispose(){timer.Dispose();line.Dispose();}
    }
}
