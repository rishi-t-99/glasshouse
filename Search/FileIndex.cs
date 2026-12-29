using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Glasshouse.Search {

struct FileEntry {
    public string Name;
    public ulong Letters;
    public long Written;
    public bool Folder;
    public MediaKind Kind;
}

// Names, paths and dates of the user's files, held in memory only. It never
// opens a file. Each folder is replaced as a whole, so a search running on
// another thread always sees a complete listing.
sealed class FileIndex : IDisposable {
    internal const int Limit=1000000;
    readonly ConcurrentDictionary<string,FileEntry[]> folders=new ConcurrentDictionary<string,FileEntry[]>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,FileSystemWatcher> watchers=new Dictionary<string,FileSystemWatcher>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> dirty=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly AutoResetEvent wake=new AutoResetEvent(false);
    // Watched one level at a time. AppData and Windows change constantly and
    // would otherwise flood the change notifications.
    readonly HashSet<string> shallow=new HashSet<string>(StringComparer.OrdinalIgnoreCase),drives=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly string[] roots;
    volatile bool stopped,ready;
    bool rescan=true;
    int count;
    public bool Ready {get{return ready;}}
    public int Count {get{return count;}}
    public IEnumerable<KeyValuePair<string,FileEntry[]>> Folders {get{return folders;}}

    public FileIndex(string profile,IEnumerable<string> extra,IEnumerable<string> disks=null){
        var list=new List<string>();
        if(!String.IsNullOrEmpty(profile)){list.Add(Trim(profile));shallow.Add(Trim(profile));}
        if(disks!=null)foreach(string disk in disks){drives.Add(disk);shallow.Add(disk);list.Add(disk);}
        foreach(string path in extra){
            string clean=Trim(path);
            if(clean.Length>0 && !list.Exists(root=>Same(clean,root) || Inside(clean,root) && !Hidden(clean,root)))list.Add(clean);
        }
        roots=list.ToArray();
        new Thread(Run){IsBackground=true,Priority=ThreadPriority.BelowNormal,Name="Glasshouse file index"}.Start();
    }
    static string Trim(string path){return path.Length>3?path.TrimEnd('\\'):path;}
    internal static bool Inside(string path,string root){
        return path.StartsWith(root,StringComparison.OrdinalIgnoreCase) &&
            (path.Length==root.Length || root.EndsWith("\\") || path[root.Length]=='\\');
    }
    static bool Skipped(string name){
        return name[0]=='.' || name[0]=='$' || Same(name,"node_modules") || Same(name,"AppData") || Same(name,"__pycache__") ||
            Same(name,"System Volume Information") || Same(name,"steamapps") || Same(name,"XboxGames");
    }
    // Windows and installed programs, at the top of a drive only. Your user
    // folder is indexed by itself, so the rest of Users is left alone.
    static readonly HashSet<string> system=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Windows","Windows.old","Program Files",
        "Program Files (x86)","ProgramData","Users","Recovery","PerfLogs","MSOCache","Config.Msi","OneDriveTemp"};
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    bool Hidden(string path,string root){
        if(drives.Contains(root) && path.Length>root.Length && system.Contains(path.Substring(root.Length).Split('\\')[0]))return true;
        foreach(string part in path.Substring(root.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries))
            if(Skipped(part))return true;
        return false;
    }

    void Run(){
        var hourly=System.Diagnostics.Stopwatch.StartNew();
        while(!stopped){
            try{
                bool all;string[] changed;
                lock(dirty){
                    all=rescan||hourly.ElapsedMilliseconds>3600000;rescan=false;
                    changed=new string[dirty.Count];dirty.CopyTo(changed);dirty.Clear();
                }
                if(all){Everything();hourly.Restart();}
                else foreach(string path in changed)if(!stopped)Update(path);
            }catch(Exception e){Log.Error("Indexing files",e);}
            wake.WaitOne(600000);
            // Collect a burst, such as an archive being unpacked, into one pass.
            if(!stopped)Thread.Sleep(350);
        }
    }
    void Everything(){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string root in roots){
            // Watch first, so a file saved during the scan is not missed.
            Watch(root,!shallow.Contains(root));
            Scan(root,seen);
        }
        if(stopped)return;
        foreach(var pair in folders)if(!seen.Contains(pair.Key))Drop(pair.Key);
        if(!ready){
            // Reading a whole profile leaves a lot of short-lived memory behind.
            ready=true;GC.Collect(2,GCCollectionMode.Optimized,false);
        }
    }
    void Scan(string top,HashSet<string> seen){
        var stack=new Stack<string>();stack.Push(top);
        while(stack.Count>0 && !stopped){
            string path=stack.Pop();
            if(count>=Limit)return;
            if(seen!=null && !seen.Add(path))continue;
            var list=List(path);
            if(list==null){Drop(path);continue;}
            Put(path,list);
            foreach(var item in list)if(item.Folder){
                string next=Combine(path,item.Name);
                if(shallow.Contains(path))Watch(next,true);
                stack.Push(next);
            }
        }
    }
    // One folder changed. Read it again and follow folders that came or went.
    void Update(string path){
        FileEntry[] before;
        folders.TryGetValue(path,out before);
        if(before==null && !Array.Exists(roots,root=>Same(root,path)) && !folders.ContainsKey(Path.GetDirectoryName(path)??""))return;
        var list=List(path);
        if(list==null){Remove(path);return;}
        Put(path,list);
        var now=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in list)if(item.Folder){
            string next=Combine(path,item.Name);now.Add(next);
            if(!folders.ContainsKey(next)){
                if(shallow.Contains(path))Watch(next,true);
                Scan(next,null);
            }
        }
        if(before!=null)foreach(var item in before)if(item.Folder && !now.Contains(Combine(path,item.Name)))Remove(Combine(path,item.Name));
    }
    void Put(string path,FileEntry[] list){
        FileEntry[] old;
        count+=list.Length-(folders.TryGetValue(path,out old)?old.Length:0);
        folders[path]=list;
    }
    void Drop(string path){
        FileEntry[] old;
        if(folders.TryRemove(path,out old))count-=old.Length;
    }
    void Remove(string path){
        foreach(var pair in folders)if(Inside(pair.Key,path))Drop(pair.Key);
        lock(watchers){
            FileSystemWatcher watcher;
            if(watchers.TryGetValue(path,out watcher)){watchers.Remove(path);watcher.Dispose();}
        }
    }
    static string Combine(string folder,string name){return folder.EndsWith("\\")?folder+name:folder+"\\"+name;}

    void Watch(string path,bool deep){
        lock(watchers){
            if(stopped || watchers.ContainsKey(path) || !Directory.Exists(path))return;
            FileSystemWatcher watcher=null;
            try{
                watcher=new FileSystemWatcher(path){IncludeSubdirectories=deep,InternalBufferSize=65536,
                    NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};
                watcher.Created+=Changed;watcher.Deleted+=Changed;
                watcher.Renamed+=delegate(object sender,RenamedEventArgs e){Mark(e.OldFullPath);Mark(e.FullPath);};
                watcher.Error+=delegate{
                    // Too many changes at once, or the drive went away.
                    lock(dirty)rescan=true;
                    wake.Set();
                };
                watcher.EnableRaisingEvents=true;
                watchers.Add(path,watcher);
            }catch(Exception e){
                // A network or removable drive may not report changes. The hourly scan covers it.
                if(watcher!=null)watcher.Dispose();
                Log.Error("Watching a folder",e);
            }
        }
    }
    void Changed(object sender,FileSystemEventArgs e){Mark(e.FullPath);}
    void Mark(string path){
        int cut=path.LastIndexOf('\\');
        if(cut<=0 || stopped)return;
        string folder=cut==2?path.Substring(0,3):path.Substring(0,cut);
        foreach(string root in roots)if(Inside(folder,root) && !Hidden(folder,root)){
            lock(dirty)dirty.Add(folder);
            wake.Set();return;
        }
    }
    public void Dispose(){
        stopped=true;wake.Set();
        lock(watchers){foreach(var watcher in watchers.Values)watcher.Dispose();watchers.Clear();}
    }

    // Directory.GetFiles would need a second call for dates and attributes.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct FindData {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Created,Accessed,Written;
        public uint SizeHigh,SizeLow,Tag,Reserved;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)]public string Short;
    }
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr FindFirstFileExW(string path,int level,out FindData data,int op,IntPtr filter,int flags);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern bool FindNextFileW(IntPtr handle,out FindData data);
    [DllImport("kernel32")]static extern bool FindClose(IntPtr handle);
    FileEntry[] List(string path){
        bool top=drives.Contains(path);
        FindData data;
        string pattern=Combine(path,"*");
        if(pattern.Length>240)pattern=pattern.StartsWith("\\\\")?"\\\\?\\UNC\\"+pattern.Substring(2):"\\\\?\\"+pattern;
        var handle=FindFirstFileExW(pattern,1,out data,0,IntPtr.Zero,2);
        if(handle==new IntPtr(-1))return null;
        var list=new List<FileEntry>();
        try{
            do{
                // Hidden and system items stay out. Links are skipped because they can loop.
                // Cloud folders carry other tags and are followed without downloading anything.
                if(data.Name=="." || data.Name==".." || (data.Attributes&6)!=0)continue;
                bool folder=(data.Attributes&16)!=0;
                if(folder && ((data.Attributes&1024)!=0 && (data.Tag==0xA0000003 || data.Tag==0xA000000C) || Skipped(data.Name) || top && system.Contains(data.Name)))continue;
                list.Add(new FileEntry{Name=data.Name,Letters=Matcher.Letters(data.Name),Folder=folder,Kind=folder?MediaKind.None:Media.Of(data.Name),
                    Written=((long)data.Written.dwHighDateTime<<32)|(uint)data.Written.dwLowDateTime});
            }while(FindNextFileW(handle,out data));
        }finally{FindClose(handle);}
        return list.ToArray();
    }
}
}
