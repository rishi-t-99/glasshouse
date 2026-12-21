using System;
using System.IO;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

// Debounce shell notifications on the owning form's UI thread. The second
// read handles a notification arriving before a slideshow updates its file.
public sealed class WallpaperWatcher : IDisposable {
    readonly Timer refreshGlass=new Timer();
    readonly Control owner;
    readonly Frost frost;
    readonly Action changed;
    FileSystemWatcher wallpaperWatch;
    bool forceReload,followUp,closing;
    public bool Active {get{return wallpaperWatch!=null;}}
    public bool Pending {get{return refreshGlass.Enabled;}}
    public WallpaperWatcher(Control owner,Frost frost,Action onChange){
        this.owner=owner;this.frost=frost;changed=onChange;
        refreshGlass.Tick+=delegate{
            refreshGlass.Stop();
            bool retry=followUp, force=forceReload;
            followUp=forceReload=false;
            if(frost.Reload(force))changed();
            // File and slideshow notifications can precede the shell's new path.
            // One settling check, then no timer until another change.
            if(retry && !closing){refreshGlass.Interval=850;refreshGlass.Start();}
        };
    }
    public void Watch(string folder){
        if(wallpaperWatch!=null){wallpaperWatch.Dispose();wallpaperWatch=null;}
        if(!Directory.Exists(folder))return;
        try{
            wallpaperWatch=new FileSystemWatcher(folder){
                SynchronizingObject=owner,
                NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.Size|NotifyFilters.FileName
            };
            wallpaperWatch.Created+=WallpaperFileChanged;
            wallpaperWatch.Changed+=WallpaperFileChanged;
            wallpaperWatch.Deleted+=WallpaperFileChanged;
            wallpaperWatch.Renamed+=WallpaperFileChanged;
            wallpaperWatch.EnableRaisingEvents=true;
        }catch(Exception ex){
            if(!(ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException ||
                 ex is System.ComponentModel.Win32Exception || ex is ArgumentException))throw;
            if(wallpaperWatch!=null)wallpaperWatch.Dispose();
            wallpaperWatch=null;
        }
    }
    void WallpaperFileChanged(object sender,FileSystemEventArgs e){
        if(sender!=wallpaperWatch || closing || String.IsNullOrEmpty(e.Name))return;
        if(e.Name.StartsWith("Transcoded",StringComparison.OrdinalIgnoreCase))ScheduleReload(false);
        else if(e.Name.Equals("slideshow.ini",StringComparison.OrdinalIgnoreCase))ScheduleReload(false);
    }
    void ScheduleReload(bool force){
        if(closing)return;
        forceReload|=force;
        followUp=true;
        refreshGlass.Stop();refreshGlass.Interval=180;refreshGlass.Start();
    }

    public void Notify(int message,IntPtr parameter){
        long code=parameter.ToInt64();
        if(message==0x15 || message==0x7e)ScheduleReload(true);
        else if(message==0x31a || (message==0x1a && (code==0 || code==20)) ||
                (message==0x218 && (code==18 || code==7)))ScheduleReload(false);
    }
    public void Stop(){
        refreshGlass.Stop();forceReload=followUp=false;
        if(wallpaperWatch!=null){wallpaperWatch.Dispose();wallpaperWatch=null;}
    }
    public void Dispose(){if(closing)return;closing=true;Stop();refreshGlass.Dispose();}
}
}