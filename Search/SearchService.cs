using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Glasshouse.Rendering;

namespace Glasshouse.Search {

enum ResultKind {App,File,Folder,Command,Answer}
sealed class SearchResult {
    public string Title,Detail,Target;
    public ResultKind Kind;
    public MediaKind Media;
    public bool Shortcut;
    public Glyph Icon;
    public Action Run;
    internal double Score;
    internal long Written;
}

// Apps, the file index, icons and what was opened before. Lives as long as
// search is switched on. The bar itself is created each time it opens.
sealed class SearchService : IDisposable {
    const int Shown=8;
    readonly string usageFile;
    readonly Func<List<SearchResult>> commands;
    readonly FileIndex files;
    readonly Dictionary<string,int> usage=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
    readonly Queue<KeyValuePair<string,bool>> wanted=new Queue<KeyValuePair<string,bool>>();
    readonly AutoResetEvent wake=new AutoResetEvent(false);
    volatile List<InstalledApp> apps=new List<InstalledApp>();
    volatile HashSet<string> appNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> desktops=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    volatile bool disposed,refresh=true;
    volatile int version;
    public event Action IconReady;
    public bool Indexing {get{return !files.Ready;}}
    public int FileCount {get{return files.Count;}}

    public SearchService(string folder,string home,IEnumerable<string> extra,Func<List<SearchResult>> actions,IEnumerable<string> drives=null){
        usageFile=Path.Combine(folder,"search-opened.txt");commands=actions;
        LoadUsage();
        foreach(string path in new[]{Path.Combine(home,"Desktop"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)})desktops.Add(path);
        files=new FileIndex(home,extra,drives);
        // Shell objects are created and used on one thread.
        var thread=new Thread(Work){IsBackground=true,Name="Glasshouse apps and icons"};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
    }
    // Called when the bar opens, so a newly installed app appears by the next search.
    public void RefreshApps(){
        if(listed.IsRunning && listed.ElapsedMilliseconds<60000)return;
        refresh=true;wake.Set();
    }
    readonly System.Diagnostics.Stopwatch listed=new System.Diagnostics.Stopwatch();
    void Work(){
        while(!disposed){
            if(refresh){refresh=false;var next=Shell32.Apps();if(next.Count>0)List(next);listed.Restart();}
            string path=null;bool picture=false;
            lock(icons)if(wanted.Count>0){var next=wanted.Dequeue();path=next.Key;picture=next.Value;}
            if(path==null){wake.WaitOne();continue;}
            var image=Shell32.Icon(path,64,picture && Local(path));
            lock(icons){
                if(disposed){if(image!=null)image.Dispose();return;}
                icons[path]=image;
            }
            var ready=IconReady;if(ready!=null)ready();
        }
    }
    // A file that is only in the cloud keeps its plain icon. Making a thumbnail
    // would download it.
    static bool Local(string path){
        try{return ((int)File.GetAttributes(path)&(0x400000|0x40000|0x1000))==0;}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    // Null until loaded. Draw inside the callback, since the cache owns the image.
    public bool WithIcon(string path,bool picture,Action<Bitmap> draw){
        lock(icons){
            Bitmap image;
            if(!icons.TryGetValue(path,out image)){
                if(icons.Count>200){
                    foreach(var old in icons.Values)if(old!=null)old.Dispose();
                    icons.Clear();wanted.Clear();
                }
                icons[path]=null;wanted.Enqueue(new KeyValuePair<string,bool>(path,picture));wake.Set();return false;
            }
            if(image==null)return false;
            draw(image);return true;
        }
    }

    internal void List(List<InstalledApp> next){
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var app in next)names.Add(app.Name);
        appNames=names;apps=next;
    }

    // Only the newest query matters. Older ones stop early and stay silent.
    public void Find(string query,Action<string,List<SearchResult>> done){
        int mine=++version;
        var actions=commands();
        ThreadPool.QueueUserWorkItem(delegate{
            try{
                var list=Search(query,actions,delegate{return disposed || mine!=version;});
                if(list!=null)done(query,list);
            }catch(Exception e){Log.Error("Searching",e);}
        });
    }
    internal List<SearchResult> Search(string query,List<SearchResult> actions,Func<bool> stale){
        var best=new List<SearchResult>();
        string answer=Calculator.Solve(query);
        if(answer!=null)best.Add(new SearchResult{Title="= "+answer,Detail="Press Enter to copy",Kind=ResultKind.Answer,Icon=Glyph.Sum,Target=answer.Replace(",",""),Score=1000});
        var words=Matcher.Words(query);
        if(words.Length==0)return best;
        for(int pass=0;pass<2;pass++){
            bool fuzzy=pass==1;
            var needed=new ulong[words.Length];
            var asked=Array.ConvertAll(words,Media.Named);
            // A type word is met by the extension, so it cannot rule out a name.
            for(int i=0;i<words.Length;i++)needed[i]=asked[i]==MediaKind.None?Matcher.Letters(words[i]):0;
            foreach(var app in apps){
                int score=Matcher.Score(app.Name,null,words,fuzzy);
                if(score==0)continue;
                bool minor=app.Name.StartsWith("Uninstall",StringComparison.OrdinalIgnoreCase);
                Offer(best,new SearchResult{Title=app.Name,Detail="App",Target=app.Id,Kind=ResultKind.App,Score=score+(minor?-20:45)});
            }
            if(actions!=null)foreach(var action in actions){
                int score=Matcher.Score(action.Title,null,words,fuzzy);
                if(score>0){action.Score=score+20;Offer(best,action);}
            }
            // One letter matches nearly everything. Apps are enough until the second.
            if(query.Trim().Length>1){
                var merge=new object();
                Parallel.ForEach(files.Folders,delegate{return new List<SearchResult>();},delegate(KeyValuePair<string,FileEntry[]> folder,ParallelLoopState loop,List<SearchResult> mine){
                    if(stale())loop.Stop();
                    else Look(folder,words,needed,asked,fuzzy,mine);
                    return mine;
                },delegate(List<SearchResult> mine){lock(merge)foreach(var item in mine)Insert(best,item);});
                if(stale())return null;
            }
            // Allow for a typing mistake only when the exact letters found little.
            if(best.Count>=3)break;
        }
        return stale()?null:best;
    }
    void Look(KeyValuePair<string,FileEntry[]> folder,string[] words,ulong[] needed,MediaKind[] asked,bool fuzzy,List<SearchResult> best){
        string parent=Path.GetFileName(folder.Key);bool desktop=desktops.Contains(folder.Key);var known=appNames;
        // Words the folder's own name can satisfy must not rule out its files.
        ulong common=0,around=words.Length>1?Matcher.Letters(parent):0;
        if(!fuzzy)foreach(ulong word in needed)if((word&~around)!=0)common|=word;
        foreach(var item in folder.Value){
            if((common&~item.Letters)!=0)continue;
            int score=Matcher.Score(item.Name,parent,words,fuzzy,asked,item.Kind);
            if(score==0)continue;
            string title=item.Name;
            bool shortcut=!item.Folder && Matcher.IsShortcut(title);
            if(shortcut){
                // Windows hides this ending too. An installed app is already listed once.
                title=title.Substring(0,title.Length-4);
                if(known.Contains(title))continue;
            }
            // Something on the desktop was put there to be opened, so it ranks with apps.
            double total=score+Recent(item.Written)+(item.Folder?4:shortcut && desktop?45:Matcher.IsSupport(item.Name,words)?-30:0)-Math.Min(8,item.Name.Length/12.0);
            // Skip building a path that cannot make the list. 35 is the most past use can add.
            if(best.Count==Shown && total+35<best[Shown-1].Score)continue;
            Offer(best,new SearchResult{Title=title,Shortcut=shortcut,Detail=folder.Key,Target=folder.Key.TrimEnd('\\')+"\\"+item.Name,
                Kind=item.Folder?ResultKind.Folder:ResultKind.File,Media=item.Kind,Score=total,Written=item.Written});
        }
    }
    static double Recent(long written){
        if(written<=0)return 0;
        double days=(DateTime.UtcNow.ToFileTimeUtc()-written)/864000000000.0;
        return days<1?12:days<7?9:days<30?6:days<180?3:0;
    }
    void Offer(List<SearchResult> best,SearchResult next){
        if(next.Target!=null)next.Score+=Habit(next.Target);
        Insert(best,next);
    }
    static void Insert(List<SearchResult> best,SearchResult next){
        if(best.Exists(r=>r.Target!=null && String.Equals(r.Target,next.Target,StringComparison.OrdinalIgnoreCase) || r==next))return;
        int i=best.Count;
        while(i>0 && (best[i-1].Score<next.Score || best[i-1].Score==next.Score && (best[i-1].Written<next.Written ||
            best[i-1].Written==next.Written && String.CompareOrdinal(best[i-1].Target,next.Target)>0)))i--;
        if(i>=Shown)return;
        best.Insert(i,next);
        if(best.Count>Shown)best.RemoveAt(Shown);
    }

    // What was opened, most recent last. Kept on this computer only.
    double Habit(string target){
        int n;lock(usage)if(!usage.TryGetValue(target,out n))return 0;
        return Math.Min(35,14+7*Math.Log(n,2));
    }
    public void Opened(string target){
        string[] lines;
        lock(usage){
            int n;usage.TryGetValue(target,out n);usage[target]=n+1;
            if(usage.Count>300){
                string least=null;foreach(var pair in usage)if(pair.Key!=target && (least==null || pair.Value<usage[least]))least=pair.Key;
                usage.Remove(least);
            }
            var list=new List<string>();
            foreach(var pair in usage)list.Add(pair.Value.ToString(CultureInfo.InvariantCulture)+"|"+pair.Key);
            lines=list.ToArray();
        }
        try{Directory.CreateDirectory(Path.GetDirectoryName(usageFile));File.WriteAllLines(usageFile,lines,new UTF8Encoding(false));}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Forget(){
        lock(usage)usage.Clear();
        try{File.Delete(usageFile);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void LoadUsage(){
        try{
            if(!File.Exists(usageFile))return;
            foreach(string line in File.ReadAllLines(usageFile)){
                int cut=line.IndexOf('|'),n;
                if(cut>0 && Int32.TryParse(line.Substring(0,cut),out n) && n>0)usage[line.Substring(cut+1)]=n;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;version++;files.Dispose();wake.Set();
        lock(icons){foreach(var image in icons.Values)if(image!=null)image.Dispose();icons.Clear();}
    }
}
}
