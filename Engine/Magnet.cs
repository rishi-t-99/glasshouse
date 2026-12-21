using System;
using System.Drawing;

namespace Glasshouse.Rendering {

// The pointer stays free. A wider exit radius prevents jitter at the capture edge.
public sealed class Magnet {
    Point? held;
    Rectangle area;
    public void Reset(){held=null;}
    static Rectangle Targets(Size size,Rectangle work,float scale,float dpi,bool legacy){
        if(legacy){
            int shadow=(int)(GlassCard.P*scale);
            return Rectangle.FromLTRB(work.Left-shadow,work.Top-shadow,work.Right-size.Width+shadow,work.Bottom-size.Height+shadow);
        }
        // Margin is measured to the card, independent of zoom and shadow.
        int pad=(int)Math.Round(GlassCard.P*scale);
        int margin=(int)Math.Round(14*dpi);
        int dx=Math.Min(margin,Math.Max(0,(work.Width-size.Width+2*pad)/2))-pad;
        int dy=Math.Min(margin,Math.Max(0,(work.Height-size.Height+2*pad)/2))-pad;
        return Rectangle.FromLTRB(work.Left+dx,work.Top+dy,work.Right-size.Width-dx,work.Bottom-size.Height-dy);
    }
    public static Point Reanchor(Point point,Size oldSize,float oldScale,Size size,float scale,Rectangle work,float dpi,bool legacy){
        var old=Targets(oldSize,work,oldScale,dpi,legacy);
        var next=Targets(size,work,scale,dpi,false);
        if(point.Y!=old.Top && point.Y!=old.Bottom)return point;
        int x;
        if(point.X==old.Left)x=next.Left;
        else if(point.X==old.Right)x=next.Right;
        else if(point.Y==old.Top && point.X==old.Left+old.Width/2)x=next.Left+next.Width/2;
        else return point;
        return new Point(x,point.Y==old.Top?next.Top:next.Bottom);
    }
    public Point Resolve(Point raw,Size size,Rectangle work,float scale,float dpi){
        var targets=Targets(size,work,scale,dpi,false);
        int left=targets.Left,right=targets.Right,top=targets.Top,bottom=targets.Bottom;
        int middle=left+targets.Width/2;
        if(held.HasValue && area==work){
            var p=held.Value;
            if(Math.Abs(raw.X-p.X)<=36*dpi && Math.Abs(raw.Y-p.Y)<=36*dpi)return p;
        }
        held=null;
        // A slow drag can reach the edge before the pointer reaches the edge.
        // Clamp only the candidate, so a neighbouring monitor remains reachable.
        if(!work.Contains(raw.X+size.Width/2,raw.Y+size.Height/2))return raw;
        int x=Math.Min(right,Math.Max(left,raw.X)),y=Math.Min(bottom,Math.Max(top,raw.Y));
        bool upper=Math.Abs(y-top)<=18*dpi,lower=Math.Abs(y-bottom)<=18*dpi;
        if(!upper&&!lower)return raw;
        int target=Math.Abs(x-left)<=18*dpi?left:Math.Abs(x-right)<=18*dpi?right:
                   upper && Math.Abs(x-middle)<=22*dpi?middle:int.MinValue;
        if(target==int.MinValue)return raw;
        area=work;held=new Point(target,upper?top:bottom);
        return held.Value;
    }
}
}