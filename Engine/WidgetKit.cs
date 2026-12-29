using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace Glasshouse.Rendering {
    public static class WidgetKit {
        public const int Width=336,Height=160,Footer=130,Title=17,Strong=1,Regular=0,Primary=253,Secondary=213,Quiet=170;
        public const float Body=12.5f,Caption=12,Small=10.5f,Icon=14,Stroke=1.65f;
        public const double HoverMs=165;
        public static float Ease(double t){t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));}
        public static void Focus(Graphics g,Color ink,float x,float y,float w,float h){
            using(var path=GlassCard.Shape(x,y,w,h,7))
            using(var pen=new Pen(Color.FromArgb(175,ink),1.5f))g.DrawPath(pen,path);
        }
        public static StringFormat Line(){
            return new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Near,FormatFlags=StringFormatFlags.NoWrap,
                Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center};
        }
        public static void Empty(Graphics g,GlassCard card,string heading,string action){
            using(var fmt=Line())using(var b=new SolidBrush(card.Ink(Primary))){
                float y=(card.Height-Height)*.5f;
                g.DrawString(heading,card.Fonts.Get(Title,Strong),b,new RectangleF(GlassCard.Padding,16+y,290,32),fmt);
                g.DrawString(action,card.Fonts.Get(32,2),b,new RectangleF(GlassCard.Padding,58+y,290,56),fmt);
            }
        }
    }
    public static class Pager {
        const int Gap=41,Y=WidgetKit.Footer;
        static int First(int n,int index){return Math.Max(0,Math.Min(index-2,n-5));}
        static float Dot(int n,int i,float x){return x+(i-(n-1)*.5f)*11;}
        public static int Direction(Keys keys){
            return keys==Keys.Left||keys==Keys.PageUp?-1:keys==Keys.Right||keys==Keys.PageDown?1:0;
        }
        public static int Hit(int n,int index,float x,float y,float zoom,float center=268){
            float half=Math.Max(16,14/zoom);
            if(n<2 || Math.Abs(y-Y)>half)return -1;
            int count=Math.Min(5,n);
            for(int i=0;i<count;i++)if(Math.Abs(x-Dot(count,i,center))<=5.5f)return 10+First(n,index)+i;
            if(Math.Abs(x-(center-Gap))<=half)return 4;
            return Math.Abs(x-(center+Gap))<=half?5:-1;
        }
        public static void Draw(Graphics g,GlassCard card,int n,int index,float hover,bool keyboard,float center=268){
            if(n<2)return;
            int count=Math.Min(5,n),first=First(n,index);
            for(int i=0;i<count;i++){
                bool on=first+i==index;
                float r=on?3:2.35f;
                using(var b=new SolidBrush(card.Ink(on?248:123+(int)(42*hover))))
                    g.FillEllipse(b,Dot(count,i,center)-r,Y-r,2*r,2*r);
            }
            if(keyboard)WidgetKit.Focus(g,card.Ink(255),center-53,Y-11,106,22);
            if(hover<=0)return;
            using(var p=new Pen(card.Ink((int)(229*hover)),WidgetKit.Stroke)){
                p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                for(int dir=-1;dir<=1;dir+=2){
                    float x=center+dir*Gap,d=WidgetKit.Icon/7;
                    g.DrawLines(p,new[]{new PointF(x-dir*d,Y-4),new PointF(x+dir*d,Y),new PointF(x-dir*d,Y+4)});
                }
            }
        }
    }
    // Each channel retargets from its current value, including mid-fade reversals.
    public sealed class Fade {
        float origin,target;
        double since;
        public float Value { get; private set; }
        public bool Update(bool on,double now,bool animate,double duration){
            float next=on?1:0;
            if(!animate){origin=target=Value=next;return false;}
            if(target!=next){origin=Value;target=next;since=now;}
            float t=WidgetKit.Ease((now-since)/duration);
            Value=origin+(target-origin)*t;
            return t<1 && origin!=target;
        }
    }


}
