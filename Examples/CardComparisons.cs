using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Glasshouse.Music;
using Glasshouse.Rendering;

// Deterministic fixtures. Both frames come directly from the production compositors.
// No desktop, playback metadata or profile is captured.
static class CardComparisons {
    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    static Bitmap Sky(int w,int h){
        var map=new Bitmap(w,h);
        using(var g=Graphics.FromImage(map)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(w/800f,h/244f);
            using(var sky=new LinearGradientBrush(new Point(0,0),new Point(824,185),C(0x102549),C(0xffc499))){
                sky.InterpolationColors=new ColorBlend{Positions=new[]{0f,.25f,.49f,.7f,.91f,1f},
                    Colors=new[]{C(0x142e50),C(0x354978),C(0x9182ab),C(0xf89d8f),C(0xffce99),C(0xffe7c0)}};
                g.FillRectangle(sky,-1,-1,802,246);
            }
            var random=new Random(135);
            using(var star=new SolidBrush(Color.FromArgb(128,255,248,228)))
                for(int i=0;i<150;i++){
                    float r=(float)random.NextDouble()*1.3f;
                    g.FillEllipse(star,random.Next(0,460),random.Next(0,143),r,r);
                }
            using(var sun=new SolidBrush(C(0xffefc9)))g.FillEllipse(sun,701,21,52,52);
            for(int row=0;row<5;row++){
                var ridge=new PointF[804];double y=0;
                for(int x=0;x<=801;x++){
                    y=y*.94+(random.NextDouble()-.5)*2.5;
                    double crest=128+24*row+28*Math.Sin(x*.011+row*1.9)+13*Math.Cos(x*.036+row*2)+6*Math.Sin(.069*x)+y;
                    ridge[x]=new PointF(x,(float)crest);
                }
                ridge[802]=new PointF(801,290);ridge[803]=new PointF(0,290);
                int[] colors={0x9c6f96,0x695f8c,0x474c76,0x283d60,0x192e4b};
                using(var b=new SolidBrush(Color.FromArgb(142+row*24,C(colors[row]))))g.FillPolygon(b,ridge);
            }
        }
        return map;
    }
    static Bitmap Sleeve(){
        var image=new Bitmap(320,320,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var wash=new LinearGradientBrush(new Point(0,0),new Point(80,320),C(0x131d42),C(0x597298)))g.FillRectangle(wash,0,0,320,320);
            using(var sun=new LinearGradientBrush(new Point(0,42),new Point(0,228),C(0xffdfa5),C(0xf36447)))
                g.FillEllipse(sun,68,42,184,184);
            using(var disk=new Pen(Color.FromArgb(155,255,237,186),2))
                for(int i=0;i<3;i++)g.DrawEllipse(disk,58-i*8,32-i*8,204+i*16,204+i*16);
            for(int i=0;i<5;i++){
                var p=new PointF[323];
                for(int x=0;x<=320;x++)p[x]=new PointF(x,(float)(170+i*26+27*Math.Sin(x*.015+i*1.45)+7*Math.Cos(x*.048+i)));
                p[321]=new PointF(320,321);p[322]=new PointF(0,321);
                using(var b=new SolidBrush(C(new[]{0xE48061,0xA44B52,0x552e50,0x252241,0x10182E}[i])))g.FillPolygon(b,p);
            }
        }
        return image;
    }
    public static void Capture(TypeKit fonts){
        Directory.CreateDirectory("comparisons");
        var now=Countdown.Epoch(new DateTime(2027,6,18,12,0,0));
        foreach(int size in new[]{75,100,150})
        foreach(string theme in new[]{"light","dark","auto"}){
            var style=new GlassStyle(theme=="light",60,size,theme=="auto");
            float scale=style.Zoom*2;
            string name=(size==75?"small":size==100?"medium":"large")+"-"+theme+".png";
            using(var sky=Sky((int)(800*scale),(int)(244*scale)))
            using(var map=new Frost())
            using(var face=new Face(fonts,scale))
            using(var card=new GlassCard(fonts,scale,MusicCard.Width,MusicCard.Height))
            using(var player=new MusicCard()){
                var screen=new Rectangle(Point.Empty,sky.Size);
                map.SetTestScreen(screen,(Bitmap)sky.Clone());
                var left=new Point(face.Px(34),face.Px(32));
                var right=new Point(face.Px(410),left.Y);
                var c=new Countdown{title="Summer break",note="Last day of classes",target=now+Countdown.Day*42,
                    start=now-Countdown.Day*18,kind="late",label="Late July 2027",color="#81cbee"};
                var data=new Settings{items=new System.Collections.Generic.List<Countdown>{c,c,c},index=1};
                face.Glass(map,screen,left,c,style);face.Draw(data,now,false);
                var ui=new MusicInteraction();
                var playback=new Playback{Playing=true,Toggle=true,Previous=true,Next=true,Duration=228,Seek=true};
                player.PageCount=3;player.Index=1;
                player.Set(new Track("Night Train","The Sundials",Sleeve(),"After Midnight"),1,0,false);
                player.Source.Set(MediaSource.Resolve("Spotify.exe"),0,false);
                card.RenderGlass(map,screen,right,player.Tint(0),style);
                player.Draw(card,0,playback,.44,1,ui,-1,0,.44);
                if(face.Frame.Size!=card.Frame.Size || face.Light!=(theme=="light") || card.Light!=(theme!="dark"))
                    throw new Exception("Card size or expected appearance "+name+" "+face.Light+" "+card.Light);
                for(int y=0;y<card.Frame.Height;y+=2)for(int x=0;x<card.Frame.Width;x+=2)
                    if(face.Back.GetPixel(x,y).A!=card.Back.GetPixel(x,y).A)throw new Exception("Shadow or rim mismatch "+name);
                using(var g=Graphics.FromImage(sky)){
                    g.DrawImageUnscaled(face.Frame,left);
                    g.DrawImageUnscaled(card.Frame,right);
                }
                sky.Save(Path.Combine("comparisons",name),ImageFormat.Png);
                if(size!=100 || theme!="auto")continue;
                using(var extras=new Bitmap(card.Frame.Width*2,card.Frame.Height))
                using(var g=Graphics.FromImage(extras)){
                    player.PageCount=0;player.Set(new Track(),1,0,false);player.Source.Set(null,0,false);
                    foreach(var at in new[]{left,right}){
                        card.RenderGlass(map,screen,at,player.Tint(0),style);
                        if(player.Draw(card,0,new Playback(),0,0,ui,-1,0,0))throw new Exception("Empty marquee");
                        g.DrawImageUnscaled(card.Frame,at==left?0:card.Frame.Width,0);
                    }
                    extras.Save("empty-state.png",ImageFormat.Png);
                }
            }
        }
        Console.WriteLine("9 matched size, shadow and theme captures passed at 200% DPI.");
    }
}
