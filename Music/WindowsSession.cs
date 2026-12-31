using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Foundation;
using Windows.Storage.Streams;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Glasshouse.Music {
    sealed class Playback {
        public bool Playing,Previous,Toggle,Next,Seek;
        public double Start,Duration,Position,Speed=1,Min,Max;
        public readonly Stopwatch Age=Stopwatch.StartNew();
        public double Fraction {
            get{
                if(Duration<=0)return 0;
                return Math.Max(0,Math.Min(1,(Position-Start+(Playing?Age.Elapsed.TotalSeconds*Speed:0))/Duration));
            }
        }
        public double SeekFraction(double fraction){
            if(!Seek || Duration<=0)return 0;
            double low=Max>Min?Math.Max(0,(Min-Start)/Duration):0;
            double high=Max>Min?Math.Min(1,(Max-Start)/Duration):1;
            return Math.Max(low,Math.Min(high,fraction));
        }
        public long Ticks(double fraction){
            return TimeSpan.FromSeconds(Math.Max(Min,Math.Min(Max,Start+Duration*fraction))).Ticks;
        }
    }

    // One object per WinRT session. Two browser sessions may share an app id.
    sealed class Channel : IDisposable {
        internal Session Session;
        internal MediaSource Source;
        internal string App;
        internal Track Song=new Track();
        internal Playback State=new Playback();
        internal int Version,Skip=1;
        internal long SkipUntil,Started=-1;
        internal bool CanToggle,Live;
        internal void Update(Playback next,long now){
            if(next.Playing!=State.Playing)Started=next.Playing?now:-1;
            State=next;
        }
        public void Dispose(){Version++;Song.Dispose();}
    }

    // All policy runs on the UI thread. Only a pending decision needs a timer.
    sealed class Selection {
        internal readonly List<Channel> Pages=new List<Channel>();
        internal Channel Current;
        internal bool Manual;
        internal long HoldUntil;
        internal int Index {get{return Pages.IndexOf(Current);}}
        internal void Remove(Channel c){
            int i=Pages.IndexOf(c);
            if(i<0)return;
            Pages.RemoveAt(i);
            if(Current==c){Current=Pages.Count==0?null:Pages[i%Pages.Count];HoldUntil=0;}
        }
        internal void Pick(int delta,long now){
            if(Pages.Count<2)return;
            Current=Pages[((Index+delta)%Pages.Count+Pages.Count)%Pages.Count];
            HoldUntil=now+10000;
        }
        internal int Decide(long now){
            if(Current==null && Pages.Count>0)Current=Pages[0];
            if(Manual)return 0;
            Channel newest=null;
            foreach(var c in Pages)
                if(c.State.Playing && c.Started>=0 && (newest==null || c.Started>newest.Started ||
                   (c.Started==newest.Started && c==Current)))newest=c;
            if(newest==null || newest==Current)return 0;
            long due=Math.Max(HoldUntil,newest.Started+1000);
            if(now<due)return (int)(due-now);
            Current=newest;
            return 0;
        }
    }

    sealed class WindowsSession : IDisposable {
        readonly SynchronizationContext ui=SynchronizationContext.Current;
        readonly Action<Channel,int,int,int,bool> show;
        readonly Action<string> report;
        // The service can be late after sign-in. Try again a few times, then stay idle.
        static readonly int[] Retries={5000,30000,120000};
        readonly System.Windows.Forms.Timer retry=new System.Windows.Forms.Timer();
        int attempts;
        readonly Dictionary<Session,Channel> all=new Dictionary<Session,Channel>();
        readonly Selection selection=new Selection();
        readonly System.Windows.Forms.Timer follow=new System.Windows.Forms.Timer();
        readonly Stopwatch clock=Stopwatch.StartNew();
        Manager manager;
        Channel visible;
        int lastCount,lastIndex;
        bool disposed,enumerating;
        public WindowsSession(Action<Channel,int,int,int,bool> callback,Action<string> problem,bool manual){
            show=callback;report=problem;
            retry.Tick+=delegate{retry.Stop();if(manager==null)Start();else Sync(true);};
            selection.Manual=manual;
            follow.Tick+=delegate{follow.Stop();Publish(null);};
        }
        public bool Manual {
            set{if(selection.Manual==value)return;selection.Manual=value;Publish(null);}
        }
        public void Pick(int delta){
            if(disposed || selection.Pages.Count<2)return;
            selection.Pick(delta,clock.ElapsedMilliseconds);Publish(null,null,Math.Sign(delta));
        }
        void Publish(Channel dirty,Channel metadata=null,int direction=0){
            if(enumerating || disposed)return;
            long now=clock.ElapsedMilliseconds;
            // Show the adjacent page first when the visible player closes.
            if(visible!=null && !selection.Pages.Contains(visible) && selection.Current!=null)
                selection.HoldUntil=now+1000;
            int wait=selection.Decide(now);
            follow.Stop();
            if(wait>0){follow.Interval=wait;follow.Start();}
            var next=selection.Current;
            int count=selection.Pages.Count,index=selection.Index;
            bool changed=visible!=next;
            if(!changed && next!=dirty && count==lastCount && lastIndex==index)return;
            if(direction==0)direction=visible!=null && selection.Pages.Contains(visible) && index<lastIndex?-1:1;
            visible=next;lastCount=count;lastIndex=index;
            show(next,count,index,direction,changed || (metadata!=null && next==metadata));
        }
        // Framework csc sees the OS metadata as separate assemblies, while
        // WindowsRuntimeSystemExtensions expects the merged SDK Windows.winmd.
        // Use the native completion callback so the SDK is unnecessary.
        static Task<T> Complete<T>(IAsyncOperation<T> operation){
            var result=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed=delegate(IAsyncOperation<T> sender,AsyncStatus status){
                try{
                    if(status==AsyncStatus.Canceled)result.TrySetCanceled();
                    else result.TrySetResult(sender.GetResults());
                }catch(Exception ex){result.TrySetException(ex);}
            };
            return result.Task;
        }
#if MUSIC_CHECKS
        internal static void Probe(){
            try{
                var request=Complete(Manager.RequestAsync());
                if(!request.Wait(5000)){Console.WriteLine("Media session service timed out");return;}
                var result=request.Result;
                Console.WriteLine("Media session manager ready: {0}",result!=null);
            }catch(AggregateException ex){Console.WriteLine("Media service error: "+ex.GetBaseException().Message);}
        }
#endif
        public async void Start(){
            try{
                var result=await Complete(Manager.RequestAsync());
                if(disposed)return;
                if(result==null)throw new InvalidOperationException("Windows returned no media session manager.");
                manager=result;
                manager.SessionsChanged+=SessionsChanged;
                Sync(true);
            }catch(Exception ex){Failed("Connecting to Windows media controls",ex);}
        }
        void Failed(string context,Exception ex){
            if(disposed)return;
            Log.Error(context,ex);
            report(ex is UnauthorizedAccessException || ex.HResult==unchecked((int)0x80070005)?
                "Windows blocked access to media controls":"Windows media controls did not respond");
            if(attempts<Retries.Length && !retry.Enabled){retry.Interval=Retries[attempts++];retry.Start();}
        }
        void SessionsChanged(Manager sender,SessionsChangedEventArgs e){Post(delegate{Sync(false);});}
        void MediaChanged(Session sender,MediaPropertiesChangedEventArgs e){Changed(sender,true);}
        void PlaybackChanged(Session sender,PlaybackInfoChangedEventArgs e){Changed(sender,false);}
        void TimelineChanged(Session sender,TimelinePropertiesChangedEventArgs e){Changed(sender,false);}
        void Changed(Session sender,bool track){
            Post(delegate{Channel c;if(all.TryGetValue(sender,out c))ReadState(c,track);});
        }
        void Post(Action action){
            if(disposed)return;
            try{ui.Post(delegate{if(!disposed)action();},null);}
            catch(InvalidOperationException){}
        }
        static void Try(Action action){
            try{action();}catch(Exception ex){Log.Error("Music session",ex);}
        }
        void Detach(Channel c){
            var old=c.Session;
            all.Remove(old);selection.Remove(c);c.Dispose();
            Try(delegate{old.MediaPropertiesChanged-=MediaChanged;});
            Try(delegate{old.PlaybackInfoChanged-=PlaybackChanged;});
            Try(delegate{old.TimelinePropertiesChanged-=TimelineChanged;});
        }
        void Sync(bool first){
            enumerating=true;
            try{
                var live=new List<Session>(manager.GetSessions());
                foreach(var old in new List<Channel>(all.Values))if(!live.Contains(old.Session))Detach(old);
                foreach(var session in live){
                    if(all.ContainsKey(session))continue;
                    var c=new Channel{Session=session};
                    all.Add(session,c);
                    string id=null;
                    Try(delegate{id=session.SourceAppUserModelId;});
                    c.App=id;c.Source=MediaSource.Resolve(id);
                    Try(delegate{session.MediaPropertiesChanged+=MediaChanged;});
                    Try(delegate{session.PlaybackInfoChanged+=PlaybackChanged;});
                    Try(delegate{session.TimelinePropertiesChanged+=TimelineChanged;});
                    ReadState(c,true);
                }
                if(first){
                    Channel selected;
                    var current=manager.GetCurrentSession();
                    if(current!=null && all.TryGetValue(current,out selected) && selected.Live)selection.Current=selected;
                    foreach(var channel in selection.Pages)if(channel.State.Playing)channel.Started=0;
                }
                retry.Stop();attempts=0;report(null);
            }catch(Exception ex){Failed("Listing media players",ex);}
            finally{enumerating=false;Publish(null);}
        }
        void ReadState(Channel c,bool metadata=false){
            var session=c.Session;
            var p=new Playback();
            try{
                var info=session.GetPlaybackInfo();
                if(info==null)return;
                if(info.PlaybackStatus==Status.Closed || info.PlaybackStatus==Status.Stopped){
                    if(c.Live){c.Version++;c.Live=false;c.Update(p,clock.ElapsedMilliseconds);selection.Remove(c);
                        c.Song.Dispose();c.Song=new Track();Publish(c);}
                    return;
                }
                if(info.PlaybackStatus!=Status.Playing && info.PlaybackStatus!=Status.Paused)return;
                var controls=info.Controls;
                p.Playing=info.PlaybackStatus==Status.Playing;
                p.Speed=info.PlaybackRate??1;
                p.Previous=controls.IsPreviousEnabled;p.Next=controls.IsNextEnabled;
                p.Seek=controls.IsPlaybackPositionEnabled;
                c.CanToggle=controls.IsPlayPauseToggleEnabled;
                p.Toggle=c.CanToggle || (p.Playing?controls.IsPauseEnabled:controls.IsPlayEnabled);
            }catch(Exception ex){Log.Error("Reading playback state",ex);return;}
            Try(delegate{
                var time=session.GetTimelineProperties();
                p.Start=time.StartTime.TotalSeconds;
                p.Duration=(time.EndTime-time.StartTime).TotalSeconds;
                p.Position=time.Position.TotalSeconds;
                p.Min=Math.Max(p.Start,time.MinSeekTime.TotalSeconds);
                p.Max=Math.Min(time.EndTime.TotalSeconds,time.MaxSeekTime.TotalSeconds);
                if(p.Max<=p.Min){p.Min=p.Start;p.Max=time.EndTime.TotalSeconds;}
                p.Seek=p.Seek && p.Duration>0;
                double age=(DateTimeOffset.UtcNow-time.LastUpdatedTime).TotalSeconds;
                if(p.Playing && age>0 && age<86400)p.Position+=age*p.Speed;
            });
            if(!c.Live){c.Live=true;selection.Pages.Add(c);metadata=true;}
            c.Update(p,clock.ElapsedMilliseconds);
            Publish(c);
            if(metadata)ReadTrack(c);
        }
        async void ReadTrack(Channel c){
            int token=++c.Version;
            try{
                var props=await Complete(c.Session.TryGetMediaPropertiesAsync());
                if(token!=c.Version || props==null)return;
                string title=props.Title,artist=props.Artist,album=null,albumArtist=null;
                int count=0;
                Try(delegate{album=props.AlbumTitle;count=props.AlbumTrackCount;});
                Try(delegate{albumArtist=props.AlbumArtist;});
                IRandomAccessStreamReference thumbnail=null;
                Try(delegate{thumbnail=props.Thumbnail;});
                var art=await Thumbnail(thumbnail);
                if(token!=c.Version){if(art!=null)art.Dispose();return;}
                c.Song.Dispose();
                c.Song=new Track(title??"",artist,art,album){Count=count,AlbumArtist=albumArtist};
                Publish(c,c,clock.ElapsedMilliseconds<c.SkipUntil?c.Skip:1);
                c.SkipUntil=0;
            }catch(Exception ex){Log.Error("Reading track details",ex);}
        }
        static async Task<Bitmap> Thumbnail(IRandomAccessStreamReference reference){
            if(reference==null)return null;
            try{
                using(var source=await Complete(reference.OpenReadAsync())){
                    if(source.Size==0 || source.Size>8388608)return null;
                    uint length=(uint)source.Size;
                    var bytes=new byte[length];
                    using(var reader=new DataReader(source.GetInputStreamAt(0))){
                        if(await Complete<uint>(reader.LoadAsync(length))!=length)return null;
                        reader.ReadBytes(bytes);
                    }
                    using(var copy=new MemoryStream(bytes,false)){
                        return await Task.Run(delegate{
                            using(var image=Image.FromStream(copy)){
                                if((long)image.Width*image.Height>24000000)return null;
                                return Track.Crop(image);
                            }
                        });
                    }
                }
            }catch(Exception ex){Log.Error("Reading album art",ex);return null;}
        }
        public async void Command(int button,double fraction){
            var c=visible;
            if(disposed || c==null || !c.Live)return;
            var target=c.Session;var state=c.State;
            try{
                bool ok;
                if(button==3 && state.Seek)ok=await Complete(target.TryChangePlaybackPositionAsync(state.Ticks(fraction)));
                else if(button==1 && state.Toggle){
                    if(c.CanToggle)ok=await Complete(target.TryTogglePlayPauseAsync());
                    else if(state.Playing)ok=await Complete(target.TryPauseAsync());
                    else ok=await Complete(target.TryPlayAsync());
                }else if((button==0 && state.Previous)||(button==2 && state.Next)){
                    c.Skip=button-1;c.SkipUntil=clock.ElapsedMilliseconds+3000;
                    if(button==0)ok=await Complete(target.TrySkipPreviousAsync());
                    else ok=await Complete(target.TrySkipNextAsync());
                }else return;
                if(!disposed && visible==c){
                    if(!ok)c.SkipUntil=0;
                    if(!ok || button==3)ReadState(c);
                }
            }catch(Exception ex){Log.Error("Sending a media command",ex);}
        }
        public void Dispose(){
            disposed=true;retry.Dispose();follow.Dispose();
            if(manager!=null)Try(delegate{manager.SessionsChanged-=SessionsChanged;});
            foreach(var c in new List<Channel>(all.Values))Detach(c);
            manager=null;
        }
    }
}
