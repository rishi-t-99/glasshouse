using Glasshouse.Rendering;
using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

sealed partial class Widget:Form {
    readonly Settings state;
    readonly Shell shell;
    readonly bool ownsShell;
    GlassStyle glassStyle;
    Preferences prefs;
    float monitorScale=1;
    Point? sizeAnchor;
    Size anchorSize;
    float anchorScale;
    public int GlassPasses{get{return frost.MainBlurs;}}
    public int CropCount{get{return frost.Captures;}}
    public string Renderer{get{return face.Renderer;}}
    public bool PerMonitor{get{return frost.PerMonitor;}}
    readonly Store store;
    readonly TypeKit fonts;
    readonly Frost frost;
    readonly Timer alarm=new Timer();
    readonly WallpaperWatcher wallpaper;
    Point glassAt;
    bool dragging;
    GlassMenu menu;
    readonly List<MenuEntry> commands=new List<MenuEntry>();
    readonly bool testing;
    Face face;
    Surface surface;
    Editor editor;
    bool hover,ready,closing,cleaned,pagerFocus,revealing;
    readonly Fade hoverFade=new Fade();
    readonly Marquee titles;
    double titleAt;
    void DrawCard(long now){
        double ms=Clock;
        revealing=hoverFade.Update(hover||pagerFocus,ms,animateEnabled,WidgetKit.HoverMs);
        face.Reveal=hoverFade.Value;face.PagerFocus=pagerFocus;
        titles.Begin(animateEnabled && !pages.Active && !dragging && prefs.Marquee!=2 && (prefs.Marquee==0||hover)?ms-titleAt:-1);
        face.Titles=titles;
        face.Draw(state,now,hover);
        titles.End();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){
        RestartCycle();
        int dir=Pager.Direction(keys);
        if(ready && state.items.Count>1 && dir!=0){pagerFocus=true;Step(dir);return true;}
        if(keys==Keys.Apps){OpenMenu(PointToScreen(new Point(Width/2,Height/2)));return true;}
        return base.ProcessCmdKey(ref msg,keys);
    }
    protected override void OnLostFocus(EventArgs e){
        base.OnLostFocus(e);
        if(pagerFocus && ready && !closing){pagerFocus=false;Redraw(false);}
    }
    bool animateEnabled=Desktop.Animations;
    long previousSecond=-1;
    int activeZone=-1;
    public int Draws,Frames,AnimSteps; public long AnimTicks;
    public int Interval{get{return alarm.Enabled?alarm.Interval:0;}}
    public Size PixelSize{get{return face.Frame.Size;}}
    public bool Sampled{get{return frost.Loaded;}}
    // Tests have no running application, so they create private shared services.
    public Widget(Settings settings,Store storage,TypeKit type,bool test):this(settings,storage,type,new Shell(settings,storage,type,test),test){
        ownsShell=true;shell.Attach(this);
    }
    public Widget(Settings settings,Store storage,TypeKit type,Shell host):this(settings,storage,type,host,false){}
    Widget(Settings settings,Store storage,TypeKit type,Shell host,bool test){
        shell=host;frost=host.Frost;wallpaper=host.Wallpaper;
        titles=new Marquee(delegate{if(ready && !closing && !dragging)Redraw(false);});
        titleAt=Clock;
        state=settings;store=storage;fonts=type;testing=test;
        prefs=host.Choices;
        glassStyle=prefs.Style;
        animateEnabled=Desktop.Animations;
        Text="Glasshouse Countdown";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        Location=InitialLocation();
        cycleTimer.Tick+=delegate{ScheduleCycle(true);};
        alarm.Tick+=delegate{
            var c=state.Current();
            long now=Countdown.Now;
            if(c!=null&&c.detail&&previousSecond>0&&c.Seconds(now)==previousSecond){
                alarm.Stop();alarm.Interval=Math.Max(1,c.Next(now));alarm.Start();
            }else Redraw(true);
        };
        display=new DisplayFrames(this,Animate);
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;}
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){}
    Point InitialLocation(){
        var r=Screen.PrimaryScreen.WorkingArea;
        if(state.pos!=null)return new Point(state.pos.x,state.pos.y);
        return new Point(r.Right-(face==null?Face.W:face.Frame.Width)-20,r.Top+24);
    }
    Point Constrain(Point point,Rectangle r){
        int pad=(int)(face.Scale*Face.P);
        return new Point(Math.Max(r.Left-pad,Math.Min(point.X,r.Right-Width+pad)),
                         Math.Max(r.Top-pad,Math.Min(point.Y,r.Bottom-Height+pad)));
    }
    void Clamp(){Location=Constrain(Location,Screen.FromControl(this).WorkingArea);}
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        shell.StartWallpaper();
        ResetSurface();
        if(state.pos==null)Location=new Point(Screen.PrimaryScreen.WorkingArea.Right-Width-20,Screen.PrimaryScreen.WorkingArea.Top+24);
        else if(prefs.Snap){
            // Recognise exact pre-margin anchors without rewriting saved events.
            var work=Screen.FromControl(this).WorkingArea;
            Location=Magnet.Reanchor(Location,Size,face.Scale,Size,face.Scale,work,monitorScale,true);
        }
        Clamp();ready=true;Rebuild();
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);Desktop.Layer(Handle,state.top,prefs.Normal);
        RestartCycle();
    }
    static float FitScale(float dpi,float zoom,Rectangle work){
        return Math.Min(dpi*zoom,Math.Min(work.Width/(float)Face.W,work.Height/(float)Face.H));
    }
    void ResetSurface(float scale=0){
        DisposeMotion();
        if(face!=null)face.Dispose();
        if(surface!=null)surface.Dispose();
        if(scale==0)scale=Math.Max(1,Desktop.GetDpiForWindow(Handle)/96f);
        monitorScale=scale;
        var screen=dragging?dragScreen:Screen.FromControl(this);
        face=new Face(fonts,FitScale(scale,glassStyle.Zoom,screen.WorkingArea));
        if(!dragging)Size=face.Frame.Size;
        surface=new Surface(face.Frame.Width,face.Frame.Height);
    }
    void SampleGlass(Rectangle monitor,Point origin){
        bool before=face.Light;
        face.Glass(frost,monitor,origin,state.Current(),glassStyle,animateEnabled);
        fill.Observe(surface.Pixels,glassStyle,face.Light,animateEnabled && !dragging);
        if(before!=face.Light){
            ClearPages();
            DrawCard(Countdown.Now);
        }
    }
    void Rebuild(bool wallpaperChange=false){
        if(!ready||closing)return;
        bool transition=wallpaperChange && animateEnabled && !dragging && Location==glassAt;
        PrepareBackground(transition);
        frost.Warm(glassStyle.Radius*glassStyle.Zoom,monitorScale);
        glassAt=Location;
        SampleGlass(Screen.FromControl(this).Bounds,glassAt);
        if(face.Adapting)transition=false;
        if(transition){fadeStart=Clock;fading=true;}
        Redraw(false);
    }
    protected override void OnLocationChanged(EventArgs e){
        base.OnLocationChanged(e);
        if(ready&&!closing && !dragging && !updatingPosition && Location!=glassAt)Rebuild();
    }
    void FinishMove(){
        // Check the actual source even if no WM_SETTINGCHANGE ever arrived.
        bool changed=frost.Reload(false);
        if(changed || Location!=glassAt)Rebuild(changed);
        if(changed)shell.RefreshOthers(this);
    }
    protected override void WndProc(ref Message m){
        if(leaving && m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(ready&&!closing){
            if(m.Msg==DisplayFrames.Pulse){display.Dispatch();return;}
            if(m.Msg==0x112 && ((int)m.WParam&0xfff0)==0xf020)return;
            if(m.Msg==0x1e){Redraw(false);ScheduleCycle(false);}
            if(m.Msg==0x218 && (m.WParam.ToInt64()==18||m.WParam.ToInt64()==7)){Redraw(false);RestartCycle();}
            if(m.Msg==0x1a){
                bool before=animateEnabled;MotionPreference(Desktop.Animations);
                if(before!=animateEnabled)RestartCycle();
            }
            if(m.Msg==0x100 || m.Msg==0x104 || m.Msg==0x20e)RestartCycle();
            wallpaper.Notify(m.Msg,m.WParam);
            if(m.Msg==0x7e && !dragging){
                var work=Screen.FromControl(this).WorkingArea;
                if(Math.Abs(FitScale(monitorScale,glassStyle.Zoom,work)-face.Scale)>.001f)ResetSurface(monitorScale);
                Clamp();
            }
            if(m.Msg==0x2e0){
                if(dragging||updatingPosition)return;
                base.WndProc(ref m);
                ResetSurface();
                frost.DpiChanged(Screen.FromControl(this).Bounds,monitorScale);
                Clamp();Rebuild();return;
            }
        }
        base.WndProc(ref m);
    }
    void Save(){
        shell.SaveState();
    }
    void Redraw(bool tick){
        if(!ready||closing)return;
        alarm.Stop();
        long now=Countdown.Now;var c=state.Current();
        long seconds=c!=null&&c.detail?c.Seconds(now):-1;
        bool patch=seconds>=0&&previousSecond>=0&&seconds/60==previousSecond/60;
        previousSecond=seconds;
        bool roll=tick && c!=null && animateEnabled;
        if(roll)CaptureDigits();
        if(tick && patch && face.CanPatch(c,now))face.Second(c,now);
        else DrawCard(now);
        if(roll)BeginRoll();
        Draws++;
        int delay=c==null?0:c.Next(now);
        if(delay>0){
            alarm.Interval=Math.Max(1,delay-(int)Math.Max(0,Countdown.Now-now));alarm.Start();
        }
        Present(Clock);
    }
    int Zone(Point pt){
        return face.Hit(state,pt.X/face.Scale-Face.P,pt.Y/face.Scale-Face.P,face.Scale/monitorScale);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(!ready)return;
        if(dragging)return;
        int z=Zone(e.Location);
        if(!hover)EnterCountdown();
        if(activeZone!=z){activeZone=z;Cursor=z>0?Cursors.Hand:state.@lock?Cursors.Default:Cursors.SizeAll;}
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);if(dragging)return;
        if(hover){hover=false;activeZone=-1;ClearPages();Redraw(false);}
        RestartCycle();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(!ready)return;
        cycleTimer.Stop();
        if(pagerFocus){pagerFocus=false;Redraw(false);}
        int z=Zone(e.Location);
        suppressRelease=false;
        if(e.Button==MouseButtons.Left&&z==0&&!state.@lock)BeginMove(e.Location);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        RestartCycle();
        if(dragging){EndMove();return;}
        if(suppressRelease){suppressRelease=false;return;}
        if(e.Button==MouseButtons.Right){OpenMenu(Cursor.Position);return;}
        if(e.Button!=MouseButtons.Left)return;
        int zone=Zone(e.Location);
        // Explicit navigation can take focus. Dragging and ordinary desktop clicks stay non-activating.
        if(zone>=4)Focus();
        if(zone>=10){Step(zone-10-state.index);return;}
        switch(zone){
            case 1:Edit(true);break;
            case 2:OpenMenu(Cursor.Position);break;
            case 3:Toggle();break;
            case 4:Step(-1);break;
            case 5:Step(1);break;
        }
    }
    public void Toggle(){
        var c=state.Current();if(c==null){Edit(true);return;}
        StopAnimation();c.detail=!c.detail;Save();Redraw(false);
    }
    public void Step(int dir){
        Navigate(dir,true);RestartCycle();
    }
    void Navigate(int dir,bool manual){
        if(dir==0 || state.items.Count<2)return;
        if(animateEnabled){
            double ms=Clock;
            CacheDeparture(ms);
            pages.Step(dir,ms);
        }
        state.Step(dir);titleAt=Clock;
        if(manual)Save();
        Redraw(false);
    }
    void ChangeGlass(GlassStyle style){
        bool resize=style.Percent!=glassStyle.Percent;
        bool switchTheme=style.Auto!=glassStyle.Auto || style.Light!=glassStyle.Light;
        if(!resize && !switchTheme && style.Level==glassStyle.Level)return;
        StopAnimation();
        glassStyle=style;
        if(resize){
            var work=Screen.FromControl(this).WorkingArea;
            var initial=sizeAnchor??Location;
            var oldSize=sizeAnchor.HasValue && !anchorSize.IsEmpty?anchorSize:Size;
            var oldScale=sizeAnchor.HasValue && !anchorSize.IsEmpty?anchorScale:face.Scale;
            updatingPosition=true;
            try{
                ResetSurface(monitorScale);
                if(prefs.Snap)initial=Magnet.Reanchor(initial,oldSize,oldScale,Size,face.Scale,work,monitorScale,false);
                Location=Constrain(initial,work);
            }finally{updatingPosition=false;}
        }
        if(menu!=null)menu.ApplyAppearance(style);
        Rebuild();
    }
    void PreviewPreferences(Preferences next){shell.Preview(next);}
    void Edit(bool add){
        if(shell.SettingsOpen())return;
        if(editor!=null){editor.Activate();return;}
        cycleTimer.Stop();
        Countdown c=add?null:state.Current();
        var r=Screen.FromControl(this).WorkingArea;
        using(editor=new Editor(c,fonts,Icon,monitorScale,glassStyle,frost,r.Size)){
            editor.Location=new Point(Math.Max(r.Left,Math.Min(Left,r.Right-editor.Width)),Math.Max(r.Top,Math.Min(Top,r.Bottom-editor.Height)));
            if(editor.ShowDialog()==DialogResult.OK){
                StopAnimation();titleAt=Clock;
                if(editor.Result==null){
                    state.items.RemoveAt(state.index);state.index=Math.Max(0,Math.Min(state.index,state.items.Count-1));
                }else if(c==null){state.items.Add(editor.Result);state.index=state.items.Count-1;}
                else state.items[state.index]=editor.Result;
                Save();Rebuild();
            }
        }
        editor=null;RestartCycle();
    }
    public void OpenMenu(Point anchor){
        if(closing)return;
        if(shell.SettingsOpen())return;
        if(editor!=null){editor.Activate();return;}
        if(menu!=null)menu.Close();
        if(hover){hover=false;activeZone=-1;ClearPages();Redraw(false);}
        MakeMenu();
        cycleTimer.Stop();
        var screen=Screen.FromPoint(anchor);
        float scale=monitorScale;
        if(screen.Bounds!=Screen.FromControl(this).Bounds)scale=GlassPanel.ScaleAt(anchor,scale);
        scale=GlassMenu.Fit(commands,fonts,screen.WorkingArea,scale);
        var popup=new GlassMenu(new List<MenuEntry>(commands),fonts,frost,scale,glassStyle,Face.Accent(state.Current()));
        menu=popup;
        popup.FormClosed+=delegate{if(menu==popup){menu=null;RestartCycle();}};
        popup.PositionAt(anchor,screen.WorkingArea);
        popup.Show();
    }
    public void CheckLayers(){if(testing){shell.Layer(true);shell.Layer(false);}}
    void MakeMenu(){
        commands.Clear();
        var current=state.Current();
        commands.Add(new MenuEntry{Title="New countdown",Icon=Glyph.Plus,Invoke=delegate{Edit(true);}});
        if(current!=null){
            commands.Add(new MenuEntry{Title="Edit countdown",Icon=Glyph.Edit,Invoke=delegate{Edit(false);}});
            commands.Add(new MenuEntry{Title=current.detail?"Show days":"Show live time",Icon=Glyph.Clock,Invoke=Toggle});
        }
        commands.Add(new MenuEntry());
        commands.Add(new MenuEntry{Title="Auto cycle",Icon=Glyph.Repeat,Items=CycleMenu,Widest="Every 60s",
            Value=delegate{return prefs.AutoCycle?"Every "+prefs.SwitchSeconds+"s":"Off";}});
        var scroll=shell.ScrollSwitch();scroll.Icon=Glyph.Text;
        commands.Add(scroll);
        commands.AddRange(shell.WidgetCommands(this));
    }
    // Alt+F4 or an external close request quits the application, as before.
    protected override void OnFormClosing(FormClosingEventArgs e){
        base.OnFormClosing(e);
        if(!testing && !closing && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;BeginInvoke((Action)shell.Quit);}
    }
    void Cleanup(){
        if(cleaned)return;
        cleaned=closing=true;ready=false;
        if(dragClock!=null)dragClock.Dispose();
        cycleTimer.Dispose();alarm.Dispose();DisposeMotion();
        titles.Dispose();if(menu!=null)menu.Close();
        if(face!=null)face.Dispose();if(surface!=null)surface.Dispose();
        if(ownsShell)shell.Dispose();
    }
    protected override void Dispose(bool disposing){
        if(disposing)Cleanup();
        base.Dispose(disposing);
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        Cleanup();
        base.OnFormClosed(e);
    }
}
