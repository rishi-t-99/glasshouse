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
    public void ApplyAppearance(GlassStyle next){
        style=next;
        RefreshWallpaper();
    }
    readonly Stopwatch opening=new Stopwatch();
    readonly int logicalHeight;
    readonly int logicalWidth;
    readonly float radius;
    protected readonly float ScaleFactor;
    protected readonly Color Accent;
    protected GlassStyle style;
    Bitmap background,controls;
    Lens lens;
    bool painting;
    protected virtual void InkChanged(){}
    public void RefreshWallpaper(){if(showing && !disposed)PaintPanel(true);}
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
    protected void RequestInner(){if(showing)frames.Request();}
    void Pulse(){
        if(!showing||disposed)return;
        bool adapting=lens!=null && lens.Changing;
        if(adapting || InnerMotion)PaintPanel(adapting);
        else PresentPanel();
    }
    Surface surface;
    bool showing,disposed,flipX,flipY;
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
    protected Color Emphasis {get{return Light?Color.FromArgb(30,97,202):Color.FromArgb(160,203,255);}}
    protected GlassPanel(TypeKit type,Frost map,float dpi,GlassStyle appearance,Color accent,int w,int h,float corner){
        fonts=type;frost=map;ScaleFactor=dpi;style=appearance;Accent=accent;
        logicalWidth=w;logicalHeight=h;radius=corner;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        TopMost=true;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        ClientSize=new Size(Px(w+GlassCard.P*2),Px(h+GlassCard.P*2));
        frames=new DisplayFrames(this,Pulse);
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
        flipX=anchor.X+Width>work.Right;
        flipY=preferAbove||anchor.Y+Height>work.Bottom;
        int x=flipX?anchor.X-Width:anchor.X,y=flipY?anchor.Y-Height:anchor.Y;
        Location=ClampTo(new Point(x,y),work);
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
            var bounds=Screen.FromRectangle(Bounds).Bounds;
            {
                if(lens==null)lens=new Lens(background.Size,ScaleFactor,logicalWidth,logicalHeight,radius,true);
                var tint=new GlassStyle(style.Light,Math.Max(72,style.Level),100,style.Auto);
                lens.Paint(background,frost,bounds,Location,tint,Accent,showing && Desktop.Animations);
                if(surface!=null){
                    fill.Observe(surface.Pixels,style,lens.Light,showing && Desktop.Animations);
                    if(fill.Active)opening.Stop();
                }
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
        if(!NativeInputs && Desktop.Animations)opening.Restart();
        PresentPanel();
    }
    internal bool Opening {get{return opening.IsRunning;}}
    void PresentPanel(){
        if(!showing||disposed)return;
        if(NativeInputs){Invalidate();return;}
        if(Desktop.Reduced){opening.Stop();fill.Stop();}
        double t=opening.IsRunning?Math.Min(1,opening.Elapsed.TotalMilliseconds/220):1;
        float value=(float)(1-Math.Pow(1-Math.Min(1,t*2.7),3));
        using(var g=Graphics.FromImage(surface.Pixels)){
            g.CompositingMode=CompositingMode.SourceCopy;
            if(t>=1)g.DrawImageUnscaled(controls,0,0);
            else{
                g.Clear(Color.Transparent);
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                float zoom=Bubble(t);
                int w=(int)Math.Round(Width*zoom),h=(int)Math.Round(Height*zoom);
                float ax=zoom>=1?.5f:flipX?.9f:.1f,ay=zoom>=1?.5f:flipY?.9f:.1f;
                g.DrawImage(controls,new Rectangle((int)((Width-w)*ax),(int)((Height-h)*ay),w,h));
            }
        }
        fill.Paint(surface.Pixels);
        painting=true;
        try{surface.Show(Handle,Location,(byte)Math.Round(255*(.08+.92*value)));}
        finally{painting=false;}
        if(t>=1)opening.Stop();
        if(t<1 || fill.Active)frames.Request();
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

public sealed class MenuEntry {
    public string Title;
    public Action Invoke;
    public bool Checked;
    public bool Enabled=true;
    public bool Separator {get{return Title==null;}}
}

public sealed class GlassMenu : GlassPanel,IMessageFilter {
    const int Row=28,Gap=11,Inset=6;
    readonly int PanelWidth;
    static int MenuWidth(List<MenuEntry> menu){
        return menu.Exists(item=>!item.Separator && item.Title.Length>24)?248:224;
    }
    readonly List<MenuEntry> items;
    int selected=-1,pressed=-1;
    bool dismissed,watching;
    Point lastPointer;
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr window);
    internal int Selected {get{return selected;}}
    static int MenuHeight(List<MenuEntry> menu){
        int h=2*Inset;
        foreach(var item in menu)h+=item.Separator?Gap:Row;
        return h;
    }
    public GlassMenu(List<MenuEntry> menu,TypeKit type,Frost map,float scale,GlassStyle appearance,Color accent)
        :base(type,map,scale,appearance,accent,MenuWidth(menu),MenuHeight(menu),17){
        PanelWidth=MenuWidth(menu);
        items=menu;Text=Application.ProductName+" menu";AccessibleRole=AccessibleRole.MenuPopup;
    }
    public void PositionAt(Point anchor,Rectangle work){PlaceBy(anchor,work,false);}
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        lastPointer=Cursor.Position;
        Application.AddMessageFilter(this);watching=true;
        SetForegroundWindow(Handle);Activate();
    }
    public bool PreFilterMessage(ref Message m){
        if(!dismissed && (m.Msg==0x201||m.Msg==0x204||m.Msg==0x207||m.Msg==0xa1) && m.HWnd!=Handle)
            Dismiss();
        return false;
    }
    void Unwatch(){if(watching){Application.RemoveMessageFilter(this);watching=false;}}
    protected override void Dispose(bool disposing){if(disposing)Unwatch();base.Dispose(disposing);}
    protected override void OnDeactivate(EventArgs e){
        base.OnDeactivate(e);
        if(!dismissed && Visible)Dismiss();
    }
    void Dismiss(){
        if(dismissed)return;
        dismissed=true;Unwatch();Close();
    }
    protected override void DrawControls(Graphics g){
        int y=Inset;
        for(int i=0;i<items.Count;i++){
            MenuEntry item=items[i];
            if(item.Separator){Hairline(g,15,y+Gap/2f,PanelWidth-15);y+=Gap;continue;}
            bool hot=selected==i && item.Enabled;
            if(hot){
                var r=new RectangleF(6,y,PanelWidth-12,Row);
                Fill(g,r,8,Color.FromArgb(InitialAlpha(),Accent));
                Outline(g,r,8,Ink(32),.7f);
            }
            Color text=Ink(item.Enabled?255:Contrast.MinimumInk);
            if(item.Checked){
                using(var p=new Pen(text,1.75f)){
                    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                    g.DrawLines(p,new[]{new PointF(15.5f,y+14),new PointF(19,y+17.5f),new PointF(25,y+10.5f)});
                }
            }
            Label(g,item.Title,new RectangleF(34,y,PanelWidth-43,Row),13.5f,text);
            y+=Row;
        }
    }
    int InitialAlpha(){return pressed==selected?36:28;}
    int Hit(Point point){
        var p=Local(point);
        if(p.X<Inset||p.X>=PanelWidth-Inset)return -1;
        int y=Inset;
        for(int i=0;i<items.Count;i++){
            int height=items[i].Separator?Gap:Row;
            if(p.Y>=y && p.Y<y+height)return items[i].Enabled&&!items[i].Separator?i:-1;
            y+=height;
        }
        return -1;
    }
    void SelectRow(int i){
        if(selected==i)return;
        selected=i;AccessibleName=i<0?Text:items[i].Title;PaintPanel();
    }
    void Execute(int i){
        if(i<0 || !items[i].Enabled || items[i].Separator)return;
        Action chosen=items[i].Invoke;
        Dismiss();
        chosen();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(lastPointer==Cursor.Position)return;
        lastPointer=Cursor.Position;
        SelectRow(Hit(e.Location));
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);SelectRow(-1);}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left){Dismiss();return;}
        pressed=Hit(e.Location);SelectRow(pressed);PaintPanel();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        int i=pressed;pressed=-1;
        if(i>=0 && i==Hit(e.Location))Execute(i);
        else if(!dismissed)PaintPanel();
    }
    internal bool HandleKey(Keys key){
        if(key==Keys.Escape){Dismiss();return true;}
        if(key==Keys.Enter||key==Keys.Space){Execute(selected);return true;}
        if(key!=Keys.Up&&key!=Keys.Down&&key!=Keys.Home&&key!=Keys.End)return false;
        int step=(key==Keys.Up||key==Keys.End)?-1:1;
        int index=(selected<0 || key==Keys.Home || key==Keys.End)?(step>0?-1:0):selected;
        for(int n=0;n<items.Count;n++){
            index=(index+step+items.Count)%items.Count;
            if(items[index].Enabled && !items[index].Separator){SelectRow(index);break;}
        }
        return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        return HandleKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
}

}