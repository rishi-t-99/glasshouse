using Glasshouse.Rendering;
using Glasshouse.Search;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Search has a keyboard shortcut instead of a place on the desktop, so it is
// not a widget. It is off until the user turns it on.
sealed partial class Shell {
    [DllImport("user32",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32")]static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr window);
    const int HotKey=0x5EA;
    static readonly string[] Shortcuts={"Alt+Space","Ctrl+Space","Ctrl+Alt+Space"};
    static readonly uint[] Modifiers={1,2,3};
    readonly List<string> searchFolders=new List<string>();
    SearchService search;
    SearchBar bar;
    int shortcut;
    Point? searchPlace;
    bool shortcutTaken,allDrives=true;
    public bool SearchOn {get{return search!=null;}}
    public string SearchStatus {
        get{
            return search==null?"Find apps and files from anywhere":shortcutTaken?Shortcuts[shortcut]+" is used by another app":
                Shortcuts[shortcut]+(search.Indexing?"  ·  Reading your folders...":"  ·  "+search.FileCount.ToString("N0")+" files and folders");
        }
    }
    string SearchFile {get{return Path.Combine(store.Folder,"search-v1.txt");}}

    // First line on|shortcut|x|y with an optional position, then one extra folder per line.
    void StartSearch(){
        try{
            if(!File.Exists(SearchFile))return;
            string[] lines=File.ReadAllLines(SearchFile);
            if(lines.Length==0)return;
            string[] fields=lines[0].Split('|');
            int n;
            if(fields.Length>1 && Int32.TryParse(fields[1],out n) && n>=0 && n<Shortcuts.Length)shortcut=n;
            int x,y;
            if(fields.Length==4 && Int32.TryParse(fields[2],out x) && Int32.TryParse(fields[3],out y))searchPlace=new Point(x,y);
            for(int i=1;i<lines.Length;i++)if(lines[i]=="-drives")allDrives=false;
                else if(lines[i].Trim().Length>0)searchFolders.Add(lines[i].Trim());
            if(fields[0]=="on")EnableSearch(true,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void SaveSearch(){
        if(testing)return;
        try{
            var lines=new List<string>{(search!=null?"on|":"off|")+shortcut+(searchPlace.HasValue?"|"+searchPlace.Value.X+"|"+searchPlace.Value.Y:"")};if(!allDrives)lines.Add("-drives");lines.AddRange(searchFolders);
            Directory.CreateDirectory(store.Folder);File.WriteAllLines(SearchFile,lines);
        }catch(Exception e){MessageBox.Show(e.Message,"Could not save search settings");}
    }
    public void EnableSearch(bool on,bool save=true){
        if(testing || closing)return;
        StopSearch();
        if(on){
            StartWallpaper();
            search=new SearchService(store.Folder,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),SearchPlaces(),SearchCommands,allDrives?Drives():null);
            BindShortcut();
        }
        if(save)SaveSearch();
        if(manager!=null)manager.Reload();
    }
    // Pictures, Videos and the rest can be moved to another drive, and Windows
    // keeps a shared set for everyone on the PC.
    IEnumerable<string> SearchPlaces(){
        var list=new List<string>(searchFolders);
        foreach(var place in new[]{Environment.SpecialFolder.MyPictures,Environment.SpecialFolder.MyVideos,Environment.SpecialFolder.MyMusic,
            Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonPictures,
            Environment.SpecialFolder.CommonVideos,Environment.SpecialFolder.CommonMusic,Environment.SpecialFolder.CommonDocuments,Environment.SpecialFolder.CommonDesktopDirectory}){
            string path=Environment.GetFolderPath(place);
            if(path.Length>0)list.Add(path);
        }
        return list;
    }
    // Built-in drives only. Network and USB drives can be slow or disappear.
    static List<string> Drives(){
        var list=new List<string>();
        foreach(var drive in DriveInfo.GetDrives())
            try{if(drive.DriveType==DriveType.Fixed && drive.IsReady)list.Add(drive.RootDirectory.FullName);}
            catch(IOException){}catch(UnauthorizedAccessException){}
        return list;
    }
    void StopSearch(){
        if(bar!=null)bar.Finish();
        UnregisterHotKey(window.Handle,HotKey);
        if(search!=null){search.Dispose();search=null;}
    }
    void BindShortcut(){
        UnregisterHotKey(window.Handle,HotKey);
        // 0x4000 ignores repeats while the keys are held.
        shortcutTaken=!RegisterHotKey(window.Handle,HotKey,Modifiers[shortcut]|0x4000,0x20);
    }
    void ChooseShortcut(int n){
        shortcut=n;
        if(search!=null)BindShortcut();
        SaveSearch();
        if(manager!=null)manager.Reload();
    }
    public void ToggleSearch(){
        if(closing || search==null)return;
        if(bar!=null){bar.Finish();return;}
        if(SettingsOpen())return;
        if(menu!=null)menu.Close();
        // A moved bar stays on its own screen, if that screen is still there.
        bool kept=searchPlace.HasValue && Array.Exists(Screen.AllScreens,s=>s.WorkingArea.Contains(new Point(searchPlace.Value.X+40,searchPlace.Value.Y+40)));
        var work=Screen.FromPoint(kept?new Point(searchPlace.Value.X+40,searchPlace.Value.Y+40):Cursor.Position).WorkingArea;
        float dpi=GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1);
        search.RefreshApps();
        bar=new SearchBar(search,fonts,Frost,SearchBar.Fit(work,dpi),prefs.Style,DefaultAccent,OpenResult,delegate(Point p){searchPlace=p;SaveSearch();});
        var opened=bar;
        bar.FormClosed+=delegate{if(bar==opened)bar=null;};
        bar.Place(work,kept?searchPlace:null);bar.Show();
        SetForegroundWindow(bar.Handle);bar.Activate();
    }
    void OpenResult(SearchResult result,bool reveal){
        if(result.Run!=null){result.Run();return;}
        if(result.Kind==ResultKind.Answer){SearchBar.Copy(result.Target);return;}
        bool app=result.Kind==ResultKind.App;
        try{
            if(reveal && !app)Process.Start("explorer.exe","/select,\""+result.Target+"\"");
            else if(app && result.Target.StartsWith("shell:"))Process.Start("explorer.exe","\""+result.Target+"\"");
            else{
                var start=new ProcessStartInfo(result.Target){UseShellExecute=true};
                if(!app)start.WorkingDirectory=Path.GetDirectoryName(result.Target)??"";
                Process.Start(start);
            }
            if(search!=null)search.Opened(result.Target);
        }catch(System.ComponentModel.Win32Exception e){
            // 1223 means the user declined the Windows permission prompt.
            if(e.NativeErrorCode!=1223)MessageBox.Show(e.Message,"Could not open "+result.Title);
        }catch(FileNotFoundException e){MessageBox.Show(e.Message,"Could not open "+result.Title);}
    }
    List<SearchResult> SearchCommands(){
        var list=new List<SearchResult>{
            new SearchResult{Title="Manage widgets",Kind=ResultKind.Command,Icon=Glyph.Widgets,Run=OpenManager},
            new SearchResult{Title="Glasshouse settings",Kind=ResultKind.Command,Icon=Glyph.Gear,Run=OpenSettings}
        };
        foreach(var entry in slots){
            var slot=entry;
            list.Add(new SearchResult{Title=(slot.Window==null?"Show ":"Hide ")+slot.Title+" widget",Kind=ResultKind.Command,Icon=slot.Icon,
                Run=delegate{SetOpen(slot,slot.Window==null);}});
        }
        return list;
    }
    List<MenuEntry> SearchMenu(){
        var list=new List<MenuEntry>{
            new MenuEntry{Title="Search bar",Kind=MenuKind.Switch,State=delegate{return search!=null;},Invoke=delegate{EnableSearch(search==null);}},
            new MenuEntry{Title="Shortcut",Kind=MenuKind.Caption}
        };
        for(int i=0;i<Shortcuts.Length;i++){
            int n=i;
            list.Add(new MenuEntry{Title=Shortcuts[n],Kind=MenuKind.Choice,State=delegate{return shortcut==n;},Invoke=delegate{ChooseShortcut(n);}});
        }
        list.Add(new MenuEntry{Title="Where to look",Kind=MenuKind.Caption});
        list.Add(new MenuEntry{Title="All built-in drives",Kind=MenuKind.Switch,State=delegate{return allDrives;},Invoke=delegate{
            allDrives=!allDrives;
            if(search!=null)EnableSearch(true);else SaveSearch();
        }});
        foreach(string path in searchFolders.ToArray()){
            string folder=path;
            list.Add(new MenuEntry{Title=folder.Length>34?folder.Substring(0,10)+"..."+folder.Substring(folder.Length-21):folder,Kind=MenuKind.Switch,
                State=delegate{return searchFolders.Contains(folder);},Invoke=delegate{
                    if(!searchFolders.Remove(folder))searchFolders.Add(folder);
                    if(search!=null)EnableSearch(true);else SaveSearch();
                }});
        }
        list.Add(Command("Add a folder...",Glyph.Plus,AddSearchFolder));
        list.Add(new MenuEntry());
        list.Add(new MenuEntry{Title="Reset position",Icon=Glyph.Reset,Enabled=searchPlace.HasValue,Invoke=delegate{searchPlace=null;SaveSearch();}});
        list.Add(new MenuEntry{Title="Forget what I opened",Icon=Glyph.Clock,Enabled=search!=null,Invoke=delegate{if(search!=null)search.Forget();}});
        return list;
    }
    void AddSearchFolder(){
        using(var dialog=new FolderBrowserDialog{Description="Your user folder is already included. Choose another folder to search.",ShowNewFolderButton=false}){
            if(dialog.ShowDialog()!=DialogResult.OK || searchFolders.Contains(dialog.SelectedPath))return;
            searchFolders.Add(dialog.SelectedPath);
            if(search!=null)EnableSearch(true);else SaveSearch();
        }
    }
}
