using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {

// Forms a card out of a small glowing pill, and melts it back again. It works
// on the finished frame, so the widget underneath keeps drawing as usual.
public sealed class GlassMorph {
    public const int Appear=640,Vanish=440;
    readonly Stopwatch watch=new Stopwatch();
    bool active,leaving;
    int[] pixels,spare;
    public bool Active {get{return active;}}
    public byte Opacity {get;private set;}
    public GlassMorph(){Opacity=255;}
    // The clock starts with the first frame, not while the widget is loading.
    public void Start(bool appear){active=true;leaving=!appear;watch.Reset();Opacity=(byte)(appear?0:255);}
    public void Stop(){active=false;watch.Reset();pixels=spare=null;Opacity=(byte)(leaving?0:255);}

    static float Smooth(double t){t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));}
    static float Mix(float a,float b,float t){return a+(b-a)*t;}
    // Passes the full size once by a few pixels, then settles.
    static float Spring(double t){return t<=0?0:t>=1?1:(float)(1-Math.Exp(-6.6*t)*Math.Cos(7.4*t));}
    static float Back(double t){return (float)(1-t*t*(2.3*t-1.3));}

    public void Paint(Bitmap frame,float scale,bool light){
        if(!active)return;
        if(!watch.IsRunning)watch.Start();
        double t=watch.Elapsed.TotalMilliseconds/(leaving?Vanish:Appear);
        if(t>=1){
            Stop();
            if(leaving)using(var g=Graphics.FromImage(frame))g.Clear(Color.Transparent);
            return;
        }
        PaintAt(frame,scale,light,t);
    }
    internal void PaintAt(Bitmap frame,float scale,bool light,double t){
        // Width moves first and height follows, like a drop being pulled.
        float wide=leaving?Back(t):Spring(t),tall=leaving?Back(Math.Min(1,t*1.06)):Spring((t-.06)/.94);
        float haze=leaving?Smooth(t/.62):1-Smooth(t/.74),glow=leaving?Smooth(t/.8):1-Smooth((t-.04)/.62);
        float settled=leaving?1-Smooth(t/.4):Smooth((t-.5)/.3);
        Opacity=(byte)Math.Round(255*(leaving?1-Smooth((t-.7)/.3):Smooth(t/.15)));
        float margin=GlassCard.P*scale,W=frame.Width-2*margin,H=frame.Height-2*margin;
        float w=Mix(W*.44f,W,wide),h=Mix(H*.40f,H,tall);
        var box=new RectangleF((frame.Width-w)/2,(frame.Height-h)/2,w,h);
        float round=Math.Min(Math.Min(w,h)/2,Mix(h/2,GlassCard.Corner*scale,Smooth((Math.Min(wide,tall)-.35)/.6)));
        using(var whole=(Bitmap)frame.Clone())
        using(var soft=Blur(frame,13*scale*haze))
        using(var g=Graphics.FromImage(frame)){
            g.Clear(Color.Transparent);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            // The finished card brings its own shadow. Until then draw a light one.
            if(settled>0){
                float sx=w/W,sy=h/H;
                Draw(g,whole,new RectangleF(box.X-margin*sx,box.Y-margin*sy,frame.Width*sx,frame.Height*sy),settled);
            }
            // Bezier shoulders match the card. A full pill needs true arcs.
            using(var path=round>=Math.Min(w,h)*.46f?Pill(box,round):GlassCard.Shape(box.X,box.Y,box.Width,box.Height,round)){
                if(settled<1)for(int i=3;i>0;i--)using(var shade=new Pen(Color.FromArgb((int)(13*(1-settled)),0,0,0),i*4*scale))g.DrawPath(shade,path);
                // Keep the soft copy solid until the sharp card is complete. Fading
                // one into the other would let the desktop show through both.
                if(settled<1 || haze>0)using(var brush=new TextureBrush(soft,WrapMode.TileFlipXY)){
                    float k=soft.Width/(float)frame.Width;
                    brush.TranslateTransform(box.X,box.Y);brush.ScaleTransform(w/(W*k),h/(H*k));brush.TranslateTransform(-margin*k,-margin*k);
                    g.FillPath(brush,path);
                }
                using(var bloom=new SolidBrush(Color.FromArgb((int)(glow*(light?165:112)),Color.White)))g.FillPath(bloom,path);
                float rim=Math.Max(glow,1-settled);
                if(rim>.01f)using(var shine=new LinearGradientBrush(RectangleF.Inflate(box,2,2),Color.White,Color.White,58f)){
                    int bright=(int)(235*rim),dim=(int)(40*rim);
                    shine.InterpolationColors=new ColorBlend{Positions=new[]{0f,.3f,.7f,1f},Colors=new[]{
                        Color.FromArgb(bright,Color.White),Color.FromArgb(dim,Color.White),Color.FromArgb(dim,Color.White),Color.FromArgb(bright,Color.White)}};
                    using(var pen=new Pen(shine,1.7f*scale))g.DrawPath(pen,path);
                }
            }
        }
    }
    static GraphicsPath Pill(RectangleF r,float radius){
        var p=new GraphicsPath();float d=radius*2;
        p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    static void Draw(Graphics g,Bitmap image,RectangleF to,float alpha){
        using(var attrs=new ImageAttributes()){
            attrs.SetColorMatrix(new ColorMatrix{Matrix33=alpha});
            g.DrawImage(image,new[]{to.Location,new PointF(to.Right,to.Top),new PointF(to.Left,to.Bottom)},
                new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel,attrs);
        }
    }
    // Two box passes. A strong blur hides detail, so it runs at half size.
    Bitmap Blur(Bitmap source,float radius){
        bool half=radius>=6;
        int w=half?(source.Width+1)/2:source.Width,h=half?(source.Height+1)/2:source.Height;
        var result=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(result)){
            g.CompositingMode=CompositingMode.SourceCopy;
            if(half){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(source,new Rectangle(0,0,w,h));}
            else g.DrawImageUnscaled(source,0,0);
        }
        int r=(int)Math.Round(radius*(half?.5f:1)*.6f);
        if(pixels==null || pixels.Length<w*h){pixels=new int[w*h];spare=new int[w*h];}
        var data=result.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,result.PixelFormat);
        try{
            for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),pixels,y*w,w);
            // Leave out the shadow, or its black would bleed into the corners.
            for(int i=0;i<w*h;i++)if(((pixels[i]>>24)&255)<250)pixels[i]=0;
            for(int pass=0;pass<(half?2:1) && r>0;pass++){Rows(pixels,spare,w,h,r);Rows(spare,pixels,h,w,r);}
            // The shape decides the edge, so give the blurred rim full strength.
            for(int i=0;i<w*h;i++){
                int c=pixels[i],a=(c>>24)&255;
                if(a==0 || a==255)continue;
                pixels[i]=unchecked((int)0xff000000)|Math.Min(255,((c>>16)&255)*255/a)<<16|Math.Min(255,((c>>8)&255)*255/a)<<8|Math.Min(255,(c&255)*255/a);
            }
            for(int y=0;y<h;y++)Marshal.Copy(pixels,y*w,IntPtr.Add(data.Scan0,y*data.Stride),w);
        }finally{result.UnlockBits(data);}
        return result;
    }
    // Averages along each row and writes it as a column, so two calls restore the layout.
    static void Rows(int[] from,int[] to,int w,int h,int r){
        int n=2*r+1;
        for(int y=0;y<h;y++){
            int a=0,red=0,green=0,blue=0,row=y*w;
            for(int x=-r;x<=r;x++){int c=from[row+Math.Max(0,Math.Min(w-1,x))];a+=(c>>24)&255;red+=(c>>16)&255;green+=(c>>8)&255;blue+=c&255;}
            for(int x=0,at=y;x<w;x++,at+=h){
                to[at]=(a/n)<<24|(red/n)<<16|(green/n)<<8|(blue/n);
                int i=from[row+Math.Min(w-1,x+r+1)],o=from[row+Math.Max(0,x-r)];
                a+=((i>>24)&255)-((o>>24)&255);red+=((i>>16)&255)-((o>>16)&255);green+=((i>>8)&255)-((o>>8)&255);blue+=(i&255)-(o&255);
            }
        }
    }
}
}
