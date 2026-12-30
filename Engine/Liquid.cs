using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Glasshouse.Rendering {

// A drop of clear glass lying on a picture, in logical units. It bends what is
// under its edge, catches light from two sides and casts a soft shadow.
struct Drop {
    public float X,Y,Wide,High,Round;
    // From 0, not there, to 1.
    public float Power;
    const float Band=15;
    // Depth is measured inwards from the edge, and the normal points outwards.
    public float Depth(float x,float y,out float nx,out float ny){
        float px=x-X,py=y-Y,ax=Math.Abs(px)-(Wide-Round),ay=Math.Abs(py)-(High-Round);
        nx=ny=0;
        if(ax<=0 || ay<=0){
            if(ax>ay){nx=px<0?-1:1;return Round-ax;}
            ny=py<0?-1:1;return Round-ay;
        }
        float length=(float)Math.Sqrt(ax*ax+ay*ay);
        nx=ax/length*(px<0?-1:1);ny=ay/length*(py<0?-1:1);
        return Round-length;
    }
    // Light entering a rounded edge arrives from further in.
    public float Push(float depth){
        float near=1-Math.Max(0,depth)/Math.Min(Band,High*.9f);
        return near<=0?0:near*near*13*Power;
    }
    // Works on premultiplied colour. The edges facing up and left are brightest.
    public void Light(float depth,float nx,float ny,float x,float y,bool bright,ref float r,ref float g,ref float b,ref float a){
        if(depth<-9)return;
        float cover=depth+.5f;cover=cover<0?0:cover>1?1:cover;
        if(cover<1){
            float mx,my,under=-Depth(x,y-2.6f,out mx,out my);
            if(under<9)Over(ref r,ref g,ref b,ref a,0,(1-cover)*Power*(bright?.13f:.24f)*(float)Math.Exp(-Math.Max(0,under)*Math.Max(0,under)/17));
        }
        if(cover<=0)return;
        float strength=cover*Power,face=-.42f*nx-.91f*ny,lit=face>0?face*face*face:-.78f*face*face*face;
        Over(ref r,ref g,ref b,ref a,255,strength*(bright?.17f:.055f));
        if(depth>22)return;
        float edge=(depth-1.1f)/.9f;
        // A thin contour keeps clear glass visible on a white card.
        float rim=(depth-2.9f)/1.6f;
        Over(ref r,ref g,ref b,ref a,0,strength*(float)Math.Exp(-rim*rim)*(bright?.15f:.09f)*(1-.7f*lit));
        Over(ref r,ref g,ref b,ref a,255,strength*Math.Min(1,(float)Math.Exp(-edge*edge)*(.20f+.72f*lit)+(float)Math.Exp(-depth/5f)*.26f*lit));
    }
    static void Over(ref float r,ref float g,ref float b,ref float a,float tone,float alpha){
        if(alpha<=.002f)return;
        r+=(tone-r)*alpha;g+=(tone-g)*alpha;b+=(tone-b)*alpha;a+=(255-a)*alpha;
    }
}

// Changes one page into the next. A drop of glass glides across. Ahead of it the
// old page drifts away and softens, and behind it the new one comes into focus.
// The picture depends only on the position, so it can stop or turn back anywhere.
public sealed class LiquidPages : IDisposable {
    readonly int w,h,hw,hh;
    readonly float scale;
    readonly int[] first,second,output,spare;
    readonly int[] softFirst,softSecond;
    readonly Bitmap canvas;
    public LiquidPages(Size size,float dpi){
        if(size.Width<8 || size.Height<8)throw new ArgumentOutOfRangeException("size");
        w=size.Width;h=size.Height;scale=dpi;hw=(w+1)/2;hh=(h+1)/2;
        first=new int[w*h];second=new int[w*h];output=new int[w*h];
        softFirst=new int[4*hw*hh];softSecond=new int[4*hw*hh];spare=new int[8*hw*hh];
        canvas=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    }
    static float Smooth(float t){t=t<0?0:t>1?1:t;return t*t*(3-2*t);}
    // The caller owns the pages. Clear areas, in logical units, stay empty of
    // text because fixed controls are drawn there.
    public void Draw(Graphics target,double position,Func<int,Bitmap> pageAt,bool bright,params RectangleF[] clear){
        int slot=(int)Math.Floor(position+1e-6);
        float part=Math.Max(0,(float)(position-slot));
        if(part<.0005f){target.DrawImageUnscaled(pageAt(slot),0,0);return;}
        Pixels.Read(pageAt(slot),first);Pixels.Read(pageAt(slot+1),second);
        Compose(part,bright,clear);
        target.DrawImageUnscaled(canvas,0,0);
    }
    void Compose(float part,bool bright,RectangleF[] clear){
        float W=w/scale,H=h/scale,swell=(float)Math.Sin(Math.PI*part);
        float half=Math.Max(34,Math.Min(66,W*.13f)),reach=half*.55f;
        var drop=new Drop{X=W+reach-(W+2*reach)*part,Y=H/2,Wide=half*(.72f+.28f*swell),High=(H/2-14)*(.62f+.32f*swell),
            Power=Smooth(Math.Min(part,1-part)/.17f)};
        drop.Round=Math.Min(drop.Wide,drop.High);
        float drift=W*.24f,leave=part*drift,arrive=(1-part)*drift;
        // Both pages are sharp at rest. Blur is mixed in, so it can come and go.
        float haze=Smooth(part/.5f),mist=Smooth((1-part)/.62f);
        float fade=1-.55f*Smooth(part/.8f),appear=Smooth(part/.55f);
        int radius=Math.Max(1,(int)Math.Round(3.2f*scale));
        Parallel.Invoke(delegate{if(haze>0)Soften(first,softFirst,0,radius);},delegate{if(mist>0)Soften(second,softSecond,4*hw*hh,radius);});
        float inv=1/scale,seam=drop.Wide*.8f;
        // Nothing may cross the edge of the card. Text fades just before it.
        const float edge=GlassCard.P+1;
        int from=(int)Math.Ceiling(edge*scale),to=w-from;
        Array.Clear(output,0,output.Length);
        Parallel.For(0,h,y=>{
            var sum=new float[4];
            float ly=(y+.5f)*inv;
            for(int x=from;x<to;x++){
                float lx=(x+.5f)*inv,nx,ny;
                if(Math.Abs(lx-drop.X)>drop.Wide+9){
                    Mix(lx,ly,drop.X,seam,leave,arrive,haze,mist,fade,appear,clear,sum);
                    float dim=Math.Min(1,(Math.Min(lx,W-lx)-edge)/9);
                    if(sum[3]>0)output[y*w+x]=Pixels.Pack(sum[0]*dim,sum[1]*dim,sum[2]*dim,sum[3]*dim);
                    continue;
                }
                float depth=drop.Depth(lx,ly,out nx,out ny);
                float u=lx,v=ly,push=depth>0?drop.Push(depth):0,split=push*.10f;
                if(depth>0){
                    // The middle magnifies slightly.
                    float near=1-.05f*drop.Power;
                    u=drop.X+(lx-drop.X)*near-nx*push;v=drop.Y+(ly-drop.Y)*near-ny*push;
                }
                float r,g,b,a;
                Mix(u,v,drop.X,seam,leave,arrive,haze,mist,fade,appear,clear,sum);
                r=sum[0];g=sum[1];b=sum[2];a=sum[3];
                if(split>.12f){
                    // Red and blue bend by slightly different amounts.
                    Mix(u-nx*split,v-ny*split,drop.X,seam,leave,arrive,haze,mist,fade,appear,clear,sum);r=sum[0];a=Math.Max(a,sum[3]);
                    Mix(u+nx*split,v+ny*split,drop.X,seam,leave,arrive,haze,mist,fade,appear,clear,sum);b=sum[2];a=Math.Max(a,sum[3]);
                }
                float keep=Math.Min(1,(Math.Min(lx,W-lx)-edge)/9);
                r*=keep;g*=keep;b*=keep;a*=keep;
                drop.Light(depth,nx,ny,lx,ly,bright,ref r,ref g,ref b,ref a);
                output[y*w+x]=Pixels.Pack(r,g,b,a);
            }
        });
        Pixels.Write(canvas,output);
    }
    void Mix(float u,float v,float middle,float seam,float leave,float arrive,float haze,float mist,float fade,float appear,RectangleF[] clear,float[] sum){
        sum[0]=sum[1]=sum[2]=sum[3]=0;
        float open=1;
        foreach(var box in clear){
            float gap=Math.Max(Math.Max(box.Left-u,u-box.Right),Math.Max(box.Top-v,v-box.Bottom));
            open*=Smooth(gap/7);
        }
        if(open<=0)return;
        float side=Smooth((u-middle)/(2*seam)+.5f);
        Add(first,softFirst,u+leave,v,haze,(1-side)*fade*open,sum);
        Add(second,softSecond,u-arrive,v,mist,side*appear*open,sum);
    }
    void Add(int[] page,int[] soft,float u,float v,float blur,float strength,float[] sum){
        if(strength<=.003f)return;
        float x=u*scale-.5f,y=v*scale-.5f;
        if(x<0 || y<0 || x>=w-1 || y>=h-1)return;
        if(blur<1){
            int i=(int)x,j=(int)y,at=j*w+i,p=page[at],q=page[at+1],s=page[at+w],t=page[at+w+1];
            if((p|q|s|t)!=0){
                float fx=x-i,fy=y-j,k=strength*(1-blur),k0=(1-fx)*(1-fy)*k,k1=fx*(1-fy)*k,k2=(1-fx)*fy*k,k3=fx*fy*k;
                sum[0]+=((p>>16)&255)*k0+((q>>16)&255)*k1+((s>>16)&255)*k2+((t>>16)&255)*k3;
                sum[1]+=((p>>8)&255)*k0+((q>>8)&255)*k1+((s>>8)&255)*k2+((t>>8)&255)*k3;
                sum[2]+=(p&255)*k0+(q&255)*k1+(s&255)*k2+(t&255)*k3;
                sum[3]+=((p>>24)&255)*k0+((q>>24)&255)*k1+((s>>24)&255)*k2+((t>>24)&255)*k3;
            }
        }
        if(blur>0){
            x=Math.Max(0,Math.Min(hw-1.001f,x*.5f-.25f));y=Math.Max(0,Math.Min(hh-1.001f,y*.5f-.25f));
            int i=(int)x,j=(int)y,at=j*hw+i,n=hw*hh,last=at+3*n;
            if((soft[last]|soft[last+1]|soft[last+hw]|soft[last+hw+1])==0)return;
            float fx=x-i,fy=y-j,k=strength*blur/16;
            for(int lane=0;lane<4;lane++,at+=n)
                sum[lane]+=((soft[at]*(1-fx)+soft[at+1]*fx)*(1-fy)+(soft[at+hw]*(1-fx)+soft[at+hw+1]*fx)*fy)*k;
        }
    }
    // Half size, with 4 extra bits so faint marks survive.
    void Soften(int[] page,int[] soft,int offset,int radius){
        int n=hw*hh;
        for(int y=0;y<hh;y++){
            int y0=y*2*w,y1=Math.Min(h-1,y*2+1)*w;
            for(int x=0;x<hw;x++){
                int x0=x*2,x1=Math.Min(w-1,x0+1),at=y*hw+x;
                int p=page[y0+x0],q=page[y0+x1],s=page[y1+x0],t=page[y1+x1];
                if((p|q|s|t)==0){soft[at]=soft[at+n]=soft[at+2*n]=soft[at+3*n]=0;continue;}
                soft[at]=(((p>>16)&255)+((q>>16)&255)+((s>>16)&255)+((t>>16)&255))*4;
                soft[at+n]=(((p>>8)&255)+((q>>8)&255)+((s>>8)&255)+((t>>8)&255))*4;
                soft[at+2*n]=((p&255)+(q&255)+(s&255)+(t&255))*4;
                soft[at+3*n]=(((p>>24)&255)+((q>>24)&255)+((s>>24)&255)+((t>>24)&255))*4;
            }
        }
        Parallel.For(0,4,lane=>{
            for(int pass=0;pass<2;pass++){
                Pixels.Box(soft,lane*n,spare,offset+lane*n,hw,hh,radius);Pixels.Box(spare,offset+lane*n,soft,lane*n,hh,hw,radius);
            }
        });
    }
    public void Dispose(){canvas.Dispose();}
}

// The marker behind the chosen item of a row. At rest it is a plain frosted
// pill. To move, it lifts into a clear drop, stretches along the way and settles.
sealed class LiquidPill : IDisposable {
    const int Time=460;
    readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();
    RectangleF from,to;
    Bitmap labels,canvas;
    int[] input,output;
    static int Length {get{return GlassMorph.Timed(Time);}}
    public bool Moving {get{return watch.IsRunning && watch.ElapsedMilliseconds<Length;}}
    double Phase {get{return Math.Min(1,watch.Elapsed.TotalMilliseconds/Length);}}
    // How far it has lifted from its frosted state.
    public float Lift {get{return Moving?LiftAt(Phase):0;}}
    static float LiftAt(double t){return Smooth(t/.18)*(1-Smooth((t-.52)/.48));}
    static float Smooth(double t){t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));}
    public RectangleF Box {get{return Moving?BoxAt(Phase):to;}}
    // The front edge sets off first and the back edge catches up.
    RectangleF BoxAt(double t){
        float lead=(float)PageMotion.Flow(t,9.5),trail=(float)PageMotion.Flow(t,6.2);
        bool right=to.X>=from.X;
        float left=from.Left+(to.Left-from.Left)*(right?trail:lead),end=from.Right+(to.Right-from.Right)*(right?lead:trail);
        return RectangleF.FromLTRB(left,to.Top,end,to.Bottom);
    }
    public void Place(RectangleF box,bool animate){
        if(box==to)return;
        if(!animate || to.IsEmpty || to.Y!=box.Y){to=box;watch.Reset();return;}
        from=Box;to=box;watch.Restart();
    }
    public void Forget(){to=RectangleF.Empty;watch.Reset();}
    // Redraws the labels as seen through the drop. The area is in logical units.
    public void Draw(Graphics g,RectangleF area,float scale,bool bright,Action<Graphics> paint){
        int w=(int)Math.Ceiling(area.Width*scale),h=(int)Math.Ceiling(area.Height*scale);
        if(labels==null || labels.Width!=w || labels.Height!=h){
            Release();
            labels=new Bitmap(w,h,PixelFormat.Format32bppPArgb);canvas=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            input=new int[w*h];output=new int[w*h];
        }
        using(var layer=Graphics.FromImage(labels)){
            layer.Clear(Color.Transparent);layer.ScaleTransform(scale,scale);layer.TranslateTransform(-area.X,-area.Y);
            layer.SmoothingMode=g.SmoothingMode;layer.TextRenderingHint=g.TextRenderingHint;
            paint(layer);
        }
        Pixels.Read(labels,input);
        var box=Box;float lift=Lift;
        box.Inflate(3.5f*lift,3.5f*lift);
        var drop=new Drop{X=box.X+box.Width/2-area.X,Y=box.Y+box.Height/2-area.Y,Wide=box.Width/2,High=box.Height/2,Power=lift};
        drop.Round=Math.Min(drop.Wide,9+(drop.High-9)*Math.Min(1,lift*1.6f));
        float inv=1/scale;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float lx=(x+.5f)*inv,ly=(y+.5f)*inv,nx,ny,depth=drop.Depth(lx,ly,out nx,out ny),r,gr,b,a;
            float u=lx,v=ly;
            if(depth>0){
                float push=drop.Push(depth)*.55f,near=1-.09f*lift;
                u=drop.X+(lx-drop.X)*near-nx*push;v=drop.Y+(ly-drop.Y)*near-ny*push;
            }
            Pixels.Sample(input,w,h,u*scale-.5f,v*scale-.5f,out r,out gr,out b,out a);
            drop.Light(depth,nx,ny,lx,ly,bright,ref r,ref gr,ref b,ref a);
            output[y*w+x]=Pixels.Pack(r,gr,b,a);
        }
        Pixels.Write(canvas,output);
        var corner=new[]{new PointF(area.X,area.Y)};
        g.TransformPoints(System.Drawing.Drawing2D.CoordinateSpace.Device,System.Drawing.Drawing2D.CoordinateSpace.World,corner);
        var saved=g.Save();g.ResetTransform();
        g.DrawImageUnscaled(canvas,(int)Math.Round(corner[0].X),(int)Math.Round(corner[0].Y));
        g.Restore(saved);
    }
    void Release(){if(labels!=null)labels.Dispose();if(canvas!=null)canvas.Dispose();labels=canvas=null;}
    public void Dispose(){Release();}
}

// Shared access to 32-bit premultiplied bitmaps.
static class Pixels {
    public static void Read(Bitmap image,int[] to){
        int w=image.Width,h=image.Height;
        if(to.Length!=w*h || image.PixelFormat!=PixelFormat.Format32bppPArgb)throw new ArgumentException("Expected a matching 32-bit premultiplied image.");
        var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),to,y*w,w);}
        finally{image.UnlockBits(data);}
    }
    public static void Write(Bitmap image,int[] from){
        int w=image.Width,h=image.Height;
        var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try{for(int y=0;y<h;y++)Marshal.Copy(from,y*w,IntPtr.Add(data.Scan0,y*data.Stride),w);}
        finally{image.UnlockBits(data);}
    }
    // Premultiplied colour can never exceed its alpha.
    public static int Pack(float r,float g,float b,float a){
        int A=(int)(a+.5f);if(A<=0)return 0;if(A>255)A=255;
        return A<<24|Fit(r,A)<<16|Fit(g,A)<<8|Fit(b,A);
    }
    static int Fit(float v,int alpha){int n=(int)(v+.5f);return n<0?0:n>alpha?alpha:n;}
    public static void Sample(int[] page,int w,int h,float x,float y,out float r,out float g,out float b,out float a){
        r=g=b=a=0;
        x=x<0?0:x>w-1.001f?w-1.001f:x;y=y<0?0:y>h-1.001f?h-1.001f:y;
        int i=(int)x,j=(int)y,at=j*w+i,p=page[at],q=page[at+1],s=page[at+w],t=page[at+w+1];
        if((p|q|s|t)==0)return;
        float fx=x-i,fy=y-j,k0=(1-fx)*(1-fy),k1=fx*(1-fy),k2=(1-fx)*fy,k3=fx*fy;
        r=((p>>16)&255)*k0+((q>>16)&255)*k1+((s>>16)&255)*k2+((t>>16)&255)*k3;
        g=((p>>8)&255)*k0+((q>>8)&255)*k1+((s>>8)&255)*k2+((t>>8)&255)*k3;
        b=(p&255)*k0+(q&255)*k1+(s&255)*k2+(t&255)*k3;
        a=((p>>24)&255)*k0+((q>>24)&255)*k1+((s>>24)&255)*k2+((t>>24)&255)*k3;
    }
    // Averages along each row and writes it as a column, so two calls restore the layout.
    public static void Box(int[] from,int start,int[] to,int offset,int w,int h,int r){
        int n=2*r+1;
        for(int y=0;y<h;y++){
            int row=start+y*w,sum=0;
            for(int x=0;x<=r && x<w;x++)sum+=from[row+x];
            for(int x=0,at=offset+y;x<w;x++,at+=h){
                to[at]=sum/n;
                if(x+r+1<w)sum+=from[row+x+r+1];
                if(x-r>=0)sum-=from[row+x-r];
            }
        }
    }
}
}
