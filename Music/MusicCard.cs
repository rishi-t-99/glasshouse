using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using Glasshouse.Rendering;

namespace Glasshouse.Music {
    sealed class Track : IDisposable {
        public readonly string Title,Artist,Album;
        public string AlbumArtist;
        public int Count;
        public object Owner;
        internal Track Copy(object owner){
            return new Track(Empty?null:Title,Empty?null:Artist,Art==null?null:(Bitmap)Art.Clone(),Album){Owner=owner,Count=Count,AlbumArtist=AlbumArtist};
        }
        public readonly Bitmap Art;
        public readonly Color Accent,GlassTint;
        public readonly bool Empty;
        public Track(string title=null,string artist=null,Bitmap image=null,string album=null){
            Empty=title==null && artist==null && image==null;
            Title=Empty?"Nothing playing":String.IsNullOrWhiteSpace(title)?"Unknown title":title.Trim();
            Artist=artist??"";
            Album=album??"";
            Art=image;
            GlassTint=Color.FromArgb(100,151,232);
            Accent=Color.White;
            if(image==null)return;
            // Retain the soft average on the glass, but use a dominant hue
            // for progress so complementary colours never cancel each other.
            var bins=new Swatch[24];
            int samples=0;
            double r=0,g=0,b=0,total=0;
            int stride=Math.Max(1,Math.Min(image.Width,image.Height)/24);
            for(int y=stride/2;y<image.Height;y+=stride)for(int x=stride/2;x<image.Width;x+=stride){
                var c=image.GetPixel(x,y);
                double weight=c.A*(.08+c.GetSaturation());
                r+=weight*c.R;g+=weight*c.G;b+=weight*c.B;total+=weight;
                samples++;
                int hi=Math.Max(c.R,Math.Max(c.G,c.B)),lo=Math.Min(c.R,Math.Min(c.G,c.B));
                if(c.A<180 || hi<65 || hi-lo<42 || hi-lo<hi*.23)continue;
                bins[(int)((c.GetHue()+7.5)/15)%24].Add(c,(hi-lo)*(double)(hi-lo)*c.A);
            }
            if(total>0)GlassTint=Color.FromArgb((int)(r/total),(int)(g/total),(int)(b/total));
            Swatch best=new Swatch();
            foreach(var s in bins)if(s.Score>best.Score && s.Count>=Math.Max(1,samples/100))best=s;
            if(best.Score>0)Accent=best.Vibrant();
        }
        struct Swatch {
            public int Count;
            public double Score,R,G,B;
            public void Add(Color c,double score){
                Count++;Score+=score;R+=c.R*score;G+=c.G*score;B+=c.B*score;
            }
            public Color Vibrant(){
                double r=R/Score,g=G/Score,b=B/Score;
                double hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b));
                double low=Math.Min(78,lo*245/hi),factor=(245-low)/(hi-lo);
                return Color.FromArgb((int)(low+(r-lo)*factor),(int)(low+(g-lo)*factor),(int)(low+(b-lo)*factor));
            }
        }
        // Mirror the outer texels when the resampling kernel crosses an edge.
        internal static Bitmap Crop(Image image){
            int side=Math.Min(image.Width,image.Height);
            var square=new Bitmap(256,256,PixelFormat.Format32bppPArgb);
            try{
                using(var g=Graphics.FromImage(square))
                using(var attributes=new ImageAttributes()){
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(image,new Rectangle(0,0,256,256),(image.Width-side)/2,
                        (image.Height-side)/2,side,side,GraphicsUnit.Pixel,attributes);
                }
                return square;
            }catch{square.Dispose();throw;}
        }

        // Cache the antialiased silhouette, edge and penumbra at display scale.
        // The glass and pause treatment stay outside this per-track cache.
        Bitmap tile;
        float tileRadius;
        internal Bitmap CoverTile(float scale,float radius=8){
            int pixels=(int)Math.Ceiling(112*scale);
            if(tile!=null && tile.Width==pixels && radius==tileRadius)return tile;
            tileRadius=radius;
            if(tile!=null)tile.Dispose();
            tile=new Bitmap(pixels,pixels,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(tile)){
                g.ScaleTransform(pixels/112f,pixels/112f);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                for(int i=9;i>=1;i--){
                    float d=.81f*i;
                    using(var shade=new SolidBrush(Color.FromArgb(1+(9-i)/3,7,12,22)))
                    using(var shadow=GlassCard.Shape(10-d,12-d,92+2*d,92+2*d,radius+d))
                        g.FillPath(shade,shadow);
                }
                using(var shape=GlassCard.Shape(10,10,92,92,radius)){
                    if(Art!=null){
                        using(var texture=new TextureBrush(Art,WrapMode.TileFlipXY)){
                            float fit=92f/Math.Min(Art.Width,Art.Height);
                            texture.TranslateTransform(56-Art.Width*fit/2,56-Art.Height*fit/2);
                            texture.ScaleTransform(fit,fit);
                            g.FillPath(texture,shape);
                        }
                    }else{
                        using(var wash=new LinearGradientBrush(new Point(10,10),new Point(102,102),
                            Color.FromArgb(91,141,202),Color.FromArgb(56,67,103)))g.FillPath(wash,shape);
                        using(var p=new Pen(Color.FromArgb(210,Color.White),3.6f)){
                            p.StartCap=p.EndCap=LineCap.Round;
                            float[] heights={6,14,20,10,5};
                            for(int i=0;i<5;i++)g.DrawLine(p,38+i*9,56-heights[i],38+i*9,56+heights[i]);
                        }
                    }
                }
                using(var rim=GlassCard.Shape(10.4f,10.4f,91.2f,91.2f,radius-.4f))
                using(var p=new Pen(Color.FromArgb(82,Color.White),.8f))g.DrawPath(p,rim);
            }
            return tile;
        }
        public void Dispose(){
            if(tile!=null)tile.Dispose();
            if(Art!=null)Art.Dispose();
        }
    }

    sealed class MusicInteraction {
        public readonly Fade Reveal=new Fade(),Dim=new Fade();
        public readonly Fade[] Hot={new Fade(),new Fade(),new Fade()};
        public readonly Fade[] Down={new Fade(),new Fade(),new Fade()};
        public bool Update(double now,bool animate,bool show,bool paused,int hot,int pressed){
            bool active=Reveal.Update(show,now,animate,WidgetKit.HoverMs);
            active|=Dim.Update(paused,now,animate,190);
            for(int i=0;i<3;i++){
                active|=Hot[i].Update(show && hot==i,now,animate,110);
                active|=Down[i].Update(pressed==i,now,animate,pressed==i?60:135);
            }
            return active;
        }
    }

    sealed class MusicCard : IDisposable {
        public const int Width=WidgetKit.Width,Height=WidgetKit.Height;
        const int Pad=GlassCard.Padding,Corner=GlassCard.Corner-Pad;
        public const float Right=Width-Pad,SourceY=31;
        public const int SourceControl=6;
        bool HasLabel {get{return LabelEnabled && !String.IsNullOrWhiteSpace(RecordLabel);}}
        bool Footer(Track song){return PageCount>1 || !String.IsNullOrWhiteSpace(song.Album) || (song==Current && HasLabel);}
        int Side(Track song){return Height-2*Pad-(Footer(song)?30:0);}
        public float Left {get{return Pad+Side(Current)+16;}}
        public float ButtonY {get{return Pad+Side(Current)-9;}}
        public float RailY {get{return ButtonY-25;}}
        public readonly SourceBadge Source=new SourceBadge();
        public const double Duration=PageMotion.Duration;
        readonly PageMotion motion=new PageMotion(Width);
        readonly Dictionary<int,Track> pages=new Dictionary<int,Track>();
        public Track Current {get{return pages[motion.Target];}}
        Color from,fromAccent;
        double start;
        readonly Marquee lines;
        public int PageCount,Index;
        public bool PagerFocus;
        public bool LabelEnabled;
        string recordLabel,labelCaption;
        internal readonly FooterRotation Rotation=new FooterRotation();
        internal bool FooterHover,Reduced;
        internal RectangleF FooterBox {get{return new RectangleF(Pad,WidgetKit.Footer-11,(PageCount>1?209:Right)-Pad,22);}}
        internal void Sleep(){lines.Sleep();Rotation.Reset();}
        public string RecordLabel {
            get{return recordLabel;}
            set{
                if(value==recordLabel)return;
                recordLabel=value;
                labelCaption=String.IsNullOrWhiteSpace(value)?null:"\u00a9\u00a0"+value.Trim().TrimStart('\u00a9').TrimStart();
            }
        }
        public MusicCard(Action wake=null){pages[0]=new Track();lines=new Marquee(wake);Source.Lines=lines;}
        internal double Offset(double ms){return motion.At(ms);}
        internal int Buffered {get{return pages.Count;}}
        public bool Sliding {get{return motion.Active;}}
        public static float Ease(double t){
            return WidgetKit.Ease(t);
        }
        static Color Mix(Color a,Color b,float t){
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        public Color Tint(double ms){
            return Sliding?Mix(from,Current.GlassTint,Ease((ms-start)/Duration)):Current.GlassTint;
        }
        internal Color Accent(double ms){
            return Sliding?Mix(fromAccent,Current.Accent,Ease((ms-start)/Duration)):Current.Accent;
        }
        public void Set(Track next,int direction,double ms,bool animate){
            if(next.Owner!=Current.Owner || next.Title!=Current.Title || next.Artist!=Current.Artist || next.Album!=Current.Album || next.Empty!=Current.Empty){
                Rotation.Reset();RecordLabel=null;
            }
            if(!animate){ClearPages();motion.Reset();pages[0]=next;return;}
            if(next.Owner==Current.Owner && next.Album==Current.Album && next.Title==Current.Title && next.Artist==Current.Artist && next.Empty==Current.Empty){
                Current.Dispose();pages[motion.Target]=next;return;
            }
            from=Tint(ms);fromAccent=Accent(ms);start=ms;
            double position=Offset(ms);
            motion.Step(direction,ms);
            // The spring can be retargeted indefinitely. Retain only the two
            // visible neighbours, the destination, and a small recoil margin.
            foreach(int key in new List<int>(pages.Keys)){
                if(Math.Abs(key-position)<=2 || Math.Abs(key-motion.Target)<=1)continue;
                pages[key].Dispose();pages.Remove(key);
            }
            Track replaced;
            if(pages.TryGetValue(motion.Target,out replaced))replaced.Dispose();
            pages[motion.Target]=next;
        }
        public void Settle(){
            var keep=Current;
            pages.Remove(motion.Target);ClearPages();motion.Reset();pages[0]=keep;
        }
        void ClearPages(){
            foreach(var page in pages.Values)page.Dispose();
            pages.Clear();Source.DropCache();ClearStrip();
        }
        public void Dispose(){ClearPages();lines.Dispose();}
        public void Finish(double ms){
            if(Sliding && motion.Finished(ms))Settle();
        }
        internal const int ArtistAlpha=232,SecondaryAlpha=WidgetKit.Secondary;
        internal float ButtonX(int i){return (Left+Right)*.5f+(i-1)*32;}
        internal static int Veil(bool light){return light?16:32;}
        void Cover(Graphics g,Track song,float scale,float dim){
            // The cached cover includes a ten-unit bleed for the shadow.
            int side=Side(song);
            float fit=side/92f;
            const int top=Pad;
            var tile=song.CoverTile(scale*fit,Corner/fit);
            if(Sliding)g.DrawImage(tile,new RectangleF(Pad-10*fit,top-10*fit,112*fit,112*fit));
            else{
                // Avoid a fractional rescale of an already DPI-sized tile on every tick.
                var saved=g.Save();g.ResetTransform();
                g.DrawImageUnscaled(tile,(int)Math.Round((GlassCard.P+Pad+side/2)*scale-tile.Width*.5f),
                    (int)Math.Round((GlassCard.P+top+side/2)*scale-tile.Height*.5f));
                g.Restore(saved);
            }
            if(dim>0)using(var shape=GlassCard.Shape(Pad,top,side,side,Corner))
                using(var shade=new SolidBrush(Color.FromArgb((int)(43*dim),Color.Black)))
                    g.FillPath(shade,shape);
        }
        static PointF[] Bar(float x,float top,float bottom,float endTop,float endBottom){
            return new[]{new PointF(x,top),new PointF(x+5,endTop),new PointF(x+5,endBottom),new PointF(x,bottom)};
        }
        // The two halves of the play triangle pull apart into pause bars.
        void Button(Graphics g,int i,Color ink,bool enabled,float morph,MusicInteraction ui,bool focus){
            float reveal=ui.Reveal.Value,down=enabled?ui.Down[i].Value:0,hot=enabled?ui.Hot[i].Value:0;
            var saved=g.Save();g.TranslateTransform(ButtonX(i),ButtonY);
            float zoom=i==1?1+.025f*hot-.09f*down:1+.035f*hot-.105f*down;
            g.ScaleTransform(zoom,zoom);
            if(focus)WidgetKit.Focus(g,ink,-13,-13,26,26);
            int wash=i==1?0:(int)(reveal*(28*hot+35*down));
            if(wash>0)using(var b=new SolidBrush(Color.FromArgb(wash,ink)))g.FillEllipse(b,-14,-14,28,28);
            var color=Color.FromArgb((int)((enabled?255:95)*(.87f+.13f*reveal)*(i==1?1-.16f*down:1)),ink);
            using(var brush=new SolidBrush(color)){
                if(i==1){
                    g.ScaleTransform(1.09f,1.09f);
                    g.TranslateTransform(-.5f*morph,0);
                    float h=4+4*morph;
                    if(morph==0){
                        g.FillPolygon(brush,new[]{new PointF(-4,-8),new PointF(-4,8),new PointF(6,0)});
                    }else{
                        g.FillPolygon(brush,Bar(-5-morph,-8,8,-h,h));
                        g.FillPolygon(brush,Bar(2*morph,-h,h,-8*morph,8*morph));
                    }
                }else{
                    if(i==0)g.ScaleTransform(-1,1);
                    using(var path=new GraphicsPath()){
                        path.AddLine(-6,-4.6f,-6,4.6f);
                        path.AddBezier(-6,4.6f,-6,6,-4.9f,6.3f,-3.8f,5.6f);
                        path.AddLine(-3.8f,5.6f,3.3f,1.2f);
                        path.AddBezier(3.3f,1.2f,4.4f,.5f,4.4f,-.5f,3.3f,-1.2f);
                        path.AddLine(3.3f,-1.2f,-3.8f,-5.6f);
                        path.AddBezier(-3.8f,-5.6f,-4.9f,-6.3f,-6,-6,-6,-4.6f);
                        path.CloseFigure();g.FillPath(brush,path);
                    }
                    using(var pen=new Pen(color,2.5f)){
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        g.DrawLine(pen,5.4f,-4.9f,5.4f,4.9f);
                    }
                }
            }
            g.Restore(saved);
        }
        internal static string Stamp(long seconds){
            return seconds>=3600
                ?String.Format(CultureInfo.InvariantCulture,"{0}:{1:00}:{2:00}",seconds/3600,seconds/60%60,seconds%60)
                :String.Format(CultureInfo.InvariantCulture,"{0}:{1:00}",seconds/60,seconds%60);
        }
        // Fixed digit cells keep the counters steady even with proportional Inter.
        void Counter(Graphics g,Font font,string text,Brush brush,bool right,StringFormat format){
            float width=0;
            foreach(char c in text)width+=c==':'?3.3f:6.6f;
            var saved=g.Save();
            g.TranslateTransform(right?Right:Left,ButtonY);
            g.ScaleTransform(Math.Min(1,((Right-Left)*.5f-45)/width),1);
            float x=right?-width:0;
            foreach(char c in text){
                float advance=c==':'?3.3f:6.6f;
                g.DrawString(c.ToString(),font,brush,new PointF(x+advance/2,0),format);
                x+=advance;
            }
            g.Restore(saved);
        }
        long elapsed=-1,remaining=-1;
        string elapsedLabel,remainingLabel;
        internal string ElapsedLabel {get{return elapsedLabel;}}
        internal string RemainingLabel {get{return remainingLabel;}}
        void Times(Graphics g,GlassCard card,double duration,double fraction,float reveal){
            if(duration<=0 || reveal<=0)return;
            long total=(long)Math.Ceiling(duration);
            long sec=fraction>=1?total:(long)Math.Floor(fraction*duration+.0001);
            if(sec!=elapsed){elapsed=sec;elapsedLabel=Stamp(sec);}
            if(total-sec!=remaining){remaining=total-sec;remainingLabel="\u2212"+Stamp(remaining);}
            using(var brush=new SolidBrush(card.Ink((int)(SecondaryAlpha*reveal))))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
                // Copy first. Windows shares one typographic format, and changing it
                // would centre text in every other window.
                fmt.Alignment=fmt.LineAlignment=StringAlignment.Center;
                var font=card.Fonts.Get(WidgetKit.Small,WidgetKit.Regular);
                Counter(g,font,elapsedLabel,brush,false,fmt);
                Counter(g,font,remainingLabel,brush,true,fmt);
            }
        }
        // A known opaque rail makes fill contrast independent of the wallpaper.
        static readonly double[] linear=MakeLut();
        static double[] MakeLut(){
            var values=new double[256];
            for(int i=0;i<256;i++){
                double v=i/255.0;
                values[i]=v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
            }
            return values;
        }
        static double Lum(Color c){return .2126*linear[c.R]+.7152*linear[c.G]+.0722*linear[c.B];}
        internal static Color Rail(bool light){
            return light?Color.FromArgb(190,198,212):Color.FromArgb(200,209,222);
        }
        // Reserve a little contrast headroom for the paused veil and rounding.
        // Use the same foreground on the thumb and the progress line.
        internal static Color Fill(Color accent,Color rail,float dim,bool light,double glass){
            // Keep the played segment darker than the rail in both themes.
            // Neutral artwork uses slate. Deepen a vivid hue only as needed.
            if(accent.ToArgb()==Color.White.ToArgb())accent=Color.FromArgb(65,79,103);
            Color fill=Mix(accent,rail,.08f*dim);
            double bound=light?Math.Min(Lum(rail),glass*(1-.17*dim)):Lum(rail);
            double target=(bound+.05)/3.35-.05;
            if(Lum(fill)<=target)return fill;
            Color end=Color.Black;
            float low=0,high=1;
            for(int i=0;i<8;i++){
                float mid=(low+high)*.5f;
                double value=Lum(Mix(fill,end,mid));
                if(value>target)low=mid;else high=mid;
            }
            return Mix(fill,end,high);
        }
        GlassCard measured;
        int revision=-1;
        float measuredY;
        double glassLimit;
        void Progress(Graphics g,GlassCard card,Color accent,bool seek,double fraction,float reveal,float dim){
            if(measured!=card || revision!=card.Revision || measuredY!=RailY){
                measuredY=RailY;
                measured=card;revision=card.Revision;
                glassLimit=card.GlassLimit(new RectangleF(Left-6,RailY-6,Right-Left+12,12));
            }
            Color rail=Rail(card.Light);
            Color fill=Fill(accent,rail,dim,card.Light,glassLimit);
            // A dark accent can disappear on dark glass. Let a thin edge of
            // the light track remain visible behind it, including the thumb.
            bool outline=!card.Light && Lum(fill)+.05<3.2*(glassLimit+.05);
            float x=Left+(Right-Left)*(float)fraction;
            // Align the upper edge between device pixels. Even a 2 px core
            // then leaves a full, unblended pixel of rim on dark backgrounds.
            // Interpolate the snapped endpoints so hover never jumps a pixel.
            float rest=Math.Max(1,1.25f*card.Scale),hover=2*card.Scale;
            float half=rest+(hover-rest)*reveal;
            float top=(float)(Math.Ceiling(rest)*(1-reveal)+Math.Ceiling(hover)*reveal);
            float y=(card.Px(GlassCard.P+RailY)+half-top+.5f)/card.Scale-GlassCard.P;
            float width=2*half/card.Scale;
            using(var p=new Pen(rail,width)){
                p.StartCap=p.EndCap=LineCap.Round;
                float core=p.Width;
                if(outline)p.Width=core+Math.Max(1.6f,2.1f/card.Scale);
                g.DrawLine(p,Left,y,Right,y);
                if(fraction>0){
                    p.Width=core;
                    p.Color=fill;
                    g.DrawLine(p,Left,y,x,y);
                }
            }
            if(seek && reveal>0){
                float r=2+2.25f*reveal;
                if(outline)using(var edge=new SolidBrush(Color.FromArgb((int)(255*reveal),rail)))
                    g.FillEllipse(edge,x-r-1,y-r-1,2*r+2,2*r+2);
                using(var thumb=new SolidBrush(Color.FromArgb((int)(255*reveal),fill)))
                    g.FillEllipse(thumb,x-r,y-r,2*r,2*r);
            }
        }
        PagePixels strip;
        sealed class CachedPage : IDisposable {
            public Track Song;
            public Bitmap Pixels;
            public Color Ink;
            public float Dim,Reserve;
            public void Dispose(){if(Pixels!=null)Pixels.Dispose();}
        }
        // At most two pages intersect the viewport. Repaint a slot only on a visual change.
        readonly CachedPage[] cache={new CachedPage(),new CachedPage()};
        void ClearStrip(){
            if(strip!=null){strip.Dispose();strip=null;}
            foreach(var c in cache){c.Dispose();c.Pixels=null;c.Song=null;}
        }
        internal const string EmptyHint="Play something in Spotify, a browser or any media app";
        // Set when Windows refuses access, so a fault never looks like silence.
        internal string Problem;
        internal const string RetryHint="Turn Music off and on to try again";
        void Empty(Graphics g,GlassCard card){
            using(var pen=new Pen(card.Ink(WidgetKit.Secondary),WidgetKit.Stroke)){
                pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                var saved=g.Save();g.TranslateTransform(Width/2-12,32);
                SourceBadge.DrawIcon(g,pen,SourceGlyph.Music);
                g.Restore(saved);
            }
            using(var format=WidgetKit.Line())
            using(var ink=new SolidBrush(card.Ink(WidgetKit.Primary))){
                format.Alignment=StringAlignment.Center;
                g.DrawString(Problem==null?"Nothing playing":"Music unavailable",card.Fonts.Get(16,WidgetKit.Regular),ink,new RectangleF(Pad,63,Width-2*Pad,24),format);
                ink.Color=card.Ink(WidgetKit.Secondary);
                format.FormatFlags=StringFormatFlags.LineLimit;
                g.DrawString(Problem==null?EmptyHint.Replace(" or any","\nor any"):Problem+"\n"+RetryHint,card.Fonts.Get(WidgetKit.Caption,WidgetKit.Regular),
                    ink,new RectangleF(Pad,89,Width-2*Pad,38),format);
            }
        }
        void FooterLine(Graphics g,GlassCard card,Track song,bool label,float offset,float opacity,double age,bool once){
            if(opacity<=0)return;
            var box=FooterBox;box.Y+=offset;
            var font=card.Fonts.GetStyle(WidgetKit.Caption,label?FontStyle.Italic:FontStyle.Regular);
            lines.Draw(g,label?labelCaption:song.Album,font,card.Ink((int)((label?194:SecondaryAlpha)*opacity)),
                box,maxAge:Math.Max(0,age),once:once);
        }
        void DrawFooter(Graphics g,GlassCard card,Track song,double ms){
            bool current=song==Current && !Sliding;
            bool both=current && HasLabel && !String.IsNullOrWhiteSpace(song.Album);
            var box=FooterBox;
            var clip=g.Save();g.SetClip(box,CombineMode.Intersect);
            if(current && Rotation.Rolling){
                float p=(float)Rotation.Position,alpha=Math.Min(1,p);
                float travel=WidgetKit.Caption+4;
                FooterLine(g,card,song,!Rotation.Label,-p*travel,1-alpha,ms-Rotation.PreviousStart,true);
                FooterLine(g,card,song,Rotation.Label,(1-p)*travel,alpha,ms-Rotation.Start,true);
            }else FooterLine(g,card,song,current && Rotation.Label,0,1,ms-Rotation.Start,both);
            g.Restore(clip);
        }
        void Page(Graphics g,GlassCard card,Track song,float dim,Color ink,float badge,double ms){
            if(song.Empty){Empty(g,card);return;}
            Cover(g,song,card.Scale,dim);
            float left=Pad+Side(song)+16;
            float space=Right-left-(badge>0?badge+7:0);
            // Clip the revealed end without changing the title origin or its marquee phase.
            float covered=badge>0?Source.Reveal*Source.Reserve(g,card):0;
            lines.Draw(g,song.Title,card.Fonts.Get(WidgetKit.Title,WidgetKit.Strong),ink,
                new RectangleF(left,SourceY-12,space,24),false,covered);
            lines.Draw(g,song.Artist,card.Fonts.Get(WidgetKit.Body,WidgetKit.Regular),card.Ink(ArtistAlpha),
                new RectangleF(left,Footer(song)?41:44,Right-left,20));
            if(Footer(song))DrawFooter(g,card,song,ms);
        }
        public bool Draw(GlassCard card,double ms,Playback state,double progress,float morph,
                         MusicInteraction ui,int focus,double hoverAge,double sampledFraction){
            float reveal=ui.Reveal.Value,dim=ui.Dim.Value;
            Color ink=card.Ink(WidgetKit.Primary-(int)(12*dim));
            lines.Begin(Sliding || !state.Playing || Reduced?-1:hoverAge);
            using(var g=Graphics.FromImage(card.Content)){
                g.Clear(Color.Transparent);card.ClipGlass(g,motion.GlassZoom(ms));card.Setup(g);
                if(dim>0)using(var veil=new SolidBrush(Color.FromArgb((int)(Veil(card.Light)*dim),Color.Black)))
                    g.FillRectangle(veil,0,0,Width,card.Height);
                float badge=Current.Empty?0:Source.Width(g,card);
                if(!Sliding && !Current.Empty){
                    bool album=!String.IsNullOrWhiteSpace(Current.Album);
                    double read=0,loop=0;
                    if(album && HasLabel && state.Playing && !Reduced && hoverAge>=0){
                        var font=card.Fonts.GetStyle(WidgetKit.Caption,Rotation.Label?FontStyle.Italic:FontStyle.Regular);
                        read=lines.ReadTime(g,Rotation.Label?labelCaption:Current.Album,font,FooterBox.Width,out loop);
                    }
                    Rotation.Update(ms,album,HasLabel,state.Playing,!Reduced,FooterHover,read,hoverAge<0?Double.MaxValue:hoverAge,loop);
                    lines.WakeAfter(Rotation.Delay);
                }
                double position=Offset(ms);
                if(!Sliding)Page(g,card,Current,dim,ink,badge,ms);
                else{
                    if(strip==null || cache[0].Pixels.Size!=card.Frame.Size){
                        ClearStrip();strip=new PagePixels(card.Frame.Size);
                        foreach(var c in cache)c.Pixels=new Bitmap(card.Frame.Width,card.Frame.Height,PixelFormat.Format32bppPArgb);
                    }
                    var saved=g.Save();g.ResetTransform();
                    strip.DrawSlide(g,motion,ms,card.PageWidth,delegate(int slot,double time){
                        Track song;
                        if(!pages.TryGetValue(slot,out song))song=Current;
                        var c=cache[slot&1];
                        float reserve=badge+Source.Reveal*Source.Reserve(g,card);
                        if(c.Song==song && c.Dim==dim && c.Ink==ink && c.Reserve==reserve)return c.Pixels;
                        c.Song=song;c.Dim=dim;c.Ink=ink;c.Reserve=reserve;
                        using(var canvas=Graphics.FromImage(c.Pixels)){
                            canvas.Clear(Color.Transparent);card.Setup(canvas);
                            Page(canvas,card,song,dim,ink,badge,ms);
                        }
                        return c.Pixels;
                    });
                    g.Restore(saved);
                }
                if(!Current.Empty){
                    float visibility=Sliding?Ease((Math.Abs(position-Math.Round(position))-.28)/-.24):1;
                    Source.Paint(g,card,Right,SourceY,visibility);
                    if(focus==SourceControl)WidgetKit.Focus(g,ink,Right-19,SourceY-12,24,24);
                    Progress(g,card,Accent(ms),state.Seek,progress,reveal,dim);
                    Times(g,card,state.Duration,sampledFraction,reveal);
                    for(int i=0;i<3;i++)Button(g,i,ink,i==0?state.Previous:i==1?state.Toggle:state.Next,morph,ui,focus==i);
                }
                Pager.Draw(g,card,PageCount,Index,reveal,PagerFocus);
            }
            if(Sliding){
                card.PressGlass(card.Frame,motion.GlassZoom(ms));
                using(var g=Graphics.FromImage(card.Frame))g.DrawImageUnscaled(card.Content,0,0);
            }else card.Compose();
            lines.End();
            return lines.Moving || (!Sliding && Rotation.Rolling);
        }
    }
}
