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
                string second=find("dsdv pdf")[1].Target;
                for(int i=0;i<4;i++)service.Opened(second);
                Require(find("dsdv pdf")[0].Target==second,"learn what is opened");
                service.Forget();
                Require(find("dsdv pdf")[0].Target!=second && !File.Exists(Path.Combine(root,"search-opened.txt")),"forget");
            }
        }finally{try{Directory.Delete(root,true);}catch(IOException){}}
        // Only real Windows lists Store apps, so report this instead of failing.
        var listed=Shell32.Apps();
        using(var icon=listed.Count==0?null:Shell32.Icon(listed[0].Id,64))
            Console.WriteLine(listed.Count+" apps found, "+listed.FindAll(a=>a.Id.StartsWith("shell:")).Count+" from Windows. First icon "+(icon==null?"missing":icon.Width+" px")+".");
        // A large listing, searched the way the bar does it.
        var words=Matcher.Words("glass pan");int hits=0;
        var names=new string[300000];for(int i=0;i<names.Length;i++)names[i]="Report "+i+(i%1000==0?" GlassPanel.cs":" draft notes.docx");
        var time=Stopwatch.StartNew();
        foreach(string name in names)if(Matcher.Score(name,"Documents",words,false)>0)hits++;
        Require(hits==300,"large listing");
        Console.WriteLine("Matching, sums, live index, ranking and history passed. 300,000 names in "+time.ElapsedMilliseconds+" ms.");
    }
}
