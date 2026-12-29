using System;
using Glasshouse.Rendering;

namespace Glasshouse.Music {
    // Shares the card's sleeping marquee timer and compositor requests.
    sealed class FooterRotation {
        internal const double Period=4000;
        internal bool Label,Rolling;
        internal double Start=-1,PreviousStart,Delay,Position;
        double due;
        bool suspended,paired;
        internal void Reset(){
            Start=-1;Label=Rolling=suspended=paired=false;Delay=Position=0;
        }
        internal void Update(double now,bool album,bool label,bool playing,bool motion,bool hover,double readTime,double scrollAge,double loop=0){
            Delay=0;
            if(Start<0){Start=now;due=now+Period;}
            if(!album || !label || !motion){
                bool show=label && (!album || (!motion && hover));
                if(show!=Label){Start=now;due=now+Period;}
                Label=show;Rolling=false;Position=0;suspended=!playing || !motion;paired=false;
                return;
            }
            if(!playing){Rolling=false;suspended=true;return;}
            if(suspended){due=now+Period;suspended=false;}
            // A late lookup may land during a second pass of a long album.
            // Keep its current offset instead of jumping to the final letters.
            if(!paired && loop>0){
                double elapsed=Math.Min(now-Start,scrollAge);
                Start=now-elapsed%loop;
            }
            paired=true;
            if(Rolling){
                Position=VerticalRoll.At(now-Start);
                if(now-Start<VerticalRoll.Duration)return;
                Rolling=false;
            }
            if(hover)return;
            double end=Math.Max(due,Math.Max(Start,now-scrollAge)+readTime);
            if(now<end){Delay=end-now;return;}
            PreviousStart=Start;Start=now;due=now+Period;
            Label=!Label;Position=0;Rolling=true;
        }
    }
}
