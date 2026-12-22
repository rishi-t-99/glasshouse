using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {

// A feathered front travels across the already composed frames. Each side
// keeps its own text and contrast. The desktop crop never moves or blurs again.
public sealed class FrostFill {
    internal const double Duration=520;
    readonly Stopwatch watch=new Stopwatch();
    int[] prior,row;
    float[] crest;
    int w,h;
    bool light;
    int mode=-1;
    // The first presentation establishes a baseline. Wallpaper changes in Auto
    // continue to use the lens's adaptive transition, not a new fill per crop.
    public void Observe(Bitmap previous,GlassStyle style,bool resolvedLight,bool animate){
        int next=style.Auto?0:style.Light?1:2;
        if(!animate)Stop();
        else if(mode>=0 && mode!=next && previous!=null)Begin(previous,resolvedLight);
        mode=next;
    }
    public bool Active {get{return prior!=null;}}
    public void Stop(){watch.Reset();prior=row=null;crest=null;}
    public void Begin(Bitmap frame,bool toLight){
        w=frame.Width;h=frame.Height;light=toLight;
        prior=new int[w*h];row=new int[w];crest=new float[w];
        var data=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,frame.PixelFormat);
        try{
            for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),prior,y*w,w);
        }finally{frame.UnlockBits(data);}
        for(int x=0;x<w;x++){
            double u=(double)x/w;
            crest[x]=(float)(.12*(u-.5)+.032*Math.Sin(u*7.0-2.5)+.012*Math.Sin(u*12));
        }
        watch.Restart();
    }
    public void Paint(Bitmap frame){
        if(!Active)return;
        double t=watch.Elapsed.TotalMilliseconds/Duration;
        if(t>=1||w!=frame.Width||h!=frame.Height){Stop();return;}
        PaintAt(frame,t);
    }
    internal void PaintAt(Bitmap frame,double t){
        double travel=t*t*(3-2*t);
        float front=(float)(travel*1.50-.25);
        const float half=.10f;
        var data=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadWrite,frame.PixelFormat);
        try{
            for(int y=0;y<h;y++){
                float d=front-(light?1-(float)y/h:(float)y/h);
                if(d>.23f)continue;
                IntPtr address=IntPtr.Add(data.Scan0,y*data.Stride);
                if(d<-.23f){Marshal.Copy(prior,y*w,address,w);continue;}
                Marshal.Copy(address,row,0,w);
                for(int x=0;x<w;x++){
                    int i=y*w+x;
                    float delta=d-crest[x];
                    if(delta>=half+.012f)continue;
                    if(delta<=-half-.012f){row[x]=prior[i];continue;}
                    int old=prior[i],next=row[x];
                    if((next>>24)!=-1)continue;
                    int seed=unchecked((i*374761393)^(x*668265263));
                    seed=unchecked((seed^(seed>>13))*1274126177);
                    float grain=((seed>>16)&255)/255f-.5f;
                    float v=Math.Max(0,Math.Min(1,.5f+(delta+grain*.019f)/(2*half)));
                    int a=(int)(v*v*(3-2*v)*256),b=256-a;
                    int veil=(int)(v*(1-v)*(light?260:165)*(1+grain*.75f));
                    int rb=unchecked((((old&0xff00ff)*b+(next&0xff00ff)*a)>>8)&0xff00ff);
                    int g=(((old&0xff00)*b+(next&0xff00)*a)>>8)&0xff00;
                    rb=unchecked(((((rb*(256-veil))+0xe500ff*veil)>>8)&0xff00ff));
                    g=((g*(256-veil)+0xf600*veil)>>8)&0xff00;
                    row[x]=unchecked((int)0xff000000)|rb|g;
                }
                Marshal.Copy(row,0,address,w);
            }
        }finally{frame.UnlockBits(data);}
    }
}
}