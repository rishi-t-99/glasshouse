using System;
using System.Drawing;

namespace Glasshouse.Rendering {

// WCAG relative luminance of sRGB, after alpha composition. Compare the
// nominal ink colour, not the partial coverage of an antialiased glyph edge.
public static class Contrast {
    public const int MinimumInk=190, BadgeFill=22, BadgeInk=246;
    const double Target=4.65; // headroom for the rounding of premultiplied channels
    static double Linear(int channel){
        double x=channel/255.0;
        return x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
    }
    static int Over(int bg,int ink,int alpha){return (bg*(255-alpha)+ink*alpha+127)/255;}
    // Move the division in the contrast ratio to the other side. This leaves
    // three independent channel contributions, computed just once at startup.
    internal sealed class Guard {
        internal readonly float[] R,G,B;
        internal readonly bool Light;
        public Guard(bool light,bool panel){
            Light=light;
            R=Table(light?(panel?20:15):255,.2126,panel);
            G=Table(light?(panel?27:21):255,.7152,panel);
            B=Table(light?(panel?40:33):255,.0722,panel);
        }
        double Margin(int background,int foreground){
            double b=Linear(background)+.05,f=Linear(foreground)+.05;
            return Light?b-Target*f:f-Target*b;
        }
        float[] Table(int ink,double weight,bool panel){
            var scores=new float[256];
            for(int i=0;i<256;i++){
                double score=Margin(i,Over(i,ink,MinimumInk));
                if(!panel){
                    int badge=Over(i,ink,BadgeFill);
                    score=Math.Min(score,Margin(badge,Over(badge,ink,BadgeInk)));
                }
                scores[i]=(float)(weight*score);
            }
            return scores;
        }
        // A tiny search on a failing hue finds the least neutral tint needed.
        public int Needed(int r,int g,int b){
            int low=0,high=256,tone=Light?255:0;
            while(high-low>1){
                int alpha=(low+high)/2,k=256-alpha,v=alpha*tone+128;
                if(R[(r*k+v)>>8]+G[(g*k+v)>>8]+B[(b*k+v)>>8]>=0)high=alpha;
                else low=alpha;
            }
            return high;
        }
    }
    static readonly Guard dark=new Guard(false,false),light=new Guard(true,false),
        darkPanel=new Guard(false,true),lightPanel=new Guard(true,true);
    internal static Guard For(bool isLight,bool panel){
        return panel?(isLight?lightPanel:darkPanel):(isLight?light:dark);
    }
}
}