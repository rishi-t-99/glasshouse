using Glasshouse.Rendering;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// What the application needs from a widget. A widget never refers to another one.
interface IDesktopWidget : IDisposable {
    Rectangle Bounds {get;}
    void Open(Point position,Preferences preferences,bool animate);
    // Play the closing effect. False means there is none, so dispose it now.
    bool Depart();
    void RefreshView(Preferences preferences);
    void WallpaperChanged();
    // One line for the widget manager, such as the current event or player.
    string Status {get;}
    // Lift the window above the others for a moment, then restore its layer.
    void Raise(bool on);
    // Countdown knows its own starting place. Other widgets use the given one.
    void ResetPosition(Point point);
    // The tray icon was clicked, or Glasshouse was launched a second time.
    void Primary();
    // Settings are previewed live. Keep a fixed anchor until the dialog closes.
    void BeginPreview();
    void EndPreview(bool keep);
}

// One entry per kind of widget. Window is null while the widget is hidden.
sealed class WidgetSlot {
    public string Key,Title,Description;
    public Glyph Icon;
    public bool OpenByDefault;
    public bool KeepsOwnPosition;
    public Func<IDesktopWidget> Create;
    public IDesktopWidget Window;
    public Point? Position;
    // Still melting away after it was switched off.
    internal IDesktopWidget Leaving;
    internal Timer Ending;
}

delegate void PreferenceEdit(ref Preferences preferences);

// Owns everything shared: tray icon, wallpaper, preferences, startup and the
// list of widgets. To add a widget, implement IDesktopWidget, write a method
// that returns its slot (see Music/Host.cs) and add it to the list below.
sealed partial class Shell : ApplicationContext {
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Settings state;
    readonly Store store;
    readonly TypeKit fonts;
    readonly bool testing;
    readonly string glassFile;
    readonly HiddenWindow window;
    readonly NotifyIcon tray;
    readonly List<WidgetSlot> slots=new List<WidgetSlot>();
    public readonly Frost Frost=new Frost();
    public readonly WallpaperWatcher Wallpaper;
    Preferences prefs;
    GlassOptions options;
    GlassMenu menu;
    WidgetManager manager;
    Beacon beacon;
    readonly Timer lowering=new Timer{Interval=1800};
    IDesktopWidget raised;
    bool closing,watching,disposed;
    public Preferences Choices {get{return prefs;}}

    public Shell(Settings settings,Store storage,TypeKit type,bool test){
        state=settings;store=storage;fonts=type;testing=test;
        glassFile=Path.Combine(test?Environment.CurrentDirectory:store.Folder,"glass.txt");
        prefs=Preferences.Read(glassFile,state.@lock,state.top);
        Desktop.Reduced=prefs.Reduced;Desktop.Limit=prefs.Limit;GlassMorph.Speed=prefs.Speed;Palette.Chosen=prefs.Accent;
        window=new HiddenWindow(this,test?"Glasshouse checks":"Glasshouse");
        Wallpaper=new WallpaperWatcher(window,Frost,WallpaperChanged);
        slots.Add(CountdownSlot());
        slots.Add(MusicSlot());
        slots.Add(ClockSlot());
        lowering.Tick+=delegate{Lower();};
        tray=new NotifyIcon{Text="Glasshouse",Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Visible=!test};
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Right)TrayMenu();
            else if(e.Button==MouseButtons.Left)Summon();
        };
    }
    // Open the widgets that were showing last time.
    public void Start(){
        foreach(var slot in slots)if(ReadSlot(slot))SetOpen(slot,true,false);
        StartSearch();
    }
    // A test creates its own window and only needs the shared services.
    public void Attach(IDesktopWidget widget){slots[0].Window=widget;}
    public void StartWallpaper(){
        if(watching)return;
        watching=true;
        Wallpaper.Watch(Frost.ThemeFolder);
        Frost.Reload();
    }

    // Widgets
    IDesktopWidget First(IDesktopWidget except=null){
        foreach(var slot in slots)if(slot.Window!=null && slot.Window!=except)return slot.Window;
        return null;
    }
    void Refresh(IDesktopWidget except=null){
        if(closing)return;
        foreach(var slot in slots)if(slot.Window!=null && slot.Window!=except)slot.Window.RefreshView(prefs);
        if(manager!=null)manager.ApplyAppearance(prefs.Style);
    }
    public void RefreshOthers(IDesktopWidget sender){Refresh(sender);}
    void WallpaperChanged(){
        if(closing)return;
        foreach(var slot in slots)if(slot.Window!=null)slot.Window.WallpaperChanged();
        if(options!=null && !options.IsDisposed)options.RefreshWallpaper();
        if(menu!=null && !menu.IsDisposed)menu.RefreshWallpaper();
        if(manager!=null)manager.RefreshWallpaper();
    }
    public void SetOpen(WidgetSlot slot,bool open,bool save=true){
        if(testing || closing || open==(slot.Window!=null))return;
        if(open){
            StartWallpaper();
            Finish(slot);
            var position=slot.Position??NewPosition();
            IDesktopWidget created=null;
            try{
                created=slot.Create();slot.Window=created;
                created.Open(position,prefs,save);
                // Remember an automatic place too, so it cannot change after a restart.
                if(!slot.KeepsOwnPosition)slot.Position=position;
            }catch(Exception ex){
                slot.Window=null;
                if(created!=null)created.Dispose();
                Log.Error("Opening "+slot.Title,ex);
                MessageBox.Show(ex.Message,"Could not open "+slot.Title);
                return;
            }
        }else{
            var old=slot.Window;slot.Window=null;
            if(raised==old)Lower();
            Finish(slot);
            if(save && old.Depart()){
                slot.Leaving=old;
                slot.Ending=new Timer{Interval=GlassMorph.Leaving+60};
                slot.Ending.Tick+=delegate{Finish(slot);};
                slot.Ending.Start();
            }else old.Dispose();
        }
        if(save)SaveSlot(slot);
        if(manager!=null)manager.Reload();
    }
    static void Finish(WidgetSlot slot){
        if(slot.Ending!=null){slot.Ending.Dispose();slot.Ending=null;}
        if(slot.Leaving!=null){var old=slot.Leaving;slot.Leaving=null;old.Dispose();}
    }
    // Find a widget that sits behind other windows or has faded out.
    public void Locate(WidgetSlot slot){
        if(closing || slot.Window==null)return;
        Lower();
        raised=slot.Window;raised.Raise(true);
        beacon=new Beacon(raised.Bounds,Frost.Tone(Screen.FromRectangle(raised.Bounds).Bounds));
        beacon.Show();
        lowering.Start();
    }
    void Lower(){
        lowering.Stop();
        if(beacon!=null){beacon.Dispose();beacon=null;}
        var widget=raised;raised=null;
        if(widget!=null && !closing && slots.Exists(slot=>slot.Window==widget))widget.Raise(false);
    }
    public void ResetPosition(WidgetSlot slot){
        if(closing || slot.Window==null)return;
        slot.Window.ResetPosition(NewPosition(slot.Window));
    }
    // Below the first open widget, or above it when there is no room. With nothing
    // open, leave the top corner free because Countdown starts there.
    Point NewPosition(IDesktopWidget self=null){
        var other=First(self);
        var work=other==null?Screen.PrimaryScreen.WorkingArea:Screen.FromRectangle(other.Bounds).WorkingArea;
        float scale=GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1)*prefs.Style.Zoom;
        int width=(int)Math.Round((WidgetKit.Width+2*GlassCard.P)*scale),height=(int)Math.Round((WidgetKit.Height+2*GlassCard.P)*scale);
        if(other==null)return new Point(work.Right-width-20,work.Top+24+height);
        // Go below the open widgets, then above, then beside the first one.
        var near=other.Bounds;
        foreach(var spot in new[]{0,1,2,-1,-2}){
            var at=new Rectangle(near.Left,near.Top+spot*near.Height,width,height);
            if(at.Top<work.Top-20 || at.Bottom>work.Bottom+20)continue;
            // Shadow margins may overlap, so compare slightly smaller areas.
            var core=Rectangle.Inflate(at,-width/12,-height/12);
            if(!slots.Exists(slot=>slot.Window!=null && slot.Window!=self && slot.Window.Bounds.IntersectsWith(core)))return at.Location;
        }
        return new Point(Math.Max(work.Left,near.Left-width),near.Top);
    }

    // Each slot is stored as on|x|y. The position is optional.
    string SlotFile(WidgetSlot slot){return Path.Combine(store.Folder,slot.Key+"-v1.txt");}
    bool ReadSlot(WidgetSlot slot){
        try{
            var file=SlotFile(slot);
            if(!File.Exists(file))return slot.OpenByDefault;
            string[] fields=File.ReadAllText(file).Trim().Split('|');
            int x,y;
            if(fields.Length==3 && int.TryParse(fields[1],out x) && int.TryParse(fields[2],out y))slot.Position=new Point(x,y);
            if(fields[0]=="on")return true;
            if(fields[0]=="off")return false;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return slot.OpenByDefault;
    }
    void SaveSlot(WidgetSlot slot){
        if(testing)return;
        try{
            Directory.CreateDirectory(store.Folder);
            var file=SlotFile(slot);
            string value=slot.Window==null?"off":"on";
            if(slot.Position.HasValue)value+="|"+slot.Position.Value.X+"|"+slot.Position.Value.Y;
            File.WriteAllText(file+".new",value);
            if(File.Exists(file))File.Replace(file+".new",file,null);
            else File.Move(file+".new",file);
        }catch(Exception ex){MessageBox.Show(ex.Message,"Could not save "+slot.Title+" settings");}
    }

    // Preferences
    public void Preview(Preferences next){
        prefs=next;
        Desktop.Limit=prefs.Limit;Desktop.Reduced=prefs.Reduced;GlassMorph.Speed=prefs.Speed;Palette.Chosen=prefs.Accent;
        state.@lock=prefs.Locked;state.top=prefs.Top;
        Refresh();
    }
    void SavePreferences(){
        if(testing)return;
        try{prefs.Write(glassFile);}
        catch(Exception e){MessageBox.Show(e.Message,"Could not save settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    // Change one preference, show the result and keep it.
    void Change(PreferenceEdit edit){
        edit(ref prefs);
        Palette.Chosen=prefs.Accent;
        Refresh();SavePreferences();
    }
    // Events, plus the lock and topmost choices stored with them.
    public void SaveState(){
        if(testing)return;
        try{store.Save(state);}
        catch(Exception e){MessageBox.Show(e.Message,"Glasshouse could not save",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    public void Layer(bool top,bool normal=false){
        prefs.Top=state.top=top;prefs.Normal=normal;
        Refresh();
        SavePreferences();SaveState();
    }
    static string StartupPath(){return "\""+Application.ExecutablePath+"\"";}
    public bool Startup(out bool available){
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
    public void ToggleStartup(){
        bool available;
        bool on=Startup(out available);
        if(!available)return;
        try{SetStartup(!on);}
        catch(Exception e){MessageBox.Show(e.Message,"Startup setting");}
        if(manager!=null)manager.Reload();
    }
    // Brings the settings window forward when it is already open.
    public bool SettingsOpen(){
        if(options==null)return false;
        options.Activate();return true;
    }
    public void OpenSettings(){OpenSettings(First());}
    public void OpenSettings(IDesktopWidget from){
        if(closing || SettingsOpen())return;
        bool available;
        prefs.Startup=Startup(out available);
        var initial=prefs;
        var bounds=from==null?new Rectangle(Cursor.Position,Size.Empty):from.Bounds;
        var work=Screen.FromRectangle(bounds).WorkingArea;
        float dpi=Math.Min(GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1),Math.Min(work.Width/(float)(GlassOptions.W+2*GlassCard.P),work.Height/(float)(GlassOptions.H+2*GlassCard.P)));
        foreach(var slot in slots)if(slot.Window!=null)slot.Window.BeginPreview();
        using(options=new GlassOptions(initial,dpi,Preview,fonts,Frost,available)){
            options.ShowNear(bounds,work);
            bool keep=options.ShowDialog()==DialogResult.OK;
            if(closing){options=null;return;}
            Preview(keep?options.Choices:initial);
            foreach(var slot in slots)if(slot.Window!=null)slot.Window.EndPreview(keep);
            if(keep){
                SavePreferences();
                if(initial.Locked!=prefs.Locked || initial.Top!=prefs.Top)SaveState();
                if(available && initial.Startup!=prefs.Startup){
                    try{SetStartup(prefs.Startup);}
                    catch(Exception e){prefs.Startup=initial.Startup;MessageBox.Show(e.Message,"Startup setting");}
                }
            }
        }
        options=null;
    }

    public void OpenManager(){
        if(closing || SettingsOpen())return;
        if(manager!=null){manager.Activate();return;}
        var from=First();
        var work=(from==null?Screen.FromPoint(Cursor.Position):Screen.FromRectangle(from.Bounds)).WorkingArea;
        float dpi=GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1);
        manager=new WidgetManager(this,slots,fonts,Frost,WidgetManager.Fit(slots.Count,work,dpi),prefs.Style);
        manager.FormClosed+=delegate{manager=null;};
        manager.Center(work);
        manager.Show();manager.Activate();
    }

    // Menus. Every widget puts its own commands above WidgetCommands.
    static MenuEntry Command(string title,Glyph icon,Action action){
        return new MenuEntry{Title=title,Icon=icon,Invoke=action};
    }
    public MenuEntry Choice(string title,Func<bool> state,PreferenceEdit edit){
        return new MenuEntry{Title=title,Kind=MenuKind.Choice,State=state,Invoke=delegate{Change(edit);}};
    }
    public MenuEntry Switch(string title,Func<bool> state,PreferenceEdit edit){
        return new MenuEntry{Title=title,Kind=MenuKind.Switch,State=state,Invoke=delegate{Change(edit);}};
    }
    public MenuEntry ScrollSwitch(){
        return Switch("Scroll long text",delegate{return prefs.Marquee!=2;},delegate(ref Preferences p){p.Marquee=p.Marquee==2?0:2;});
    }
    // The same choices as Settings, Appearance.
    List<MenuEntry> ToneMenu(){
        var list=new List<MenuEntry>{Choice("From wallpaper",delegate{return prefs.Accent==0;},delegate(ref Preferences p){p.Accent=0;}),new MenuEntry()};
        list[0].Swatch=delegate{return Frost.Automatic(Screen.FromPoint(Cursor.Position).Bounds);};
        for(int i=0;i<Palette.Presets.Length;i++){
            var tone=Palette.Presets[i];
            var entry=Choice(Palette.Names[i],delegate{return prefs.Accent==tone.ToArgb();},delegate(ref Preferences p){p.Accent=tone.ToArgb();});
            entry.Swatch=delegate{return tone;};list.Add(entry);
        }
        list.Add(new MenuEntry());
        list.Add(new MenuEntry{Title="Custom...",Checked=Palette.Name(prefs.Accent)=="Custom",Invoke=delegate{
            using(var picker=new ColorDialog{FullOpen=true,Color=Frost.Tone(Screen.FromPoint(Cursor.Position).Bounds)})
                if(picker.ShowDialog()==DialogResult.OK && !closing){int tone=picker.Color.ToArgb();Change(delegate(ref Preferences p){p.Accent=tone;});}
        }});
        return list;
    }
    static MenuEntry LayerChoice(string title,Func<bool> state,Action action){
        return new MenuEntry{Title=title,Kind=MenuKind.Choice,State=state,Invoke=action};
    }
    List<MenuEntry> PositionMenu(WidgetSlot slot){
        return new List<MenuEntry>{
            LayerChoice("Normal",delegate{return prefs.Normal;},delegate{Layer(false,true);}),
            LayerChoice("Desktop only",delegate{return !prefs.Top && !prefs.Normal;},delegate{Layer(false);}),
            LayerChoice("Always on top",delegate{return prefs.Top;},delegate{Layer(true);}),
            new MenuEntry(),
            new MenuEntry{Title="Lock position",Kind=MenuKind.Switch,State=delegate{return prefs.Locked;},Invoke=delegate{
                prefs.Locked=state.@lock=!state.@lock;Refresh();SaveState();
            }},
            Command("Reset position",Glyph.Reset,delegate{ResetPosition(slot);})
        };
    }
    public List<MenuEntry> WidgetCommands(IDesktopWidget from){return WidgetCommands(slots.Find(slot=>slot.Window==from));}
    List<MenuEntry> WidgetCommands(WidgetSlot slot){
        return new List<MenuEntry>{
            new MenuEntry{Title="Position",Icon=Glyph.Layers,Widest="Always on top",
                Value=delegate{return prefs.Top?"Always on top":prefs.Normal?"Normal":"Desktop only";},
                Items=delegate{return PositionMenu(slot);}},
            Command("Hide "+slot.Title,Glyph.Hide,delegate{SetOpen(slot,false);}),
            new MenuEntry(),
            Command("Manage widgets...",Glyph.Widgets,OpenManager),
            Command("Settings...",Glyph.Gear,delegate{OpenSettings(slot.Window);}),
            new MenuEntry(),
            Command("Quit Glasshouse",Glyph.Power,Quit)
        };
    }
    // The tray belongs to the app rather than to one widget.
    List<MenuEntry> TrayCommands(){
        var list=new List<MenuEntry>();
        foreach(var entry in slots){
            var slot=entry;
            list.Add(new MenuEntry{Title=slot.Title,Icon=slot.Icon,Kind=MenuKind.Switch,
                State=delegate{return slot.Window!=null;},Invoke=delegate{SetOpen(slot,slot.Window==null);}});
        }
        bool available;
        Startup(out available);
        list.Add(new MenuEntry());
        list.Add(new MenuEntry{Title="Search",Icon=Glyph.Search,Items=SearchMenu,Widest="Ctrl+Alt+Space",
            Value=delegate{return search==null?"Off":Shortcuts[shortcut];}});
        list.Add(Command("Manage widgets...",Glyph.Widgets,OpenManager));
        list.Add(Command("Settings...",Glyph.Gear,OpenSettings));
        list.Add(new MenuEntry{Title="Start with Windows",Icon=Glyph.Start,Kind=MenuKind.Switch,Enabled=available,
            State=delegate{bool ignored;return Startup(out ignored);},Invoke=ToggleStartup});
        list.Add(new MenuEntry());
        list.Add(Command("Quit Glasshouse",Glyph.Power,Quit));
        return list;
    }
    void TrayMenu(){
        if(closing || SettingsOpen())return;
        if(menu!=null)menu.Close();
        var anchor=Cursor.Position;
        var work=Screen.FromPoint(anchor).WorkingArea;
        var items=TrayCommands();
        var popup=new GlassMenu(items,fonts,Frost,GlassMenu.Fit(items,fonts,work,GlassPanel.ScaleAt(anchor,1)),prefs.Style);
        menu=popup;
        popup.FormClosed+=delegate{if(menu==popup)menu=null;};
        popup.PositionAt(anchor,work);
        popup.Show();
    }
    void Summon(){
        if(closing || SettingsOpen())return;
        var widget=First();
        if(widget!=null)widget.Primary();
        else SetOpen(slots[0],true);
    }
    public void Quit(){
        if(closing)return;
        closing=true;Desktop.Closing=false;
        tray.Visible=false;
        if(menu!=null)menu.Close();
        if(manager!=null)manager.Close();
        StopSearch();
        Lower();
        foreach(var slot in slots)Finish(slot);
        foreach(var slot in slots)if(slot.Window!=null){
            var old=slot.Window;slot.Window=null;old.Dispose();
        }
        ExitThread();
    }
    protected override void Dispose(bool disposing){
        if(disposing && !disposed){
            disposed=closing=true;
            StopSearch();
            Wallpaper.Dispose();lowering.Dispose();
            if(beacon!=null)beacon.Dispose();
            if(manager!=null)manager.Dispose();
            tray.Visible=false;tray.Dispose();
            window.Dispose();Frost.Dispose();
        }
        base.Dispose(disposing);
    }

    // Never shown. Receives display and wallpaper broadcasts, and the message
    // from a second launch, whichever widgets happen to be open.
    sealed class HiddenWindow : Form {
        readonly Shell shell;
        public HiddenWindow(Shell owner,string title){
            shell=owner;Text=title;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
            CreateHandle();
        }
        protected override void SetVisibleCore(bool value){base.SetVisibleCore(false);}
        protected override void WndProc(ref Message m){
            if(shell!=null && !shell.closing && shell.Wallpaper!=null){
                if(m.Msg==0x312){shell.ToggleSearch();return;}
                if(m.Msg==0x8123){shell.Summon();return;}
                if(m.Msg==0x10){shell.Quit();return;}
                shell.Wallpaper.Notify(m.Msg,m.WParam);
            }
            base.WndProc(ref m);
        }
    }
}
