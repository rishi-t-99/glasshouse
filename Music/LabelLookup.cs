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
        internal RecordQuery(Track track,double seconds){
            Album=track.Album.Trim();Artist=track.Artist.Trim();Title=track.Title.Trim();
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
        static bool Same(string a,string b){return String.Equals(a.Normalize(),b.Normalize(),StringComparison.OrdinalIgnoreCase);}
        static bool Album(XElement x,RecordQuery q){
            var artists=x.Element(Ns+"artist-credit");
            if(artists==null || !Same(Text(x,"title"),q.Album) || Text(x,"status")!="Official")return false;
            var credits=artists.Elements(Ns+"name-credit").ToList();
            if(credits.Count!=1)return false;
            var artist=credits[0].Element(Ns+"artist");
            return Same(Text(credits[0],"name"),q.Artist) || (artist!=null && Same(Text(artist,"name"),q.Artist));
        }
        internal static List<string> Candidates(XDocument search,RecordQuery q){
            var list=search.Root.Element(Ns+"release-list");
            if(list==null || (int?)list.Attribute("count")!=list.Elements(Ns+"release").Count())return null;
            var ids=new List<string>();
            foreach(var item in list.Elements(Ns+"release")){
                if(!Album(item,q))continue;
                Guid id;
                if(!Guid.TryParse((string)item.Attribute("id"),out id))return null;
                if(!ids.Contains(id.ToString()))ids.Add(id.ToString());
            }
            // Refuse incomplete searches and bound the work for extensively reissued albums.
            return ids.Count>12?null:ids;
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
                foreach(var label in r.Elements(Ns+"label-info-list").Elements(Ns+"label-info").Elements(Ns+"label")){
                    string name=Text(label,"name");
                    if(name=="" || Same(name,"[no label]") || Same(name,"[unknown]"))continue;
                    string old;
                    if(!dates.TryGetValue(name,out old) || String.CompareOrdinal(date,old)<0)dates[name]=date;
                }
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
        static XDocument Fetch(string path,CancellationToken token){
            gate.Wait(token);
            try{
                long wait=next-clock.ElapsedMilliseconds;
                if(wait>0 && token.WaitHandle.WaitOne((int)wait))token.ThrowIfCancellationRequested();
                token.ThrowIfCancellationRequested();
                ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;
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
                if(error.Response!=null)error.Response.Dispose();
                if(!token.IsCancellationRequested)next=clock.ElapsedMilliseconds+10000;
                throw;
            }finally{gate.Release();}
        }
        internal List<XElement> Load(RecordQuery q,CancellationToken token){
            var ids=RecordMatch.Candidates(fetch(q.Search,token),q);
            if(ids==null)return new List<XElement>();
            var result=new List<XElement>();
            foreach(string id in ids){
                token.ThrowIfCancellationRequested();
                var release=fetch("release/"+id+"?inc=artist-credits+labels+recordings&fmt=xml",token).Root.Element(RecordMatch.Ns+"release");
                if(release==null || (string)release.Attribute("id")!=id)throw new InvalidDataException();
                result.Add(RecordMatch.Compact(release));
            }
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
            if(owner!=active || current==null || current.Title!=song.Title || current.Artist!=song.Artist.Trim() ||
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
                    if(cache.Count>=16)cache.Remove(cache.Keys.First());
                    cache[query.Key]=releases;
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
