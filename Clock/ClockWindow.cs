using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

enum ClockFace {None,Classic,Numbers,Roman,Dots,Rings,Minimal}
struct ClockOptions {
    // 0 follows Windows until the format is chosen, 1 is 12-hour and 2 is 24-hour.
    public int Hours;
    public bool Seconds;
    public ClockFace Face;
    public static ClockOptions Default {get{return new ClockOptions{Face=ClockFace.Classic};}}
    public override string ToString(){return "v1|"+Hours+"|"+(Seconds?1:0)+"|"+(int)Face;}
    public static ClockOptions Parse(string text){
        var fields=text.Trim().Split('|');int hours,face;
        if(fields.Length!=4 || fields[0]!="v1" || !Int32.TryParse(fields[1],out hours) || hours<0 || hours>2 ||
           !Int32.TryParse(fields[3],out face) || !Enum.IsDefined(typeof(ClockFace),face))return Default;
        return new ClockOptions{Hours=hours,Seconds=fields[2]=="1",Face=(ClockFace)face};
    }
    public bool TwentyFour(CultureInfo culture){return Hours==0?culture.DateTimeFormat.ShortTimePattern.IndexOf('H')>=0:Hours==2;}
}

sealed class ClockWindow : CardWindow {
    static readonly Color Tone=Color.FromArgb(160,203,255);
    readonly Timer tick=new Timer();
    readonly Func<DateTime> now;
    ClockOptions options;
    public ClockWindow(TypeKit type,Frost map,Func<List<MenuEntry>> menu,Action<Point> moved,Action close,ClockOptions chosen,Func<DateTime> source=null)
        :base("Glasshouse Clock",type,map,menu,moved,close){
        options=chosen;now=source??(()=>DateTime.Now);
        tick.Tick+=delegate{Beat();};
    }
    public override Color Accent {get{return Tone;}}
    public override string Status {get{return now().ToString("dddd, d MMMM",CultureInfo.CurrentCulture);}}
    public ClockOptions Options {set{options=value;digits="";Beat(false);}}
    // Digits that change roll upwards, with the same curve as the countdown.
    // The hands travel along with them.
    DateTime shown,before;
    string digits="",oldDigits="";
    readonly System.Diagnostics.Stopwatch roll=new System.Diagnostics.Stopwatch();
    protected override bool Moving {get{return roll.IsRunning && roll.Elapsed.TotalMilliseconds<VerticalRoll.Duration;}}
    string Compose(DateTime at){
        return at.ToString(options.TwentyFour(CultureInfo.CurrentCulture)?"HH:mm":"h:mm",CultureInfo.InvariantCulture)+
            (options.Seconds?" "+at.ToString("ss",CultureInfo.InvariantCulture):"");
    }
    void Advance(bool animate){
        var at=now();string next=Compose(at);
        if(next==digits)return;
        oldDigits=digits;digits=next;before=shown;shown=at;
        if(animate && Desktop.Animations && oldDigits.Length>0 && Math.Abs((shown-before).TotalSeconds)<90)roll.Restart();
        else{roll.Reset();oldDigits=digits;before=shown;}
    }
    // Wake once for the next change that can be seen: a second or a minute.
    void Beat(){Beat(true);}
    void Beat(bool animate){
        if(Gone)return;
        tick.Stop();
        Advance(animate && !Dragging);
        if(!Dragging)Render(false);
        tick.Interval=Wait(now(),options.Seconds);tick.Start();
    }
    internal static int Wait(DateTime at,bool seconds){
        int left=seconds?1000-at.Millisecond:60000-at.Second*1000-at.Millisecond;
        return Math.Max(15,left+8);
    }
    public override void RefreshView(Preferences next){base.RefreshView(next);if(!Gone)Beat();}
    protected override void WndProc(ref Message m){
        // The clock was set, or the computer woke up.
        if(!Gone && (m.Msg==0x1e || m.Msg==0x218 && (m.WParam.ToInt64()==18 || m.WParam.ToInt64()==7))){
            TimeZoneInfo.ClearCachedData();CultureInfo.CurrentCulture.ClearCachedData();
            if(IsHandleCreated)BeginInvoke((Action)Beat);
        }
        base.WndProc(ref m);
    }
    protected override void DrawContent(Graphics g){
        if(digits.Length==0)Advance(false);
        double turn=roll.IsRunning?VerticalRoll.At(roll.Elapsed.TotalMilliseconds):1;
        var at=shown;var culture=CultureInfo.CurrentCulture;
        bool face=options.Face!=ClockFace.None,full=options.TwentyFour(culture);
        const float left=GlassCard.Padding;
        float room=face?174:290;
        using(var line=WidgetKit.Line())using(var strong=new SolidBrush(Card.Ink(WidgetKit.Primary)))using(var soft=new SolidBrush(Card.Ink(WidgetKit.Secondary))){
            g.DrawString(at.ToString("dddd",culture),Fonts.Get(WidgetKit.Title,WidgetKit.Strong),strong,new RectangleF(left-1,18,room,28),line);
            g.DrawString(at.ToString("d MMMM yyyy",culture),Fonts.Get(WidgetKit.Caption,WidgetKit.Regular),soft,new RectangleF(left,WidgetKit.Footer-10,room,20),line);
            string half=full?null:at.ToString("tt",culture),time=digits.Split(' ')[0];
            var small=Fonts.Get(face?12:16,1);
            float secondSize=face?17:30,side=Math.Max(options.Seconds?2*Cell(g,Fonts.Get(secondSize,1)):0,Measure(g,half,small));
            // The largest size that leaves room beside it, whatever the time is.
            float size=face?56:70,free=room-(side>0?side+8:0),wide=Extent(g,"00:00",Fonts.Get(size,1));
            if(wide>free)size=(float)Math.Floor(size*free/wide);
            var big=Fonts.Get(size,1);
            // A narrow 1 is centred in its cell, so move it back to the margin.
            float middle=83,edge=left-size*.055f-(time[0]=='1'?(Cell(g,big)-Measure(g,"1",big))*.5f:0),x=edge+Extent(g,time,big)+8;
            Digits(g,time,oldDigits.Split(' ')[0],big,strong,edge,middle,turn);
            // Small text shares the baseline of the large digits.
            float foot=middle+size*.363f;
            if(options.Seconds){
                Digits(g,digits.Split(' ')[1],oldDigits.IndexOf(' ')<0?"":oldDigits.Split(' ')[1],Fonts.Get(secondSize,1),soft,x,foot-secondSize*.363f,turn);
                foot-=secondSize*.73f+(face?6:8);
            }
            if(half!=null)g.DrawString(half,small,soft,new RectangleF(x,foot-small.Size*.363f-10,60,20),line);
        }
        if(face){
            // Between ticks the hands move from the old time to the new one.
            var from=before.Date.AddSeconds(Math.Floor(before.TimeOfDay.TotalSeconds));
            var to=shown.Date.AddSeconds(Math.Floor(shown.TimeOfDay.TotalSeconds));
            if(!options.Seconds){from=from.AddSeconds(-from.Second);to=to.AddSeconds(-to.Second);}
            Dial(g,to.TimeOfDay.TotalSeconds-(to-from).TotalSeconds*(1-turn),WidgetKit.Width-GlassCard.Padding-52,WidgetKit.Height/2f,52);
        }
    }
    // Digits share one width, so the time never shifts sideways as it changes.
    static float Cell(Graphics g,Font font){return Measure(g,"0",font)*1.01f;}
    static float Extent(Graphics g,string text,Font font){
        float width=0;foreach(char c in text)width+=c==':'?Measure(g,":",font):Cell(g,font);
        return width;
    }
    static void Digits(Graphics g,string text,string old,Font font,Brush ink,float x,float middle,double turn){
        float high=font.Size*.98f,cell=Cell(g,font);
        using(var line=WidgetKit.Line()){
            line.Alignment=StringAlignment.Center;line.Trimming=StringTrimming.None;
            for(int i=0;i<text.Length;i++){
                char c=text[i];
                int j=old.Length-text.Length+i;char last=j>=0 && j<old.Length?old[j]:' ';
                if(c==':'){
                    float w=Measure(g,":",font);
                    // Inter places the colon for lowercase. Lift it to the middle of the digits.
                    g.DrawString(":",font,ink,new RectangleF(x-5,middle-high-font.Size*.075f,w+10,2*high),line);x+=w;continue;
                }
                var box=new RectangleF(x-6,middle-high,cell+12,2*high);
                if(turn>=1 || last==c)g.DrawString(c.ToString(),font,ink,box,line);
                else{
                    var saved=g.Save();
                    g.SetClip(new RectangleF(x-3,middle-high/2,cell+6,high),CombineMode.Intersect);
                    float shift=(float)(turn*high);
                    box.Y-=shift;if(last!=' ')g.DrawString(last.ToString(),font,ink,box,line);
                    box.Y+=high;g.DrawString(c.ToString(),font,ink,box,line);
                    g.Restore(saved);
                }
                x+=cell;
            }
        }
    }
    static float Measure(Graphics g,string text,Font font){
        return String.IsNullOrEmpty(text)?0:g.MeasureString(text,font,Int32.MaxValue,StringFormat.GenericTypographic).Width;
    }
    static readonly string[] roman={"XII","I","II","III","IV","V","VI","VII","VIII","IX","X","XI"};
    void Dial(Graphics g,double seconds,float x,float y,float r){
        var accent=Card.Light?Color.FromArgb(30,97,202):Tone;
        double minute=seconds/60,hour=minute/60;
        if(options.Face==ClockFace.Rings){
            Ring(g,x,y,r-4,7,hour%12/12,Card.Ink(235));
            Ring(g,x,y,r-15,7,minute%60/60,accent);
            if(options.Seconds)Ring(g,x,y,r-26,7,Turn(seconds%60)/60,Card.Ink(150));
            return;
        }
        using(var plate=new SolidBrush(Card.Ink(20)))g.FillEllipse(plate,x-r,y-r,2*r,2*r);
        using(var ring=new Pen(Card.Ink(46),1))g.DrawEllipse(ring,x-r,y-r,2*r,2*r);
        bool letters=options.Face==ClockFace.Numbers || options.Face==ClockFace.Roman;
        if(letters)using(var line=WidgetKit.Line())using(var ink=new SolidBrush(Card.Ink(225))){
            line.Alignment=StringAlignment.Center;line.Trimming=StringTrimming.None;
            bool numbers=options.Face==ClockFace.Numbers;
            var font=Fonts.Get(numbers?10.5f:8.5f,1);
            for(int i=0;i<12;i++){
                double a=(i*30-90)*Math.PI/180;float cx=x+(float)Math.Cos(a)*(r-(numbers?11:11.5f)),cy=y+(float)Math.Sin(a)*(r-(numbers?11:11.5f));
                g.DrawString(numbers?(i==0?12:i).ToString():roman[i],font,ink,new RectangleF(cx-14,cy-9,28,18),line);
            }
        }else for(int i=0;i<12;i++){
            bool main=i%3==0;
            if(options.Face==ClockFace.Dots){
                double a=i*30*Math.PI/180;float d=main?2.4f:1.4f,cx=x+(float)Math.Cos(a)*(r-9),cy=y+(float)Math.Sin(a)*(r-9);
                using(var dot=new SolidBrush(Card.Ink(main?230:140)))g.FillEllipse(dot,cx-d,cy-d,2*d,2*d);
            }else if(options.Face==ClockFace.Classic)Hand(g,x,y,i*30,r-(main?12:9),r-5,main?2.2f:1.3f,Card.Ink(main?225:125));
            else if(i==0)Hand(g,x,y,0,r-12,r-5,2.6f,accent);
        }
        float reach=letters?r*.62f:r*.76f;
        Hand(g,x,y,hour*30,0,letters?r*.40f:r*.50f,4.4f,Card.Ink(250));
        Hand(g,x,y,minute*6,0,reach,3.1f,Card.Ink(250));
        if(options.Seconds)Hand(g,x,y,seconds*6,-r*.16f,reach+r*.05f,1.5f,accent);
        using(var hub=new SolidBrush(options.Seconds?accent:Card.Ink(250)))g.FillEllipse(hub,x-3.4f,y-3.4f,6.8f,6.8f);
    }
    // A full ring reads better than an empty one at the top of the minute.
    static double Turn(double value){return value<=0?60:value;}
    void Ring(Graphics g,float x,float y,float r,float width,double part,Color color){
        using(var track=new Pen(Card.Ink(30),width))g.DrawEllipse(track,x-r,y-r,2*r,2*r);
        using(var pen=new Pen(color,width){StartCap=LineCap.Round,EndCap=LineCap.Round})
            g.DrawArc(pen,x-r,y-r,2*r,2*r,-90,(float)Math.Max(.5,Math.Min(359.9,360*part)));
    }
    static void Hand(Graphics g,float x,float y,double degrees,float from,float to,float width,Color color){
        double a=(degrees-90)*Math.PI/180;float c=(float)Math.Cos(a),s=(float)Math.Sin(a);
        using(var pen=new Pen(color,width){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(pen,x+c*from,y+s*from,x+c*to,y+s*to);
    }
    protected override void Dispose(bool disposing){if(disposing)tick.Dispose();base.Dispose(disposing);}
}
