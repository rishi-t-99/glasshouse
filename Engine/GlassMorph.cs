using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Glasshouse.Rendering {

// Forms a card out of a drop of clear glass, and melts it back again.
//
// The drop is a lens: its middle is truly transparent, its edge bends the
// wallpaper behind it and catches light from two sides. As it spreads out it
// turns milky, frosts over, and the text condenses in place. Nothing is
// stretched, so the contents never look squashed. Melting is the same path
// walked backwards. All of it is worked out per pixel from the finished frame
// and its bare glass, so widgets and popups share one effect.
public sealed class GlassMorph {
    const int Appear=560,Vanish=400;
    static readonly float[] Pace={1.6f,1,.62f};
    public static int Speed=1;
    static int Timed(int milliseconds){return (int)(milliseconds*Pace[Speed]);}
    public static int Leaving {get{return Timed(Vanish);}}
    const float Band=20;
    readonly Stopwatch watch=new Stopwatch();
    bool active,leaving;
    int duration=Appear;
    double skipped;
    // How far the card has formed, from 0 to 1.
    public double Formed {get{return !active?1:leaving?1-Elapsed:Elapsed;}}
    double Elapsed {get{return Math.Min(1,skipped+watch.Elapsed.TotalMilliseconds/duration);}}
    float anchorX=.5f,anchorY=.5f;
    int[] front,glass,wall,red,green,blue,spare;
    int wallWidth,wallHeight,wallX,wallY;
    Point wallAt;Size wallFor;bool walled;
    public bool Active {get{return active;}}

    // The clock starts with the first frame, not while the widget is loading.
    // The anchor is where the drop lands, from 0 to 1 across the card.
    // Skip is how much of the path is already behind it, for one that was cut short.
    public void Start(bool appear,int milliseconds=0,float x=.5f,float y=.5f,double skip=0){
        active=true;leaving=!appear;walled=false;watch.Reset();
        duration=Timed(milliseconds>0?milliseconds:appear?Appear:Vanish);anchorX=x;anchorY=y;skipped=Math.Max(0,Math.Min(.95,skip));
    }
    public void Stop(){
        active=false;watch.Reset();
        front=glass=wall=red=green=blue=spare=null;
    }
    static float Smooth(double t){t=Math.Max(0,Math.Min(1,t));return (float)(t*t*(3-2*t));}
    static float Unit(float t){return t<0?0:t>1?1:t;}
    // Critically damped, like something heavy and wet. It never overshoots.
    static float Flow(double t,double speed){
        Func<double,double> f=v=>1-(1+speed*v)*Math.Exp(-speed*v);
        return (float)(f(Math.Max(0,Math.Min(1,t)))/f(1));
    }

    // Frame holds the finished card and receives the effect. Back is its glass alone.
    public void Paint(Bitmap frame,Bitmap back,Frost frost,Rectangle monitor,Point origin,float scale,float corner){
        if(!active)return;
        if(!watch.IsRunning)watch.Start();
        double t=Elapsed;
        if(t>=1){
            bool clear=leaving;
            Stop();
            if(clear)using(var g=Graphics.FromImage(frame))g.Clear(Color.Transparent);
            return;
        }
        PaintAt(frame,back,frost,monitor,origin,scale,corner,leaving?1-t:t);
    }
    internal void PaintAt(Bitmap frame,Bitmap back,Frost frost,Rectangle monitor,Point origin,float scale,float corner,double t){
        int w=frame.Width,h=frame.Height;
        Read(frame,ref front);Read(back,ref glass);
        if(!walled || wallAt!=origin || wallFor!=frame.Size){
            wall=frost==null?null:frost.Clear(monitor,new Rectangle(origin,frame.Size),out wallWidth,out wallHeight,out wallX,out wallY);
            walled=true;wallAt=origin;wallFor=frame.Size;
        }
        // The card's corners are squarer than a circle, hence the .87 below.
        // Timeline. Every curve overlaps the next one, so no step is visible.
        float presence=Smooth(t/.16),milk=Smooth((t-.05)/.22)*(1-Smooth((t-.30)/.40));
        float frosted=Smooth((t-.26)/.46),ink=Smooth((t-.16)/.30),done=Smooth((t-.74)/.26);
        float haze=15*(1-Smooth((t-.22)/.56)),sharp=Unit(1-haze/3.2f);
        float zoom=1-.05f*(1-Smooth(t/.62)),thick=presence*(1-.80f*Smooth((t-.34)/.5));

        float W=w/scale-2*GlassCard.P,H=h/scale-2*GlassCard.P;
        float wide=Flow(t,8.6),tall=Flow(t,7.4);
        float w0=Math.Min(W*.36f,118),h0=Math.Min(H*.42f,66);
        w0*=.72f+.28f*presence;h0*=.72f+.28f*presence;
        float bw=w0+(W-w0)*wide,bh=h0+(H-h0)*tall;
        float left=GlassCard.P+(W-bw)*anchorX,top=GlassCard.P+(H-bh)*anchorY;
        float half=Math.Min(bw,bh)/2,round=Math.Min(half,half+(corner*.87f-half)*Smooth((Math.Min(wide,tall)-.25)/.7));
        float cx=left+bw/2,cy=top+bh/2,ex=bw/2-round,ey=bh/2-round;
        float band=Math.Min(Band,half*.92f),bend=24*thick;

        int hw=(w+1)/2,hh=(h+1)/2;
        if(ink>0 && sharp<1)Soften(w,h,hw,hh,Math.Max(1,(int)Math.Round(haze*scale*.30f)));
        float inv=1/scale,middleX=w*.5f,middleY=h*.5f;
        Parallel.For(0,h,y=>{
            float py=(y+.5f)*inv-cy,ay=Math.Abs(py)-ey;
            int row=y*w;
            for(int x=0;x<w;x++){
                int i=row+x,full=front[i];
                float px=(x+.5f)*inv-cx,ax=Math.Abs(px)-ex,d,nx=0,ny=0;
                if(ax<=0 || ay<=0){
                    if(ax>ay){d=round-ax;nx=px<0?-1:1;}else{d=round-ay;ny=py<0?-1:1;}
                }else{
                    float len=(float)Math.Sqrt(ax*ax+ay*ay);d=round-len;
                    nx=ax/len*(px<0?-1:1);ny=ay/len*(py<0?-1:1);
                }
                float cover=Unit(.5f+d*scale),a=0,r=0,g=0,b=0;
                if(cover>0){
                    float near=d<band?1-Math.Max(0,d)/band:0;
                    if(near>0 && thick>.01f){
                        // Light entering a rounded edge arrives from further in. Red
                        // and blue bend by slightly different amounts.
                        float push=bend*near*near*scale,far=Unit(near*1.9f)*Unit(thick*1.6f),one,two,three;
                        if(wall!=null){
                            Look(x-nx*push*1.07f,y-ny*push*1.07f,out r,out one,out two);
                            Look(x-nx*push,y-ny*push,out one,out g,out two);
                            Look(x-nx*push*.93f,y-ny*push*.93f,out one,out three,out b);
                        }else{int c=glass[i];r=(c>>16)&255;g=(c>>8)&255;b=c&255;}
                        // Glass gathers a little light towards its lit side.
                        float lift=1+.10f*near*(-ny);
                        r=Math.Min(255,r*lift)*far;g=Math.Min(255,g*lift)*far;b=Math.Min(255,b*lift)*far;a=far;
                    }
                    Over(ref r,ref g,ref b,ref a,255,255,255,.05f*presence);
                    int under=glass[i];
                    float br=(under>>16)&255,bg=(under>>8)&255,bb=under&255,ba=((under>>24)&255)/255f;
                    if(frosted>0){
                        r+=(br-r)*frosted;g+=(bg-g)*frosted;b+=(bb-b)*frosted;a+=(ba-a)*frosted;
                    }
                    if(milk>0)Over(ref r,ref g,ref b,ref a,255,255,255,milk*(.30f+.36f*Unit(d/(half*.8f+1))));
                    if(ink>0 && ba>.98f){
                        float dr=((full>>16)&255)-br,dg=((full>>8)&255)-bg,db=(full&255)-bb;
                        if(sharp<1){
                            float sr,sg,sb;
                            Smudge((middleX+(x+.5f-middleX)/zoom)*.5f-.5f,(middleY+(y+.5f-middleY)/zoom)*.5f-.5f,hw,hh,out sr,out sg,out sb);
                            dr=sr+(dr-sr)*sharp;dg=sg+(dg-sg)*sharp;db=sb+(db-sb)*sharp;
                        }
                        float strong=Math.Max(Math.Abs(dr),Math.Max(Math.Abs(dg),Math.Abs(db)));
                        float mark=Math.Max(Unit(strong/80)*.92f,frosted)*ink;
                        if(mark>0){
                            r+=(Limit(br+dr)-r)*mark;g+=(Limit(bg+dg)-g)*mark;b+=(Limit(bb+db)-b)*mark;a+=(1-a)*mark;
                        }
                    }
                    if(d<band && presence>0){
                        // A bright line where the edge faces either light, and a softer
                        // glow behind it. Sides facing neither stay almost clear.
                        float face=-.42f*nx-.91f*ny,lit=face>0?face*face*face:-.78f*face*face*face;
                        float edge=(d-1.15f)/.95f,line=(float)Math.Exp(-edge*edge);
                        float shine=(line*(.13f+.87f*lit)+(float)Math.Exp(-Math.Max(0,d)/5.5f)*.34f*lit)*presence*(1-.55f*frosted)*(1-done);
                        Over(ref r,ref g,ref b,ref a,255,255,255,Unit(shine));
                        // A thin dark contour keeps clear glass visible on white.
                        float rim=(d-3.4f)/1.7f;
                        Over(ref r,ref g,ref b,ref a,0,0,0,(float)Math.Exp(-rim*rim)*.10f*(1-lit)*presence*(1-frosted));
                    }
                    r*=cover;g*=cover;b*=cover;a*=cover;
                }
                if(cover<1){
                    float sy=Math.Abs(py-2.2f)-ey,sx=ax,away=(sx<=0||sy<=0?Math.Max(sx,sy):(float)Math.Sqrt(sx*sx+sy*sy))-round;
                    if(away<9){
                        float shade=.15f*presence*(float)Math.Exp(-Math.Max(0,away)*Math.Max(0,away)/19);
                        a+=(1-a)*shade;
                    }
                }
                if(done>0){
                    r+=(((full>>16)&255)-r)*done;g+=(((full>>8)&255)-g)*done;b+=((full&255)-b)*done;a+=(((full>>24)&255)/255f-a)*done;
                }
                int A=(int)(255*a+.5f);if(A<0)A=0;else if(A>255)A=255;
                front[i]=A<<24|Fit(r,A)<<16|Fit(g,A)<<8|Fit(b,A);
            }
        });
        var data=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try{for(int y=0;y<h;y++)Marshal.Copy(front,y*w,IntPtr.Add(data.Scan0,y*data.Stride),w);}
        finally{frame.UnlockBits(data);}
    }
    static float Limit(float v){return v<0?0:v>255?255:v;}
    // Premultiplied colour can never exceed its alpha.
    static int Fit(float v,int alpha){int n=(int)(v+.5f);return n<0?0:n>alpha?alpha:n;}
    static void Over(ref float r,ref float g,ref float b,ref float a,float cr,float cg,float cb,float alpha){
        if(alpha<=0)return;
        r+=(cr-r)*alpha;g+=(cg-g)*alpha;b+=(cb-b)*alpha;a+=(1-a)*alpha;
    }
    static void Read(Bitmap image,ref int[] to){
        int w=image.Width,h=image.Height;
        if(to==null || to.Length!=w*h)to=new int[w*h];
        var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),to,y*w,w);}
        finally{image.UnlockBits(data);}
    }
    // The wallpaper is kept at a quarter of its size. Bent light is soft anyway.
    void Look(float x,float y,out float r,out float g,out float b){
        float u=(x+.5f-wallX)*.25f-.5f,v=(y+.5f-wallY)*.25f-.5f;
        u=u<0?0:u>wallWidth-1.001f?wallWidth-1.001f:u;v=v<0?0:v>wallHeight-1.001f?wallHeight-1.001f:v;
        int i=(int)u,j=(int)v,at=j*wallWidth+i;
        float fx=u-i,fy=v-j,k0=(1-fx)*(1-fy),k1=fx*(1-fy),k2=(1-fx)*fy,k3=fx*fy;
        int p=wall[at],q=wall[at+1],s=wall[at+wallWidth],t=wall[at+wallWidth+1];
        r=((p>>16)&255)*k0+((q>>16)&255)*k1+((s>>16)&255)*k2+((t>>16)&255)*k3;
        g=((p>>8)&255)*k0+((q>>8)&255)*k1+((s>>8)&255)*k2+((t>>8)&255)*k3;
        b=(p&255)*k0+(q&255)*k1+(s&255)*k2+(t&255)*k3;
    }
    void Smudge(float u,float v,int w,int h,out float r,out float g,out float b){
        u=u<0?0:u>w-1.001f?w-1.001f:u;v=v<0?0:v>h-1.001f?h-1.001f:v;
        int i=(int)u,j=(int)v,at=j*w+i;
        float fx=u-i,fy=v-j,k0=(1-fx)*(1-fy),k1=fx*(1-fy),k2=(1-fx)*fy,k3=fx*fy;
        r=(red[at]*k0+red[at+1]*k1+red[at+w]*k2+red[at+w+1]*k3)/16;
        g=(green[at]*k0+green[at+1]*k1+green[at+w]*k2+green[at+w+1]*k3)/16;
        b=(blue[at]*k0+blue[at+1]*k1+blue[at+w]*k2+blue[at+w+1]*k3)/16;
    }
    // Text, icons and art are whatever differs from the bare glass. Blur only
    // that difference, at half size, with 4 extra bits so faint marks survive.
    void Soften(int w,int h,int hw,int hh,int radius){
        int n=hw*hh;
        if(red==null || red.Length!=n){red=new int[n];green=new int[n];blue=new int[n];spare=new int[3*n];}
        Parallel.For(0,hh,y=>{
            int y0=y*2,y1=Math.Min(h-1,y0+1);
            for(int x=0;x<hw;x++){
                int x0=x*2,x1=Math.Min(w-1,x0+1),r=0,g=0,b=0;
                Add(y0*w+x0,ref r,ref g,ref b);Add(y0*w+x1,ref r,ref g,ref b);Add(y1*w+x0,ref r,ref g,ref b);Add(y1*w+x1,ref r,ref g,ref b);
                int at=y*hw+x;red[at]=r*4;green[at]=g*4;blue[at]=b*4;
            }
        });
        var lanes=new[]{red,green,blue};
        Parallel.For(0,3,lane=>{
            for(int pass=0;pass<2;pass++){Box(lanes[lane],0,spare,lane*n,hw,hh,radius);Box(spare,lane*n,lanes[lane],0,hh,hw,radius);}
        });
    }
    void Add(int i,ref int r,ref int g,ref int b){
        int f=front[i],k=glass[i];
        if((k>>24&255)<250)return;
        r+=((f>>16)&255)-((k>>16)&255);g+=((f>>8)&255)-((k>>8)&255);b+=(f&255)-(k&255);
    }
    // Averages along each row and writes it as a column, so two calls restore the layout.
    static void Box(int[] from,int start,int[] to,int offset,int w,int h,int r){
        int n=2*r+1;
        for(int y=0;y<h;y++){
            int row=start+y*w,sum=0;
            for(int x=-r;x<=r;x++)if(x>=0 && x<w)sum+=from[row+x];
            for(int x=0,at=offset+y;x<w;x++,at+=h){
                to[at]=sum/n;
                if(x+r+1<w)sum+=from[row+x+r+1];
                if(x-r>=0)sum-=from[row+x-r];
            }
        }
    }
}
}
