using System;
using System.Drawing;

namespace Glasshouse.Rendering {

// Picks an accent from a picture, and keeps any accent readable on the glass.
public static class Palette {
    // One accent for the whole app. Zero follows the wallpaper.
    public static int Chosen;
    public static readonly Color Neutral=Color.FromArgb(160,203,255);
    public static readonly string[] Names={"Sky","Violet","Mint","Green","Amber","Coral","Pink"};
    public static readonly Color[] Presets=Array.ConvertAll(
        new[]{"#a0dfff","#a99aff","#6ddbc4","#bade87","#ffbf74","#ff928d","#f598d6"},ColorTranslator.FromHtml);
    public static string Name(int accent){
        int i=Array.FindIndex(Presets,tone=>tone.ToArgb()==accent);
        return accent==0?"Wallpaper":i<0?"Custom":Names[i];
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
    // Soft is an average weighted towards colour. Accent is one dominant hue, so
    // complementary colours never cancel each other. Null when the image is grey.
    internal static void Read(Bitmap image,int chroma,out Color? soft,out Color? accent){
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
            if(c.A<180 || hi<Math.Min(65,chroma*2) || hi-lo<chroma || hi-lo<hi*.23*chroma/42)continue;
            bins[(int)((c.GetHue()+7.5)/15)%24].Add(c,(hi-lo)*(double)(hi-lo)*c.A);
        }
        soft=accent=null;
        if(total>0)soft=Color.FromArgb((int)(r/total),(int)(g/total),(int)(b/total));
        var best=new Swatch();
        foreach(var s in bins)if(s.Score>best.Score && s.Count>=Math.Max(1,samples/100))best=s;
        if(best.Score>0)accent=best.Vibrant();
    }
    // Black or white text for the top of a filled colour. One of them always
    // reaches 4.5:1, which a softer dark does not on mid tones.
    public static Color Over(Color fill){return Ratio(Color.Black,fill)>Ratio(Color.White,fill)?Color.Black:Color.White;}
    static double Luminance(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    static double Linear(int channel){
        double x=channel/255.0;
        return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
    }
    public static double Ratio(Color a,Color b){
        double x=Luminance(a)+.05,y=Luminance(b)+.05;
        return x>y?x/y:y/x;
    }
    // The same hue, darkened on light glass or lightened on dark glass only as
    // far as text needs.
    public static Color Readable(Color wanted,bool light,params Color[] behind){
        var best=wanted;
        for(int step=0;step<=40;step++){
            double t=step/40.0;int end=light?0:255;
            best=Color.FromArgb((int)(wanted.R+(end-wanted.R)*t),(int)(wanted.G+(end-wanted.G)*t),(int)(wanted.B+(end-wanted.B)*t));
            if(Array.TrueForAll(behind,back=>Ratio(best,back)>=4.6 && Luminance(best)<Luminance(back)==light))break;
        }
        return best;
    }
}
}
