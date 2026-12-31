using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Glasshouse.Rendering;

namespace Glasshouse.Music {
    sealed partial class MusicWindow : Form,IDesktopWidget {
        readonly TypeKit fonts;
        readonly Frost frost;
        readonly Action settings,hide;
        readonly Action<Point> save;
        readonly MusicCard content;
        readonly Func<List<MenuEntry>> sharedMenu;
        readonly LabelLookup labels;
        readonly Fade sourceFade=new Fade(),hidden=new Fade();
        readonly FrostFill fill=new FrostFill();
        readonly Timer sourceDelay=new Timer{Interval=150},emptyDelay=new Timer{Interval=5000};
        bool sourceHover,hideDue;
        byte opacity=255;
        bool SourceFocus {get{return keyboard && !pageFocus && focus==MusicCard.SourceControl;}}
        bool HasSource {get{return active!=null && active.Source!=null && !content.Current.Empty;}}
        Rectangle SourceBounds {
            get {
                int w=Math.Max(28,(int)Math.Ceiling(28*Math.Max(dpi,card.Scale)));
                return new Rectangle(card.Px(GlassCard.P+MusicCard.Right-WidgetKit.Icon/2)-w/2,
                    card.Px(GlassCard.P+MusicCard.SourceY)-w/2,w,w);
            }
        }
        void HoverSource(bool inside){
            sourceDelay.Stop();
            if(!inside)sourceHover=false;
            else if(!sourceHover && content.Source.ShowName(card))sourceDelay.Start();
        }
        void CheckEmpty(){
            if(!prefs.HideEmpty || active!=null || !content.Current.Empty || content.Problem!=null){
                emptyDelay.Stop();hideDue=false;
            }else if(!emptyDelay.Enabled && !hideDue)emptyDelay.Start();
        }
        Channel active;
        double trackAt;
        bool pageFocus;
        readonly MusicInteraction interaction=new MusicInteraction();
        readonly DisplayFrames frames;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Timer second=new Timer{Interval=1000};
        readonly Magnet magnet=new Magnet();
        GlassMenu menu;
        DragClock drag;
        WindowsSession source;
        Preferences prefs;
        GlassCard card;
        Surface surface;
        Playback state=new Playback();
        bool hover,keyboard,animate,stopped;
        Color renderedTint;
        Point grab,origin;
        float dpi,morph,morphFrom;
        int pressed=-1,focus=1,hot=-1;
        bool Scrubbing {get{return pressed==3;}}
        double preview;
        double hoverStart,progress,from,to,progressAt=-1000,morphAt=-1000,lastSample=-1000;
        double Now {get{return clock.Elapsed.TotalMilliseconds;}}

        public MusicWindow(TypeKit type,Frost map,Action configure,Action disable,Action<Point> persist,Func<List<MenuEntry>> shared=null){
            sharedMenu=shared;
            content=new MusicCard(delegate{PaintFrame(false);});
            labels=new LabelLookup(delegate(string text){
                content.RecordLabel=text;
                if(!stopped)PaintFrame(false);
            });
            fonts=type;frost=map;settings=configure;hide=disable;save=persist;
            Text="Glasshouse Music";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            frames=new DisplayFrames(this,delegate{PaintFrame(false);});
            sourceDelay.Tick+=delegate{
                sourceDelay.Stop();
                sourceHover=hover && hot==MusicCard.SourceControl && HasSource && drag==null;
                if(sourceHover)PaintFrame(false);
            };
            emptyDelay.Tick+=delegate{
                emptyDelay.Stop();
                if(!prefs.HideEmpty || active!=null || !content.Current.Empty || content.Problem!=null)return;
                if(drag!=null || menu!=null){emptyDelay.Start();return;}
                hideDue=true;PaintFrame(false);
            };
            second.Tick+=delegate{
                second.Stop();
                SampleProgress(false);
            };
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80;return p;}
        }
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e){}
        readonly GlassMorph melt=new GlassMorph();
        bool leaving;
        public void Open(Point position,Preferences preferences,bool animated=false){
            if(animated && Desktop.Animations)melt.Start(true);
            origin=position;prefs=preferences;Location=position;Show();
        }
        protected override void OnShown(EventArgs e){
            base.OnShown(e);
            RefreshView(prefs);
            #if MUSIC_CHECKS
            if(synthetic)return;
#endif
            source=new WindowsSession(ShowPage,Report,prefs.Manual);
            source.Start();
        }
        void Report(string problem){
            if(stopped || content.Problem==problem)return;
            content.Problem=problem;AccessibleDescription=problem;
            CheckEmpty();PaintFrame(false);
        }
        public void WallpaperChanged(){RefreshView(prefs);}
        public void Primary(){settings();}
        public void BeginPreview(){}
        public void EndPreview(bool keep){}
        public string Status {
            get{
                if(content.Problem!=null)return content.Problem;
                if(content.Current.Empty)return prefs.HideEmpty?"Hidden until something plays":"Nothing playing";
                string source=active!=null && active.Source!=null?active.Source.Name:null;
                return (state.Playing?"Playing":"Paused")+(String.IsNullOrEmpty(source)?"":state.Playing?" from "+source:" in "+source);
            }
        }
        public void Raise(bool on){
            if(stopped)return;
            if(on){
                // Bring back a card that faded out. The usual five second delay restarts.
                emptyDelay.Stop();hideDue=false;CheckEmpty();
                Desktop.Layer(Handle,true);PaintFrame(false);
            }else Desktop.Layer(Handle,prefs.Top,prefs.Normal);
        }
        public void ResetPosition(Point point){
            if(stopped || card==null || drag!=null)return;
            origin=Clamp(point,Screen.FromPoint(point).WorkingArea);
            ResizeCard(Screen.FromPoint(point));
            PaintFrame(true);save(origin);
        }
        void ResizeCard(Screen screen){
            var work=screen.WorkingArea;
            dpi=GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1);
            const int height=MusicCard.Height;
            float scale=Math.Min(dpi*prefs.Style.Zoom,Math.Min(work.Width/(float)MusicCard.Width,work.Height/(float)height));
            if(card!=null && Math.Abs(card.Scale-scale)<.001f && card.Height==height)return;
            var next=new GlassCard(fonts,scale,MusicCard.Width,height);
            if(card!=null){
                if(drag==null && prefs.Snap)origin=Magnet.Reanchor(origin,card.Frame.Size,card.Scale,next.Frame.Size,scale,work,dpi,false);
                if(drag!=null){
                    float ratio=scale/card.Scale;
                    grab=new Point((int)Math.Round(grab.X*ratio),(int)Math.Round(grab.Y*ratio));
                }
                card.Dispose();surface.Dispose();
            }
            fill.Stop();HoverSource(false);
            card=next;surface=new Surface(card.Frame.Width,card.Frame.Height);
        }
        Point Clamp(Point point,Rectangle work){
            int pad=card.Px(GlassCard.P);
            return new Point(Math.Max(work.Left-pad,Math.Min(point.X,work.Right-card.Frame.Width+pad)),
                             Math.Max(work.Top-pad,Math.Min(point.Y,work.Bottom-card.Frame.Height+pad)));
        }
        public void RefreshView(Preferences preferences){
            if(stopped)return;
            prefs=preferences;animate=Desktop.Animations;frames.Reset();
            if(!animate){content.Settle();fill.Stop();melt.Stop();}
            CheckEmpty();
            content.LabelEnabled=prefs.ShowLabel && prefs.RotateLabel;
            if(source!=null)source.Manual=prefs.Manual;
            labels.Update(content.LabelEnabled,active);
            var screen=Screen.FromControl(this);
            ResizeCard(screen);
            origin=Clamp(origin,screen.WorkingArea);
            Desktop.Layer(Handle,prefs.Top,prefs.Normal);
            PaintFrame(true);
            if(menu!=null)menu.ApplyAppearance(prefs.Style);
        }
        public bool Depart(){
            // A card that already faded out has nothing left to animate.
            if(stopped || !animate || opacity==0 || drag!=null || card==null)return false;
            if(menu!=null)menu.Close();
            leaving=true;melt.Start(false);PaintFrame(false);
            return true;
        }
        protected override void WndProc(ref Message m){
            if(leaving && m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            if(!stopped && card!=null){
                if(m.Msg==DisplayFrames.Pulse){frames.Dispatch();return;}
                if(m.Msg==0x2e0 && drag!=null)return;
                if(m.Msg==0x1a || m.Msg==0x7e || m.Msg==0x2e0)
{
                    bool scaled=m.Msg==0x2e0;
                    BeginInvoke((Action)delegate{
                        if(stopped)return;
                        if(scaled)frost.DpiChanged(Screen.FromControl(this).Bounds,Desktop.GetDpiForWindow(Handle)/96f);
                        RefreshView(prefs);
                    });
                }
            }
            base.WndProc(ref m);
        }
        void ShowPage(Channel next,int count,int index,int direction,bool metadata){
            if(stopped)return;
            bool hadSource=HasSource;
            bool changed=next!=active;
            bool layout=content.PageCount!=count || content.Index!=index;
            if((changed || metadata && next!=null && next.Song.Title!=content.Current.Title) && Scrubbing)CancelScrub();
            content.PageCount=count;content.Index=index;
            if(count<2)pageFocus=false;
            active=next;

            var playback=next==null?new Playback():next.State;
            if(changed || metadata){
                if(changed){
                    content.Source.Set(next==null?null:next.Source,Now,animate && next!=null);
                    progress=from=to=playback.Fraction;progressAt=-1000;
                    pressed=hot=-1;HoverSource(false);
                    if(next==null){keyboard=pageFocus=false;focus=1;}
                }
                if(changed || next==null || content.Current.Title!=next.Song.Title || content.Current.Album!=next.Song.Album || content.Current.Artist!=next.Song.Artist){
                    trackAt=Now;content.RecordLabel=null;
                }
                var song=next==null?new Track():next.Song.Copy(next);
                content.Set(song,direction,Now,animate && next!=null && !song.Empty && opacity>0);
                if((changed || !hadSource) && HasSource){
                    if(hover && SourceBounds.Contains(PointToClient(Cursor.Position))){hot=MusicCard.SourceControl;HoverSource(true);}
                    AccessibilityNotifyClients(AccessibleEvents.NameChange,0);
                }
                if(changed || hadSource!=HasSource)AccessibilityNotifyClients(AccessibleEvents.Reorder,-1);
                if(next==null){interaction.Update(Now,false,false,false,-1,-1);morphAt=-1000;}
            }
            CheckEmpty();
            UpdateState(playback);
            labels.Update(content.LabelEnabled,next);
            if(layout || changed || metadata){SampleProgress(true);PaintFrame(true);}
        }
        void ChangeTrack(Track next,int direction){
            if(stopped){next.Dispose();return;}
            bool changed=next.Title!=content.Current.Title || next.Artist!=content.Current.Artist;
            if(changed && Scrubbing)CancelScrub();
            content.Set(next,direction,Now,animate);
            hoverStart=Now;
            if(changed)SampleProgress(true);
            PaintFrame(true);
        }
        void UpdateState(Playback next){
            bool changed=state.Playing!=next.Playing;
            bool controls=state.Duration!=next.Duration || state.Previous!=next.Previous || state.Next!=next.Next || state.Toggle!=next.Toggle || state.Seek!=next.Seek;
            if(changed){morphFrom=morph;morphAt=Now;}
            bool cancel=Scrubbing && (!next.Seek || state.Duration!=next.Duration || state.Start!=next.Start);
            state=next;
            if(cancel){CancelScrub();return;}
            SampleProgress(changed);
            if(changed || controls)PaintFrame(false);
        }
        void SampleProgress(bool force){
            if(content.Current.Empty || (!Visible && surface!=null)){second.Stop();return;}
            if(Scrubbing)return;
            double now=Now;
            if(!force && now-lastSample<1000){
                if(!second.Enabled && (state.Playing || Math.Abs(state.Fraction-to)>.000001)){
                    second.Interval=Math.Max(1,(int)Math.Ceiling(1000-now+lastSample));second.Start();
                }
                return;
            }
            second.Stop();
            if(state.Playing && state.Duration>0){second.Interval=1000;second.Start();}
            lastSample=now;
            double value=state.Fraction;
            if(Math.Abs(value-to)<.000001)return;
            from=progress;to=value;progressAt=now;
            PaintFrame(false);
        }
        bool FooterAt(Point pt){
            return card!=null && !content.Current.Empty && content.FooterBox.Contains(
                pt.X/card.Scale-GlassCard.P,pt.Y/card.Scale-GlassCard.P);
        }
        protected override void OnVisibleChanged(EventArgs e){
            base.OnVisibleChanged(e);
            if(stopped || card==null)return;
            if(!Visible){content.Sleep();second.Stop();}
            else{SampleProgress(true);PaintFrame(true);}
        }
        void PaintFrame(bool glass){
            if(card==null || stopped)return;
            if(!Visible && surface!=null){content.Sleep();return;}
            double now=Now;
            content.Finish(now);
            if(content.Sliding && drag==null)frames.Request();
            var tint=content.Tint(now);
            if(glass || renderedTint!=tint || card.Adapting){
                card.RenderGlass(frost,Screen.FromRectangle(new Rectangle(origin,card.Frame.Size)).Bounds,
                    origin,tint,prefs.Style,animate);
                if(surface!=null)fill.Observe(surface.Pixels,prefs.Style,card.Light,animate && drag==null && opacity>0);
                renderedTint=tint;
            }
            float phase=animate?MusicCard.Ease((now-progressAt)/180):1;
            progress=Scrubbing?preview:from+(to-from)*phase;
            float t=animate?MusicCard.Ease((now-morphAt)/170):1;
            morph=morphFrom+((state.Playing?1:0)-morphFrom)*t;
            content.Source.Advance(now,animate && !content.Current.Empty);
            bool changing=interaction.Update(now,animate && !content.Current.Empty,(hover||keyboard||Scrubbing) && (!content.Current.Empty || content.PageCount>1),
                !state.Playing && !content.Current.Empty,hot,pressed);
            bool name=HasSource && content.Source.ShowName(card) && (sourceHover || SourceFocus);
            changing|=sourceFade.Update(name,now,animate && HasSource && content.Source.ShowName(card),220);
            content.Source.Reveal=sourceFade.Value;
            changing|=hidden.Update(hideDue,now,animate,320);
            opacity=(byte)Math.Round(255*Math.Min(1,Math.Max(0,PageMotion.Spring(1-hidden.Value))));
            content.Reduced=!animate;
            content.FooterHover=hover && FooterAt(PointToClient(Cursor.Position));
            content.PagerFocus=keyboard && pageFocus;
            double age=!animate || drag!=null || Scrubbing || prefs.Marquee==2 || (prefs.Marquee==1 && !hover)?-1:
                now-(prefs.Marquee==1?Math.Max(hoverStart,trackAt):trackAt);
            bool scroll=content.Draw(card,now,state,progress,morph,interaction,
                keyboard && !pageFocus?focus:-1,age,Scrubbing?preview:to);
#if MUSIC_CHECKS
            if(synthetic && surface==null)return;
#endif
            using(var g=Graphics.FromImage(surface.Pixels)){
                g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImageUnscaled(card.Frame,0,0);
            }
            fill.Paint(surface.Pixels);
            if(melt.Active)melt.Paint(surface.Pixels,card.Back,frost,Screen.FromRectangle(new Rectangle(origin,card.Frame.Size)).Bounds,origin,card.Scale,GlassCard.Corner);
            surface.Show(Handle,origin,opacity);
#if MUSIC_CHECKS
            presentations++;
#endif
            if(Location!=origin || Size!=surface.Pixels.Size)UpdateBounds();
            if(changing || fill.Active || melt.Active || card.Adapting || (!content.Current.Empty &&
                (content.Source.Active || content.Sliding || scroll || t<1 || phase<1)))frames.Request();
        }
        int Hit(Point point){
            if(card==null)return -1;
            float x=point.X/card.Scale-GlassCard.P,y=point.Y/card.Scale-GlassCard.P;
            int page=Pager.Hit(content.PageCount,content.Index,x,y,card.Scale/dpi);
            if(page>=0)return page;
            if(content.Current.Empty)return -1;
            if(HasSource && SourceBounds.Contains(point))return MusicCard.SourceControl;
            if(state.Seek && y>=content.RailY-8 && y<content.RailY+9 && x>=content.Left-5 && x<=MusicCard.Right+5)return 3;
            if(Math.Abs(y-content.ButtonY)<=16)
                for(int i=0;i<3;i++)if(Math.Abs(x-content.ButtonX(i))<16)return i;
            return -1;
        }
        // The pointer drives both labels and the thumb. Timeline events can
        // update state, but cannot overwrite the preview until release.
        double SeekAt(int clientX){
            double x=clientX/(double)card.Scale-GlassCard.P;
            return state.SeekFraction((x-content.Left)/(MusicCard.Right-content.Left));
        }
        void BeginScrub(int x){
            second.Stop();
            pressed=hot=3;
            preview=SeekAt(x);
        }
        bool MoveScrub(int x){
            double value=SeekAt(x);
            if(value==preview)return false;
            preview=value;
            return true;
        }
        void CancelScrub(){
            pressed=hot=-1;
            Cursor=Cursors.Default;
            if(Capture)Capture=false;
            progress=from=to=state.Fraction;
            progressAt=-1000;
            SampleProgress(true);
            PaintFrame(false);
        }
        void CommitScrub(Point at){
            double value=SeekAt(at.X);
            pressed=-1;
            if(Capture)Capture=false;
            hover=ClientRectangle.Contains(at);
            hot=hover?Hit(at):-1;
            Cursor=hot>=0?Cursors.Hand:Cursors.Default;
            progress=from=to=value;
            progressAt=-1000;
            lastSample=Now;
            // One reconciliation covers players which don't send a seek event.
            second.Stop();second.Interval=1000;second.Start();
            if(source!=null)source.Command(3,value);
            PaintFrame(false);
        }
        protected override void OnMouseEnter(EventArgs e){
            base.OnMouseEnter(e);hover=true;hoverStart=Now;PaintFrame(false);
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);HoverSource(false);hover=false;hot=-1;Cursor=Cursors.Default;PaintFrame(false);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(Scrubbing){
                if(MoveScrub(e.X))frames.Request();
                return;
            }
            int next=drag==null?Hit(e.Location):-1;
            if(next==hot && FooterAt(e.Location)==content.FooterHover && (next!=MusicCard.SourceControl || sourceDelay.Enabled || sourceHover || !content.Source.ShowName(card)))return;
            HoverSource(next==MusicCard.SourceControl);
            hot=next;
            Cursor=hot>=0?Cursors.Hand:Cursors.Default;
            if(animate)frames.Request();else PaintFrame(false);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            keyboard=pageFocus=false;
            if(e.Button!=MouseButtons.Left || card==null){PaintFrame(false);return;}
            pressed=Hit(e.Location);
            HoverSource(pressed==MusicCard.SourceControl);
            if(Scrubbing){
                BeginScrub(e.X);
                Capture=true;Cursor=Cursors.Hand;
            }else if(pressed<0 && !prefs.Locked && drag==null){
                fill.Stop();grab=e.Location;magnet.Reset();Capture=true;
                drag=new DragClock(this,MoveFrame,DragClock.Rate(Screen.FromControl(this)),Desktop.Limit);
            }
            PaintFrame(false);
        }
        void MoveFrame(){
            if(drag==null || stopped)return;
            var cursor=Cursor.Position;
            var screen=Screen.FromPoint(new Point(cursor.X-grab.X+Width/2,cursor.Y-grab.Y+Height/2));
            if(screen.DeviceName!=Screen.FromControl(this).DeviceName){
                drag.SetRate(DragClock.Rate(screen));ResizeCard(screen);
            }
            var raw=new Point(cursor.X-grab.X,cursor.Y-grab.Y);
            if(prefs.Snap && (ModifierKeys&Keys.Shift)==0)
                raw=magnet.Resolve(raw,card.Frame.Size,screen.WorkingArea,card.Scale,dpi);
            else magnet.Reset();
            if(origin==raw)return;
            origin=raw;PaintFrame(true);
        }
        void EndDrag(){
            if(drag==null || stopped)return;
            MoveFrame();drag.Dispose();drag=null;Capture=false;
            origin=Clamp(origin,Screen.FromControl(this).WorkingArea);
            if(!prefs.Normal && !prefs.Top)Desktop.Bottom(Handle);
            PaintFrame(true);save(origin);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            base.OnMouseCaptureChanged(e);
            if(!Capture && Scrubbing && !stopped){CancelScrub();return;}
            if(!Capture && drag!=null)EndDrag();
            if(!Capture && pressed>=0 && (Control.MouseButtons&MouseButtons.Left)!=0){
                pressed=-1;PaintFrame(false);
            }
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(Scrubbing){
                if(e.Button==MouseButtons.Left)CommitScrub(e.Location);
                else if(e.Button==MouseButtons.Right)CancelScrub();
                return;
            }
            if(e.Button==MouseButtons.Right){ShowMenu();return;}
            if(e.Button!=MouseButtons.Left)return;
            EndDrag();
            int button=pressed;pressed=-1;
            if(button==MusicCard.SourceControl){
                if(button==Hit(e.Location))OpenPlayer();
            }else if(button>=0 && button==Hit(e.Location) && source!=null){
                if(button>=4)source.Pick(button==4?-1:button==5?1:button-10-content.Index);
                else source.Command(button,0);
            }
            PaintFrame(false);
        }
        void OpenPlayer(){
            if(HasSource)PlayerWindow.Open(active.App,active.Source,active.Song.Empty?null:active.Song.Title);
        }
        void ShowMenu(){OpenMenu(Cursor.Position);}
        public void OpenMenu(Point anchor){
            if(menu!=null)menu.Close();
            var items=sharedMenu!=null?sharedMenu():new List<MenuEntry>{
                new MenuEntry{Title="Settings...",Invoke=settings},
                new MenuEntry{Title="Music",Checked=true,Invoke=hide}
            };
            var work=Screen.FromPoint(anchor).WorkingArea;
            menu=new GlassMenu(items,fonts,frost,GlassMenu.Fit(items,fonts,work,dpi),prefs.Style);
            menu.PositionAt(anchor,work);
            menu.FormClosed+=delegate{menu=null;};menu.Show();
        }
        protected override void OnGotFocus(EventArgs e){
            base.OnGotFocus(e);
        }
        protected override void OnLostFocus(EventArgs e){
            base.OnLostFocus(e);keyboard=false;PaintFrame(false);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys){
            if(Scrubbing && keys==Keys.Escape){CancelScrub();return true;}
            if(source==null && keys!=Keys.Tab && keys!=(Keys.Shift|Keys.Tab) && keys!=Keys.Apps)return base.ProcessCmdKey(ref msg,keys);
            int dir=Pager.Direction(keys);
            if(dir!=0 && content.PageCount>1){
                keyboard=pageFocus=true;source.Pick(dir);PaintFrame(false);return true;
            }
            if(keys!=Keys.Tab && keys!=(Keys.Shift|Keys.Tab) && keys!=Keys.Space && keys!=Keys.Enter && dir==0 && keys!=Keys.Apps)
                return base.ProcessCmdKey(ref msg,keys);
            keyboard=true;pageFocus=false;
            if(keys==Keys.Tab || keys==(Keys.Shift|Keys.Tab)){
                int size=HasSource?4:3;
                int i=focus==MusicCard.SourceControl?3:focus;
                i=(i+(keys==Keys.Tab?1:size-1))%size;
                focus=i==3?MusicCard.SourceControl:i;
                if(SourceFocus)AccessibilityNotifyClients(AccessibleEvents.Focus,0);
            }
            else if(keys==Keys.Enter && SourceFocus)OpenPlayer();
            else if(keys==Keys.Space || keys==Keys.Enter)source.Command(keys==Keys.Space?1:focus,0);
            else if(keys==Keys.Left || keys==Keys.Right)source.Command(keys==Keys.Left?0:2,0);
            else if(keys==Keys.Apps)ShowMenu();
            else return base.ProcessCmdKey(ref msg,keys);
            PaintFrame(false);return true;
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            base.OnFormClosing(e);
            if(!stopped && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;BeginInvoke(hide);}
        }
        protected override void Dispose(bool disposing){
            if(disposing && !stopped){
                stopped=true;second.Dispose();sourceDelay.Dispose();emptyDelay.Dispose();fill.Stop();labels.Dispose();
                if(source!=null)source.Dispose();
                if(menu!=null)menu.Close();
                if(drag!=null)drag.Dispose();
                if(card!=null)card.Dispose();
                if(surface!=null)surface.Dispose();
                content.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
