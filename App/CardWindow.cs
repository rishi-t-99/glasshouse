using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

// A desktop card with everything a simple widget needs: glass, sizing, snapping,
// dragging, layers, its menu and the opening and closing effects. A widget
// derives from this and draws itself. See Clock/ClockWindow.cs.
abstract class CardWindow : Form,IDesktopWidget {
    protected readonly TypeKit Fonts;
    readonly Frost frost;
    readonly Func<List<MenuEntry>> commands;
    readonly Action<Point> save;
    readonly Action hide;
    readonly GlassMorph melt=new GlassMorph();
    readonly FrostFill fill=new FrostFill();
    readonly Magnet magnet=new Magnet();
    readonly DisplayFrames frames;
    protected Preferences Prefs;
    protected GlassCard Card;
    Surface surface;
    GlassMenu menu;
    DragClock drag;
    Point origin,grab;
    float dpi=1;
    bool leaving;
    protected bool Gone {get;private set;}
    protected bool Dragging {get{return drag!=null;}}

    protected CardWindow(string title,TypeKit type,Frost map,Func<List<MenuEntry>> menuItems,Action<Point> moved,Action close){
        Fonts=type;frost=map;commands=menuItems;save=moved;hide=close;
        Text=title;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        frames=new DisplayFrames(this,delegate{Render(Card!=null && Card.Adapting);});
    }
    // Draw text and shapes in card coordinates. The glass is already there.
    protected abstract void DrawContent(Graphics g);
    public abstract Color Accent {get;}
    public abstract string Status {get;}
    protected Color? WallpaperAccent {get{return frost.Accent(Screen.FromRectangle(Card==null?new Rectangle(origin,new Size(1,1)):new Rectangle(origin,Card.Frame.Size)).Bounds);}}
    protected virtual void Clicked(){}
    // True while the content itself is animating and needs more frames.
    protected virtual bool Moving {get{return false;}}

    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80;return p;}
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){}
    public virtual void Open(Point position,Preferences preferences,bool animated){
        origin=position;Prefs=preferences;Location=position;
        if(animated && Desktop.Animations)melt.Start(true);
        Show();
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);RefreshView(Prefs);}
    public virtual void RefreshView(Preferences next){
        if(Gone)return;
        Prefs=next;
        if(!Desktop.Animations){fill.Stop();melt.Stop();}
        var screen=Screen.FromControl(this);
        Resize(screen);
        origin=Keep(origin,screen.WorkingArea);
        Desktop.Layer(Handle,Prefs.Top,Prefs.Normal);
        Render(true);
        if(menu!=null)menu.ApplyAppearance(Prefs.Style);
    }
    public void WallpaperChanged(){RefreshView(Prefs);}
    public virtual void Primary(){OpenMenu(Cursor.Position);}
    public void BeginPreview(){}
    public void EndPreview(bool keep){}
    public void Raise(bool on){if(!Gone)Desktop.Layer(Handle,on||Prefs.Top,!on&&Prefs.Normal);}
    public void ResetPosition(Point point){
        if(Gone || Card==null || drag!=null)return;
        var screen=Screen.FromPoint(point);
        origin=point;Resize(screen);origin=Keep(origin,screen.WorkingArea);
        Render(true);save(origin);
    }
    public bool Depart(){
        if(Gone || Card==null || drag!=null || !Desktop.Animations)return false;
        if(menu!=null)menu.Close();
        leaving=true;melt.Start(false);Render(false);
        return true;
    }
    Point Keep(Point p,Rectangle work){
        int pad=Card.Px(GlassCard.P);
        return new Point(Math.Max(work.Left-pad,Math.Min(p.X,work.Right-Card.Frame.Width+pad)),
            Math.Max(work.Top-pad,Math.Min(p.Y,work.Bottom-Card.Frame.Height+pad)));
    }
    new void Resize(Screen screen){
        var work=screen.WorkingArea;
        dpi=GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1);
        float scale=Math.Min(dpi*Prefs.Style.Zoom,Math.Min(work.Width/(float)(WidgetKit.Width+2*GlassCard.P),work.Height/(float)(WidgetKit.Height+2*GlassCard.P)));
        if(Card!=null && Math.Abs(Card.Scale-scale)<.001f)return;
        var next=new GlassCard(Fonts,scale,WidgetKit.Width,WidgetKit.Height);
        if(Card!=null){
            if(drag==null && Prefs.Snap)origin=Magnet.Reanchor(origin,Card.Frame.Size,Card.Scale,next.Frame.Size,scale,work,dpi,false);
            grab=new Point((int)(grab.X*scale/Card.Scale),(int)(grab.Y*scale/Card.Scale));
            Card.Dispose();surface.Dispose();fill.Stop();
        }
        Card=next;surface=new Surface(next.Frame.Width,next.Frame.Height);
    }
    protected void Render(bool glass){
        if(Gone || Card==null)return;
        var monitor=Screen.FromRectangle(new Rectangle(origin,Card.Frame.Size)).Bounds;
        bool animate=Desktop.Animations && drag==null;
        if(glass){
            Card.RenderGlass(frost,monitor,origin,Accent,Prefs.Style,animate);
            fill.Observe(surface.Pixels,Prefs.Style,Card.Light,animate);
        }
        using(var g=Graphics.FromImage(Card.Content)){g.Clear(Color.Transparent);Card.Setup(g);DrawContent(g);}
        Card.Compose();
        using(var g=Graphics.FromImage(surface.Pixels)){
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.DrawImageUnscaled(Card.Frame,0,0);
        }
        fill.Paint(surface.Pixels);
        if(melt.Active)melt.Paint(surface.Pixels,Card.Back,frost,monitor,origin,Card.Scale,GlassCard.Corner);
        surface.Show(Handle,origin);
        if(Location!=origin || Size!=surface.Pixels.Size)UpdateBounds();
        if(fill.Active || melt.Active || Card.Adapting || Moving && Desktop.Animations)frames.Request();
    }
    protected override void WndProc(ref Message m){
        if(leaving && m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(!Gone && Card!=null){
            if(m.Msg==DisplayFrames.Pulse){frames.Dispatch();return;}
            if(m.Msg==0x2e0 && drag!=null)return;
            if(m.Msg==0x1a || m.Msg==0x7e || m.Msg==0x2e0){
                bool scaled=m.Msg==0x2e0;
                BeginInvoke((Action)delegate{
                    if(Gone)return;
                    if(scaled)frost.DpiChanged(Screen.FromControl(this).Bounds,Desktop.GetDpiForWindow(Handle)/96f);
                    RefreshView(Prefs);
                });
            }
        }
        base.WndProc(ref m);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left || Card==null || Prefs.Locked || drag!=null)return;
        fill.Stop();grab=e.Location;magnet.Reset();Capture=true;pressedAt=origin;
        drag=new DragClock(this,Follow,DragClock.Rate(Screen.FromControl(this)),Desktop.Limit);
    }
    Point pressedAt;
    void Follow(){
        if(drag==null || Gone)return;
        var cursor=Cursor.Position;
        var screen=Screen.FromPoint(new Point(cursor.X-grab.X+Width/2,cursor.Y-grab.Y+Height/2));
        if(screen.DeviceName!=Screen.FromControl(this).DeviceName){drag.SetRate(DragClock.Rate(screen));Resize(screen);}
        var next=new Point(cursor.X-grab.X,cursor.Y-grab.Y);
        if(Prefs.Snap && (ModifierKeys&Keys.Shift)==0)next=magnet.Resolve(next,Card.Frame.Size,screen.WorkingArea,Card.Scale,dpi);
        else magnet.Reset();
        if(next==origin)return;
        origin=next;Render(true);
    }
    void Drop(){
        if(drag==null || Gone)return;
        Follow();drag.Dispose();drag=null;Capture=false;
        origin=Keep(origin,Screen.FromControl(this).WorkingArea);
        if(!Prefs.Normal && !Prefs.Top)Desktop.Bottom(Handle);
        Render(true);
        if(origin!=pressedAt)save(origin);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture && drag!=null)Drop();}
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Right){OpenMenu(Cursor.Position);return;}
        if(e.Button!=MouseButtons.Left)return;
        Drop();
        if(origin==pressedAt && ClientRectangle.Contains(e.Location))Clicked();
    }
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);Cursor=Prefs.Locked?Cursors.Default:Cursors.SizeAll;}
    public void OpenMenu(Point anchor){
        if(Gone)return;
        if(menu!=null)menu.Close();
        var items=commands();var work=Screen.FromPoint(anchor).WorkingArea;
        var popup=new GlassMenu(items,Fonts,frost,GlassMenu.Fit(items,Fonts,work,dpi),Prefs.Style,Accent);
        menu=popup;
        popup.FormClosed+=delegate{if(menu==popup)menu=null;};
        popup.PositionAt(anchor,work);popup.Show();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){
        if(keys==Keys.Apps){OpenMenu(PointToScreen(new Point(Width/2,Height/2)));return true;}
        return base.ProcessCmdKey(ref msg,keys);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        base.OnFormClosing(e);
        if(!Gone && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;BeginInvoke(hide);}
    }
    protected override void Dispose(bool disposing){
        if(disposing && !Gone){
            Gone=true;fill.Stop();melt.Stop();
            if(menu!=null)menu.Close();
            if(drag!=null)drag.Dispose();
            if(Card!=null)Card.Dispose();
            if(surface!=null)surface.Dispose();
        }
        base.Dispose(disposing);
    }
}
