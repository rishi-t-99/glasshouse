using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Glasshouse.Rendering;

namespace Glasshouse.Music {
    enum SourceGlyph { Music, Video, Browser, Local, Generic }

    // SourceAppUserModelId identifies the player, not the media URL. In
    // particular, a site in a browser is always identified by its browser.
    sealed class MediaSource {
        public readonly string Name;
        public readonly SourceGlyph Glyph;
        MediaSource(string name,SourceGlyph glyph){Name=name;Glyph=glyph;}

        public static MediaSource Resolve(string id){
            string raw=(id??"").Trim();
            raw=raw.Substring(Math.Max(raw.LastIndexOf('/'),raw.LastIndexOf('\\'))+1);
            string key=raw.ToLowerInvariant();
            if(key.Contains("youtubemusic") || key.Contains("youtube music") || key.Contains("music.youtube.com"))return new MediaSource("YouTube Music",SourceGlyph.Music);
            if(key.Contains("youtube"))return new MediaSource("YouTube",SourceGlyph.Video);
            if(key.Contains("firefox") || key=="308046b0af4a39cb")return new MediaSource("Firefox",SourceGlyph.Browser);
            if(key.Contains("msedge") || key.Contains("microsoftedge"))return new MediaSource("Edge",SourceGlyph.Browser);
            if(key.Contains("brave"))return new MediaSource("Brave",SourceGlyph.Browser);
            if(key.Contains("vivaldi"))return new MediaSource("Vivaldi",SourceGlyph.Browser);
            if(key.Contains("opera"))return new MediaSource("Opera",SourceGlyph.Browser);
            if(key.Contains("chrome"))return new MediaSource("Chrome",SourceGlyph.Browser);
            if(key.Contains("chromium"))return new MediaSource("Chromium",SourceGlyph.Browser);
            if(key.Contains("spotify"))return new MediaSource("Spotify",SourceGlyph.Music);
            if(key.Contains("applemusic") || key.Contains("apple music"))return new MediaSource("Apple Music",SourceGlyph.Music);
            if(key.Contains("itunes"))return new MediaSource("iTunes",SourceGlyph.Music);
            if(key.Contains("tidal"))return new MediaSource("TIDAL",SourceGlyph.Music);
            if(key.Contains("vlc"))return new MediaSource("VLC",SourceGlyph.Video);
            if(key.Contains("zunevideo"))return new MediaSource("Films & TV",SourceGlyph.Video);
            if(key.Contains("mpv"))return new MediaSource("mpv",SourceGlyph.Video);
            if(key.Contains("zunemusic") || key.Contains("mediaplayer") || key.Contains("wmplayer"))
                return new MediaSource("Media Player",SourceGlyph.Local);
            if(key.Contains("foobar2000"))return new MediaSource("foobar2000",SourceGlyph.Local);
            if(key.Contains("musicbee"))return new MediaSource("MusicBee",SourceGlyph.Local);
            if(key=="local" || key=="file")return new MediaSource("Local files",SourceGlyph.Local);
            // Avoid displaying package publisher hashes or executable paths.
            string name=raw.Split('!','_')[0];
            if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
            name=name.Substring(name.LastIndexOf('.')+1);
            Guid guid;
            if(String.IsNullOrWhiteSpace(name) || Guid.TryParse(name,out guid) ||
               (name.Length>=16 && name.Trim("0123456789abcdefABCDEF".ToCharArray()).Length==0))name="Music";
            return new MediaSource(name,key.Contains("browser")?SourceGlyph.Browser:
                key.Contains("video") || key.Contains("movie")?SourceGlyph.Video:
                key.Contains("local") || key.Contains("file")?SourceGlyph.Local:SourceGlyph.Generic);
        }
    }

    // The badge is fixed to the card while the track layer slides. A new
    // selection during a fade replaces the destination, never the visible ink.
    sealed class SourceBadge {
        MediaSource current,target;
        double began;
        float initial,opacity;
        bool fading;
        float nameWidth;
        MediaSource measured;
        public float Reserve(Graphics g,GlassCard card){
            if(!ShowName(card) || current==null)return 0;
            if(current!=measured){
                using(var fmt=WidgetKit.Line())nameWidth=Math.Min(80,(float)Math.Ceiling(g.MeasureString(current.Name,card.Fonts.Get(WidgetKit.Small,WidgetKit.Regular),Int32.MaxValue,fmt).Width)+2);
                measured=current;
            }
            return nameWidth+6;
        }
        public float Reveal;
        public Marquee Lines;
        static string Slug(string name){
            switch(name){
                case "Spotify":return "spotify";
                case "Apple Music":return "applemusic";
                case "YouTube Music":return "youtubemusic";
                case "YouTube":return "youtube";
                case "VLC":return "vlcmediaplayer";
                case "Chrome":return "googlechrome";
                case "Firefox":return "firefox";
                case "Edge":return "microsoftedge";
                case "Brave":return "brave";
                default:return null;
            }
        }
        static bool Brand(Graphics g,string name,Color ink){
            string slug=Slug(name);
            if(slug==null)return false;
            using(var stream=typeof(SourceBadge).Assembly.GetManifestResourceStream("source."+slug+".png")){
                if(stream==null)return false;
                using(var mask=new Bitmap(stream))
                using(var attrs=new System.Drawing.Imaging.ImageAttributes()){
                    attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{
                        Matrix00=ink.R/255f,Matrix11=ink.G/255f,Matrix22=ink.B/255f,Matrix33=ink.A/255f});
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(mask,new Rectangle(0,0,24,24),0,0,mask.Width,mask.Height,GraphicsUnit.Pixel,attrs);
                }
            }
            return true;
        }
        Bitmap tile;
        MediaSource cached;
        float cachedScale;
        bool cachedLight;
        internal void DropCache(){if(tile!=null){tile.Dispose();tile=null;}cached=null;}
        public bool Active {get{return fading;}}
        internal float Opacity {get{return opacity;}}
        internal MediaSource Visible {get{return current;}}
        static bool Same(MediaSource a,MediaSource b){
            return a==b || (a!=null && b!=null && a.Glyph==b.Glyph && a.Name==b.Name);
        }
        public void Set(MediaSource next,double now,bool animate){
            if(!animate){
                current=target=next;opacity=next==null?0:1;fading=false;
                return;
            }
            if(Same(next,target))return;
            Advance(now,true);
            target=next;began=now;initial=opacity;fading=true;
            Advance(now,true);
        }
        public void Advance(double now,bool animate){
            if(!fading)return;
            if(!animate){Set(target,now,false);return;}
            if(!Same(current,target)){
                double outMs=95*initial;
                if(now<began+outMs){
                    opacity=initial*(1-MusicCard.Ease((now-began)/outMs));return;
                }
                current=target;began+=outMs;initial=0;
            }
            opacity=current==null?0:initial+(1-initial)*MusicCard.Ease((now-began)/135);
            fading=current!=null && opacity<1;
        }
        internal bool ShowName(GlassCard card){return card.ZoomPercent>75;}
        public float Width(Graphics g,GlassCard card){return current==null?0:WidgetKit.Icon;}
        public void Paint(Graphics g,GlassCard card,float right,float y,float visibility){
            if(current==null || opacity<=0 || visibility<=0)return;
            float alpha=opacity*visibility;
            if(ShowName(card) && Reveal>0 && Lines!=null){
                float x=right-19;
                Reserve(g,card);
                var saved=g.Save();
                g.SetClip(new RectangleF(x-nameWidth-1,y-9,nameWidth+2,18),CombineMode.Intersect);
                float slide=PageMotion.Spring(Reveal);
                Lines.Draw(g,current.Name,card.Fonts.Get(WidgetKit.Small,WidgetKit.Regular),
                    card.Ink((int)(WidgetKit.Quiet*alpha*Reveal)),new RectangleF(x-nameWidth+12*(1-slide),y-9,nameWidth,18),true);
                g.Restore(saved);
            }
            int x0=card.Px(right+GlassCard.P),cy=card.Px(y+GlassCard.P);
            if(tile==null || cached!=current || cachedScale!=card.Scale || cachedLight!=card.Light){
                DropCache();
                cached=current;cachedScale=card.Scale;cachedLight=card.Light;
                int size=card.Px(WidgetKit.Icon+4);
                tile=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using(var canvas=Graphics.FromImage(tile)){
                    canvas.SmoothingMode=SmoothingMode.AntiAlias;
                    canvas.TranslateTransform(card.Scale*2,card.Scale*2);
                    canvas.ScaleTransform(WidgetKit.Icon*card.Scale/24,WidgetKit.Icon*card.Scale/24);
                    var ink=card.Ink(WidgetKit.Quiet);
                    if(!Brand(canvas,current.Name,ink))using(var p=new Pen(ink,WidgetKit.Stroke*24/WidgetKit.Icon)){
                        p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
                        DrawIcon(canvas,p,current.Glyph);
                    }
                }
            }
            var save=g.Save();g.ResetTransform();
            int left=x0-tile.Width+card.Px(2),top=cy-tile.Height/2;
            if(alpha>=1)g.DrawImageUnscaled(tile,left,top);
            else using(var attributes=new System.Drawing.Imaging.ImageAttributes()){
                attributes.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix33=alpha});
                g.DrawImage(tile,new Rectangle(left,top,tile.Width,tile.Height),0,0,tile.Width,tile.Height,GraphicsUnit.Pixel,attributes);
            }
            g.Restore(save);
        }
        // Lucide contributors and Feather authors. See Music/Lucide-LICENSE.txt.
        // GDI+ paths adapted from the 24-unit music, music-2, play, globe and folder icons.
        internal static void DrawIcon(Graphics g,Pen p,SourceGlyph glyph){
            switch(glyph){
                case SourceGlyph.Music:
                    g.DrawLines(p,new Point[]{new Point(9,18),new Point(9,5),new Point(21,3),new Point(21,16)});
                    g.DrawEllipse(p,3,15,6,6);g.DrawEllipse(p,15,13,6,6);break;
                case SourceGlyph.Video:
                    using(var path=new GraphicsPath()){
                        path.AddBezier(5,5,5,3.45f,6.7f,2.49f,8,3.27f);
                        path.AddLine(8,3.27f,20,10.27f);
                        path.AddBezier(20,10.27f,21.34f,11,21.34f,13,20,13.73f);
                        path.AddLine(20,13.73f,8,20.73f);
                        path.AddBezier(8,20.73f,6.7f,21.5f,5,20.55f,5,19);
                        path.CloseFigure();g.DrawPath(p,path);
                    }break;
                case SourceGlyph.Browser:
                    g.DrawEllipse(p,2,2,20,20);g.DrawLine(p,2,12,22,12);
                    g.DrawBezier(p,12,2,6.7f,7.6f,6.7f,16.4f,12,22);
                    g.DrawBezier(p,12,2,17.3f,7.6f,17.3f,16.4f,12,22);break;
                case SourceGlyph.Local:
                    using(var path=new GraphicsPath()){
                        path.AddArc(18,16,4,4,90,-90);path.AddArc(18,6,4,4,0,-90);
                        path.AddLine(20,6,12,6);path.AddBezier(12,6,10,6,10,3,8,3);
                        path.AddArc(2,3,4,4,270,-90);path.AddArc(2,16,4,4,180,-90);
                        path.CloseFigure();g.DrawPath(p,path);
                    }break;
                default:
                    g.DrawEllipse(p,4,14,8,8);
                    g.DrawLines(p,new Point[]{new Point(12,18),new Point(12,2),new Point(19,6)});break;
            }
        }
    }
}
