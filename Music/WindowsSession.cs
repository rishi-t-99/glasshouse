using System;
using System.Diagnostics;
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
        public long Ticks(double fraction){
            return TimeSpan.FromSeconds(Math.Max(Min,Math.Min(Max,Start+Duration*fraction))).Ticks;
        }
    }

    // Only this adapter knows about WinRT. Marshal all state changes back
    // to the forms thread, including the results of asynchronous reads.
    sealed class WindowsSession : IDisposable {
        readonly SynchronizationContext ui=SynchronizationContext.Current;
        readonly Action<Track,int> track;
        readonly Action<Playback> playback;
        Manager manager;
        Session session;
        int version,skip=1;
        long skipUntil;
        bool disposed,canToggle;
        Playback state=new Playback();
        readonly Stopwatch clock=Stopwatch.StartNew();

        public WindowsSession(Action<Track,int> changed,Action<Playback> updated){
            track=changed;playback=updated;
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
                if(disposed || result==null)return;
                manager=result;
                manager.CurrentSessionChanged+=CurrentChanged;
                manager.SessionsChanged+=SessionsChanged;
                Select();
            }catch(Exception ex){Debug.WriteLine(ex);}
        }
        void CurrentChanged(Manager sender,CurrentSessionChangedEventArgs e){Post(Select);}
        void SessionsChanged(Manager sender,SessionsChangedEventArgs e){Post(Select);}
        void MediaChanged(Session sender,MediaPropertiesChangedEventArgs e){
            Post(delegate{if(session==sender){ReadState(true);}});
        }
        void PlaybackChanged(Session sender,PlaybackInfoChangedEventArgs e){
            Post(delegate{if(session==sender)ReadState();});
        }
        void TimelineChanged(Session sender,TimelinePropertiesChangedEventArgs e){
            Post(delegate{if(session==sender)ReadState();});
        }
        void Post(Action action){
            if(disposed)return;
            try{ui.Post(delegate{if(!disposed)action();},null);}
            catch(InvalidOperationException){}
        }
        static void Try(Action action){
            try{action();}catch(Exception ex){Debug.WriteLine(ex);}
        }
        void Detach(){
            version++;
            var old=session;session=null;
            if(old==null)return;
            Try(delegate{old.MediaPropertiesChanged-=MediaChanged;});
            Try(delegate{old.PlaybackInfoChanged-=PlaybackChanged;});
            Try(delegate{old.TimelinePropertiesChanged-=TimelineChanged;});
        }
        void Select(){
            try{
                var next=manager.GetCurrentSession();
                if(next==session)return;
                Detach();session=next;skipUntil=0;
                if(next!=null){
                    next.MediaPropertiesChanged+=MediaChanged;
                    next.PlaybackInfoChanged+=PlaybackChanged;
                    next.TimelinePropertiesChanged+=TimelineChanged;
                }
                ReadState(true);
            }catch(Exception ex){
                Debug.WriteLine(ex);Detach();ReadState(true);
            }
        }
        bool inactive=true;
        void ReadState(bool metadata=false){
            var p=new Playback();
            bool empty=true;
            if(session!=null)Try(delegate{
                var info=session.GetPlaybackInfo();
                empty=info==null || info.PlaybackStatus==Status.Closed || info.PlaybackStatus==Status.Stopped;
                if(empty)return;
                var controls=info.Controls;
                p.Playing=info.PlaybackStatus==Status.Playing;
                p.Speed=info.PlaybackRate??1;
                p.Previous=controls.IsPreviousEnabled;p.Next=controls.IsNextEnabled;
                canToggle=controls.IsPlayPauseToggleEnabled;
                p.Toggle=canToggle || (p.Playing?controls.IsPauseEnabled:controls.IsPlayEnabled);
                var time=session.GetTimelineProperties();
                p.Start=time.StartTime.TotalSeconds;
                p.Duration=(time.EndTime-time.StartTime).TotalSeconds;
                p.Position=time.Position.TotalSeconds;
                p.Min=Math.Max(p.Start,time.MinSeekTime.TotalSeconds);
                p.Max=Math.Min(time.EndTime.TotalSeconds,time.MaxSeekTime.TotalSeconds);
                if(p.Max<=p.Min){p.Min=p.Start;p.Max=time.EndTime.TotalSeconds;}
                p.Seek=controls.IsPlaybackPositionEnabled && p.Duration>0;
                double age=(DateTimeOffset.UtcNow-time.LastUpdatedTime).TotalSeconds;
                if(p.Playing && age>0 && age<86400)p.Position+=age*p.Speed;
            });
            bool changed=inactive!=empty;
            inactive=empty;
            state=p;playback(p);
            if(changed || metadata)ReadTrack();
        }
        async void ReadTrack(){
            int token=++version;
            if(session==null || inactive){track(new Track(),1);return;}
            try{
                var props=await Complete(session.TryGetMediaPropertiesAsync());
                if(token!=version)return;
                if(props==null){track(new Track(),1);return;}
                var title=props.Title;
                var artist=props.Artist;
                IRandomAccessStreamReference thumbnail=null;
                Try(delegate{thumbnail=props.Thumbnail;});
                var art=await Thumbnail(thumbnail);
                if(token!=version){if(art!=null)art.Dispose();return;}
                track(new Track(title,artist,art),clock.ElapsedMilliseconds<skipUntil?skip:1);
                skipUntil=0;
            }catch(Exception ex){
                Debug.WriteLine(ex);
                if(token==version)track(new Track(),1);
            }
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
                                int side=Math.Min(image.Width,image.Height);
                                var result=new Bitmap(192,192);
                                using(var g=Graphics.FromImage(result))
                                    g.DrawImage(image,new Rectangle(0,0,192,192),(image.Width-side)/2,(image.Height-side)/2,side,side,GraphicsUnit.Pixel);
                                return result;
                            }
                        });
                    }
                }
            }catch(Exception ex){Debug.WriteLine(ex);return null;}
        }
        public async void Command(int button,double fraction){
            var target=session;
            if(disposed || target==null || inactive)return;
            try{
                bool ok;
                if(button==3 && state.Seek)ok=await Complete(target.TryChangePlaybackPositionAsync(state.Ticks(fraction)));
                else if(button==1 && state.Toggle){
                    if(canToggle)ok=await Complete(target.TryTogglePlayPauseAsync());
                    else if(state.Playing)ok=await Complete(target.TryPauseAsync());
                    else ok=await Complete(target.TryPlayAsync());
                }else if((button==0 && state.Previous)||(button==2 && state.Next)){
                    skip=button-1;skipUntil=clock.ElapsedMilliseconds+3000;
                    if(button==0)ok=await Complete(target.TrySkipPreviousAsync());
                    else ok=await Complete(target.TrySkipNextAsync());
                }else return;
                if(!disposed && target==session && !ok){skipUntil=0;ReadState();}
            }catch(Exception ex){Debug.WriteLine(ex);}
        }
        public void Dispose(){
            disposed=true;Detach();
            if(manager==null)return;
            Try(delegate{manager.CurrentSessionChanged-=CurrentChanged;});
            Try(delegate{manager.SessionsChanged-=SessionsChanged;});
            manager=null;
        }
    }
}
