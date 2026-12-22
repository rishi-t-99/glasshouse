using Glasshouse.Rendering;
using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Collections.Generic;

sealed partial class Widget:Form {
    readonly Settings state;
    readonly string glassFile;
    GlassStyle glassStyle;
    Preferences prefs;
    float monitorScale=1;
    Point? sizeAnchor;
    Size anchorSize;
    float anchorScale;
    GlassOptions options;
    public int GlassPasses{get{return frost.MainBlurs;}}
    public int CropCount{get{return frost.Captures;}}
    public string Renderer{get{return face.Renderer;}}
    public bool PerMonitor{get{return frost.PerMonitor;}}
    readonly Store store;
    readonly TypeKit fonts;
    readonly Frost frost=new Frost();
    readonly Timer alarm=new Timer();
    readonly WallpaperWatcher wallpaper;
    Point glassAt;
    bool dragging;
    readonly NotifyIcon tray;
    GlassMenu menu;
    readonly List<MenuEntry> commands=new List<MenuEntry>();
    readonly bool testing;
    Face face;
    Surface surface;
    Editor editor;
    bool hover,ready,closing,pagerFocus,revealing;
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
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string StartupPath(){return "\""+Application.ExecutablePath+"\"";}
    public Widget(Settings settings,Store storage,TypeKit type,bool test){
        titles=new Marquee(delegate{if(ready && !closing && !dragging)Redraw(false);});
        titleAt=Clock;
        state=settings;store=storage;fonts=type;testing=test;
        glassFile=Path.Combine(test ? Environment.CurrentDirectory :
            storage.Folder,"glass.txt");
        prefs=Preferences.Read(glassFile,state.@lock,state.top);
        glassStyle=prefs.Style;
        Desktop.Reduced=prefs.Reduced;Desktop.Limit=prefs.Limit;
        animateEnabled=Desktop.Animations;
        Text="Glasshouse";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        Location=InitialLocation();
        alarm.Tick+=delegate{
            var c=state.Current();
            long now=Countdown.Now;
            if(c!=null&&c.detail&&previousSecond>0&&c.Seconds(now)==previousSecond){
                alarm.Stop();alarm.Interval=Math.Max(1,c.Next(now));alarm.Start();
            }else Redraw(true);
        };
        display=new DisplayFrames(this,Animate);
        wallpaper=new WallpaperWatcher(this,frost,delegate{
            if(closing)return;
            Rebuild(true);
            RefreshCompanion();
            foreach(var panel in new GlassPanel[]{options,editor,menu})
                if(panel!=null && !panel.IsDisposed)panel.RefreshWallpaper();
        });
        tray=new NotifyIcon{Text="Glasshouse countdown",Icon=Icon,Visible=!test};
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Right)OpenMenu(Cursor.Position);
            else if(e.Button==MouseButtons.Left)Edit(false);
        };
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
        wallpaper.Watch(Frost.ThemeFolder);
        frost.Reload();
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
        if(!testing)RestoreCompanion();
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
        if(changed)RefreshCompanion();
    }
    protected override void WndProc(ref Message m){
        if(ready&&!closing){
            if(m.Msg==DisplayFrames.Pulse){display.Dispatch();return;}
            if(m.Msg==0x112 && ((int)m.WParam&0xfff0)==0xf020)return;
            if(m.Msg==0x1e || (m.Msg==0x218 && (m.WParam.ToInt64()==18||m.WParam.ToInt64()==7)))Redraw(false);
            if(m.Msg==0x1a)MotionPreference(Desktop.Animations);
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
            if(m.Msg==0x8123){Edit(false);return;}
        }
        base.WndProc(ref m);
    }
    void Save(){
        if(testing)return;
        try{store.Save(state);}catch(Exception e){MessageBox.Show(e.Message,"Glasshouse could not save",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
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
        if(!hover){
            hover=true;if(prefs.Marquee==1)titleAt=Clock;ClearPages();Redraw(false);
        }
        if(activeZone!=z){activeZone=z;Cursor=z>0?Cursors.Hand:state.@lock?Cursors.Default:Cursors.SizeAll;}
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);if(!hover||dragging)return;
        hover=false;activeZone=-1;ClearPages();Redraw(false);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(!ready)return;
        if(pagerFocus){pagerFocus=false;Redraw(false);}
        int z=Zone(e.Location);
        suppressRelease=false;
        if(e.Button==MouseButtons.Left&&z==0&&!state.@lock)BeginMove(e.Location);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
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
        if(dir==0 || state.items.Count<2)return;
        if(animateEnabled){
            double ms=Clock;
            CacheDeparture(ms);
            pages.Step(dir,ms);
        }
        state.Step(dir);titleAt=Clock;
        Save();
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
    void PreviewPreferences(Preferences next){
        bool layer=next.Normal!=prefs.Normal || state.top!=next.Top;
        bool motion=prefs.Reduced!=next.Reduced;
        prefs=next;
        Desktop.Limit=prefs.Limit;Desktop.Reduced=prefs.Reduced;
        if(motion)MotionPreference(Desktop.Animations);
        state.@lock=prefs.Locked;state.top=prefs.Top;
        if(layer)Desktop.Layer(Handle,state.top,prefs.Normal);
        ChangeGlass(prefs.Style);
        RefreshCompanion();
    }
    bool Startup(out bool available){
        available=true;
        if(testing)return false;
        try{return String.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,"Glasshouse","") as string,StartupPath(),StringComparison.OrdinalIgnoreCase);}
        catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(IOException){}
        available=false;return false;
    }
    void SetStartup(bool on){
        if(testing)return;
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
            if(on)key.SetValue("Glasshouse",StartupPath());else key.DeleteValue("Glasshouse",false);
        }
    }
    void SavePreferences(){
        try{prefs.Write(glassFile);}
        catch(Exception e){MessageBox.Show(e.Message,"Could not save settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void CustomizeGlass(){
        if(options!=null){options.Activate();return;}
        bool available;
        prefs.Startup=Startup(out available);
        var initial=prefs;
        sizeAnchor=Location;anchorSize=Size;anchorScale=face.Scale;
        var screen=Screen.FromControl(this);
        float dpi=Math.Min(monitorScale,Math.Min(screen.WorkingArea.Width/400f,screen.WorkingArea.Height/498f));
        using(options=new GlassOptions(initial,dpi,PreviewPreferences,fonts,frost,Face.Accent(state.Current()),available)){
            options.ExtraLabel="Music";options.ExtraEnabled=companion!=null;
            options.ShowNear(Bounds,screen.WorkingArea);
            if(options.ShowDialog()==DialogResult.OK){
                PreviewPreferences(options.Choices);
                bool musicOnly=options.ExtraEnabled!=(companion!=null) && initial.Equals(prefs) && Location==sizeAnchor.Value;
                SetMusic(options.ExtraEnabled);
                if(available && initial.Startup!=prefs.Startup){
                    try{SetStartup(prefs.Startup);}
                    catch(Exception e){prefs.Startup=initial.Startup;MessageBox.Show(e.Message,"Startup setting");}
                }
                if(Location!=sizeAnchor.Value)state.pos=new Position{x=Left,y=Top};
                if(!musicOnly)SavePreferences();
                if(initial.Locked!=prefs.Locked || initial.Top!=prefs.Top || Location!=sizeAnchor.Value)Save();
            }else PreviewPreferences(initial);
        }
        options=null;sizeAnchor=null;anchorSize=Size.Empty;
    }
    void Edit(bool add){
        if(options!=null){options.Activate();return;}
        if(editor!=null){editor.Activate();return;}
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
        editor=null;
    }
    void Item(string text,Action action,bool check=false){
        commands.Add(new MenuEntry{Title=text,Checked=check,Invoke=action});
    }
    void OpenMenu(Point anchor){
        if(closing)return;
        if(options!=null){options.Activate();return;}
        if(editor!=null){editor.Activate();return;}
        if(menu!=null)menu.Close();
        if(hover){hover=false;activeZone=-1;ClearPages();Redraw(false);}
        MakeMenu();
        var screen=Screen.FromPoint(anchor);
        float scale=monitorScale;
        if(screen.Bounds!=Screen.FromControl(this).Bounds)scale=GlassPanel.ScaleAt(anchor,scale);
        var popup=new GlassMenu(new List<MenuEntry>(commands),fonts,frost,scale,glassStyle,Face.Accent(state.Current()));
        menu=popup;
        popup.FormClosed+=delegate{if(menu==popup)menu=null;};
        popup.PositionAt(anchor,screen.WorkingArea);
        popup.Show();
    }
    void Layer(bool top,bool normal=false){
        prefs.Top=state.top=top;prefs.Normal=normal;
        Desktop.Layer(Handle,top,normal);
        RefreshCompanion();
        if(!testing){SavePreferences();Save();}
        Rebuild();
    }
    public void CheckLayers(){if(testing){Layer(true);Layer(false);}}
    void MakeMenu(){
        commands.Clear();
        Item("New countdown",delegate{Edit(true);});
        if(state.Current()!=null){
            Item("Edit countdown",delegate{Edit(false);});
            Item(state.Current().detail?"Show days":"Show live time",Toggle);
        }
        commands.Add(new MenuEntry());
        SharedCommands(false);
    }
    List<MenuEntry> MusicMenu(){
        commands.Clear();
        Item("Auto follow",delegate{FollowMode(false);},!prefs.Manual);
        Item("Manual",delegate{FollowMode(true);},prefs.Manual);
        Item("Hide when nothing is playing",delegate{
            prefs.HideEmpty=!prefs.HideEmpty;RefreshCompanion();SavePreferences();
        },prefs.HideEmpty);
        commands.Add(new MenuEntry());
        SharedCommands(true);
        return new List<MenuEntry>(commands);
    }
    void FollowMode(bool manual){
        prefs.Manual=manual;RefreshCompanion();SavePreferences();
    }
    void SharedCommands(bool music){
        Item("Settings...",CustomizeGlass);
        Item("Scroll long text",delegate{
            prefs.Marquee=prefs.Marquee==2?0:2;
            titleAt=Clock;Redraw(false);RefreshCompanion();SavePreferences();
        },prefs.Marquee!=2);
        Item("Lock position",delegate{prefs.Locked=state.@lock=!state.@lock;RefreshCompanion();Save();},state.@lock);
        Item("Normal",delegate{Layer(false,true);},prefs.Normal);
        Item("Desktop only",delegate{Layer(false);},!state.top&&!prefs.Normal);
        Item("Always on top",delegate{Layer(true);},state.top);
        if(!music)Item("Reset position",delegate{state.pos=null;Location=InitialLocation();Clamp();Save();FinishMove();});
        commands.Add(new MenuEntry());
        bool canEditStartup;
        bool on=Startup(out canEditStartup);
        Item("Start with Windows",delegate{
            try{SetStartup(!on);}
            catch(Exception e){MessageBox.Show(e.Message,"Startup setting");}
        },on);
        commands[commands.Count-1].Enabled=canEditStartup;
        Item("Music",delegate{SetMusic(companion==null);},companion!=null);
        Item("Quit Glasshouse",Close);
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        closing=true;ready=false;
        if(companion!=null)companion.Dispose();
        wallpaper.Dispose();
        if(dragClock!=null)dragClock.Dispose();
        alarm.Dispose();DisposeMotion();
        titles.Dispose();tray.Visible=false;tray.Dispose();if(menu!=null)menu.Close();
        if(face!=null)face.Dispose();if(surface!=null)surface.Dispose();frost.Dispose();
        base.OnFormClosed(e);
    }
}
