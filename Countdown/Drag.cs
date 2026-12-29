using Glasshouse.Rendering;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed partial class Widget {
    readonly Magnet magnet=new Magnet();
    DragClock dragClock;
    Point grab;
    Screen dragScreen;
    bool inDragFrame,dirtyDrag,updatingPosition;
    Func<Point> dragProbe=null;
    Action<double> recordDrag=null;
    bool suppressRelease;

    void BeginMove(Point anchor,int limit=-1){
        cycleTimer.Stop();
        magnet.Reset();
        if(limit<0)limit=Desktop.Limit;
        grab=anchor;
        dragScreen=Screen.FromControl(this);
        dragging=true;dirtyDrag=true;suppressRelease=false;
        if(!testing)Capture=true;
        dragClock=new DragClock(this,DragFrame,DragClock.Rate(dragScreen),limit);
    }
    Point DragTarget(){
        if(testing && dragProbe!=null)return dragProbe();
        var p=Cursor.Position;
        var raw=new Point(p.X-grab.X,p.Y-grab.Y);
        if(!prefs.Snap || (ModifierKeys&Keys.Shift)!=0){magnet.Reset();return raw;}
        var screen=Screen.FromPoint(new Point(raw.X+Width/2,raw.Y+Height/2));
        return magnet.Resolve(raw,Size,screen.WorkingArea,face.Scale,monitorScale);
    }
    void DragFrame(){
        if(!dragging || closing || !ready)return;
        var target=DragTarget();
        RenderMove(target);
    }
    void RenderMove(Point point){
        if(point==glassAt && !Moving && !dirtyDrag)return;
        double start=Clock;
        inDragFrame=true;dirtyDrag=false;
        try{
            if(point!=glassAt || face.Adapting){
                fading=false;Release(ref oldGlass);fill.Stop();
                var centre=new Point(point.X+Width/2,point.Y+Height/2);
                if(!dragScreen.Bounds.Contains(centre)){
                    var screen=Screen.FromPoint(centre);
                    if(screen.DeviceName!=dragScreen.DeviceName){
                        dragScreen=screen;
                        dragClock.SetRate(DragClock.Rate(screen));
                        float scale=GlassPanel.ScaleAt(centre,monitorScale);
                        float nextScale=FitScale(scale,glassStyle.Zoom,screen.WorkingArea);
                        if(Math.Abs(face.Scale-nextScale)>.001f || scale!=monitorScale){
                            var ratio=nextScale/face.Scale;
                            var newGrab=new Point((int)Math.Round(grab.X*ratio),(int)Math.Round(grab.Y*ratio));
                            point.Offset(grab.X-newGrab.X,grab.Y-newGrab.Y);grab=newGrab;
                            ResetSurface(scale);
                            face.Draw(state,Countdown.Now,hover);
                        }
                    }
                }
                glassAt=point;
                SampleGlass(dragScreen.Bounds,point);
            }
            if(Moving)Animate();else Present(Clock);
            // UpdateLayeredWindow does not reliably send WM_WINDOWPOSCHANGED.
            // Synchronize WinForms' cached bounds without moving the HWND again.
            if(Location!=glassAt || Size!=surface.Pixels.Size)UpdateBounds();
            if(testing && recordDrag!=null)recordDrag(Clock-start);
        }finally{inDragFrame=false;}
    }
    void EndMove(){
        if(!dragging)return;
        dragClock.Dispose();
        var destination=DragTarget();
        var work=Screen.FromRectangle(new Rectangle(destination,Size)).WorkingArea;
        RenderMove(Constrain(destination,work));
        dragging=false;dragClock=null;
        if(Capture)Capture=false;
        if(!state.top && !prefs.Normal)Desktop.Bottom(Handle);
        if(hover && !ClientRectangle.Contains(PointToClient(Cursor.Position))){
            hover=false;activeZone=-1;ClearPages();Redraw(false);
        }
        face.Compose(false);
        if(Moving)display.Request();
        state.pos=new Position{x=glassAt.X,y=glassAt.Y};
        Save();FinishMove();RestartCycle();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(dragging && !testing && !closing && !Capture){
            suppressRelease=true;
            EndMove();
        }
    }
}
