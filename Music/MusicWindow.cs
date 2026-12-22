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
        readonly MusicCard content=new MusicCard();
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
        Point grab,origin;
        float dpi,morph,morphFrom;
        int pressed=-1,focus=1;
        double hoverStart,progress,from,to,progressAt=-1000,morphAt=-1000,lastSample=-1000;
        double Now {get{return clock.Elapsed.TotalMilliseconds;}}

        public MusicWindow(TypeKit type,Frost map,Action configure,Action disable,Action<Point> persist){
            fonts=type;frost=map;settings=configure;hide=disable;save=persist;
            Text="Glasshouse Music";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            frames=new DisplayFrames(this,delegate{PaintFrame(false);});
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
        public void Open(Point position,Preferences preferences){
            origin=position;prefs=preferences;Location=position;Show();
        }
        protected override void OnShown(EventArgs e){
            base.OnShown(e);
            RefreshView(prefs);
            #if MUSIC_CHECKS
            if(synthetic)return;
#endif
            source=new WindowsSession(ChangeTrack,UpdateState);
            source.Start();
        }
        void ResizeCard(Screen screen){
            var work=screen.WorkingArea;
            dpi=GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1);
            float scale=Math.Min(dpi*prefs.Style.Zoom,Math.Min(work.Width/(float)MusicCard.Width,work.Height/(float)MusicCard.Height));
            if(card!=null && Math.Abs(card.Scale-scale)<.001f)return;
            var next=new GlassCard(fonts,scale,MusicCard.Width,MusicCard.Height,28);
            if(card!=null){
                if(drag==null && prefs.Snap)origin=Magnet.Reanchor(origin,card.Frame.Size,card.Scale,next.Frame.Size,scale,work,dpi,false);
                if(drag!=null){
                    float ratio=scale/card.Scale;
                    grab=new Point((int)Math.Round(grab.X*ratio),(int)Math.Round(grab.Y*ratio));
                }
                card.Dispose();surface.Dispose();
            }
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
            if(!animate)content.Settle();
            var screen=Screen.FromControl(this);
            ResizeCard(screen);
            origin=Clamp(origin,screen.WorkingArea);
            Desktop.Layer(Handle,prefs.Top,prefs.Normal);
            PaintFrame(true);
            if(menu!=null)menu.RefreshWallpaper();
        }
        protected override void WndProc(ref Message m){
            if(!stopped && card!=null){
                if(m.Msg==DisplayFrames.Pulse){frames.Dispatch();return;}
                if(m.Msg==0x2e0 && drag!=null)return;
                if(m.Msg==0x1a || m.Msg==0x7e || m.Msg==0x2e0)
                    BeginInvoke((Action)delegate{if(!stopped)RefreshView(prefs);});
            }
            base.WndProc(ref m);
        }
        void ChangeTrack(Track next,int direction){
            if(stopped){next.Dispose();return;}
            bool changed=next.Title!=content.Current.Title || next.Artist!=content.Current.Artist;
            content.Set(next,direction,Now,animate);
            hoverStart=Now;
            if(changed)SampleProgress(true);
            PaintFrame(true);
        }
        void UpdateState(Playback next){
            bool changed=state.Playing!=next.Playing;
            bool controls=state.Previous!=next.Previous || state.Next!=next.Next || state.Toggle!=next.Toggle || state.Seek!=next.Seek;
            if(changed){morphFrom=morph;morphAt=Now;}
            state=next;
            SampleProgress(changed);
            if(changed || controls)PaintFrame(false);
        }
        void SampleProgress(bool force){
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
        void PaintFrame(bool glass){
            if(card==null || stopped)return;
            double now=Now;
            bool sliding=content.Sliding;
            content.Finish(now);
            if(glass || sliding || card.Adapting)
                card.RenderGlass(frost,Screen.FromRectangle(new Rectangle(origin,card.Frame.Size)).Bounds,
                    origin,content.Tint(now),prefs.Style,animate);
            float phase=animate?MusicCard.Ease((now-progressAt)/180):1;
            progress=from+(to-from)*phase;
            float t=animate?MusicCard.Ease((now-morphAt)/170):1;
            morph=morphFrom+((state.Playing?1:0)-morphFrom)*t;
            bool scroll=content.Draw(card,now,state,progress,morph,hover||keyboard,pressed,
                keyboard?focus:-1,hover && animate && drag==null?now-hoverStart:-1);
            using(var g=Graphics.FromImage(surface.Pixels)){
                g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImageUnscaled(card.Frame,0,0);
            }
            surface.Show(Handle,origin);
#if MUSIC_CHECKS
            presentations++;
#endif
            if(Location!=origin || Size!=surface.Pixels.Size)UpdateBounds();
            if(content.Sliding || scroll || card.Adapting || t<1 || phase<1)frames.Request();
        }
        int Hit(Point point){
            if(card==null || content.Current.Empty)return -1;
            float x=point.X/card.Scale-GlassCard.P,y=point.Y/card.Scale-GlassCard.P;
            if(state.Seek && y>=57 && y<76 && x>=MusicCard.Left-5 && x<=MusicCard.Right+5)return 3;
            if(y>=76 && y<=111)for(int i=0;i<3;i++)if(Math.Abs(x-174-44*i)<19)return i;
            return -1;
        }
        protected override void OnMouseEnter(EventArgs e){
            base.OnMouseEnter(e);hover=true;hoverStart=Now;PaintFrame(false);
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);hover=false;PaintFrame(false);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);Cursor=Hit(e.Location)>=0?Cursors.Hand:Cursors.Default;
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left || card==null)return;
            keyboard=false;pressed=Hit(e.Location);
            if(pressed<0 && !prefs.Locked && drag==null){
                grab=e.Location;magnet.Reset();Capture=true;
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
            if(!Capture && drag!=null)EndDrag();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(e.Button==MouseButtons.Right){ShowMenu();return;}
            if(e.Button!=MouseButtons.Left)return;
            EndDrag();
            int button=pressed;pressed=-1;
            if(button>=0 && button==Hit(e.Location) && source!=null)
                source.Command(button,(e.X/card.Scale-GlassCard.P-MusicCard.Left)/(MusicCard.Right-MusicCard.Left));
            PaintFrame(false);
        }
        void ShowMenu(){
            if(menu!=null)menu.Close();
            var items=new List<MenuEntry>{
                new MenuEntry{Title="Settings...",Invoke=settings},
                new MenuEntry{Title="Music",Checked=true,Invoke=hide}
            };
            menu=new GlassMenu(items,fonts,frost,dpi,prefs.Style,content.Tint(Now));
            menu.PositionAt(Cursor.Position,Screen.FromPoint(Cursor.Position).WorkingArea);
            menu.FormClosed+=delegate{menu=null;};menu.Show();
        }
        protected override void OnGotFocus(EventArgs e){
            base.OnGotFocus(e);keyboard=true;PaintFrame(false);
        }
        protected override void OnLostFocus(EventArgs e){
            base.OnLostFocus(e);keyboard=false;PaintFrame(false);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys){
            if(source==null)return base.ProcessCmdKey(ref msg,keys);
            keyboard=true;
            if(keys==Keys.Tab || keys==(Keys.Shift|Keys.Tab))focus=(focus+(keys==Keys.Tab?1:2))%3;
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
                stopped=true;second.Dispose();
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
