using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Glasshouse.Search;

// Matching, sums and a live index over a temporary folder. Reads no user files.
static class SearchTests {
    static void Require(bool ok,string name){if(!ok)throw new Exception("Search: "+name);}
    static int Score(string name,string query,string folder=null,bool fuzzy=false){return Matcher.Score(name,folder,Matcher.Words(query),fuzzy);}
    static void Until(Func<bool> done,string name){
        var watch=Stopwatch.StartNew();
        while(!done()){if(watch.ElapsedMilliseconds>9000)throw new Exception("Search: timed out, "+name);Thread.Sleep(20);}
    }
    public static void Run(){
        Require(Score("Google Chrome","chr")==68 && Score("Chrome","chr")==85 && Score("notes.txt","notes")==100,"order of matches");
        Require(Score("Visual Studio Code","vsc")==60 && Score("DSDV_Verilog.pdf","dsdv pdf")>0 && Score("GlassPanel.cs","panel")==68,"initials and words");
        Require(Score("README.md","glasshouse readme","Glasshouse")>0 && Score("README.md","glasshouse","Glasshouse")==0,"folder words");
        foreach(string slip in new[]{"chorme","chrme","chrrome","chrone"})
            Require(Score("Chrome",slip)==0 && Score("Chrome",slip,null,true)>0,"typing mistake "+slip);
        Require(Score("Chrome","spotify",null,true)==0,"unrelated");
        foreach(var sum in new[]{"45*12=540","2+3*4=14","(2+3)*4=20","-2^2=-4","2^-1=0.5","15%*200=30","1/4=0.25","0.1+0.2=0.3","1000*1000=1,000,000","10-2-3=5"}){
            int cut=sum.LastIndexOf('=');string got=Calculator.Solve(sum.Substring(0,cut));
            Require(got==sum.Substring(cut+1),sum+" gave "+got);
        }
        foreach(string text in new[]{"","42","2026-","1/0","notes","(((","1..2+1","c++"})Require(Calculator.Solve(text)==null,"not a sum "+text);
        string root=Path.Combine(Path.GetTempPath(),"Glasshouse-search-"+Guid.NewGuid().ToString("N")),home=Path.Combine(root,"home"),extra=Path.Combine(root,"extra");
        Action<string> make=delegate(string path){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,"");};
        try{
            make(home+@"\Documents\DSDV_Verilog.pdf");make(home+@"\Documents\old\DSDV_Verilog_Updated.pdf");make(home+@"\AppData\secret.pdf");
            make(home+@"\code\node_modules\verilog.js");make(home+@"\.config\verilog.txt");make(extra+@"\Glasshouse\README.md");
            using(var service=new SearchService(root,home,new[]{extra,home+@"\Documents"},delegate{return null;})){
                Func<string,List<SearchResult>> find=delegate(string q){return service.Search(q,null,delegate{return false;}).FindAll(r=>r.Kind!=ResultKind.App);};
                Until(delegate{return !service.Indexing;},"first scan");
                Require(find("dsdv pdf").Count==2 && find("dsdv pdf")[0].Title=="DSDV_Verilog.pdf","find by parts, shortest first");
                Require(find("verilog").Count==2 && find("secret").Count==0,"skip private and generated folders");
                Require(find("dsdv verliog").Count==2,"typing mistake");
                Require(find("glasshouse readme").Count==1,"extra folder");
                make(home+@"\Documents\Invoice March.docx");Until(delegate{return find("invoice").Count==1;},"new file");
                File.Move(home+@"\Documents\Invoice March.docx",home+@"\Documents\Receipt.docx");
                Until(delegate{return find("invoice").Count==0 && find("receipt").Count==1;},"rename");
                make(home+@"\New project\deep\plan.txt");Until(delegate{return find("plan").Count==1;},"new top folder");
                make(home+@"\New project\deep\budget.txt");Until(delegate{return find("budget").Count==1;},"watch the new folder");
                Directory.Delete(home+@"\New project",true);Until(delegate{return find("budget").Count==0 && find("plan").Count==0;},"deleted folder");
                make(home+@"\Pictures\IMG_0042.jpg");make(home+@"\Videos\Goa trip.mp4");make(home+@"\Videos\Goa notes.txt");
                Until(delegate{return find("goa").Count==2 && find("img").Count==1;},"photos and videos by name");
                Require(find("photos")[0].Title=="IMG_0042.jpg" || find("photos").Exists(x=>x.Title=="IMG_0042.jpg"),"photos by type");
                Require(find("goa video")[0].Title=="Goa trip.mp4" && find("goa video")[0].Media==MediaKind.Video,"name with type");
                Require(find("videos").Exists(x=>x.Title=="Goa trip.mp4") && !find("videos").Exists(x=>x.Title=="Goa notes.txt"),"videos by type");
                string game=home+@"\Games\Night Train";
                make(game+@"\Night Train.exe");make(game+@"\Night Train.ini");make(home+@"\Desktop\Night Train.lnk");make(home+@"\Desktop\Player.url");
                Until(delegate{return find("night train").Count==4 && find("player").Count==1;},"a game with a shortcut");
                var ride=find("night train");
                Require(ride[0].Title=="Night Train" && ride[0].Shortcut && ride[0].Target.EndsWith(".lnk"),"desktop shortcut first, without its ending");
                Require(ride[3].Title=="Night Train.ini" && find("night ini")[0].Title=="Night Train.ini","support files last unless asked for");
                service.List(new List<InstalledApp>{new InstalledApp{Name="Player",Id="player"}});
                Require(find("player").Count==0 && service.Search("player",null,delegate{return false;}).Count==1,"an installed app is listed once");
                string second=find("dsdv pdf")[1].Target;
                for(int i=0;i<4;i++)service.Opened(second);
                Require(find("dsdv pdf")[0].Target==second,"learn what is opened");
                service.Forget();
                Require(find("dsdv pdf")[0].Target!=second && !File.Exists(Path.Combine(root,"search-opened.txt")),"forget");
            }
        }finally{try{Directory.Delete(root,true);}catch(IOException){}}
        // A drive leaves out Windows and programs, but nothing you put there.
        string disk=Path.Combine(Path.GetTempPath(),"Glasshouse-disk-"+Guid.NewGuid().ToString("N"));
        try{
            make(disk+@"\Windows\clip.mp4");make(disk+@"\Program Files\clip.mp4");make(disk+@"\Media\Windows\clip.mp4");
            using(var index=new FileIndex(null,new string[0],new[]{disk})){
                Until(delegate{return index.Ready;},"drive scan");
                int found=0;foreach(var folder in index.Folders)foreach(var file in folder.Value)if(file.Name=="clip.mp4")found++;
                Require(found==1,"drive contents");
            }
        }finally{Directory.Delete(disk,true);}
        // Only real Windows lists Store apps, so report this instead of failing.
        var listed=Shell32.Apps();
        using(var icon=listed.Count==0?null:Shell32.Icon(listed[0].Id,64))
            Console.WriteLine(listed.Count+" apps found, "+listed.FindAll(a=>a.Id.StartsWith("shell:")).Count+" from Windows. First icon "+(icon==null?"missing":icon.Width+" px")+".");
        // A large listing, searched the way the bar does it.
        var words=Matcher.Words("glass pan");int hits=0;
        var names=new string[300000];for(int i=0;i<names.Length;i++)names[i]="Report "+i+(i%1000==0?" GlassPanel.cs":" draft notes.docx");
        var letters=Array.ConvertAll(names,Matcher.Letters);ulong need=Matcher.Letters("glass")|Matcher.Letters("pan");
        var order=new int[names.Length];for(int i=0;i<order.Length;i++)order[i]=i;
        foreach(string name in new[]{"Glass Panel.cs","r\u00e9sum\u00e9 2026.pdf","\u65e5\u672c\u8a9e.txt"})foreach(string word in Matcher.Words(name))
            Require((Matcher.Letters(word)&~Matcher.Letters(name))==0,"letter filter keeps "+name);
        var time=Stopwatch.StartNew();
        foreach(int i in order)if((need&~letters[i])==0 && Matcher.Score(names[i],"Documents",words,false)>0)hits++;
        Require(hits==300,"large listing");
        Console.WriteLine("Matching, sums, live index, ranking and history passed. 300,000 names in "+time.ElapsedMilliseconds+" ms.");
    }
}

// Draws the real bar and looks for its letters. Text that is measured or
// placed wrongly leaves the field empty while the results still appear.
static class SearchFieldTests {
    static int Ink(System.Drawing.Bitmap image,int from,int to){
        int dark=255,light=0;
        for(int x=from;x<to;x++)for(int y=30;y<52;y++){int v=(int)(255*image.GetPixel(x,y).GetBrightness());dark=Math.Min(dark,v);light=Math.Max(light,v);}
        return light-dark;
    }
    public static void Run(){
        using(var fonts=new Glasshouse.Rendering.TypeKit())using(var map=new Glasshouse.Rendering.Frost()){
            var paper=new System.Drawing.Bitmap(64,64);
            using(var g=System.Drawing.Graphics.FromImage(paper))g.Clear(System.Drawing.Color.FromArgb(190,230,160));
            map.SetTestScreen(System.Windows.Forms.Screen.PrimaryScreen.Bounds,paper);
            string root=Path.Combine(Path.GetTempPath(),"Glasshouse-field-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            using(var service=new SearchService(root,root,new string[0],delegate{return null;}))
            foreach(bool bright in new[]{false,true})
            using(var bar=new SearchBar(service,fonts,map,1,new Glasshouse.Rendering.GlassStyle(bright,60),delegate{},delegate{})){
                bar.Type("hello  ");
                using(var shot=bar.Snapshot()){
                    if(Ink(shot,69,112)<90 || Ink(shot,150,400)>40)throw new Exception("Search: typed text is not visible, contrast "+Ink(shot,69,112)+" and "+Ink(shot,150,400));
                    if(bright)shot.Save("search-field.png");
                }
                bar.Type(new string('w',150));
                using(var shot=bar.Snapshot())if(Ink(shot,500,600)<90)throw new Exception("Search: long text does not follow the caret");
            }
            Directory.Delete(root,true);
        }
        Console.WriteLine("Typed text is visible in light and dark, and long text scrolls.");
    }
}
