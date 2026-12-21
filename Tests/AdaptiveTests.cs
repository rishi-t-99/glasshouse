using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
sealed partial class Widget {
    internal void CheckAdaptive(){
        if(!testing)return;
        VerifyMotion(!Lens.Resolve(false,145) && Lens.Resolve(true,111) && Lens.Resolve(false,146) && !Lens.Resolve(true,109),"hysteresis");
        var work=new Rectangle(-1920,40,1920,1000);
        var size=new Size(356,180);
        var m=new Magnet();
        foreach(Point p in new[]{new Point(-1916,44),new Point(-360,44),new Point(-1138,44),new Point(-1916,856),new Point(-360,856)}){
            m.Reset();
            var near=new Point(p.X+9,p.Y+10);
            VerifyMotion(m.Resolve(near,size,work,1,1)==p,"snap "+p);
            var hold=new Point(p.X+26,p.Y+26);
            VerifyMotion(m.Resolve(hold,size,work,1,1)==p,"hold "+p);
            var release=new Point(p.X+55,p.Y+(p.Y==44?55:-55));
            VerifyMotion(m.Resolve(release,size,work,1,1)==release,"release "+p);
        }
        foreach(float dpi in new[]{1f,1.25f,1.5f,1.75f,2f})
        foreach(float zoom in new[]{.75f,1f,1.13f,1.5f}){
            float s=dpi*zoom;
            var card=new Size((int)Math.Round(356*s),(int)Math.Round(180*s));
            int shadow=(int)Math.Round(Face.P*s),gap=(int)Math.Round(14*dpi);
            foreach(int side in new[]{-1,0,1})foreach(bool upper in new[]{true,false}){
                if(!upper && side==0)continue;
                int center=work.Left+(work.Width-card.Width)/2;
                int rawX=side==0?center:side<0?work.Left-shadow:work.Right-card.Width+shadow;
                int rawY=upper?work.Top-shadow:work.Bottom-card.Height+shadow;
                m.Reset();
                var p=m.Resolve(new Point(rawX,rawY),card,work,s,dpi);
                VerifyMotion(side==0?p.X==center:side<0?p.X+shadow-work.Left==gap:work.Right-p.X-card.Width+shadow==gap,"side inset");
                VerifyMotion(upper?p.Y+shadow-work.Top==gap:work.Bottom-p.Y-card.Height+shadow==gap,"vertical inset");
            }
        }
        var desktop=new Rectangle(0,0,1920,1040);
        var current=new Size(445,225);
        var previous=new Point(1487,-12);
        var aligned=Magnet.Reanchor(previous,current,1.25f,current,1.25f,desktop,1.25f,true);
        VerifyMotion(aligned==new Point(1469,6),"old upper right anchor");
        VerifyMotion(Magnet.Reanchor(aligned,current,1.25f,new Size(356,180),1,desktop,1.25f,false)==new Point(1556,8),"resize at right");
        var manual=new Point(1481,-8);
        VerifyMotion(Magnet.Reanchor(manual,current,1.25f,current,1.25f,desktop,1.25f,true)==manual,"manual position");
        var area=Screen.PrimaryScreen.Bounds;
        using(var f=new Frost())
        using(var sample=new Bitmap(356,180,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
            var picture=new Bitmap(area.Width,area.Height);
            using(var g=Graphics.FromImage(picture)){
                g.Clear(Color.Black);g.FillRectangle(Brushes.White,area.Width/2,0,area.Width,area.Height);
            }
            f.SetTestScreen(area,picture);
            var style=Preferences.Default.Style;
            var lens=new Lens(sample.Size,1,Face.W,Face.H);
            var dark=new Point(area.Left+5,area.Top+10);
            var light=new Point(area.Right-366,area.Top+10);
            lens.Paint(sample,f,area,dark,style,Color.Blue);
            VerifyMotion(!lens.Light&&!lens.Changing,"initial dark");
            int count=f.Blurs;
            lens.Paint(sample,f,area,light,style,Color.Blue,true);
            VerifyMotion(lens.Changing&&!lens.Light,"auto transition");
            AwaitChange(delegate{
                lens.Paint(sample,f,area,light,style,Color.Blue,true);
                return !lens.Changing;
            },"adaptive blend");
            VerifyMotion(lens.Light && f.Blurs==count,"auto light and cached blur");
            lens.Paint(sample,f,area,new Point(area.Left+area.Width/2-178,area.Top+10),style,Color.Blue);
            VerifyMotion(lens.ExtraTint>.15f,"mixed contrast");
            lens.Paint(sample,f,area,dark,style,Color.Blue);
            VerifyMotion(!lens.Changing&&!lens.Light,"instant adaptation");
            using(var settings=new GlassOptions(Preferences.Default,1,delegate{},fonts,f,Color.Blue))
            using(var editorProbe=new Editor(null,fonts,Icon,1,style,f,area.Size))
            using(var popup=new GlassMenu(commands,fonts,f,1,style,Color.Blue)){
                settings.Location=dark;editorProbe.Location=light;popup.Location=dark;
                foreach(GlassPanel panel in new GlassPanel[]{settings,editorProbe,popup})
                    using(var shot=panel.Snapshot())VerifyMotion(panel.IsBright==(panel==editorProbe),"panel samples own crop");
            }
        }
        File.AppendAllText("metrics.txt","Motion settings, persistence, 5 snap anchors, release, mixed contrast, auto tint, per-window brightness and hysteresis passed"+Environment.NewLine);
    }
}