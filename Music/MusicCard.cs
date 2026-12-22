using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using Glasshouse.Rendering;

namespace Glasshouse.Music {
    sealed class Track : IDisposable {
        public readonly string Title,Artist;
        public readonly Bitmap Art;
        public readonly Color Accent;
        public readonly bool Empty;
        public Track(string title=null,string artist=null,Bitmap image=null){
            Empty=title==null && artist==null && image==null;
            Title=Empty?"Nothing playing":String.IsNullOrWhiteSpace(title)?"Unknown title":title.Trim();
            Artist=artist??"";
            Art=image;
            Accent=Color.FromArgb(100,151,232);
            if(image==null)return;
            // Weight saturated pixels so a white border does not dominate.
            double r=0,g=0,b=0,total=0;
            for(int y=3;y<image.Height;y+=8)for(int x=3;x<image.Width;x+=8){
                var c=image.GetPixel(x,y);
                double weight=c.A*(.08+c.GetSaturation());
                r+=weight*c.R;g+=weight*c.G;b+=weight*c.B;total+=weight;
            }
            if(total>0)Accent=Color.FromArgb((int)(r/total),(int)(g/total),(int)(b/total));
        }
        public void Dispose(){if(Art!=null)Art.Dispose();}
    }

    sealed class MusicCard : IDisposable {
        public const int Width=336,Height=128;
        public const float Left=122,Right=314;
        public const double Duration=550;
        readonly PageMotion motion=new PageMotion(Width);
        readonly Dictionary<int,Track> pages=new Dictionary<int,Track>();
        public Track Current {get{return pages[motion.Target];}}
        Color from;
        double start;
        public MusicCard(){pages[0]=new Track();}
        static double Time(double ms){return ms*PageMotion.Duration/Duration;}
        internal double Offset(double ms){return motion.At(Time(ms));}
        internal int Buffered {get{return pages.Count;}}
        public bool Sliding {get{return motion.Active;}}
        public static float Ease(double t){
            t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));
        }
        static Color Mix(Color a,Color b,float t){
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        public Color Tint(double ms){
            return Sliding?Mix(from,Current.Accent,Ease((ms-start)/Duration)):Current.Accent;
        }
        public void Set(Track next,int direction,double ms,bool animate){
            if(!animate){Dispose();motion.Reset();pages[0]=next;return;}
            if(next.Title==Current.Title && next.Artist==Current.Artist && next.Empty==Current.Empty){
                Current.Dispose();pages[motion.Target]=next;return;
            }
            from=Tint(ms);start=ms;
            double position=Offset(ms);
            motion.Step(direction,Time(ms));
            // The spring can be retargeted indefinitely. Retain only the two
            // visible neighbours, the destination, and a small recoil margin.
            foreach(int key in new List<int>(pages.Keys)){
                if(Math.Abs(key-position)<=2 || Math.Abs(key-motion.Target)<=1)continue;
                pages[key].Dispose();pages.Remove(key);
            }
            Track replaced;
            if(pages.TryGetValue(motion.Target,out replaced))replaced.Dispose();
            pages[motion.Target]=next;
        }
        public void Settle(){
            var keep=Current;
            pages.Remove(motion.Target);Dispose();motion.Reset();pages[0]=keep;
        }
        public void Dispose(){foreach(var page in pages.Values)page.Dispose();pages.Clear();}
        public void Finish(double ms){
            if(Sliding && motion.Finished(Time(ms)))Settle();
        }
        static void Cover(Graphics g,Track song,Color accent,Color ink){
            using(var path=GlassCard.Shape(18,18,92,92,17)){
                var saved=g.Save();g.SetClip(path,CombineMode.Intersect);
                if(song.Art!=null)g.DrawImage(song.Art,new Rectangle(18,18,92,92));
                else{
                    using(var wash=new LinearGradientBrush(new Point(18,18),new Point(110,110),
                        Color.FromArgb(88,accent),Color.FromArgb(14,ink)))g.FillPath(wash,path);
                    using(var p=new Pen(Color.FromArgb(165,ink),3.6f)){
                        p.StartCap=p.EndCap=LineCap.Round;
                        for(int i=0;i<5;i++){
                            float h=new[]{6,14,20,10,5}[i];
                            g.DrawLine(p,46+i*9,64-h,46+i*9,64+h);
                        }
                    }
                }
                g.Restore(saved);
            }
        }
        static void Label(Graphics g,string text,Font font,Color color,float y,float height,float offset){
            var box=new RectangleF(Left,y,Right-Left,height);
            var saved=g.Save();g.SetClip(box,CombineMode.Intersect);
            using(var brush=new SolidBrush(color))
            using(var format=new StringFormat(StringFormatFlags.NoWrap)){
                format.LineAlignment=StringAlignment.Center;
                format.Trimming=offset==0?StringTrimming.EllipsisCharacter:StringTrimming.None;
                if(offset>0){box.X-=offset;box.Width=100000;}
                g.DrawString(text,font,brush,box,format);
            }
            g.Restore(saved);
        }
        static PointF[] Bar(float x,float top,float bottom,float endTop,float endBottom){
            return new[]{new PointF(x,top),new PointF(x+5,endTop),new PointF(x+5,endBottom),new PointF(x,bottom)};
        }
        // The two halves of the play triangle pull apart into pause bars.
        static void Button(Graphics g,int index,Color ink,bool enabled,float morph,bool pressed,bool focus){
            var saved=g.Save();g.TranslateTransform(174+44*index,93);
            if(pressed)g.ScaleTransform(.88f,.88f);
            if(focus)using(var p=new Pen(ink,1.3f))g.DrawEllipse(p,-17,-17,34,34);
            if(pressed||index==1)using(var b=new SolidBrush(Color.FromArgb(pressed?60:26,ink)))g.FillEllipse(b,-15,-15,30,30);
            using(var brush=new SolidBrush(Color.FromArgb(enabled?255:96,ink))){
                if(index==1){
                    float h=4+4*morph;
                    g.FillPolygon(brush,Bar(-5-morph,-8,8,-h,h));
                    g.FillPolygon(brush,Bar(2*morph,-h,h,-8*morph,8*morph));
                }else{
                    if(index==0)g.ScaleTransform(-1,1);
                    g.FillPolygon(brush,new[]{new PointF(-6,-6),new PointF(4,0),new PointF(-6,6)});
                    g.FillRectangle(brush,4,-6,2.5f,12);
                }
            }
            g.Restore(saved);
        }
        public bool Draw(GlassCard card,double ms,Playback state,double progress,float morph,
                         bool controls,int pressed,int focus,double hoverAge){
            bool scrolling=false;
            Color ink=card.Ink(255),accent=Mix(Tint(ms),ink,.48f);
            using(var g=Graphics.FromImage(card.Content)){
                g.Clear(Color.Transparent);card.ClipGlass(g);card.Setup(g);
                var title=card.Fonts.Get(16,1);
                double position=Offset(ms);
                float zoom=1-.04f*(float)motion.Press(Time(ms));
                foreach(var pair in pages){
                    float dx=(float)((pair.Key-position)*Width);
                    if(Math.Abs(dx)>=Width)continue;
                    var song=pair.Value;
                    var saved=g.Save();
                    g.TranslateTransform(dx+Width*(1-zoom)/2,Height*(1-zoom)/2);g.ScaleTransform(zoom,zoom);
                    Cover(g,song,accent,ink);
                    float offset=0;
                    if(!Sliding && hoverAge>=0){
                        float extra=g.MeasureString(song.Title,title).Width-(Right-Left);
                        if(extra>0){
                            double travel=extra/24,phase=hoverAge/1000%(travel*2+2);
                            offset=(float)(24*Math.Max(0,Math.Min(travel,Math.Min(phase-1,2*travel+2-phase))));
                            scrolling=true;
                        }
                    }
                    Label(g,song.Title,title,ink,song.Empty?51:14,24,offset);
                    Label(g,song.Artist,card.Fonts.Get(12.5f,0),card.Ink(213),39,19,0);
                    g.Restore(saved);
                }
                if(!Current.Empty){
                    using(var p=new Pen(Color.FromArgb(47,ink),4)){
                        p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,Left,67,Right,67);
                        float x=Left+(Right-Left)*(float)progress;
                        p.Color=accent;
                        if(progress>0)g.DrawLine(p,Left,67,x,67);
                        if(controls && state.Seek)using(var b=new SolidBrush(ink))g.FillEllipse(b,x-4,63,8,8);
                    }
                    if(controls){
                        for(int i=0;i<3;i++)Button(g,i,ink,i==0?state.Previous:i==1?state.Toggle:state.Next,morph,pressed==i,focus==i);
                    }else{
                        Label(g,state.Playing?"Playing":"Paused",card.Fonts.Get(11,0),card.Ink(200),81,22,0);
                    }
                }
            }
            card.Compose();
            return scrolling;
        }
    }
}
