using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

// Plays the closing effect for a popup. The popup itself closes at once, so the
// keyboard, dialogs and whatever it opened never wait for the picture to melt.
sealed class GlassGhost : Form {
    readonly GlassMorph melt=new GlassMorph();
    readonly DisplayFrames frames;
    readonly Bitmap card,back;
    readonly Surface surface;
    readonly Frost frost;
    readonly Rectangle monitor;
    readonly Point origin;
    readonly float scale,corner;
    bool gone;
    public GlassGhost(Bitmap frame,Bitmap glass,Frost map,Rectangle bounds,float dpi,float radius,int time,PointF anchor,double formed){
        card=(Bitmap)frame.Clone();back=(Bitmap)glass.Clone();
        frost=map;origin=bounds.Location;monitor=Screen.FromRectangle(bounds).Bounds;scale=dpi;corner=radius;
        surface=new Surface(bounds.Width,bounds.Height);
        Text="Glasshouse closing";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;Bounds=bounds;
        frames=new DisplayFrames(this,Present);
        melt.Start(false,time,anchor.X,anchor.Y,1-formed);
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        // Layered, tool window, click-through, topmost and never active.
        get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x20|0x8|0x08000000;return p;}
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){}
    protected override void OnLoad(EventArgs e){base.OnLoad(e);Present();}
    protected override void WndProc(ref Message m){
        if(m.Msg==DisplayFrames.Pulse && frames!=null){frames.Dispatch();return;}
        base.WndProc(ref m);
    }
    void Present(){
        if(gone)return;
        using(var g=Graphics.FromImage(surface.Pixels)){
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.DrawImageUnscaled(card,0,0);
        }
        melt.Paint(surface.Pixels,back,frost,monitor,origin,scale,corner);
        surface.Show(Handle,origin);
        if(melt.Active)frames.Request();
        else BeginInvoke((Action)Close);
    }
    protected override void Dispose(bool disposing){
        if(disposing && !gone){gone=true;melt.Stop();surface.Dispose();card.Dispose();back.Dispose();}
        base.Dispose(disposing);
    }
}
}
