using System;
using System.Drawing;
using System.Xml.Linq;
using System.Linq;
using Glasshouse.Rendering;
using Glasshouse.Music;

static class MusicChecks {
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException("Music "+label);
    }
    static Bitmap Solid(Color color){
        var b=new Bitmap(192,192);
        using(var g=Graphics.FromImage(b))g.Clear(color);
        return b;
    }
    static Bitmap Wallpaper(int kind){
        if(kind<2)return Solid(kind==1?Color.White:Color.Black);
        var image=new Bitmap(1280,720);
        using(var g=Graphics.FromImage(image)){
            Brush[] colors={Brushes.White,Brushes.Black,Brushes.OrangeRed,Brushes.DarkBlue,
                Brushes.Yellow,Brushes.MediumTurquoise,Brushes.DarkViolet};
            for(int y=0;y<720;y+=36)for(int x=0;x<1280;x+=44)
                g.FillRectangle(colors[(x/44+3*(y/36))%colors.Length],x,y,44,36);
        }
        return image;
    }
    static double Linear(int value){
        double v=value/255.0;
        return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
    }
    static double Luminance(Color c){
        return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
    }
    static int Blend(int b,int f,int opacity){return (b*(255-opacity)+f*opacity+127)/255;}
    static void Readability(GlassCard card,bool paused){
        // The glass is sampled after the renderer applies its contrast protection.
        // Check nominal, fully covered glyphs in both the artist and album bands.
        int veil=paused?MusicCard.Veil(card.Light):0;
        var ink=card.Ink(255);
        for(int x=24;x<314;x+=4)for(int y=42;y<=136;y+=3){
            if(x<124 && y<120)continue;
            if(y>66 && y<84)continue;
            int a=y<=66?MusicCard.ArtistAlpha:MusicCard.SecondaryAlpha;
            var bg=card.Back.GetPixel(card.Px(x+10),card.Px(y+10));
            bg=Color.FromArgb(Blend(bg.R,0,veil),Blend(bg.G,0,veil),Blend(bg.B,0,veil));
            var fg=Color.FromArgb(Blend(bg.R,ink.R,a),Blend(bg.G,ink.G,a),Blend(bg.B,ink.B,a));
            double l=Luminance(bg),f=Luminance(fg);
            Check((Math.Max(l,f)+.05)/(Math.Min(l,f)+.05)>=4.5,"text contrast");
        }
    }
    static void Interaction(){
        var ui=new MusicInteraction();
        Check(!ui.Update(0,true,false,false,-1,-1),"rest");
        Check(ui.Update(10,true,true,false,0,0),"hover starts");
        ui.Update(90,true,true,false,0,0);
        float mid=ui.Reveal.Value;
        Check(mid>0 && mid<1 && ui.Down[0].Value==1,"hover blend and press");
        ui.Update(90,true,false,true,-1,-1);
        Check(ui.Reveal.Value==mid,"fade reversal");
        Check(!ui.Update(300,true,false,true,-1,-1) && ui.Dim.Value==1 && ui.Reveal.Value==0,"paused settles");
        Check(!ui.Update(310,false,true,false,2,-1) && ui.Reveal.Value==1 && ui.Dim.Value==0,"reduced hover");
        Check(MusicCard.Stamp(9)=="0:09" && MusicCard.Stamp(3601)=="1:00:01","time labels");
        using(var wide=new Bitmap(200,100)){
            using(var g=Graphics.FromImage(wide)){g.Clear(Color.Red);g.FillRectangle(Brushes.White,47,0,106,100);}
            using(var song=new Track("Crop",null,Track.Crop(wide))){
                Check(song.Art.GetPixel(0,0).G>245 && song.Art.GetPixel(255,255).G>245,"edge sampling");
                var tile=song.CoverTile(1);
                Check(Object.ReferenceEquals(tile,song.CoverTile(1)),"art cache");
                Check(tile.GetPixel(10,10).A<60 && tile.GetPixel(56,56).A==255,"rounded corners");
                Check(tile.GetPixel(56,11).R>245,"no black edge");
            }
        }
    }
    static double worst=Double.MaxValue;
    static void CheckRail(GlassCard card,MusicCard view){
        int y=card.Px(view.RailY+GlassCard.P);
        var fill=card.Frame.GetPixel(card.Px(GlassCard.P+view.Left+25),y);
        var track=card.Frame.GetPixel(card.Px(GlassCard.P+280),y);
        double ratio=Ratio(Luminance(fill),Luminance(track));
        worst=Math.Min(worst,ratio);
        Check(Luminance(track)>Luminance(fill),"unplayed track is lighter");
        Check(ratio>=3,"rendered progress contrast "+ratio+" at "+card.Scale+" light "+card.Light+" fill "+fill+" track "+track);
    }
    static void Colours(){
        foreach(var c in new[]{Color.Gray,Color.Snow,Color.Black,Color.Transparent}){
            using(var t=new Track("Neutral","",Solid(c)))
                Check(t.Accent.ToArgb()==Color.White.ToArgb(),"neutral fallback");
        }
        using(var t=new Track("No artwork"))Check(t.Accent.ToArgb()==Color.White.ToArgb(),"no art");
        var art=Solid(Color.White);
        using(var g=Graphics.FromImage(art)){
            g.FillRectangle(Brushes.Red,10,10,105,170);
            g.FillRectangle(Brushes.Cyan,115,10,65,170);
        }
        using(var t=new Track("Split","",art)){
            Check(t.Accent.R>220 && t.Accent.G<60 && t.Accent.B<60,"dominant hue");
        }
        foreach(bool light in new[]{false,true})
        foreach(var c in new[]{Color.Red,Color.Blue,Color.Indigo,Color.Cyan,Color.White,Color.Orange,Color.Magenta}){
            var rail=MusicCard.Rail(light);
            for(int i=0;i<=10;i++){
                var fill=MusicCard.Fill(c,rail,i/10f,light,light?.37:.12);
                Check(Luminance(fill)<Luminance(rail),"played part stays darker");
                Check(Ratio(Luminance(fill),Luminance(rail))>=3.3,"fill contrast");
            }
        }
    }
    static double Ratio(double a,double b){return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);}
    static void Sources(TypeKit fonts){
        var ids=new[]{"SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify","chrome.exe",
            "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App","VideoLAN.VLC","Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic"};
        var names=new[]{"Spotify","Chrome","Apple Music","VLC","Media Player"};
        var icons=new[]{SourceGlyph.Music,SourceGlyph.Browser,SourceGlyph.Music,SourceGlyph.Video,SourceGlyph.Local};
        var badge=new SourceBadge();
        Check(MediaSource.Resolve("").Glyph==SourceGlyph.Generic,"unknown session");
        for(int i=0;i<ids.Length;i++){
            var next=MediaSource.Resolve(ids[i]);
            Check(next.Name==names[i] && next.Glyph==icons[i],"app detection "+names[i]);
            badge.Set(next,i*300,true);
            badge.Advance(i*300+35,true);
            Check(badge.Active && badge.Opacity>0 && badge.Opacity<1,"fade");
            badge.Advance(i*300+260,true);
            Check(!badge.Active && badge.Opacity==1 && badge.Visible.Name==names[i],"fade complete");
        }
        badge.Set(MediaSource.Resolve(ids[0]),1700,true);badge.Advance(1725,true);
        badge.Set(MediaSource.Resolve(ids[1]),1725,true);badge.Advance(2050,true);
        Check(badge.Visible.Name=="Chrome" && !badge.Active,"retarget source");
        badge.Set(null,2100,false);Check(!badge.Active && badge.Visible==null,"reduced motion");
        int cases=0;
        double worstGlass=Double.MaxValue;
        var screen=new Rectangle(0,0,1280,720);
        var s=new Playback{Duration=240,Playing=true,Seek=true,Toggle=true,Next=true,Previous=true};
        var colours=new[]{Color.Orange,Color.DeepSkyBlue,Color.DeepPink,Color.Indigo,Color.LimeGreen};
        foreach(int percent in new[]{75,100,150})
        foreach(int mode in new[]{0,1,2})
        foreach(int wallpaper in new[]{0,1,2})
        using(var frost=new Frost())
        using(var view=new MusicCard())
        using(var face=new Face(fonts,percent/100f))
        using(var card=new GlassCard(fonts,percent/100f,MusicCard.Width,MusicCard.Height)){
            var style=new GlassStyle(mode==1,60,percent,mode==0);
            frost.SetTestScreen(screen,Wallpaper(wallpaper));
            var data=Settings.Sample();
            var c=data.Current();c.kind="late";c.title="Summer break";c.label="Late July 2029";
            long now=Countdown.Now;c.target=now+Countdown.Day*947;
            var origin=new Point(24,24);
            face.Glass(frost,screen,origin,c,style);
            face.Draw(data,now,false);
            for(int source=0;source<ids.Length;source++){
                view.Set(new Track("Night Train","The Sundials",Solid(colours[source]),"Side A"),1,0,false);
                view.Source.Set(MediaSource.Resolve(ids[source]),0,false);
                card.RenderGlass(frost,screen,origin,view.Tint(0),style);
                Check(view.Source.ShowName(card)==(percent!=75),"badge scale");
                var ui=new MusicInteraction();
                for(int phase=0;phase<4;phase++){
                    bool paused=phase==3;
                    ui.Update(0,false,phase!=0,paused,phase==0?-1:1,phase==2?1:-1);
                    view.Draw(card,0,s,.5,paused?0:1,ui,-1,-1,.5);
                    CheckRail(card,view);
                    int y=card.Px(view.RailY+GlassCard.P);
                    int veil=paused?MusicCard.Veil(card.Light):0;
                    for(int x=card.Px(GlassCard.P+view.Left+6);x<card.Px(GlassCard.P+view.Left+(MusicCard.Right-view.Left)*.44f);x++){
                        var bg=card.Back.GetPixel(x,y);
                        bg=Color.FromArgb(Blend(bg.R,0,veil),Blend(bg.G,0,veil),Blend(bg.B,0,veil));
                        var fg=card.Frame.GetPixel(x,y);
                        double ratio=Ratio(Luminance(bg),Luminance(fg));
                        // When a dark fill needs a keyline, require the actual
                        // rendered edge to contrast with both adjacent colours.
                        if(!card.Light && ratio<3){
                            for(int j=y-1;j>=y-card.Px(5)-1;j--){
                                double edge=Luminance(card.Frame.GetPixel(x,j));
                                ratio=Math.Max(ratio,Math.Min(Ratio(edge,Luminance(bg)),Ratio(edge,Luminance(fg))));
                            }
                        }
                        worstGlass=Math.Min(worstGlass,ratio);
                        Check(ratio>=3,"glass contrast "+ratio+" "+percent+" "+names[source]+" light="+card.Light+" phase="+phase+" x="+x+" fill="+fg+" background="+bg);
                    }
                    int control=card.Px(GlassCard.P+view.ButtonX(1)+11);
                    int mid=card.Px(GlassCard.P+view.ButtonY);
                    Check(card.Content.GetPixel(control,mid).A==veil,"no button disc");
                }
                cases++;
            }
            for(int x=0;x<card.Px(40);x+=2)for(int y=0;y<card.Px(40);y+=2)
                Check(face.Back.GetPixel(x,y).A==card.Back.GetPixel(x,y).A,"shared silhouette");
            c.detail=true;face.Draw(data,now,false);
        }
        Console.WriteLine("{0} synthetic source and theme cases, lowest progress boundary/glass {1:F3}:1.",cases,worstGlass);
    }
    static void Samples(TypeKit fonts){
        var screen=new Rectangle(0,0,1280,720);
        using(var image=new Bitmap(1424,1080))
        using(var sheet=Graphics.FromImage(image)){
            sheet.Clear(Color.FromArgb(112,122,142));
            for(int row=0;row<3;row++)
            using(var frost=new Frost())
            using(var view=new MusicCard())
            using(var card=new GlassCard(fonts,2,MusicCard.Width,MusicCard.Height)){
                frost.SetTestScreen(screen,Wallpaper(row));
                var art=Solid(row==2?Color.DimGray:Color.FromArgb(19,17,32));
                using(var g=Graphics.FromImage(art)){
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillEllipse(row==2?Brushes.LightGray:row==1?Brushes.DeepPink:Brushes.DarkOrange,28,28,136,136);
                    g.FillEllipse(Brushes.Black,70,70,52,52);
                }
                view.Source.Set(MediaSource.Resolve(new[]{"Spotify.exe","AppleInc.AppleMusicWin_x!App","firefox.exe"}[row]),0,false);
                view.Set(new Track("Night Train","The Sundials",art,row==2?"":"Side A"),1,0,false);
                view.LabelEnabled=true;
                view.RecordLabel=row==0?"Boys Don't Cry":row==1?"Example Independent Recording Company and Friends":"";
                card.RenderGlass(frost,screen,new Point(70,70),view.Tint(0),new GlassStyle(row==1,60,100,true));
                var s=new Playback{Duration=237,Seek=true,Next=true,Previous=true,Toggle=true,Playing=row!=1};
                for(int col=0;col<2;col++){
                    var ui=new MusicInteraction();
                    ui.Update(0,false,col==1,!s.Playing,col==1?1:-1,row==2 && col==1?1:-1);
                    view.Draw(card,0,s,.43,s.Playing?1:0,ui,-1,0,.43);
                    CheckRail(card,view);
                    sheet.DrawImageUnscaled(card.Frame,712*col,360*row);
                }
            }
            image.Save("music-states.png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void MultiSource(TypeKit fonts){
        var player=MediaSource.Resolve("Spotify.exe");var firefox=MediaSource.Resolve("308046B0AF4A39CB");
        Check(PlayerWindow.Program("Spotify.exe",player)=="spotify" && PlayerWindow.Program("308046B0AF4A39CB",firefox)=="firefox" &&
            PlayerWindow.Program(@"C:\Apps\Tunes.exe",MediaSource.Resolve("Tunes.exe"))=="Tunes","player programs");
        Check(PlayerWindow.Rank("Spotify.exe","spotify",null,null,"Spotify","Artist - Song","Song")>0 &&
            PlayerWindow.Rank("Spotify.exe","spotify",null,null,"notepad","Song","Song")==0 &&
            PlayerWindow.Rank("Chrome","chrome",null,null,"chrome","Song - YouTube","Song")>PlayerWindow.Rank("Chrome","chrome","Chrome",null,"chrome","Mail","Song"),"player windows");
        using(var spotify=new Channel{Source=MediaSource.Resolve("Spotify.exe")})
        using(var browser=new Channel{Source=MediaSource.Resolve("chrome.exe")})
        using(var other=new Channel{Source=MediaSource.Resolve("chrome.exe")}){
            var s=new Selection();
            spotify.Update(new Playback{Playing=true},0);
            s.Pages.Add(spotify);s.Decide(0);
            s.Pages.Add(browser);browser.Update(new Playback{Playing=true},100);
            Check(s.Decide(1099)==1 && s.Current==spotify,"debounce");
            browser.Update(new Playback(),1099);
            Check(s.Decide(1101)==0 && s.Current==spotify,"short playback ignored");
            browser.Update(new Playback{Playing=true},2000);
            s.Decide(3000);Check(s.Current==browser,"auto follow");
            s.Pick(-1,3100);
            Check(s.Decide(13099)==1 && s.Current==spotify,"manual hold");
            s.Decide(13100);Check(s.Current==browser,"follow resumes");
            s.Manual=true;
            browser.Update(new Playback(),13200);s.Decide(15000);
            Check(s.Current==browser && spotify.State.Playing,"paused page preserved in manual");
            s.Pages.Add(other);s.Remove(browser);
            Check(s.Current==other && s.Pages.Count==2,"same app separate session and close");
            s.Manual=false;s.Decide(16000);
            Check(s.Current==spotify,"playing page restored");
            s.Remove(spotify);s.Remove(other);
            Check(s.Index==-1 && s.Pages.Count==0,"last page closed");
        }
        Check(Pager.Hit(1,0,268,130,1)<0 && Pager.Hit(2,0,309,130,1)==5 &&
              Pager.Hit(7,3,268,130,1)==13 && Pager.Hit(2,0,27,130,.75f,68)==4,"page hit regions");
        foreach(string slug in "spotify applemusic youtubemusic youtube vlcmediaplayer googlechrome firefox microsoftedge brave".Split(' ')){
            foreach(string ext in new[]{".png"})
                using(var stream=typeof(MusicCard).Assembly.GetManifestResourceStream("source."+slug+ext))
                    Check(stream!=null && stream.Length>100,"bundled "+slug+ext);
        }
        var screen=new Rectangle(0,0,1280,720);
        foreach(int percent in new[]{75,100,150})
        foreach(int theme in new[]{0,1,2})
        foreach(int wallpaper in new[]{0,1,2})
        using(var frost=new Frost())
        using(var view=new MusicCard())
        using(var card=new GlassCard(fonts,percent/100f,MusicCard.Width,MusicCard.Height)){
            frost.SetTestScreen(screen,Wallpaper(wallpaper));
            var style=new GlassStyle(theme==1,60,percent,theme==0);
            var ui=new MusicInteraction();
            ui.Update(0,false,true,false,-1,-1);
            view.PageCount=3;view.Index=1;view.LabelEnabled=true;
            view.Source.Set(MediaSource.Resolve("Firefox.exe"),0,false);
            string longText=new string('M',65);
            view.Set(new Track(longText,longText,Solid(Color.Orange),longText),1,0,false);
            view.RecordLabel="Example Independent Recording Company and Friends";
            card.RenderGlass(frost,screen,new Point(40,40),view.Tint(0),style);
            var p=new Playback{Playing=true,Seek=true,Previous=true,Toggle=true,Next=true,Duration=220};
            Check(!view.Draw(card,0,p,.5,1,ui,-1,0,.5),"marquee sleeps");
            Check(view.Draw(card,1600,p,.5,1,ui,-1,1600,.5),"marquee starts");
            Check(!view.Draw(card,1700,p,.5,1,ui,-1,-1,.5),"reduced motion");
            if(percent==150 && theme==0 && wallpaper==2)card.Frame.Save("music-pages.png",System.Drawing.Imaging.ImageFormat.Png);
            view.Set(new Track("Second","Artist",Solid(Color.SlateBlue),"Album"),1,1800,true);
            view.Draw(card,2040,p,.5,1,ui,-1,-1,.5);
            view.Set(new Track("Back","Artist"),-1,2040,true);
            view.Draw(card,2140,p,.5,0,ui,-1,-1,.5);
            view.Finish(2800);Check(!view.Sliding && view.Buffered==1,"switch release");
        }
        Console.WriteLine("Session policy, 9 embedded marks, 27 expanded card combinations and reversals passed.");
    }
    static XElement Release(string date,string label){
        XNamespace n=RecordMatch.Ns;
        return new XElement(n+"release",new XElement(n+"title","Album"),new XElement(n+"date",date),
            new XElement(n+"status","Official"),
            new XElement(n+"artist-credit",new XElement(n+"name-credit",new XElement(n+"artist",new XElement(n+"name","Artist")))),
            new XElement(n+"medium-list",new XElement(n+"medium",new XElement(n+"track-list",
                new XElement(n+"track",new XElement(n+"recording",new XElement(n+"title","Song")),new XElement(n+"length","202000"))))),
            new XElement(n+"label-info-list",new XElement(n+"label-info",new XElement(n+"label",new XElement(n+"name",label)))));
    }
    internal static void Labels(){
        var original=Release("2016-08-20","Original");
        var reissue=Release("2022-12-17","Reissue");
        var q=new RecordQuery(new Track("Song","Artist",null,"Album"){Count=1},202);
        Check(RecordMatch.Choose(new[]{reissue,original},q)=="Original","earliest match");
        Check(RecordMatch.Choose(new[]{Release("2016","Different"),original},q)==null,"partial date ambiguity");
        Check(RecordMatch.Choose(new[]{Release("2016-08-20","Different"),original},q)==null,"edition conflict");
        Check(RecordMatch.Choose(new[]{Release("2000","[unknown]"),Release("2001","[no label]"),Release("2002","")},q)==null,"ignore placeholders");
        Check(RecordMatch.Choose(new[]{original},new RecordQuery(new Track("Song","Artist",null,"Album"),202))=="Original","duration only");
        Check(RecordMatch.Choose(new[]{original},new RecordQuery(new Track("Song","Artist",null,"Album"){Count=1},0))=="Original","track count only");
        foreach(var bad in new[]{new Track("Wrong","Artist",null,"Album"),new Track("Song","Artist",null,"Other"),
                                  new Track("Song","Other",null,"Album"),new Track("Song","Artist",null,"Album"){Count=2}})
            Check(RecordMatch.Choose(new[]{original},new RecordQuery(bad,202))==null,"no guessing");
        Check(RecordMatch.Choose(new[]{original},new RecordQuery(new Track("Song","Artist",null,"Album"),222))==null,"duration mismatch");
        Check(!q.Search.Contains("Song"),"track stays local");
        var guest=new Track("Song","Artist, Guest",null,"Album"){AlbumArtist="Artist"};
        var guestQuery=new RecordQuery(guest,202);
        Check(guestQuery.Search==q.Search && RecordMatch.Choose(new[]{original},guestQuery)=="Original","use explicit album credit");
        guest.AlbumArtist=null;
        Check(RecordMatch.Choose(new[]{original},new RecordQuery(guest,202))==null,"never infer an album artist");
        XNamespace n=RecordMatch.Ns;
        string first=Guid.NewGuid().ToString(),second=Guid.NewGuid().ToString();
        original.SetAttributeValue("id",first);reissue.SetAttributeValue("id",second);
        var search=new XDocument(new XElement(n+"metadata",new XElement(n+"release-list",new XAttribute("count",2),reissue,original)));
        Check(LabelLookup.Temporary(System.Net.WebExceptionStatus.ProtocolError,503) &&
            LabelLookup.Temporary(System.Net.WebExceptionStatus.ProtocolError,429) &&
            !LabelLookup.Temporary(System.Net.WebExceptionStatus.ProtocolError,404) &&
            !LabelLookup.Temporary(System.Net.WebExceptionStatus.TrustFailure,0) &&
            LabelLookup.Backoff("12")==12000 && LabelLookup.Backoff(null)>=5000,"transient failures and server backoff");
        string displayed=null;
        using(var spotify=new Channel{Source=MediaSource.Resolve("Spotify.exe"),Song=new Track("Song","Artist",null,"Album"),
            State=new Playback{Playing=true,Duration=202}})
        using(var ready=new System.Threading.ManualResetEventSlim())
        using(var lookup=new LabelLookup(delegate(string label){displayed=label;if(label!=null)ready.Set();},
            delegate(string url,System.Threading.CancellationToken token){
                return url==q.Search?search:new XDocument(new XElement(n+"metadata",url.Contains(first)?original:reissue));
            })){
            var watch=System.Diagnostics.Stopwatch.StartNew();
            lookup.Update(true,spotify);
            while(!ready.IsSet && watch.ElapsedMilliseconds<7000){
                System.Windows.Forms.Application.DoEvents();
                ready.Wait(20);
            }
            Check(ready.IsSet && watch.ElapsedMilliseconds>=3900 && displayed=="Original","Spotify desktop duration-only delayed label");
            lookup.Update(false,spotify);
            Check(displayed==null,"clear visible label on opt out");
        }
        int calls=0;
        using(var service=new LabelLookup(delegate{},delegate(string url,System.Threading.CancellationToken token){
            calls++;
            if(url==q.Search)return search;
            return new XDocument(new XElement(n+"metadata",url.Contains(first)?original:reissue));
        })){
            var batch=service.Load(q,System.Threading.CancellationToken.None);
            Check(calls==3 && RecordMatch.Choose(batch,q)=="Original","release lookup pipeline");
            search.Root.Element(n+"release-list").SetAttributeValue("count",3);
            Check(service.Load(q,System.Threading.CancellationToken.None).Count==0,"ignore incomplete release list");
        }
        var co=Release("2016-08-20","Label B");
        co.Element(n+"label-info-list").Add(Release("2016-08-20","Label A").Descendants(n+"label-info").Single());
        Check(RecordMatch.Choose(new[]{co,reissue},q)=="Label A / Label B","preserve both labels on one edition");
        Check(RecordMatch.Choose(new[]{co,original},q)==null,"same-day credit sets disagree");
        var apostrophe=Release("2020","Name");
        apostrophe.Descendants(n+"recording").Single().Element(n+"title").Value="Don\u2019t";
        Check(RecordMatch.Choose(new[]{apostrophe},new RecordQuery(new Track("Don't","Artist",null,"Album"),202))=="Name","smart apostrophes");
        Check(RecordMatch.Choose(new[]{apostrophe},new RecordQuery(new Track("Don't (Live)","Artist",null,"Album"),202))==null,"preserve qualifiers");
        var group=Guid.NewGuid().ToString();
        var editions=Enumerable.Range(0,15).Select(i=>{
            var item=Release(i==14?"1999":"2010",i==14?"Original":"Reissue");
            item.SetAttributeValue("id",Guid.NewGuid());
            item.Add(new XElement(n+"release-group",new XAttribute("id",group)));
            return item;
        }).ToList();
        int pages=0;
        bool overlap=false;
        using(var lookup=new LabelLookup(delegate{},delegate(string path,System.Threading.CancellationToken token){
            bool searching=path==q.Search;
            bool secondPage=path.Contains("&offset=9");
            if(!searching){
                Check(path.Contains("release-group="+group) && path.Contains("recordings") && path.Contains("labels"),"browse grouped releases");
                pages++;
            }
            int start=secondPage?9:0;
            return new XDocument(new XElement(n+"metadata",new XElement(n+"release-list",new XAttribute("count",15),
                new XAttribute("offset",start),editions.Skip(overlap && secondPage?0:start).Take(searching?15:secondPage?6:9))));
        })){
            var batch=lookup.Load(q,System.Threading.CancellationToken.None);
            Check(batch.Count==15 && pages==2 && RecordMatch.Choose(batch,q)=="Original","original on short second page");
            overlap=true;
            Check(lookup.Load(q,System.Threading.CancellationToken.None).Count==0,"discard overlapping pages");
        }
        int requests=0;
        using(var c=new Channel{Source=MediaSource.Resolve("Spotify.exe"),State=new Playback{Playing=true,Duration=202}})
        using(var lookup=new LabelLookup(delegate(string result){Check(result==null,"stale label");},
            delegate{requests++;throw new System.Net.WebException();})){
            for(int i=0;i<100;i++){
                c.Song.Dispose();c.Song=new Track("Song "+i,"Artist",null,"Album");
                lookup.Update(true,c);
            }
            lookup.Update(false,c);
            Check(requests==0,"skip cancellation and opt out");
            bool offline=false;
            try{lookup.Load(q,System.Threading.CancellationToken.None);}catch(System.Net.WebException){offline=true;}
            Check(offline && requests==1,"offline transport");
        }
        Console.WriteLine("Release matching, edition conflicts, placeholders, offline transport and rapid skip cancellation passed.");
    }
    internal static void FooterTests(TypeKit fonts){
        var late=new FooterRotation();
        late.Update(0,true,false,true,true,false,0,0);
        late.Update(18000,true,true,true,true,false,6000,18000,15000);
        Check(!late.Label && late.Delay==3000 && late.Start==15000,"late lookup during second marquee pass");
        foreach(float scale in new[]{.75f,1f,1.5f}){
            using(var view=new MusicCard())
            using(var card=new GlassCard(fonts,scale,MusicCard.Width,MusicCard.Height)){
                var state=new Playback{Playing=true,Duration=240,Toggle=true};
                var ui=new MusicInteraction();
                view.LabelEnabled=true;view.PageCount=2;
                view.Set(new Track("Song","Artist",Solid(Color.Orange),"Album name"),1,0,false);
                card.RenderGlass(null,Rectangle.Empty,Point.Empty,view.Tint(0),GlassStyle.Default);
                Func<double,bool> draw=ms=>view.Draw(card,ms,state,.5,1,ui,-1,ms,.5);
                var rot=view.Rotation;
                Check(!draw(0) && !draw(2300) && !rot.Label && rot.Delay==0,"album only");
                view.RecordLabel="Label name";
                Check(!draw(3000) && rot.Delay==1000,"late credit");
                view.FooterHover=true;
                Check(!draw(4050) && !rot.Label && rot.Delay==0,"hover hold");
                view.FooterHover=false;
                Check(draw(4100) && rot.Rolling && rot.Label,"roll begins");
                draw(4170);
                Check(Math.Abs(rot.Position-VerticalRoll.At(70))<.00001,"shared roll");
                if(scale==1.5f)card.Frame.Save("footer-roll.png",System.Drawing.Imaging.ImageFormat.Png);
                Check(!draw(4500) && rot.Label && !rot.Rolling,"finish");
                Check(draw(8100) && !rot.Label,"reverse content after four seconds");
                draw(8600);state.Playing=false;
                Check(!draw(20000) && rot.Delay==0,"paused sleeps");
                state.Playing=true;view.Reduced=true;
                Check(!draw(22000) && !rot.Label && rot.Delay==0,"reduced album");
                view.FooterHover=true;
                Check(!draw(23000) && rot.Label && rot.Delay==0,"reduced hover label");
                view.FooterHover=false;view.Reduced=false;
                view.LabelEnabled=false;
                Check(!draw(24000) && !rot.Label && rot.Delay==0,"disabled album only");
                view.LabelEnabled=true;
                var longName=new string('M',80);
                view.Set(new Track("New","Artist",null,longName),1,25000,false);
                Check(view.RecordLabel==null,"clear stale label");
                view.RecordLabel=longName;
                draw(25000);Check(draw(30000) && !rot.Label && !rot.Rolling,"long album held");
                Check(draw(75000) && rot.Rolling && rot.Label,"long album complete");
                Check(draw(80000) && rot.Label && !rot.Rolling,"long label held");
                for(int i=0;i<25;i++){
                    view.Set(new Track("Skip "+i,"Artist",null,"New album"),1,81000+i*50,true);
                    draw(81000+i*50);
                    Check(!rot.Rolling && !rot.Label && view.RecordLabel==null,"skip reset");
                }
                view.Finish(83000);draw(83000);
                view.RecordLabel="Late arrival";
                Check(draw(90000) && rot.Label,"late label after full album dwell");
                view.Sleep();Check(!rot.Rolling && rot.Delay==0,"hidden sleeps");
                view.Set(new Track("Only label","Artist"),1,91000,false);
                view.RecordLabel="Only label";Check(!draw(91000) && rot.Label && rot.Delay==0,"label only");
                view.Set(new Track(),1,92000,false);Check(!draw(92000) && rot.Delay==0,"empty sleeps");
            }
        }
        Console.WriteLine("Footer timing, roll, idle, pause, hover, long credits, rapid skips and missing metadata passed at 75/100/150%.");
    }
    internal static void MusicStyle(TypeKit fonts){
        Check(fonts.GetStyle(WidgetKit.Caption,FontStyle.Italic).Italic,"italic label font");
        Colours();Samples(fonts);Sources(fonts);
        using(var frost=new Frost())
        using(var view=new MusicCard())
        using(var card=new GlassCard(fonts,1,MusicCard.Width,MusicCard.Height)){
            var screen=new Rectangle(0,0,1280,720);
            frost.SetTestScreen(screen,Wallpaper(1));
            view.Set(new Track("Song","Artist",null,"Album"),1,0,false);
            card.RenderGlass(frost,screen,new Point(40,40),view.Tint(0),new GlassStyle(true,60,100,false));
            var ui=new MusicInteraction();
            var state=new Playback{Playing=true,Duration=200};
            view.PageCount=2;view.LabelEnabled=true;
            view.Set(new Track("Song","Artist"),1,0,false);
            view.RecordLabel="Example Independent Recording Company and Friends";
            Check(!view.Draw(card,6400,state,.5,1,ui,-1,6400,.5),"late label starts still");
            Check(!view.Draw(card,7850,state,.5,1,ui,-1,7850,.5),"label holds for 1.5 seconds");
            Check(view.Draw(card,8100,state,.5,1,ui,-1,8100,.5),"label alone scrolls");
            Check(!view.Draw(card,8200,state,.5,1,ui,-1,-1,.5),"label respects reduced motion");
            view.RecordLabel="Short";
            Check(!view.Draw(card,8300,state,.5,1,ui,-1,8300,.5) &&
                  !view.Draw(card,10000,state,.5,1,ui,-1,10000,.5),"short label sleeps");
        }
        Console.WriteLine("Music styling passed. Lowest measured played/unplayed contrast {0:F3}:1.",worst);
    }
    public static void Run(TypeKit fonts){
        Labels();MultiSource(fonts);
        Interaction();MusicStyle(fonts);
        using(var frost=new Frost())
        using(var w=new MusicWindow(fonts,frost,delegate{},delegate{},delegate{}){synthetic=true})
            w.CheckScrubbing();
        var state=new Playback{Start=10,Position=40,Duration=60,Min=15,Max=67,Seek=true,Next=true,Toggle=true};
        Check(state.Fraction==.5 && state.Ticks(.5)==TimeSpan.FromSeconds(40).Ticks,"timeline");
        Check(state.Ticks(0)==TimeSpan.FromSeconds(15).Ticks && state.Ticks(1)==TimeSpan.FromSeconds(67).Ticks,"seek limits");
        using(var view=new MusicCard()){
            Check(view.Current.Title=="Nothing playing","empty state");
            view.Set(new Track("A"),1,0,true);
            Check(view.Offset(360)>.8 && view.Offset(600)<=1,"glides to rest");
            view.Finish(PageMotion.Duration);
            view.Set(new Track("B"),-1,600,true);
            Check(view.Offset(700)<0,"previous");
            double before=view.Offset(800);
            view.Set(new Track("C"),1,800,true);
            Check(Math.Abs(view.Offset(800)-before)<.0001,"retarget");
            view.Set(new Track("D"),1,900,false);
            Check(!view.Sliding && view.Current.Title=="D","reduced motion");
            for(int i=0;i<100;i++){
                view.Set(new Track("Skip "+i),1,1000+i*120,true);
                Check(view.Buffered<=8,"bounded artwork");
            }
            view.Finish(14000);
            Check(view.Buffered==1 && view.Current.Title=="Skip 99","release artwork");
        }
        var screen=new Rectangle(0,0,1280,720);
        int count=0;
        foreach(int percent in new[]{75,100,150})
        foreach(int mode in new[]{0,1,2})
        foreach(int wallpaper in new[]{0,1,2})
        foreach(bool white in new[]{false,true})
        using(var frost=new Frost())
        using(var view=new MusicCard())
        using(var card=new GlassCard(fonts,percent/100f,MusicCard.Width,MusicCard.Height)){
            frost.SetTestScreen(screen,Wallpaper(wallpaper));
            var style=new GlassStyle(mode==1,60,percent,mode==0);
            var art=white?Color.Ivory:Color.MidnightBlue;
            view.Set(new Track("A long title that should extend well past the right edge of this card","Artist",Solid(art),"Album"),1,0,false);
            card.RenderGlass(frost,screen,new Point(70,70),view.Tint(0),style);
            if(mode!=0 || wallpaper!=2)Check(card.Light==(mode==0?wallpaper==1:mode==1),"appearance");
            Readability(card,false);Readability(card,true);
            var ui=new MusicInteraction();
            view.Draw(card,0,state,.5,1,ui,-1,0,.5);
            CheckRail(card,view);
            using(var rest=(Bitmap)card.Frame.Clone()){
                ui.Update(0,false,true,false,0,-1);
                view.Draw(card,0,state,.5,1,ui,-1,0,.5);
                CheckRail(card,view);
                for(int x=20;x<314;x+=3)for(int y=18;y<57;y+=3){
                    int px=card.Px(x+10),py=card.Px(y+10);
                    Check(rest.GetPixel(px,py)==card.Frame.GetPixel(px,py),"stable hover layout");
                }
            }
            state.Playing=true;
            Check(view.Draw(card,2000,state,.5,1,ui,1,2000,.5),"scroll");
            state.Playing=false;
            var cover=card.Frame.GetPixel(card.Px(74),card.Px(74));
            Check(Math.Abs(cover.R-art.R)<3,"cover");
            ui.Update(0,false,false,true,-1,-1);
            view.Draw(card,0,state,.5,0,ui,-1,-1,.5);
            CheckRail(card,view);
            Check(card.Frame.GetPixel(card.Px(74),card.Px(74)).B<cover.B,"paused dim");
            view.Set(new Track("No art","Artist"),1,0,false);
            ui.Update(0,false,true,false,1,1);
            view.Draw(card,0,state,.5,0,ui,1,-1,.5);
            count++;
        }
        Console.WriteLine("Music checks passed for {0} combinations. Lowest measured progress contrast {1:F3}:1.",count,worst);
    }
}

// Only compiled into the verification harness. No real sessions or profile.
namespace Glasshouse.Music {
    sealed partial class MusicWindow {
        internal bool synthetic;
        internal int presentations;
        static void Pump(int ms){
            var watch=System.Diagnostics.Stopwatch.StartNew();
            while(watch.ElapsedMilliseconds<ms){System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(4);}
        }
        static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
        internal void CheckAppearance(bool bright){
            var size=card.Frame.Size;
            var p=Preferences.Default;
            using(var c=new Channel{Source=MediaSource.Resolve("Spotify.exe"),Song=new Track("Dawn","Artist",null,"Album")}){
                for(int stateIndex=0;stateIndex<3;stateIndex++){
                    c.State=new Playback{Playing=stateIndex==0,Duration=192,Position=33,Toggle=true};
                    if(stateIndex==2)ShowPage(null,0,-1,1,true);
                    else ShowPage(c,1,0,1,true);
                    content.Settle();
                    foreach(var mode in new[]{new GlassStyle(true,60),new GlassStyle(false,60),new GlassStyle(false,60,100,true)}){
                        p.Style=mode;RefreshView(p);
                        Require(fill.Active==Desktop.Animations,"appearance start");
                        Require(card.Light==(mode.Auto?bright:mode.Light),"wallpaper appearance");
                        Require(card.Frame.Size==size,"constant window size");
                        if(fill.Active){
                            using(var shot=(Bitmap)card.Frame.Clone()){
                                fill.PaintAt(shot,.5);
                                int y=card.Light?shot.Height*4/5:shot.Height/5;
                                Require(shot.GetPixel(shot.Width/2,y)==card.Frame.GetPixel(shot.Width/2,y),"resolved fill side");
                            }
                        }
                    }
                }
                Pump(630);
                Require(!fill.Active && !second.Enabled,"frost settles");
                int prior=presentations;Pump(220);Require(prior==presentations,"empty idle");
                if(!bright)return;
                bool reduced=Desktop.Reduced;
                try{
                    Desktop.Reduced=true;p.Reduced=true;p.Style=GlassStyle.Default;RefreshView(p);
                    Require(!fill.Active && !card.Light,"instant theme");
                }finally{Desktop.Reduced=reduced;}
                p=Preferences.Default;RefreshView(p);Pump(600);
                Require(!p.HideEmpty && !emptyDelay.Enabled && opacity==255,"default visible");
                p.HideEmpty=true;RefreshView(p);
                Pump(4500);
                Require(opacity==255 && emptyDelay.Enabled,"hide grace");
                Pump(1050);Require(hideDue && opacity==0 && !emptyDelay.Enabled,"auto hide");
                prior=presentations;Pump(150);Require(prior==presentations,"hidden idle");
                c.State=new Playback{Playing=true,Duration=250,Toggle=true};
                ShowPage(c,1,0,1,true);
                Pump(460);Require(opacity==255 && !hideDue,"resume");
                c.State=new Playback{Playing=false,Duration=250,Toggle=true};
                ShowPage(c,1,0,1,false);
                Require(!emptyDelay.Enabled && opacity==255,"pause stays visible");
                for(int i=0;i<3;i++){
                    int zoom=new[]{75,100,150}[i];
                    p.Style=new GlassStyle(false,60,zoom);RefreshView(p);
                    var rect=SourceBounds;
                    Require(rect.Width>=28 && Hit(new Point(rect.Left+1,rect.Top+1))==MusicCard.SourceControl,"source target");
                    OnMouseEnter(EventArgs.Empty);
                    OnMouseMove(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None,0,card.Px(80),card.Px(60),0));
                    Pump(220);Require(content.Source.Reveal==0,"body hover");
                    OnMouseMove(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None,0,rect.Left+4,rect.Top+5,0));
                    Pump(70);Require(content.Source.Reveal==0,"source delay");
                    Pump(430);Require(content.Source.Reveal==(i==0?0:1),"source reveal");
                    OnMouseLeave(EventArgs.Empty);Pump(285);Require(content.Source.Reveal==0,"source reversal");
                    focus=2;var msg=new System.Windows.Forms.Message();
                    ProcessCmdKey(ref msg,System.Windows.Forms.Keys.Tab);Pump(280);
                    var child=AccessibilityObject.GetChild(0);
                    Require(SourceFocus && child.Name.Contains("Spotify") && child.Bounds.Width>=28 &&
                        (child.State&System.Windows.Forms.AccessibleStates.Focused)!=0,"source accessibility");
                    Require(content.Source.Reveal==(i==0?0:1),"keyboard reveal");
                    ProcessCmdKey(ref msg,System.Windows.Forms.Keys.Tab);Pump(285);
                    Require(!SourceFocus && content.Source.Reveal==0,"keyboard exit");
                }
                ShowMenu();Pump(265);
                p.Style=new GlassStyle(true,60,150);RefreshView(p);
                Require(menu!=null && menu.Frosting==Desktop.Animations,"menu frost");
                Pump(610);Require(menu!=null && !menu.Frosting,"menu settle");
                menu.Close();
                using(var panel=new GlassOptions(p,dpi,delegate{},fonts,frost)){
                    panel.Show();Pump(250);
                    panel.SetForTest(GlassStyle.Default);
                    Require(panel.Frosting==Desktop.Animations,"popup frost");
                    panel.SetForTest(Preferences.Default.Style);
                    Require(panel.Frosting==Desktop.Animations,"popup Auto frost");
                    Pump(630);Require(!panel.Frosting,"popup settles");
                    panel.Close();
                }
            }
        }
        internal void CheckPageBinding(){
            using(var a=new Channel{Source=MediaSource.Resolve("Spotify.exe"),Song=new Track("Identical","Artist",new Bitmap(15,15),"Album"),
                    State=new Playback{Playing=true,Position=12,Duration=60,Seek=true,Previous=true}})
            using(var b=new Channel{Source=MediaSource.Resolve("Chrome.exe"),Song=new Track("Identical","Artist",new Bitmap(15,15),"Album"),
                    State=new Playback{Position=34,Duration=120,Next=true}}){
                animate=false;
                a.Song.Art.SetPixel(0,0,Color.Red);b.Song.Art.SetPixel(0,0,Color.Blue);
                ShowPage(a,2,0,1,true);
                if(card.Height!=MusicCard.Height || !state.Playing || !state.Previous || !state.Seek ||
                   content.Source.Visible.Name!="Spotify" || content.Current.Art.GetPixel(0,0).R!=255)throw new Exception("Spotify page binding");
                BeginScrub(card.Px(GlassCard.P+content.Left));
                ShowPage(b,2,1,1,true);
                if(Scrubbing || state.Playing || state.Previous || !state.Next || content.Source.Visible.Name!="Chrome" ||
                   content.Current.Art.GetPixel(0,0).B!=255 || Math.Abs(progress-34/120.0)>.001 || interaction.Dim.Value!=1)
                    throw new Exception("Browser page binding");
                keyboard=true;
                OnMouseDown(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,
                    card.Px(GlassCard.P+content.ButtonX(1)),card.Px(GlassCard.P+content.ButtonY),0));
                if(keyboard || pressed!=1)throw new Exception("Mouse focus");
                pressed=-1;
                animate=true;ShowPage(a,1,0,1,true);
                if(!content.Sliding || card.Height!=MusicCard.Height || content.PageCount!=1)throw new Exception("Slide on removal");
                ShowPage(null,0,-1,1,true);
                if(content.Sliding || !content.Current.Empty || second.Enabled)throw new Exception("Closed final session");
            }
            Console.WriteLine("Identical titles across two players, art, transport binding, pause, scrub cancellation, focus and closure passed.");
        }
        internal void CheckScrubbing(){
            content.Set(new Track("Demo","Artist"),1,0,false);
            int steps=0;
            foreach(float scale in new[]{.75f,1f,1.5f}){
                if(card!=null)card.Dispose();
                card=new GlassCard(fonts,scale,MusicCard.Width,MusicCard.Height);
                card.RenderGlass(null,Rectangle.Empty,Point.Empty,Color.White,GlassStyle.Default);
                state=new Playback{Seek=true,Duration=192,Max=192,Position=24};
                int left=card.Px(content.Left+GlassCard.P),right=card.Px(MusicCard.Right+GlassCard.P);
                BeginScrub(left);
                for(int i=0;i<=96;i++){
                    int j=i<=48?i:96-i;
                    int x=left+(right-left)*j/48;
                    MoveScrub(x);
                    if(i==17)UpdateState(new Playback{Seek=true,Duration=192,Max=192,Position=1});
                    PaintFrame(false);
                    double expected=Math.Max(0,Math.Min(1,(x/(double)scale-GlassCard.P-content.Left)/(MusicCard.Right-content.Left)))*192;
                    int stamp=(int)Math.Floor(expected+.0001);
                    if(Math.Abs(progress-expected/192)>.00001 || content.ElapsedLabel!=MusicCard.Stamp(stamp) ||
                       content.RemainingLabel!="\u2212"+MusicCard.Stamp(192-stamp))
                        throw new InvalidOperationException("Scrub thumb and label mismatch at "+i);
                    int at=card.Px(content.RailY+GlassCard.P);
                    var tip=card.Frame.GetPixel(x,at);
                    if(tip.R<225 || tip.G<225 || tip.B<225)
                        throw new InvalidOperationException("Scrub thumb missing at "+x);
                    steps++;
                }
                MoveScrub(right+200);PaintFrame(false);
                if(progress!=1)throw new InvalidOperationException("Scrub right clamp");
                CommitScrub(new Point(left-50,0));
                if(progress!=0 || Scrubbing)throw new InvalidOperationException("Scrub left release");
                BeginScrub(right);CancelScrub();
                if(Scrubbing || progress!=state.Fraction)throw new InvalidOperationException("Cancel preview");
                BeginScrub(right);
                UpdateState(new Playback{Duration=170,Position=15,Seek=false});
                if(Scrubbing)throw new InvalidOperationException("Lost seek capability");
            }
            Console.WriteLine("{0} forward and reverse scrub samples passed including paused timeline changes.",steps);
        }
        internal void AnimateForMeasurement(){
            // The hosted Windows desktop usually disables system animations.
            // Override only this synthetic form after collecting idle metrics.
            if(synthetic)animate=true;
        }
        internal void Simulate(bool playing,string name){
            var image=new Bitmap(192,192);
            using(var g=Graphics.FromImage(image))g.Clear(playing?Color.RoyalBlue:Color.Orange);
            UpdateState(new Playback{Duration=180,Position=30,Playing=playing,Toggle=true,Next=true,Previous=true});
            ChangeTrack(new Track(name,"Test artist",image),1);
        }
    }
}

sealed partial class Widget {
    internal void CycleInputChecks(){
        if(!testing)throw new InvalidOperationException();
        frost.TestPath=delegate{return "";};
        prefs=Preferences.Default;prefs.AutoCycle=true;state.items.Add(new Countdown{title="Second",target=Countdown.Now+3*Countdown.Day});
        Show();
        try{
            animateEnabled=true;
            hover=false;RestartCycle();
            VerifyMotion(cycleTimer.Enabled && cycleTimer.Interval>=179900,"cycle waits");
            using(var process=System.Diagnostics.Process.GetCurrentProcess())
            using(var paused=new MusicCard(delegate{throw new InvalidOperationException("Paused footer woke");}))
            using(var card=new GlassCard(fonts,1,MusicCard.Width,MusicCard.Height)){
                paused.Set(new Track("Song","Artist",null,"Album"),1,0,false);
                paused.LabelEnabled=true;paused.RecordLabel="Label";
                paused.Draw(card,0,new Playback{Playing=false},.5,0,new MusicInteraction(),-1,0,.5);
                System.Windows.Forms.Application.DoEvents();
                var before=process.TotalProcessorTime;
                var watch=System.Diagnostics.Stopwatch.StartNew();
                int frames=Frames;
                while(watch.ElapsedMilliseconds<8000){
                    MsgWaitForMultipleObjectsEx(0,IntPtr.Zero,(uint)Math.Max(1,8000-watch.ElapsedMilliseconds),0x4ff,4);
                    System.Windows.Forms.Application.DoEvents();
                }
                double cpu=(process.TotalProcessorTime-before).TotalMilliseconds*100/watch.Elapsed.TotalMilliseconds;
                Console.WriteLine("Idle cycle and paused footer: {0} extra frames and {1:F3}% of one CPU core in {2:F1} seconds.",Frames-frames,cpu,watch.Elapsed.TotalSeconds);
                VerifyMotion(Frames==frames && cycleTimer.Enabled,"idle timer sleeps");
            }
            cycleTimer.Stop();AdvanceCycle(true,true);
            VerifyMotion(state.index==0 && !pages.Active && cycleTimer.Enabled,"fullscreen skipped");
            cycleTimer.Stop();AdvanceCycle(true,false);
            VerifyMotion(state.index==1 && pages.Active && cycleTimer.Interval<=30000,"slide started");
            OnMouseEnter(EventArgs.Empty);
            VerifyMotion(pages.Active && !cycleTimer.Enabled,"hover preserves slide");
            OnMouseLeave(EventArgs.Empty);
            VerifyMotion(cycleTimer.Enabled && cycleTimer.Interval>=179900,"hover reset");
            StopAnimation();
            var e=new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None,0,4,4,120);
            cycle.Advanced(prefs,Clock,state.index);
            OnMouseWheel(e);
            VerifyMotion(cycleTimer.Interval>=179900,"wheel reset");
            OnMouseDown(e);VerifyMotion(!cycleTimer.Enabled,"mouse down pauses");
            OnMouseUp(e);VerifyMotion(cycleTimer.Enabled && cycleTimer.Interval>=179900,"click reset");
            var clockChange=System.Windows.Forms.Message.Create(Handle,0x1e,IntPtr.Zero,IntPtr.Zero);
            double due=cycle.Due;
            WndProc(ref clockChange);
            VerifyMotion(cycle.Due==due && cycleTimer.Enabled,"WM_TIMECHANGE preserves monotonic deadline");
            var message=new System.Windows.Forms.Message();
            ProcessCmdKey(ref message,System.Windows.Forms.Keys.Right);
            VerifyMotion(state.index==0 && cycleTimer.Interval>=179900,"keyboard reset");
            StopAnimation();
            dragProbe=delegate{return new Point(Left+2,Top+2);};
            BeginMove(Point.Empty);
            RenderMove(new Point(Left+1,Top+1));
            VerifyMotion(!cycleTimer.Enabled && dragging,"drag suspension");
            EndMove();dragProbe=null;
            VerifyMotion(!dragging && cycleTimer.Enabled && cycleTimer.Interval>=179900,"drag release");
            foreach(int size in new[]{75,150,100}){
                ChangeGlass(new GlassStyle(false,60,size,true));
                VerifyMotion(cycleTimer.Enabled && cycleTimer.Interval>=179900 && state.index==0,"resize");
            }
            MakeMenu();
            VerifyMotion(commands[4].Title=="Auto cycle" && commands[4].Value()=="Every 30s" && commands[4].Items()[0].Checked,"cycle menu");
            using(menu=new GlassMenu(commands,fonts,frost,1,glassStyle)){
                RestartCycle();VerifyMotion(!cycleTimer.Enabled,"menu suspension");
            }
            menu=null;RestartCycle();
            prefs.PinUrgent=true;state.Current().target=Countdown.Now+Countdown.Day/2;
            RestartCycle();VerifyMotion(cycleTimer.Interval>600000,"pin sleeps until due");
            Step(1);VerifyMotion(cycleTimer.Interval<=180000,"manual exit from pin");
            StopAnimation();
            Hide();VerifyMotion(!cycleTimer.Enabled,"hidden countdown");
            Show();VerifyMotion(cycleTimer.Enabled,"shown countdown");
            cycleTimer.Stop();AdvanceCycle(false,false);
            VerifyMotion(!cycleTimer.Enabled && !animateEnabled,"system motion");
            Console.WriteLine("Synthetic WinForms hover, wheel, keyboard, drag, resize, menu, visibility, fullscreen guard and motion checks passed.");
        }finally{Close();}
    }
    internal void CheckMusicBinding(){
        using(var music=new MusicWindow(fonts,frost,delegate{},delegate{},delegate{}){synthetic=true}){
            music.Open(new Point(Left,Bottom),Preferences.Default);
            System.Windows.Forms.Application.DoEvents();
            music.CheckPageBinding();
        }
        var bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        foreach(bool bright in new[]{false,true})
        using(var map=new Frost())
        using(var music=new MusicWindow(fonts,map,delegate{},delegate{},delegate{}){synthetic=true}){
            var image=new Bitmap(256,256);
            using(var g=Graphics.FromImage(image))g.Clear(bright?Color.White:Color.Black);
            map.SetTestScreen(bounds,image);
            music.Open(new Point(bounds.Left+60,bounds.Top+90),Preferences.Default);
            System.Windows.Forms.Application.DoEvents();
            music.CheckAppearance(bright);
        }
        Console.WriteLine("18 theme transitions, menu frost, source hover and accessibility tree, 5 s hide and recovery passed.");
    }
    internal static void MeasureEmpty(){
        using(var type=new TypeKit())
        using(var map=new Frost())
        using(var music=new MusicWindow(type,map,delegate{},delegate{},delegate{}){synthetic=true})
        using(var timer=new System.Windows.Forms.Timer{Interval=1000})
        using(var process=System.Diagnostics.Process.GetCurrentProcess()){
            var screen=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            map.SetTestScreen(screen,new Bitmap(256,256));
            var watch=new System.Diagnostics.Stopwatch();
            var cpu=TimeSpan.Zero;int before=0;
            using(var context=new System.Windows.Forms.ApplicationContext()){
                music.Open(new Point(screen.Left+48,screen.Top+60),Preferences.Default);
                timer.Tick+=delegate{
                    if(!watch.IsRunning){
                        before=music.presentations;cpu=process.TotalProcessorTime;watch.Start();timer.Interval=6000;return;
                    }
                    Console.WriteLine("Empty Music idle {0:F3}% of one core, {1} presentations in {2:F1}s",
                        (process.TotalProcessorTime-cpu).TotalMilliseconds*100/watch.Elapsed.TotalMilliseconds,
                        music.presentations-before,watch.Elapsed.TotalSeconds);
                    timer.Stop();context.ExitThread();
                };
                timer.Start();System.Windows.Forms.Application.Run(context);
            }
        }
    }
    internal static void MeasureMusic(){
        WindowsSession.Probe();
        var sample=Settings.Sample();
        sample.Current().detail=true;sample.Current().target=Countdown.Now+Countdown.Day;
        using(var type=new TypeKit())
        using(var host=new Widget(sample,new Store("unused.json"),type,true))
        using(var music=new MusicWindow(type,host.frost,delegate{},delegate{},delegate{}){synthetic=true})
        using(var timer=new System.Windows.Forms.Timer{Interval=1500})
        using(var process=System.Diagnostics.Process.GetCurrentProcess()){
            int phase=0,frames=0;
            var watch=new System.Diagnostics.Stopwatch();
            TimeSpan cpu=TimeSpan.Zero;
            Action begin=delegate{
                process.Refresh();cpu=process.TotalProcessorTime;
                frames=music.presentations;watch.Restart();timer.Interval=10000;
            };
            Action<string> report=delegate(string label){
                double elapsed=watch.Elapsed.TotalSeconds;
                process.Refresh();
                Console.WriteLine("{0} with live countdown | {1:F3}% of one core | {2:F2} MiB private | {3:F1} Music frames/s",
                    label,(process.TotalProcessorTime-cpu).TotalSeconds*100/elapsed,
                    process.PrivateMemorySize64/1048576.0,(music.presentations-frames)/elapsed);
            };
            host.Shown+=delegate{
                music.Open(new Point(host.Left,host.Bottom),host.prefs);
                music.Simulate(true,"Playing");timer.Start();
            };
            timer.Tick+=delegate{
                switch(phase++){
                    case 0:begin();break;
                    case 1:report("Synthetic playing");music.Simulate(false,"Playing");timer.Interval=1250;break;
                    case 2:begin();break;
                    case 3:
                        report("Synthetic paused");
                        Console.WriteLine("System motion {0}, monitor {1} Hz, cap {2}. Enabling animation in test form only.",
                            Desktop.Animations,DragClock.Rate(System.Windows.Forms.Screen.FromControl(music)),Desktop.Limit);
                        music.AnimateForMeasurement();
                        begin();timer.Interval=500;music.Simulate(false,"Track 1");break;
                    default:
                        if(phase<14)music.Simulate(false,"Track "+phase);
                        else{
                            report("Continuous skips");
                            timer.Stop();music.Dispose();host.Close();
                        }
                        break;
                }
            };
            System.Windows.Forms.Application.Run(host);
        }
    }
}
