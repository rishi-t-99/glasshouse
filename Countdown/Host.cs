using Glasshouse.Rendering;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Shell {
    // Countdown keeps its position in the events file, as in earlier versions.
    WidgetSlot CountdownSlot(){
        return new WidgetSlot{Key="countdown",Title="Countdown",Description="Counts down to your events",Icon=Glyph.Hourglass,
            OpenByDefault=true,KeepsOwnPosition=true,
            Create=delegate{return new Widget(state,store,fonts,this);}};
    }
}
sealed partial class Widget : IDesktopWidget {
    public Color Accent {get{return Face.Accent(state.Current());}}
    public string Status {
        get{
            int n=state.items.Count;
            return n==0?"No countdowns yet":n==1?state.Current().title:state.Current().title+"  ·  "+(state.index+1)+" of "+n;
        }
    }
    public void Open(Point position,Preferences preferences,bool animate){
        if(animate && animateEnabled)morph.Start(true);
        Show();
    }
    public bool Depart(){
        if(closing || !animateEnabled || dragging)return false;
        if(menu!=null)menu.Close();
        leaving=true;cycleTimer.Stop();morph.Start(false);Redraw(false);
        return true;
    }
    public void Primary(){Edit(false);}
    public void Raise(bool on){
        if(!closing)Desktop.Layer(Handle,on||prefs.Top,!on&&prefs.Normal);
    }
    public void ResetPosition(Point point){
        if(closing || dragging)return;
        state.pos=null;Location=InitialLocation();Clamp();Save();FinishMove();RestartCycle();
    }
    public void WallpaperChanged(){
        if(closing)return;
        Rebuild(true);
        foreach(var panel in new GlassPanel[]{editor,menu})
            if(panel!=null && !panel.IsDisposed)panel.RefreshWallpaper();
    }
    public void RefreshView(Preferences next){
        if(closing)return;
        bool layer=next.Normal!=prefs.Normal || next.Top!=prefs.Top;
        bool motion=next.Reduced!=prefs.Reduced,scroll=next.Marquee!=prefs.Marquee;
        prefs=next;
        if(motion)MotionPreference(Desktop.Animations);
        if(layer)Desktop.Layer(Handle,prefs.Top,prefs.Normal);
        ChangeGlass(prefs.Style);
        if(layer)Rebuild();
        if(scroll){titleAt=Clock;Redraw(false);}
        RestartCycle();
    }
    // A saved anchor also pauses the cycle until the settings window closes.
    public void BeginPreview(){sizeAnchor=Location;anchorSize=Size;anchorScale=face.Scale;RestartCycle();}
    public void EndPreview(bool keep){
        if(keep && sizeAnchor.HasValue && Location!=sizeAnchor.Value){
            state.pos=new Position{x=Left,y=Top};Save();
        }
        sizeAnchor=null;anchorSize=Size.Empty;
        RestartCycle();
    }
}
