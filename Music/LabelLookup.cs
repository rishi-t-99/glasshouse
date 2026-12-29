using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace Glasshouse.Music {
    // Only album and artist are search terms. Track evidence is compared locally.
    sealed class RecordQuery {
        internal readonly string Album,Artist,Title;
        internal readonly int Count;
        internal readonly double Seconds;
        // Use the explicit album credit on tracks with guest artists. Never
        // split an artist on commas or infer a lead artist from the song title.
        internal static string Credit(Track track){
            string albumArtist=(track.AlbumArtist??"").Trim();
            return albumArtist.Length==0 || String.Equals(albumArtist,"Various Artists",StringComparison.OrdinalIgnoreCase)
                ?track.Artist.Trim():albumArtist;
        }
        internal RecordQuery(Track track,double seconds){
            Album=track.Album.Trim();Artist=Credit(track);Title=track.Title.Trim();
            Count=track.Count;Seconds=seconds;
        }
        internal bool Eligible {get{return Album.Length>0 && Artist.Length>0 && Title.Length>0 &&
            Album.Length<=200 && Artist.Length<=200 && Title!="Unknown title" && (Count>0 || Seconds>0);}}
        internal string Key {get{return Artist+"\0"+Album;}}
        static string Quote(string value){return "\""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";}
        internal string Search {get{return "release/?query="+Uri.EscapeDataString("release:"+Quote(Album)+" AND artist:"+Quote(Artist))+"&limit=100&fmt=xml";}}
    }

    static class RecordMatch {
        internal static readonly XNamespace Ns="http://musicbrainz.org/ns/mmd-2.0#";
        static string Text(XElement x,string key){return ((string)x.Element(Ns+key)??"").Trim();}
        // Normalize typography while preserving edition and mix qualifiers.
        static string Clean(string text){
            return String.Join(" ",text.Normalize().Replace('\u2019','\'').Replace('\u2018','\'')
                .Replace('\u2010','-').Replace('\u2011','-').Replace('\u2013','-')
                .Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
        }
        static bool Same(string a,string b){
            return String.Equals(a,b,StringComparison.OrdinalIgnoreCase) ||
                String.Equals(Clean(a),Clean(b),StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Album(XElement x,RecordQuery q){
            var artists=x.Element(Ns+"artist-credit");
            if(artists==null || !Same(Text(x,"title"),q.Album) || Text(x,"status")!="Official")return false;
            var credits=artists.Elements(Ns+"name-credit").ToList();
            if(credits.Count!=1)return false;
            var artist=credits[0].Element(Ns+"artist");
            return Same(Text(credits[0],"name"),q.Artist) || (artist!=null && Same(Text(artist,"name"),q.Artist));
        }
        // Don't retain whole XML responses, credits, tags or artwork links in the album cache.
        internal static XElement Compact(XElement release){
            var n=Ns;
            var tracks=release.Elements(n+"medium-list").Elements(n+"medium").Elements(n+"track-list").Elements(n+"track");
            var list=new XElement(n+"track-list");
            foreach(var t in tracks){
                var copy=new XElement(n+"track",t.Element(n+"title"),t.Element(n+"length"));
                var recording=t.Element(n+"recording");
                if(recording!=null)copy.Add(new XElement(n+"recording",recording.Element(n+"title"),recording.Element(n+"length")));
                list.Add(copy);
            }
            return new XElement(n+"release",release.Element(n+"title"),release.Element(n+"date"),release.Element(n+"status"),
                release.Element(n+"artist-credit"),release.Element(n+"label-info-list"),
                new XElement(n+"medium-list",new XElement(n+"medium",list)));
        }
        static bool Contains(XElement release,RecordQuery q){
            var tracks=release.Elements(Ns+"medium-list").Elements(Ns+"medium").Elements(Ns+"track-list").Elements(Ns+"track").ToList();
            if(q.Count>0 && q.Count!=tracks.Count)return false;
            foreach(var t in tracks){
                var recording=t.Element(Ns+"recording");
                string title=Text(t,"title");
                if(title.Length==0 && recording!=null)title=Text(recording,"title");
                if(!Same(title,q.Title))continue;
                int ms;
                bool timed=Int32.TryParse(Text(t,"length"),out ms);
                if(!timed && recording!=null)timed=Int32.TryParse(Text(recording,"length"),out ms);
                if(timed && ms>0 && q.Seconds>0){
                    if(Math.Abs(ms/1000.0-q.Seconds)<=2)return true;
                }else if(q.Count>0)return true;
            }
            return false;
        }
        internal static string Choose(IEnumerable<XElement> releases,RecordQuery q){
            var dates=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var r in releases){
                if(r==null || !Album(r,q) || !Contains(r,q))continue;
                string date=Text(r,"date");
                DateTime parsed;
                if(!DateTime.TryParseExact(date,new[]{"yyyy-MM-dd","yyyy-MM","yyyy"},CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed))date="";
                // Compare complete credit sets between editions. Joint credits on
                // a single release are not conflicting evidence.
                var names=r.Elements(Ns+"label-info-list").Elements(Ns+"label-info").Elements(Ns+"label")
                    .Select(label=>Text(label,"name"))
                    .Where(name=>name!="" && !Same(name,"[no label]") && !Same(name,"[unknown]"))
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name=>name,StringComparer.OrdinalIgnoreCase);
                string credit=String.Join(" / ",names);
                if(credit.Length==0)continue;
                string old;
                if(!dates.TryGetValue(credit,out old) || String.CompareOrdinal(date,old)<0)dates[credit]=date;
            }
            if(dates.Count==1)return dates.Keys.First();
            // Partially specified or overlapping dates cannot break a tie.
            foreach(var candidate in dates){
                if(dates.All(other=>other.Key==candidate.Key ||
                    String.CompareOrdinal(candidate.Value,0,other.Value,0,Math.Min(candidate.Value.Length,other.Value.Length))<0))
                    return candidate.Key;
            }
            return null;
        }
    }

    sealed class LabelLookup : IDisposable {
        static readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static long next;
        readonly Dictionary<string,List<XElement>> cache=new Dictionary<string,List<XElement>>(StringComparer.OrdinalIgnoreCase);
        readonly Action<string> display;
        readonly Func<string,CancellationToken,XDocument> fetch;
        CancellationTokenSource pending;
        RecordQuery current;
        Channel owner;
        bool disposed,finished;
        internal LabelLookup(Action<string> show,Func<string,CancellationToken,XDocument> request=null){
            display=show;fetch=request??Fetch;
        }
        static LabelLookup(){
            // Standalone Framework builds inherit old TLS compatibility settings.
            // Allow Windows to select a secure protocol before WebRequest initializes.
            AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
            AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
        }
        internal static bool Temporary(WebExceptionStatus status,int code){
            return code==429 || code==502 || code==503 || code==504 ||
                status==WebExceptionStatus.Timeout || status==WebExceptionStatus.ConnectionClosed ||
                status==WebExceptionStatus.ReceiveFailure || status==WebExceptionStatus.KeepAliveFailure;
        }
        internal static int Backoff(string header){
            const int minimum=5000;
            int seconds;
            if(Int32.TryParse(header,NumberStyles.None,CultureInfo.InvariantCulture,out seconds))
                return Math.Max(minimum,Math.Min(seconds,86400)*1000);
            DateTimeOffset until;
            if(DateTimeOffset.TryParse(header,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out until))
                return (int)Math.Min(86400000,Math.Max(minimum,(until-DateTimeOffset.UtcNow).TotalMilliseconds));
            return minimum;
        }
        static XDocument Fetch(string path,CancellationToken token){
            for(int attempt=0;attempt<2;attempt++){
                var result=TryFetch(path,token,attempt==0);
                if(result!=null)return result;
            }
            throw new IOException();
        }
        static XDocument TryFetch(string path,CancellationToken token,bool retry){
            gate.Wait(token);
            try{
                long wait=next-clock.ElapsedMilliseconds;
                if(wait>0 && token.WaitHandle.WaitOne((int)wait))token.ThrowIfCancellationRequested();
                token.ThrowIfCancellationRequested();
                var request=(HttpWebRequest)WebRequest.Create("https://musicbrainz.org/ws/2/"+path);
                Uri proxy;
                if(Uri.TryCreate(Environment.GetEnvironmentVariable("HTTPS_PROXY"),UriKind.Absolute,out proxy) &&
                   proxy.Scheme==Uri.UriSchemeHttp)request.Proxy=new WebProxy(proxy);
                request.UserAgent="Glasshouse/2.0 (https://github.com/rishi-t-99)";
                request.Accept="application/xml";
                request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
                request.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                request.AllowAutoRedirect=false;request.Timeout=10000;request.ReadWriteTimeout=8000;
                next=clock.ElapsedMilliseconds+1100;
                using(token.Register(request.Abort))
                using(var response=(HttpWebResponse)request.GetResponse()){
                    if(response.StatusCode!=HttpStatusCode.OK)throw new IOException();
                    using(var reader=XmlReader.Create(response.GetResponseStream(),new XmlReaderSettings{
                        DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4000000}))
                        return XDocument.Load(reader);
                }
            }catch(WebException error){
                var response=error.Response as HttpWebResponse;
                int code=response==null?0:(int)response.StatusCode;
                string header=response==null?null:response.Headers["Retry-After"];
                if(error.Response!=null)error.Response.Dispose();
                token.ThrowIfCancellationRequested();
                if(!Temporary(error.Status,code))throw;
                next=clock.ElapsedMilliseconds+Backoff(header);
                if(retry)return null;
                throw;
            }finally{gate.Release();}
        }
        const string include="inc=artist-credits+labels+recordings&fmt=xml";
        // Browse pages can be shorter than the requested size due to the
        // server's track limit. Reject duplicate or incomplete results.
        IEnumerable<XElement> Pages(string path,bool browse,CancellationToken token){
            int offset=0,total=-1;
            var seen=new HashSet<Guid>();
            do{
                token.ThrowIfCancellationRequested();
                var doc=fetch(path+(offset==0?"":"&offset="+offset.ToString(CultureInfo.InvariantCulture)),token);
                var list=doc.Root.Element(RecordMatch.Ns+"release-list");
                int count=list==null?-1:((int?)list.Attribute("count")??-1);
                if(count<0 || (total>=0 && count!=total) || ((int?)list.Attribute("offset")??offset)!=offset)
                    throw new InvalidDataException();
                total=count;
                int start=offset;
                foreach(var item in list.Elements(RecordMatch.Ns+"release")){
                    Guid id;
                    if(!Guid.TryParse((string)item.Attribute("id"),out id) || !seen.Add(id) || ++offset>total)
                        throw new InvalidDataException();
                    yield return item;
                }
                if(offset<total && (offset==start || (!browse && offset-start<100)))throw new InvalidDataException();
            }while(offset<total);
        }
        internal List<XElement> Load(RecordQuery q,CancellationToken token){
            var n=RecordMatch.Ns;
            var result=new List<XElement>();
            var groups=new Dictionary<string,HashSet<Guid>>();
            try{
                foreach(var item in Pages(q.Search,false,token)){
                    if(!RecordMatch.Album(item,q))continue;
                    Guid group;
                    var rg=item.Element(n+"release-group");
                    string key=rg!=null && Guid.TryParse((string)rg.Attribute("id"),out group)?group.ToString():"";
                    HashSet<Guid> ids;
                    if(!groups.TryGetValue(key,out ids))groups[key]=ids=new HashSet<Guid>();
                    ids.Add(Guid.Parse((string)item.Attribute("id")));
                }
                foreach(var pair in groups){
                    var ids=pair.Value;
                    if(pair.Key!="" && ids.Count>1){
                        string browse="release?release-group="+pair.Key+"&status=official&limit=100&"+include;
                        foreach(var release in Pages(browse,true,token)){
                            if(!RecordMatch.Album(release,q))continue;
                            ids.Remove(Guid.Parse((string)release.Attribute("id")));
                            result.Add(RecordMatch.Compact(release));
                        }
                        if(ids.Count!=0)throw new InvalidDataException();
                    }else foreach(var id in ids){
                        token.ThrowIfCancellationRequested();
                        var release=fetch("release/"+id+"?"+include,token).Root.Element(n+"release");
                        if(release==null || (string)release.Attribute("id")!=id.ToString() ||
                            !RecordMatch.Album(release,q))throw new InvalidDataException();
                        result.Add(RecordMatch.Compact(release));
                    }
                }
            }catch(InvalidDataException){result.Clear();}
            return result;
        }
        void Cancel(){
            if(pending!=null){pending.Cancel();pending=null;}
        }
        internal void Update(bool enabled,Channel active){
            if(disposed)return;
            if(!enabled || active==null || active.Song.Empty || active.Source==null ||
               active.Source.Glyph==SourceGlyph.Browser || active.Source.Name=="YouTube"){
                if(current!=null){Cancel();current=null;owner=null;display(null);}
                if(!enabled)cache.Clear();
                return;
            }
            Track song=active.Song;
            if(owner!=active || current==null || current.Title!=song.Title || current.Artist!=RecordQuery.Credit(song) ||
               current.Album!=song.Album.Trim() || current.Count!=song.Count || Math.Abs(current.Seconds-active.State.Duration)>2 ||
               (current.Seconds==0 && active.State.Duration>0)){
                Cancel();owner=active;current=new RecordQuery(song,active.State.Duration);finished=false;display(null);
            }
            if(!active.State.Playing){Cancel();return;}
            if(!current.Eligible || pending!=null || finished)return;
            pending=new CancellationTokenSource();
            Resolve(current,pending);
        }
        async void Resolve(RecordQuery query,CancellationTokenSource request){
            var token=request.Token;
            try{
                await Task.Delay(4000,token);
                request.CancelAfter(30000);
                List<XElement> releases;
                if(!cache.TryGetValue(query.Key,out releases)){
                    releases=await Task.Run(()=>Load(query,token),token);
                    if(token.IsCancellationRequested || pending!=request){if(pending==request)finished=true;return;}
                    if(releases.Count>0 && releases.Count<=100){
                        while(cache.Count>=16 || cache.Values.Sum(batch=>batch.Count)+releases.Count>192)
                            cache.Remove(cache.Keys.First());
                        cache[query.Key]=releases;
                    }
                }
                var label=RecordMatch.Choose(releases,query);
                if(pending==request && !token.IsCancellationRequested){finished=true;display(label);}
            }catch(Exception){
                // Missing data, revoked access, timeout and offline all leave an empty footer.
                if(pending==request)finished=true;
            }finally{
                if(pending==request)pending=null;
                request.Dispose();
            }
        }
        public void Dispose(){disposed=true;Cancel();cache.Clear();current=null;owner=null;}
    }
}
