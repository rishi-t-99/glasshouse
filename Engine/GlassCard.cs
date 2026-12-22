using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {


public class GlassCard : IDisposable {
    // Shared logical dimensions. P reserves space outside the card for both shadows.
    public const int P=10,Padding=23,Corner=31;
    public int ZoomPercent {get;private set;}
    public int Revision {get;private set;}
    public readonly int Width,Height;
    readonly float radius;
    public readonly float Scale;
    public readonly Bitmap Back,Frame,Content,Chrome;
    public readonly TypeKit Fonts;
    readonly Lens lens;
    bool light;
    public int GlassPasses { get { return lens.Passes; } }
    public string Renderer { get { return lens.Renderer; } }
    public GlassCard(TypeKit fonts,float scale,int width,int height,float corner=Corner){
        if(width<32 || height<32 || !(scale>0) || corner<=0 || corner>Math.Min(width,height)/2f)throw new ArgumentOutOfRangeException("geometry");
        Width=width;Height=height;radius=corner;
        Fonts=fonts;Scale=scale;
        int w=(int)Math.Round((Width+P*2)*scale),h=(int)Math.Round((Height+P*2)*scale);
        Back=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        Frame=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        lens=new Lens(Back.Size,scale,width,height,corner);
        Content=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        Chrome=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
    }
    // Continuous corners have flatter shoulders than a circular rounded rectangle.
    public static GraphicsPath Shape(float x,float y,float w,float h,float r){
        float k=r*.77f;
        var p=new GraphicsPath();
        p.AddLine(x+r,y,x+w-r,y);
        p.AddBezier(x+w-r,y,x+w-r+k,y,x+w,y+r-k,x+w,y+r);
        p.AddLine(x+w,y+r,x+w,y+h-r);
        p.AddBezier(x+w,y+h-r,x+w,y+h-r+k,x+w-r+k,y+h,x+w-r,y+h);
        p.AddLine(x+w-r,y+h,x+r,y+h);
        p.AddBezier(x+r,y+h,x+r-k,y+h,x,y+h-r+k,x,y+h-r);
        p.AddLine(x,y+h-r,x,y+r);
        p.AddBezier(x,y+r,x,y+r-k,x+r-k,y,x+r,y);
        p.CloseFigure();return p;
    }
    public Color Ink(int alpha){
        return light?Color.FromArgb(alpha,15,21,33):Color.FromArgb(alpha,255,255,255);
    }
    public void Setup(Graphics g){
        g.ScaleTransform(Scale,Scale);g.TranslateTransform(P,P);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAlias;
    }

    public bool Light {get{return light;}}
    public bool Adapting {get{return lens.Changing;}}
    public void RenderGlass(Frost frost,Rectangle monitor,Point origin,Color accent,GlassStyle style,bool animate=false){
        lens.Paint(Back,frost,monitor,origin,style,accent,animate);
        light=lens.Light;
        ZoomPercent=style.Percent;
        Revision++;
    }
    public double GlassLimit(RectangleF bounds){
        int x0=Px(P+bounds.Left),x1=Px(P+bounds.Right),y0=Px(P+bounds.Top),y1=Px(P+bounds.Bottom);
        return lens.GlassLimit(x0,y0,x1,y1);
    }
    public int Px(float value){return (int)Math.Round(value*Scale);}
    public int PageWidth {get{return Px(Width);}}
    public void Compose(){ComposeRegion(Rectangle.Empty);}
    protected void ComposeRegion(Rectangle region){
        using(var g=Graphics.FromImage(Frame)){
            if(!region.IsEmpty)g.SetClip(region);
            g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(Back,0,0);
            g.CompositingMode=CompositingMode.SourceOver;g.DrawImageUnscaled(Content,0,0);
            if(region.IsEmpty)g.DrawImageUnscaled(Chrome,0,0);
        }
    }
    public void PressGlass(Bitmap dest,float zoom){
        if(dest.Size!=Back.Size || dest.PixelFormat!=Back.PixelFormat)throw new ArgumentException("Expected a matching premultiplied bitmap.");
        if(!(zoom>0 && zoom<=1))throw new ArgumentOutOfRangeException("zoom");
        if(zoom<1){lens.Press(dest,zoom);return;}
        // The uncompressed endpoint must include the exact original rim and
        // shadow. Re-interpolating these can change alpha by a rounding step.
        using(var g=Graphics.FromImage(dest)){
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImageUnscaled(Back,0,0);
        }
    }
    // Layered window bounds and hit areas never move.
    void ClipCard(Graphics g,float zoom,float inset){
        float w=Width*zoom-2*inset,h=Height*zoom-2*inset;
        using(var path=Shape(P+(Width-w)/2,P+(Height-h)/2,w,h,radius*zoom-inset*.5f))
        using(var matrix=new Matrix()){
            matrix.Scale(Scale,Scale);path.Transform(matrix);g.SetClip(path);
        }
    }
    public void ClipGlass(Graphics g,float zoom=1){
        ClipCard(g,zoom,1);
    }
    public virtual void Dispose(){Back.Dispose();Frame.Dispose();Content.Dispose();Chrome.Dispose();}
}
}