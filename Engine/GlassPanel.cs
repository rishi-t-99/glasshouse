using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

// A borderless, per-pixel-alpha window. Keep the wallpaper, painted controls
// and animation frame separate, so selection changes never repeat the blur.
public abstract class GlassPanel : Form {
    readonly TypeKit fonts;
    readonly Frost frost;
    readonly DisplayFrames frames;
    readonly FrostFill fill=new FrostFill();
    internal bool Frosting {get{return fill.Active;}}
    public virtual void ApplyAppearance(GlassStyle next){
        style=next;
        RefreshWallpaper();
    }
    readonly GlassMorph opening=new GlassMorph();
    // Menus come up quicker than windows, since they are opened far more often.
    protected virtual int OpeningTime {get{return 380;}}
    int logicalHeight;
    readonly int logicalWidth;
    readonly float radius;
    protected readonly float ScaleFactor;
    protected GlassStyle style;
    Bitmap background,controls;
    Lens lens;
    bool painting;
    protected virtual void InkChanged(){}
    public virtual void RefreshWallpaper(){if(showing && !disposed)PaintPanel(true);}
    protected override void OnLocationChanged(EventArgs e){
        base.OnLocationChanged(e);
        if(showing && !painting && !disposed)PaintPanel(true);
    }
    protected internal static float Bubble(double t){
        // A restrained rise to 100.8%, followed by one smooth settle.
        if(t>=1)return 1;
        if(t<.62)return .94f+.068f*(float)Math.Sin(t/.62*Math.PI*.5);
        double u=(t-.62)/.38;
        return 1.008f-.008f*(float)(u*u*(3-2*u));
    }
    protected virtual bool InnerMotion {get{return false;}}
    protected bool Animates {get{return showing && !NativeInputs && Desktop.Animations;}}
    protected void RequestInner(){if(showing)frames.Request();}
    void Pulse(){
        if(!showing||disposed)return;
        bool adapting=lens!=null && lens.Changing;
        if(adapting || InnerMotion)PaintPanel(adapting);
        else PresentPanel();
    }
    Surface surface;
    // Popups grow out of the point that opened them. Windows form at their centre.
    bool showing,disposed,flipX,flipY,fromEdge;
    internal bool IsBright {get{return Light;}}
    protected bool Light { get{return lens==null?style.Light:lens.Light;} }
    [DllImport("user32")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    public static float ScaleAt(Point point,float fallback){
        uint x,y;
        return GetDpiForMonitor(MonitorFromPoint(point,2),0,out x,out y)==0 && x>0?x/96f:fallback;
    }
    protected int Px(float n){return (int)Math.Round(n*ScaleFactor);}
    protected PointF Local(Point point){return new PointF(point.X/ScaleFactor-GlassCard.P,point.Y/ScaleFactor-GlassCard.P);}
    protected Color Ink(int alpha=255){return Color.FromArgb(alpha,Light?Color.FromArgb(20,27,40):Color.White);}
    // The app accent, adjusted to stay readable on this glass. Kept until the
    // glass, theme or accent changes.
    Rectangle monitor;
    Color emphasis;
    int emphasisFrom;
    bool emphasisLight,stale=true;
    protected Color Tone {get{return frost.Tone(monitor.IsEmpty?Screen.FromRectangle(Bounds).Bounds:monitor);}}
    protected Color Automatic {get{return frost.Automatic(monitor.IsEmpty?Screen.FromRectangle(Bounds).Bounds:monitor);}}
    protected internal Color Emphasis {get{
        var tone=Tone;
        if(!stale && emphasisFrom==tone.ToArgb() && emphasisLight==Light)return emphasis;
        var behind=new Color[5];
        for(int i=0;i<behind.Length;i++)behind[i]=background==null?(Light?Color.Silver:Color.FromArgb(50,55,70)):
            background.GetPixel(Width*(i%2==0?1:3)/4,Px(GlassCard.P+logicalHeight*(i+.5f)/behind.Length));
        emphasisFrom=tone.ToArgb();emphasisLight=Light;stale=false;
        return emphasis=Palette.Readable(tone,Light,behind);
    }}
    protected GlassPanel(TypeKit type,Frost map,float dpi,GlassStyle appearance,int w,int h,float corner){
        fonts=type;frost=map;ScaleFactor=dpi;style=appearance;
        logicalWidth=w;logicalHeight=h;radius=corner;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        TopMost=true;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        ClientSize=new Size(Px(w+GlassCard.P*2),Px(h+GlassCard.P*2));
        frames=new DisplayFrames(this,Pulse);
    }
    // Grow or shrink in place. The top edge stays where it is.
    protected void SetHeight(int height){
        if(height==logicalHeight || disposed)return;
        logicalHeight=height;
        painting=true;
        try{ClientSize=new Size(Width,Px(height+GlassCard.P*2));}finally{painting=false;}
        if(background!=null){background.Dispose();controls.Dispose();background=controls=null;}
        if(surface!=null){surface.Dispose();surface=new Surface(Width,Height);}
        lens=null;fill.Stop();opening.Stop();
        if(showing)PaintPanel(true);
    }
    protected virtual bool NativeInputs {get{return false;}}
    protected override CreateParams CreateParams {
        get{var p=base.CreateParams;p.ExStyle|=0x80;if(NativeInputs)p.ClassStyle|=0x20000;else p.ExStyle|=0x80000;return p;}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==DisplayFrames.Pulse && frames!=null){frames.Dispatch();return;}
        base.WndProc(ref m);
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        if(NativeInputs && controls!=null)e.Graphics.DrawImageUnscaled(controls,0,0);
    }
    protected void PlaceBy(Point anchor,Rectangle work,bool preferAbove){
        fromEdge=true;
        flipX=anchor.X+Width>work.Right;
        flipY=preferAbove||anchor.Y+Height>work.Bottom;
        int x=flipX?anchor.X-Width:anchor.X,y=flipY?anchor.Y-Height:anchor.Y;
        Location=ClampTo(new Point(x,y),work);
    }
    // Open to one side of another panel. The popup grows from the shared edge.
    protected void PlaceBeside(Point point,Rectangle work,bool left){
        fromEdge=true;flipX=left;flipY=false;Location=ClampTo(point,work);
    }
    protected Point ClampTo(Point p,Rectangle work){
        return new Point(Math.Max(work.Left,Math.Min(p.X,work.Right-Width)),
                         Math.Max(work.Top,Math.Min(p.Y,work.Bottom-Height)));
    }
    protected static GraphicsPath Rounded(RectangleF r,float radius){
        var p=new GraphicsPath();
        float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    protected static void Fill(Graphics g,RectangleF r,float radius,Color color){
        using(var path=Rounded(r,radius))using(var b=new SolidBrush(color))g.FillPath(b,path);
    }
    protected static void Outline(Graphics g,RectangleF r,float radius,Color color,float width){
        using(var path=Rounded(r,radius))using(var pen=new Pen(color,width))g.DrawPath(pen,path);
    }
    internal Action<Bitmap,Rectangle,Color,string> InspectLabel {get;set;}
    protected void Label(Graphics g,string text,RectangleF rect,float size,Color color,bool bold=false,StringAlignment align=StringAlignment.Near){
        if(color.A<Contrast.MinimumInk)color=Color.FromArgb(Contrast.MinimumInk,color);
        using(var format=new StringFormat(StringFormat.GenericTypographic)){
            format.LineAlignment=StringAlignment.Center;format.Alignment=align;
            format.FormatFlags=StringFormatFlags.NoWrap;format.Trimming=StringTrimming.EllipsisCharacter;
            if(InspectLabel!=null && !String.IsNullOrEmpty(text)){
                g.Flush();
                var area=rect;
                float width=Math.Min(rect.Width-4,g.MeasureString(text,fonts.Get(size,bold?1:0),Int32.MaxValue,format).Width);
                if(align==StringAlignment.Center)area.X+=(area.Width-width)/2;
                if(align==StringAlignment.Far)area.X+=area.Width-width;
                area.Width=width;
                area.Inflate(-1,Math.Min(0,(size-area.Height)/2));
                var corners=new[]{new PointF(area.Left,area.Top),new PointF(area.Right,area.Bottom)};
                g.TransformPoints(CoordinateSpace.Device,CoordinateSpace.World,corners);
                InspectLabel(controls,Rectangle.FromLTRB((int)corners[0].X,(int)corners[0].Y,(int)corners[1].X,(int)corners[1].Y),color,text);
            }
            using(var ink=new SolidBrush(color))g.DrawString(text,fonts.Get(size,bold?1:0),ink,rect,format);
        }
    }
    // An on/off switch. The settings window draws the same shape at a larger size.
    protected void Pill(Graphics g,RectangleF r,bool on,bool enabled=true){
        Fill(g,r,r.Height/2,on?Color.FromArgb(enabled?255:120,Emphasis):Ink(enabled?56:34));
        float d=r.Height-6;
        using(var b=new SolidBrush(on&&!Light?Color.FromArgb(29,49,78):Color.White))
            g.FillEllipse(b,on?r.Right-3-d:r.X+3,r.Y+3,d,d);
    }
    protected void Hairline(Graphics g,float x,float y,float end){
        using(var pen=new Pen(Ink(Light?44:49),1/ScaleFactor)){
            float center=(float)((Math.Floor(y*ScaleFactor)+.5)/ScaleFactor);
            g.DrawLine(pen,x,center,end,center);
        }
    }
    protected abstract void DrawControls(Graphics g);
    protected void PaintPanel(bool newGlass=false){
        if(disposed)return;
        if(background==null){
            background=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
            controls=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
            newGlass=true;
        }
        if(newGlass){
            var bounds=monitor=Screen.FromRectangle(Bounds).Bounds;
            {
                if(lens==null)lens=new Lens(background.Size,ScaleFactor,logicalWidth,logicalHeight,radius,true);
                var tint=new GlassStyle(style.Light,Math.Max(72,style.Level),100,style.Auto);
                lens.Paint(background,frost,bounds,Location,tint,Tone,showing && Desktop.Animations);
                if(surface!=null){
                    fill.Observe(surface.Pixels,style,lens.Light,showing && Desktop.Animations);
                    if(fill.Active)opening.Stop();
                }
                stale=true;
                InkChanged();
                if(lens.Changing)frames.Request();
            }
        }
        using(var g=Graphics.FromImage(controls)){
            g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(background,0,0);
            g.CompositingMode=CompositingMode.SourceOver;
            g.ScaleTransform(ScaleFactor,ScaleFactor);g.TranslateTransform(GlassCard.P,GlassCard.P);
            g.TextRenderingHint=TextRenderingHint.AntiAlias;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            DrawControls(g);
        }
        if(showing)PresentPanel();
    }
    internal Bitmap Snapshot(){
        PaintPanel();
        return controls.Clone(new Rectangle(Point.Empty,controls.Size),controls.PixelFormat);
    }
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        // A conventional HWND lets native text fields keep caret, selection,
        // clipboard and IME handling. It shares the very same glass renderer.
        if(NativeInputs){
            using(var path=GlassCard.Shape(GlassCard.P,GlassCard.P,logicalWidth,logicalHeight,radius))
            using(var matrix=new Matrix()){
                matrix.Scale(ScaleFactor,ScaleFactor);path.Transform(matrix);
                Region=new Region(path);
            }
        }else surface=new Surface(Width,Height);
        PaintPanel(true);
        showing=true;
        if(!NativeInputs && Desktop.Animations)opening.Start(true,OpeningTime,flipX?.94f:fromEdge?.06f:.5f,flipY?.94f:fromEdge?.06f:.5f);
        PresentPanel();
    }
    // Shows a newly chosen speed on the window itself.
    protected void Replay(){
        if(showing && !NativeInputs && Desktop.Animations){opening.Start(true,OpeningTime);PresentPanel();}
    }
    internal bool Opening {get{return opening.Active;}}
    void PresentPanel(){
        if(!showing||disposed)return;
        if(NativeInputs){Invalidate();return;}
        if(Desktop.Reduced){opening.Stop();fill.Stop();}
        using(var g=Graphics.FromImage(surface.Pixels)){
            g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(controls,0,0);
        }
        fill.Paint(surface.Pixels);
        if(opening.Active)opening.Paint(surface.Pixels,background,frost,Screen.FromRectangle(Bounds).Bounds,Location,ScaleFactor,radius);
        painting=true;
        try{surface.Show(Handle,Location);}
        finally{painting=false;}
        if(opening.Active || fill.Active)frames.Request();
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        base.OnFormClosed(e);
        if(!showing || disposed || NativeInputs || background==null || !Desktop.Animations || !Desktop.Closing)return;
        try{
            new GlassGhost(controls,background,frost,Bounds,ScaleFactor,radius,OpeningTime*3/4,
                new PointF(flipX?.94f:fromEdge?.06f:.5f,flipY?.94f:fromEdge?.06f:.5f),opening.Formed).Show();
        }catch(System.ComponentModel.Win32Exception){}
    }
    protected override void OnVisibleChanged(EventArgs e){
        if(!Visible)showing=false;
        base.OnVisibleChanged(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing && !disposed){
            disposed=true;showing=false;fill.Stop();
            if(surface!=null)surface.Dispose();
            if(background!=null)background.Dispose();
            if(controls!=null)controls.Dispose();
        }
        base.Dispose(disposing);
    }
}

}
