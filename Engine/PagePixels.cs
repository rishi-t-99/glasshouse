using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {

// Bilinear scaling of premultiplied glyphs. Skip transparent spans rather
// than asking GDI+ to run a colour matrix over both complete pages.
public sealed class PagePixels:IDisposable {
    readonly int w,h;
    readonly int[] input,output,indices;
    readonly uint[] fraction;
    readonly Bitmap canvas;
    public PagePixels(Size size){
        if(size.Width<2 || size.Height<2)throw new ArgumentOutOfRangeException("size");
        w=size.Width;h=size.Height;
        // Keep only two input rows and one output row. The canvas already
        // contains all the pixels from the previous stamp of this frame.
        input=new int[2*w];output=new int[w];
        indices=new int[w];fraction=new uint[w];
        canvas=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    }
    public void Begin(){using(var g=Graphics.FromImage(canvas))g.Clear(Color.Transparent);}
    static uint Mix(uint a,uint b,uint t){
        const uint mask=0xff00ff;
        uint rb=(a&mask)*(256-t)+(b&mask)*t+0x800080;
        uint ga=((a>>8)&mask)*(256-t)+((b>>8)&mask)*t+0x800080;
        return ((rb>>8)&mask)|(ga&0xff00ff00);
    }
    public void Stamp(Bitmap image,float x,float y,float scale,float opacity){
        int left=Math.Max(0,(int)Math.Ceiling(x)),right=Math.Min(w,(int)(x+(w-1)*scale));
        int top=Math.Max(0,(int)Math.Ceiling(y)),bottom=Math.Min(h,(int)(y+(h-1)*scale));
        if(left>=right || top>=bottom)return;
        if(image.Width!=w||image.Height!=h||image.PixelFormat!=canvas.PixelFormat)
            throw new ArgumentException("Page must match the canvas size and use 32-bit premultiplied alpha.");
        uint alpha=(uint)Math.Round(opacity*256);
        for(int i=left;i<right;i++){
            float px=(i+.5f-x)/scale-.5f;
            int index=indices[i]=Math.Min(w-2,(int)px);
            fraction[i]=(uint)((px-index)*256);
        }
        var rect=new Rectangle(0,0,w,h);
        var bits=image.LockBits(rect,ImageLockMode.ReadOnly,image.PixelFormat);
        try{
          var dst=canvas.LockBits(rect,ImageLockMode.ReadWrite,canvas.PixelFormat);
          try{
           for(int j=top;j<bottom;j++){
            float py=(j+.5f-y)/scale-.5f;
            int iy=Math.Min(h-2,(int)py);
            var src=IntPtr.Add(bits.Scan0,iy*bits.Stride);
            var row=IntPtr.Add(dst.Scan0,j*dst.Stride+left*4);
            if(bits.Stride==w*4)Marshal.Copy(src,input,0,w*2);
            else{
                Marshal.Copy(src,input,0,w);
                Marshal.Copy(IntPtr.Add(src,bits.Stride),input,w,w);
            }
            Marshal.Copy(row,output,left,right-left);
            uint fy=(uint)((py-iy)*256);
            for(int i=left;i<right;i++){
                int k=indices[i];
                uint a=(uint)input[k],b=(uint)input[k+1],c=(uint)input[k+w],d=(uint)input[k+w+1];
                if((a|b|c|d)==0)continue;
                uint fx=fraction[i];
                uint p=Mix(Mix(a,b,fx),Mix(c,d,fx),fy);
                output[i]=(int)Mix(0,p,alpha);
            }
            Marshal.Copy(output,left,row,right-left);
           }
          }finally{canvas.UnlockBits(dst);}
        }finally{image.UnlockBits(bits);}
    }
    public void Draw(Graphics g){
        g.DrawImageUnscaled(canvas,0,0);
    }
    // The caller owns the clip and the pages. The renderer only needs the
    // logical position and a way to fetch each visible content layer.
    public void DrawSlide(Graphics target,PageMotion motion,double ms,int pageWidth,Func<int,double,Bitmap> pageAt){
        if(pageWidth<=0)throw new ArgumentOutOfRangeException("pageWidth");
        double position=motion.At(ms);
        int left=(int)Math.Floor(position);
        float zoom=1-.04f*(float)motion.Press(ms);
        Begin();
        for(int slot=left;slot<=left+1;slot++){
            float offset=(float)((slot-position)*pageWidth);
            if(Math.Abs(offset)>=pageWidth)continue;
            float alpha=1-.30f*Math.Abs(offset)/pageWidth;
            Stamp(pageAt(slot,ms),offset+w*(1-zoom)/2,h*(1-zoom)/2,zoom,alpha);
        }
        Draw(target);
    }
    public void Dispose(){canvas.Dispose();}
}
}