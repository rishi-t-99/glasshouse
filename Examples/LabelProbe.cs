using System;
using System.Threading;
using Glasshouse.Music;

// Explicit, opt-in smoke test. Never reads the real user's session or profile.
static class LabelProbe {
    static void Test(string example,string album,string artist,string song,int count){
        using(var track=new Track(song,artist,null,album){Count=count})
        using(var service=new LabelLookup(delegate{}))
        using(var deadline=new CancellationTokenSource(30000)){
            try{
                var query=new RecordQuery(track,0);
                var records=service.Load(query,deadline.Token);
                var name=RecordMatch.Choose(records,query);
                Console.WriteLine("{0}: {1} releases, {2}",example,records.Count,name??"hidden");
                var bad=new RecordQuery(new Track("unmatched test track",artist,null,album){Count=count},0);
                if(RecordMatch.Choose(records,bad)!=null)throw new InvalidOperationException("unknown false positive");
            }catch(System.Net.WebException e){Console.WriteLine(example+" service unavailable "+e.Status);}
            catch(OperationCanceledException){Console.WriteLine(example+" timed out");}
        }
    }
    static void Main(){
        Test("well-known/reissue","Blonde","Frank Ocean","Nikes",17);
        Test("many editions","OK Computer","Radiohead","Airbag",12);
        Test("joint credits","channel ORANGE","Frank Ocean","Thinkin Bout You",17);
        Test("indie","Ants From Up There","Black Country, New Road","Concorde",10);
        Test("unknown","Glasshouse synthetic missing album 812394","Example Test Artist","Missing",12);
    }
}
