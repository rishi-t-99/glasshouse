using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

static class Preview {
    public static void Make(){
        using(var fonts=new TypeKit())
        using(var face=new Face(fonts,2))
        using(var map=new Frost())
        using(var demo=new Bitmap(740,764))
        using(var g=Graphics.FromImage(demo)){
            long now=Countdown.Epoch(new DateTime(2026,12,21,10,0,0));
            var c=new Countdown{title="Semester Exams",note="Maths & Digital Design",color="#a0dfff",target=Countdown.Epoch(new DateTime(2027,1,19,9,30,0)),start=now-Countdown.Day*25};
            Settings s=new Settings{items=new System.Collections.Generic.List<Countdown>{c,c,c}};
            using(var grad=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,740,764),Color.FromArgb(29,14,134),Color.FromArgb(94,175,232),72f)){
                grad.InterpolationColors=new System.Drawing.Drawing2D.ColorBlend{Positions=new[]{0f,.3f,.55f,1f},Colors=new[]{Color.FromArgb(20,16,139),Color.FromArgb(102,74,218),Color.FromArgb(14,67,159),Color.FromArgb(162,209,247)}};
                g.FillRectangle(grad,0,0,740,764);
            }
            map.SetTestMap(new Bitmap(demo));
            for(int i=0;i<2;i++){
                c.detail=i==1;Point pos=new Point(14,13+i*378);
                face.Glass(map,new Rectangle(0,0,740,764),pos,c);
                face.Draw(s,now,false);
                g.DrawImageUnscaled(face.Frame,pos);
            }
            File.WriteAllText("renderer.txt",face.Renderer);
            demo.Save("preview.png",ImageFormat.Png);
            File.WriteAllText("fonts.txt",fonts.Display.Name+", "+fonts.Text.Name+", "+fonts.Strong.Name);
        }
    }
}
