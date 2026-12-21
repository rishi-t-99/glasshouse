using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Recompute the ratio from the actual rendered backing, independently of the
// runtime margin tables. Fully covered glyphs include their designed opacity.
static class ContrastTests {
    static readonly double[] curve=new double[256];
    static double worst;
    static string label;
    static int[] scan=new int[1024];
    static double Y(int r,int g,int b){return .2126*curve[r]+.7152*curve[g]+.0722*curve[b]+.05;}
    static int Blend(int a,int ink,int b){return (a*ink+(255-a)*b+127)/255;}
    static void Scan(Bitmap image,Rectangle region,Color text,string name){
        region.Intersect(new Rectangle(Point.Empty,image.Size));
        if(region.Width<=0||region.Height<=0)return;
        var data=image.LockBits(region,ImageLockMode.ReadOnly,image.PixelFormat);
        try{
            if(scan.Length<region.Width)scan=new int[region.Width];
            for(int j=0;j<region.Height;j++){
                Marshal.Copy(IntPtr.Add(data.Scan0,j*data.Stride),scan,0,region.Width);
                for(int x=0;x<region.Width;x++){
                    int p=scan[x],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                    double bg=Y(r,g,b);
                    double fg=Y(Blend(text.A,text.R,r),Blend(text.A,text.G,g),Blend(text.A,text.B,b));
                    double ratio=Math.Max(bg,fg)/Math.Min(bg,fg);
                    if(ratio<worst){worst=ratio;label=name;}
                }
            }
        }finally{image.UnlockBits(data);}
    }
    static Bitmap Picture(int index,Size size){
        var b=new Bitmap(size.Width,size.Height);
        using(var g=Graphics.FromImage(b)){
            g.Clear(index==0?Color.White:index==2?Color.Gray:Color.Black);
            if(index==3){
                var rng=new Random(47);
                for(int y=0;y<b.Height;y+=18)for(int x=0;x<b.Width;x+=18)
                    using(var brush=new SolidBrush(Color.FromArgb(rng.Next(256),rng.Next(256),rng.Next(256))))
                        g.FillRectangle(brush,x,y,18,18);
                for(int x=-b.Height;x<b.Width;x+=100)
                    using(var pen=new Pen(x%200==0?Color.White:Color.Black,13))g.DrawLine(pen,x,0,x+b.Height,b.Height);
            }
            if(index==4)g.FillRectangle(Brushes.White,b.Width/2,0,b.Width,b.Height);
        }
        return b;
    }
    internal static void Run(TypeKit fonts){
        for(int i=0;i<256;i++){
            double c=i/255.0;
            curve[i]=c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);
        }
        if(Math.Abs(GlassPanel.Bubble(.62)-1.008)>.0001 || GlassPanel.Bubble(1)!=1)throw new Exception("Popup motion");
        var names=new[]{"Bright","Dark","Mid grey","Busy","Split"};
        var monitor=Screen.PrimaryScreen.Bounds;
        var pos=new Point(monitor.Left+monitor.Width/2-178,monitor.Top+monitor.Height/2-90);
        var sample=Settings.Sample();var item=sample.Current();
        long now=Countdown.Now;
        item.title="Summer break";item.note="Last day of classes";item.kind="late";item.label="Late July 2029";
        item.target=now+946*Countdown.Day+45296000;
        sample.items.Add(item);sample.items.Add(item);
        using(var face=new Face(fonts,1))
        using(var sheet=new Bitmap(760,5*210))
        using(var output=Graphics.FromImage(sheet))
        for(int n=0;n<names.Length;n++){
            worst=22;label="";
            using(var backdrop=Picture(n,monitor.Size))
            using(var map=new Frost()){
                map.SetTestScreen(monitor,new Bitmap(backdrop));
                var src=new Rectangle(pos.X-monitor.X-12,pos.Y-monitor.Y-15,380,210);
                for(int k=0;k<2;k++)output.DrawImage(backdrop,new Rectangle(380*k,n*210,380,210),src,GraphicsUnit.Pixel);
                foreach(int mode in new[]{0,1,2})foreach(int level in new[]{0,60,100}){
                    var style=new GlassStyle(mode==1,level,100,mode==0);
                    face.Glass(map,monitor,pos,item,style);
                    Color ink=face.Light?Color.FromArgb(15,21,33):Color.White;
                    Scan(face.Back,new Rectangle(29,25,298,125),Color.FromArgb(190,ink),"secondary text");
                    using(var badge=face.Back.Clone(new Rectangle(33,132,53,16),face.Back.PixelFormat)){
                        using(var g=Graphics.FromImage(badge))
                        using(var b=new SolidBrush(Color.FromArgb(Contrast.BadgeFill,ink)))g.FillRectangle(b,0,0,53,16);
                        Scan(badge,new Rectangle(2,2,49,12),Color.FromArgb(Contrast.BadgeInk,ink),"approx");
                    }
                    for(int live=0;live<=1;live++){
                        item.detail=live==1;face.Draw(sample,now,false);
                        if(mode==0 && level==0)output.DrawImageUnscaled(face.Frame,12+live*380,15+n*210);
                    }
                    if(level==0){
                        var p=Preferences.Default;p.Style=style;
                        var list=new System.Collections.Generic.List<MenuEntry>{new MenuEntry{Title="Settings..."},new MenuEntry{Title="Start with Windows",Enabled=false}};
                        using(var menu=new GlassMenu(list,fonts,map,1,style,Color.White))
                        using(var opts=new GlassOptions(p,1,delegate{},fonts,map,Color.White))
                        using(var edit=new Editor(item,fonts,null,1,style,map,monitor.Size)){
                            foreach(var panel in new GlassPanel[]{menu,opts,edit}){
                                panel.Location=new Point(monitor.Left+(monitor.Width-panel.Width)/2,monitor.Top+(monitor.Height-panel.Height)/2);
                                panel.InspectLabel=Scan;
                                using(var shot=panel.Snapshot()){}
                            }
                            menu.HandleKey(Keys.Home);
                            opts.HandleKey(Keys.Control|Keys.Tab);opts.HandleKey(Keys.Control|Keys.Tab);
                        }
                    }
                }
            }
            File.AppendAllText("metrics.txt",String.Format("{0} minimum {1:F3}:1 ({2})\r\n",names[n],worst,label));
            if(worst<4.5)throw new Exception("Low contrast on "+names[n]+" for "+label+" "+worst);
            if(n==4)sheet.Save("contrast.png",ImageFormat.Png);
        }
    }
}