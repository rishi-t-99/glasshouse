using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {

// All distances here are 96 dpi units. The slider controls the blur radius
// (three Gaussian standard deviations) and the strength of the colour wash.
public struct GlassStyle {
    public readonly bool Light,Auto;
    public readonly int Level;
    public readonly int Percent;
    public float Zoom { get { return Percent/100f; } }
    public GlassStyle(bool light,int level,int percent=100,bool auto=false) {
        Auto=auto;
        Percent=Math.Max(75,Math.Min(150,percent));
        Light=light;
        Level=Math.Max(0,Math.Min(100,level));
    }
    public static GlassStyle Default { get { return new GlassStyle(false,60); } }
    public float Radius { get { return 12f+.2f*Level; } }
    public float Tint { get { return .10f+.0065f*Level; } }
}

sealed class Lens {
    const float Corner=GlassCard.Corner, Band=11;
    readonly Size size;
    readonly float panelWidth,panelHeight,corner;
    readonly bool panel;
    readonly float scale;
    readonly int columns,rows,border;
    readonly byte[] tile,pixels;
    readonly long[] colour;
    // Straight sections of a squircle share the same optical coefficients.
    // Keep one copy for each curved corner and one row/column for the middle.
    // Only the grain and the resulting colour are different at every pixel.
    readonly Texel[] sampling;
    readonly int[] across,down;
    readonly short[] lifts;
    readonly sbyte[] grains;
    struct Texel {
        public short u,v,gain;
        public byte alpha;
    }
    static int[] Axis(int count,int edge,int stride){
        var axis=new int[count];
        int skipped=Math.Max(0,count-2*edge-1);
        for(int i=0;i<count;i++)
            axis[i]=(i<=edge?i:Math.Max(edge,i-skipped))*stride;
        return axis;
    }
    readonly byte[] fixedColour;
    readonly Rim[] mask;
    struct Rim {
        public float alpha,gain,lift;
        public static Rim Mix(Rim a,Rim b,float t){
            return new Rim{alpha=a.alpha+(b.alpha-a.alpha)*t,
                gain=a.gain+(b.gain-a.gain)*t,lift=a.lift+(b.lift-a.lift)*t};
        }
    }
    struct Edge {
        public float coverage, shadow, light, shade, grain;
    }

    public int Passes { get; private set; }
    public string Renderer { get; private set; }

    public Lens(Size size, float scale, float width, float height, float radius=Corner, bool isPanel=false) {
        panelWidth=width;panelHeight=height;corner=radius;panel=isPanel;
        this.scale=scale;
        this.size=size;
        border=Math.Max(2,(int)Math.Ceiling((2.4f*scale+1.5f)/4));
        columns=(size.Width+3)/4+2*border+1;rows=(size.Height+3)/4+2*border+1;
        tile=new byte[columns*rows*4];colour=new long[columns*rows];
        int edge=(int)Math.Ceiling((GlassCard.P+Math.Max(corner,Band)+3)*scale)+1;
        int stride=Math.Min(size.Width,edge*2+1);
        across=Axis(size.Width,edge,1);down=Axis(size.Height,edge,stride);
        sampling=new Texel[stride*Math.Min(size.Height,edge*2+1)];
        lifts=new short[checked(size.Width*size.Height)];
        pixels=new byte[checked(lifts.Length*4)];
        if(!panel){
            fixedColour=new byte[pixels.Length];mask=new Rim[sampling.Length];
            grains=new sbyte[lifts.Length];
        }
        BuildProfile();
    }

    static float Unit(float x) { return Math.Max(0,Math.Min(1,x)); }
    static byte Channel(float x) { return (byte)Math.Max(0,Math.Min(255,(int)(x+.5f))); }

    // Superelliptic shoulders with an analytic outward normal. Dividing the
    // implicit distance by the gradient length keeps the band even in corners.
    float EdgeDistance(float x,float y,out float nx,out float ny){
        return Distance(x,y,panelWidth,panelHeight,corner,out nx,out ny);
    }
    internal static float Distance(float x,float y,float w,float h,float radius,out float nx,out float ny){
        float dx=x-w*.5f, dy=y-h*.5f;
        float u=Math.Abs(dx)-(w*.5f-radius), v=Math.Abs(dy)-(h*.5f-radius);
        nx=ny=0;
        if (u<=0 || v<=0) {
            if (u>v) nx=Math.Sign(dx); else ny=Math.Sign(dy);
            return radius-Math.Max(u,v);
        }
        const double n=2.55;
        double a=Math.Pow(u,n-1), b=Math.Pow(v,n-1), length=Math.Sqrt(a*a+b*b);
        nx=(float)(a/length)*Math.Sign(dx);
        ny=(float)(b/length)*Math.Sign(dy);
        double r=Math.Pow(u*a+v*b,1/n);
        return (float)((radius-r)*Math.Pow(r,n-1)/length);
    }

    void BuildProfile() {
        var noise=new Random(713);
        for (int y=0;y<size.Height;y++) for (int x=0;x<size.Width;x++) {
            float fx=(x+.5f)/scale-GlassCard.P, fy=(y+.5f)/scale-GlassCard.P;
            float nx,ny,d=EdgeDistance(fx,fy,out nx,out ny);
            Edge edge=new Edge();
            float ox=0,oy=0;
            edge.coverage=Unit(.5f+d*scale);
            if (edge.coverage<1) {
                float sx,sy;
                float contact=Math.Max(0,-EdgeDistance(fx,fy-1,out sx,out sy));
                float ambient=Math.Max(0,-EdgeDistance(fx,fy-2.2f,out sx,out sy));
                edge.shadow=.12f*(float)Math.Exp(-contact*contact/3.9f)
                           +.085f*(float)Math.Exp(-ambient*ambient/26f);
            }
            if (edge.coverage>0) {
                edge.grain=(float)(noise.NextDouble()+noise.NextDouble()-1)*2.35f;
                if (d<Band) {
                    // The surface bends inwards along its normal, easing to zero at 11 px.
                    float t=Unit(1-d/Band);
                    float bend=t*t*(3-2*t)*.40f;
                    ox=-6*scale*nx*bend;oy=-6*scale*ny*bend;
                    float rim=Unit(.5f+(.86f-d)*scale);
                    float glow=(float)Math.Exp(-Math.Max(0,d)/3.0)*t;
                    float key=Unit(.5f+.39f*ny-.19f*nx);
                    edge.light=rim*(.085f+.22f*key)+glow*(.03f+.082f*key);
                    edge.shade=(1-key)*.23f*glow;
                }
            }
            // Store refraction as quarter-pixel offsets. Only the origin
            // changes on a move, never this profile or the wallpaper filter.
            int j=y*size.Width+x,index=down[y]+across[x];
            lifts[j]=(short)Math.Round(edge.coverage*(255*edge.light+edge.grain)*128);
            sampling[index]=new Texel{
                u=(short)Math.Round(4*ox),v=(short)Math.Round(4*oy),
                gain=(short)Math.Round(edge.coverage*(1-edge.shade)*(1-edge.light)*256),
                alpha=Channel(255*(edge.coverage+(1-edge.coverage)*edge.shadow))
            };
            if(!panel){
                grains[j]=(sbyte)Math.Round(edge.grain*32);
                float a=edge.coverage;
                mask[index]=new Rim{
                    alpha=255*(a+(1-a)*edge.shadow),
                    gain=a*(1-edge.shade)*(1-edge.light),
                    lift=a*255*edge.light
                };
            }
        }
    }

    bool? target;
    float from,mix;
    double began;
    public bool Changing {get;private set;}
    public bool Light {get{return mix>=.5f;}}
    public float Brightness {get;private set;}
    public float ExtraTint {get;private set;}
    internal static bool Resolve(bool? current,float value){
        return value>=(current.HasValue?(current.Value?110:146):128);
    }
    bool wasAuto;
    void Choose(GlassStyle style,float mean,bool animate){
        // Resolve the target before the shared frost compositor takes the frame.
        if(style.Auto!=wasAuto)animate=false;
        wasAuto=style.Auto;
        bool next=style.Auto?Resolve(target,mean):style.Light;
        double now=System.Diagnostics.Stopwatch.GetTimestamp()*1000.0/System.Diagnostics.Stopwatch.Frequency;
        if(!animate || !target.HasValue || !style.Auto){
            Changing=false;mix=next?1:0;
        }else if(next!=target.Value){
            from=mix;began=now;Changing=true;
        }
        target=next;
        if(Changing){
            float t=(float)Math.Min(1,(now-began)/250);
            mix=from+((next?1:0)-from)*t*t*(3-2*t);
            if(t>=1)Changing=false;
        }
    }
    public void Paint(Bitmap back,Frost frost,Rectangle monitor,Point origin,GlassStyle style,Color accent,bool animate=false){
        int dx=(origin.X-monitor.Left)&3,dy=(origin.Y-monitor.Top)&3;
        var first=new Point(origin.X-dx-border*4,origin.Y-dy-border*4);
        if(frost!=null){
            int before=frost.Blurs;
            Renderer=frost.Sample(monitor,first,columns,rows,tile,style.Radius*style.Zoom,panel,scale/style.Zoom);
            Passes+=frost.Blurs-before;
        }else{
            for(int i=0;i<tile.Length;i+=4){tile[i]=112;tile[i+1]=83;tile[i+2]=69;}
        }
        // Measure the visible crop, excluding the outer sampling margin and shadow.
        double sum=0,squares=0;
        int samples=0,inset=border+(int)Math.Round(GlassCard.P*scale/4);
        for(int y=inset;y<rows-inset-1;y+=2)
            for(int x=inset;x<columns-inset-1;x+=2){
                int p=4*(y*columns+x);
                float l=.213f*tile[p+2]+.715f*tile[p+1]+.072f*tile[p];
                sum+=l;squares+=l*l;samples++;
            }
        float mean=Brightness=(float)(sum/Math.Max(1,samples));
        Choose(style,mean,animate);
        float spread=(float)Math.Sqrt(Math.Max(0,squares/Math.Max(1,samples)-mean*mean));
        ExtraTint=style.Auto?.23f*Unit((spread-30)/52):0;
        float tint=Math.Min(.84f,style.Tint+ExtraTint);
        float baseR=79+138*mix+.085f*accent.R;
        float baseG=82+138*mix+.085f*accent.G;
        float baseB=92+134*mix+.085f*accent.B;
        if(panel){
            tint=.64f+.20f*tint;
            baseR=41+203*mix;baseG=46+200*mix;baseB=58+193*mix;
        }
        float darkExposure=Math.Min(1,87/Math.Max(1,mean*(1-tint)+tint*98));
        float exposure=darkExposure+(1-darkExposure)*mix;
        float paper=mix*Unit((184-mean*(1-tint)-tint*235)/Math.Max(1,255-mean*(1-tint)-tint*235));
        // Colour and contrast work is done at 1/16th the pixel count.
        for(int j=0;j<colour.Length;j++){
            int i=j*4;
            float r=(tile[i+2]*(1-tint)+baseR*tint)*exposure;
            float g=(tile[i+1]*(1-tint)+baseG*tint)*exposure;
            float b=(tile[i]*(1-tint)+baseB*tint)*exposure;
            r+=(255-r)*paper; g+=(255-g)*paper; b+=(255-b)*paper;
            // Smoothly compress only the tones that would compete with the text.
            // RMS accounts for saturated colours whose luminance a simple mean misses.
            float lum=(float)Math.Sqrt(.213f*r*r+.715f*g*g+.072f*b*b);
            if (lum>88) {
                float k=1-(1-mix)*(1-(88+25*(lum-88)/(lum-63))/lum);
                r*=k; g*=k; b*=k;
            }
            if (lum<178) {
                float k=mix*(178-lum)*.92f/(255-lum);
                r+=(255-r)*k; g+=(255-g)*k; b+=(255-b)*k;
            }
            colour[j]=((long)Channel(r)<<40)|((long)Channel(g)<<20)|Channel(b);
        }
        SamplePixels(dx*4,dy*4);
        ProtectInk();
        Write(back);
    }

    // Read the finished pixels already in memory, including tint, grain and rim.
    // Return the luminance least favourable to the current foreground polarity.
    static readonly double[] lightness=LightTable();
    static double[] LightTable(){
        var table=new double[256];
        for(int i=0;i<256;i++){
            double s=i/255.0;
            table[i]=s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);
        }
        return table;
    }
    public double GlassLimit(int x0,int y0,int x1,int y1){
        bool light=Light;
        double limit=light?1:0;
        x0=Math.Max(0,x0);x1=Math.Min(size.Width,x1);
        y0=Math.Max(0,y0);y1=Math.Min(size.Height,y1);
        for(int y=y0;y<y1;y++){
            int end=(y*size.Width+x1)*4;
            for(int i=(y*size.Width+x0)*4;i<end;i+=4){
                double l=.2126*lightness[pixels[i+2]]+.7152*lightness[pixels[i+1]]+.0722*lightness[pixels[i]];
                if(light?l<limit:l>limit)limit=l;
            }
        }
        return limit;
    }

    // Scan final glass, including grain and highlight, across the whole text
    // area. Use one tint for the card so the text never gets a patchy backing.
    public int SafetyTint {get;private set;}
    void ProtectInk(){
        var guard=Contrast.For(Light,panel);
        var rr=guard.R;var gg=guard.G;var bb=guard.B;
        int w=size.Width,h=size.Height;
        int inset=(int)Math.Round((GlassCard.P+12)*scale);
        int alpha=0,k=256,v=128,tone=guard.Light?255:0;
        for(int y=inset;y<h-inset;y++){
            int end=((y+1)*w-inset)*4;
            for(int i=(y*w+inset)*4;i<end;i+=4){
                int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
                if(rr[r]+gg[g]+bb[b]>=0)continue;
                if(alpha!=0 && rr[(r*k+v)>>8]+gg[(g*k+v)>>8]+bb[(b*k+v)>>8]>=0)continue;
                alpha=Math.Min(256,guard.Needed(r,g,b)+1);
                k=256-alpha;v=alpha*tone+128;
            }
        }
        SafetyTint=alpha;
        if(alpha==0)return;
        for(int i=0;i<pixels.Length;i+=4){
            if(pixels[i+3]!=255)continue;
            pixels[i]=(byte)((pixels[i]*k+v)>>8);
            pixels[i+1]=(byte)((pixels[i+1]*k+v)>>8);
            pixels[i+2]=(byte)((pixels[i+2]*k+v)>>8);
        }
    }

    // Three 20-bit lanes allow one bilinear interpolation for all three
    // channels. The largest lane is 255 * 16 * 16, so carries cannot mix RGB.
    void SamplePixels(int dx,int dy){
        var grid=colour;
        int j=0;
        for(int row=0;row<size.Height;row++){
          int baseIndex=down[row],baseV=dy+row*4+border*16-6;
          for(int col=0;col<size.Width;col++,j++){
            int i=j*4;
            var p=sampling[baseIndex+across[col]];
            pixels[i+3]=p.alpha;
            if(p.gain==0){
                pixels[i]=pixels[i+1]=pixels[i+2]=0;
                continue;
            }
            int u=dx+col*4+border*16-6+p.u,v=baseV+p.v;
            int k=(v>>4)*columns+(u>>4);
            int x=u&15,y=v&15;
            long a=grid[k]*(16-x)+grid[k+1]*x;
            long b=grid[k+columns]*(16-x)+grid[k+columns+1]*x;
            long rgb=a*(16-y)+b*y+((128L<<40)|(128L<<20)|128L);
            int blue=(int)(rgb>>8)&255,green=(int)(rgb>>28)&255,red=(int)(rgb>>48)&255;
            if(fixedColour!=null){
                fixedColour[i]=(byte)blue;fixedColour[i+1]=(byte)green;fixedColour[i+2]=(byte)red;
            }
            int lift=128+lifts[j]*2,gain=p.gain;
            if(gain==256 && (blue>2 && blue<253) && (green>2 && green<253) && (red>2 && red<253)){
                int grain=lift>>8;
                pixels[i]=(byte)(blue+grain);pixels[i+1]=(byte)(green+grain);pixels[i+2]=(byte)(red+grain);
                continue;
            }
            pixels[i]=(byte)Math.Max(0,Math.Min(255,(blue*gain+lift)>>8));
            pixels[i+1]=(byte)Math.Max(0,Math.Min(255,(green*gain+lift)>>8));
            pixels[i+2]=(byte)Math.Max(0,Math.Min(255,(red*gain+lift)>>8));
          }
        }
    }
    // Only the silhouette, lighting and shadow move. The Direct2D sample for
    // each physical desktop coordinate and the grain stay fixed throughout.
    int[] pressIndex;
    float[] pressFraction;
    public void Press(Bitmap dest,float zoom){
        int w=size.Width,h=size.Height;
        float factor=1/zoom-1;
        int margin=(int)Math.Ceiling((GlassCard.P+Band+4)*scale);
        int cornerEnd=Math.Min(w/2,(int)Math.Ceiling((GlassCard.P+Math.Max(corner,Band)+4)*scale));
        if(pressIndex==null){pressIndex=new int[w];pressFraction=new float[w];}
        for(int x=0;x<w;x++){
            float sx=x+(x+.5f-w*.5f)*factor;
            pressIndex[x]=(int)Math.Floor(sx);
            pressFraction[x]=sx-pressIndex[x];
        }
        int combined=256-SafetyTint,offset=(Light?255*SafetyTint:0)+128;
        for(int y=0;y<h;y++){
            float sy=y+(y+.5f-h*.5f)*factor;
            int iy=(int)Math.Floor(sy);
            if(iy<0 || iy>=h-1){Array.Clear(pixels,y*w*4,w*4);continue;}
            float fy=sy-iy;
            int c=down[iy],d=down[iy+1],last=-1;
            Rim straight=new Rim();
            for(int x=0;x<w;x++){
                if(y>=margin && y<h-margin && x==cornerEnd)x=w-cornerEnd;
                int j=y*w+x,i=j*4;
                int ix=pressIndex[x];
                if(ix<0||ix>=w-1){
                    pixels[i]=pixels[i+1]=pixels[i+2]=pixels[i+3]=0;continue;
                }
                int a=across[ix],b=across[ix+1];
                float fx=pressFraction[x];
                // The straight section shares one profile. Only the grain and
                // wallpaper vary across it. Corners still use bilinear sampling.
                Rim e;
                if(a==b){
                    if(a!=last){straight=Rim.Mix(mask[c+a],mask[d+a],fy);last=a;}
                    e=straight;
                }else if(c==d)e=Rim.Mix(mask[c+a],mask[c+b],fx);
                else e=Rim.Mix(Rim.Mix(mask[c+a],mask[c+b],fx),Rim.Mix(mask[d+a],mask[d+b],fx),fy);
                float lift=e.lift+grains[j]/32f*e.gain;
                pixels[i]=Channel(fixedColour[i]*e.gain+lift);
                pixels[i+1]=Channel(fixedColour[i+1]*e.gain+lift);
                pixels[i+2]=Channel(fixedColour[i+2]*e.gain+lift);
                pixels[i+3]=Channel(e.alpha);
                if(SafetyTint>0 && pixels[i+3]==255){
                    for(int channel=i;channel<i+3;channel++)pixels[channel]=(byte)((pixels[channel]*combined+offset)>>8);
                }
            }
        }
        Write(dest);
    }
    void Write(Bitmap back){
        BitmapData data=back.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
        finally { back.UnlockBits(data); }
    }
}

}