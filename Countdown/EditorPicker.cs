using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed partial class Editor {
    const int RowStart=40,Previous=90,Next=91,Header=92,Today=93;
    int popup=-1,cursor,mode;
    DateTime browsing;
    RectangleF popupBox;
    readonly RectangleF[] pickers=new RectangleF[94];
    static DateTime MoveDate(DateTime value,int days,int months){
        int index=(value.Year-1)*12+value.Month-1+months;
        if(index<(minDate.Year-1)*12)return minDate;
        if(index>=maxDate.Year*12)return maxDate;
        var dest=value.AddMonths(months).AddDays(days);
        return dest<minDate?minDate:dest>maxDate?maxDate:dest;
    }
    readonly System.Diagnostics.Stopwatch popping=new System.Diagnostics.Stopwatch();
    protected override bool InnerMotion {get{return popup>=0 && popping.IsRunning;}}
    void OpenPopup(int part){
        FocusPart(part);
        popup=part;hot=pressed=-1;mode=0;browsing=date;
        cursor=part==Kind?kind:month-1;
        if(Desktop.Animations)popping.Restart();else popping.Reset();
        PaintPanel();
    }
    void ClosePopup(){
        popup=hot=pressed=-1;PaintPanel();
    }
    int PopupHit(PointF point){
        for(int i=RowStart;i<pickers.Length;i++)if(pickers[i].Contains(point))return i;
        return -1;
    }
    void Pick(int id){
        if(id==Previous||id==Next){Page(id==Next?1:-1);return;}
        if(id==Today){date=DateTime.Today;}
        else if(id==Header){mode=(mode+1)%3;PaintPanel();return;}
        else{
            int n=id-RowStart;
            if(popup==Kind){
                if(kind!=n){kind=n;LayoutParts();DateChanged();}
                ClosePopup();return;
            }
            if(popup==Month)month=n+1;
            else if(mode==2){
                browsing=MoveDate(browsing,0,12*(YearBase()+n-browsing.Year));mode=1;PaintPanel();return;
            }else if(mode==1){
                browsing=MoveDate(browsing,0,n+1-browsing.Month);mode=0;PaintPanel();return;
            }else date=MoveDate(browsing,n+1-browsing.Day,0);
        }
        ClosePopup();DateChanged();
    }
    int YearBase(){return 1+(browsing.Year-1)/12*12;}
    void Page(int dir){
        browsing=MoveDate(browsing,0,dir*(mode==0?1:mode==1?12:144));PaintPanel();
    }
    bool PopupKey(Keys key){
        if(key==Keys.Escape||key==Keys.Tab){ClosePopup();return true;}
        if(key==Keys.Enter||key==Keys.Space){
            int i=popup!=Date?cursor:mode==0?browsing.Day-1:mode==1?browsing.Month-1:browsing.Year-YearBase();
            Pick(RowStart+i);return true;
        }
        int dx=key==Keys.Right?1:key==Keys.Left?-1:0;
        int dy=key==Keys.Down?1:key==Keys.Up?-1:0;
        if(popup!=Date){
            int count=popup==Kind?names.Length:12;
            cursor=key==Keys.Home?0:key==Keys.End?count-1:(cursor+dx+dy*(popup==Kind?1:3)+count)%count;
        }else if(key==Keys.PageUp||key==Keys.PageDown)Page(key==Keys.PageDown?1:-1);
        else if(key==Keys.Home)browsing=DateTime.Today;
        else if(mode==0)browsing=MoveDate(browsing,dx+dy*7,0);
        else browsing=MoveDate(browsing,0,(dx+dy*3)*(mode==1?1:12));
        hot=-1;PaintPanel();return true;
    }
    void Choice(Graphics g,int id,RectangleF box,string text,bool current,bool chosen){
        pickers[id]=box;
        bool active=hot==id || (hot<0 && current);
        if(active)Fill(g,box,8,Color.FromArgb(Light?48:74,Emphasis));
        if(chosen && popup!=Kind)Outline(g,box,8,Emphasis,1.3f);
        if(popup==Kind){
            if(chosen)using(var pen=new Pen(Ink(),1.6f)){
                pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
                float y=box.Top+14;
                g.DrawLines(pen,new[]{new PointF(39,y),new PointF(42,y+3),new PointF(48,y-4)});
            }
            Label(g,text,new RectangleF(58,box.Top,305,box.Height),13.5f,Ink());
        }else Label(g,text,box,13,Ink(),chosen,StringAlignment.Center);
    }
    void DrawPopup(Graphics g){
        Array.Clear(pickers,0,pickers.Length);
        // Keep the flyout within the card and below both native text inputs.
        popupBox=popup==Kind?new RectangleF(22,251,368,208):popup==Month?
            new RectangleF(22,297,368,184):new RectangleF(22,190,368,304);
        if(popping.IsRunning){
            double t=popping.Elapsed.TotalMilliseconds/200;
            if(t>=1 || !Desktop.Animations)popping.Reset();
            else{
                float scale=Bubble(t);
                float x=popupBox.X+popupBox.Width*.5f,y=popupBox.Y+popupBox.Height*.5f;
                g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);g.TranslateTransform(-x,-y);
                RequestInner();
            }
        }
        for(int i=6;i>0;i--){
            var r=popupBox;r.Inflate(i,i);r.Offset(0,2);
            Fill(g,r,16+i,Color.FromArgb(10,0,0,0));
        }
        Fill(g,popupBox,16,Light?Color.FromArgb(186,239,242,248):Color.FromArgb(174,40,45,56));
        Outline(g,popupBox,16,Ink(54),1);
        if(popup==Kind){
            for(int i=0;i<names.Length;i++)
                Choice(g,RowStart+i,new RectangleF(28,257+28*i,356,28),names[i],i==cursor,i==kind);
            return;
        }
        if(popup==Date){
            pickers[Header]=new RectangleF(36,200,193,31);
            if(hot==Header)Fill(g,pickers[Header],9,Ink(22));
            string caption=mode==0?browsing.ToString("MMMM yyyy",Culture):mode==1?browsing.Year.ToString():
                YearBase()+" – "+Math.Min(9998,YearBase()+11);
            Label(g,caption,Pad(pickers[Header],6),15,Ink(),true);
            for(int i=-1;i<=1;i+=2){
                int id=i==1?Next:Previous;
                int x=337+i*20;
                pickers[id]=new RectangleF(x-16,199,32,32);
                if(hot==id)Fill(g,pickers[id],10,Ink(32));
                var state=g.Save();g.TranslateTransform(x,215);g.RotateTransform(-90*i);Chevron(g,0,0,1);g.Restore(state);
            }
            Hairline(g,40,452,372);
            pickers[Today]=new RectangleF(293,457,80,30);
            if(hot==Today)Fill(g,pickers[Today],9,Ink(22));
            Label(g,"Today",pickers[Today],13,Light?Color.FromArgb(18,66,150):Emphasis,true,StringAlignment.Center);
            Label(g,browsing.ToString("ddd, d MMM yyyy",Culture),new RectangleF(42,457,192,30),12,Ink(200));
        }
        if(popup==Month || mode!=0){
            int top=popup==Month?307:245;
            for(int i=0;i<12;i++){
                int value=mode==2?YearBase()+i:i+1;
                if(mode==2 && (value<1753||value>9998))continue;
                string name=mode==2?value.ToString():Culture.DateTimeFormat.GetAbbreviatedMonthName(value);
                int current=popup==Month?cursor+1:mode==2?browsing.Year:browsing.Month;
                int chosen=popup==Month?month:mode==2?date.Year:date.Month;
                Choice(g,RowStart+i,new RectangleF(35+i%3*115,top+i/3*(popup==Month?42:49),111,37),name,value==current,value==chosen);
            }
            return;
        }
        int start=(int)System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        var first=new DateTime(browsing.Year,browsing.Month,1);
        int offset=((int)first.DayOfWeek-start+7)%7;
        for(int i=0;i<7;i++)
            Label(g,Culture.DateTimeFormat.GetShortestDayName((DayOfWeek)((start+i)%7)),new RectangleF(39+i*48,234,46,20),11,Ink(172),true,StringAlignment.Center);
        for(int i=0;i<DateTime.DaysInMonth(first.Year,first.Month);i++){
            int n=offset+i;
            Choice(g,RowStart+i,new RectangleF(43+n%7*48,257+n/7*32,38,29),(i+1).ToString(),i+1==browsing.Day,first.AddDays(i)==date);
        }
    }
}