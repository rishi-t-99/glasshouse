using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

struct ClockOptions {
    // 0 follows Windows, 1 is 12-hour and 2 is 24-hour.
    public int Hours;
    public bool Seconds,Dial;
    public static ClockOptions Default {get{return new ClockOptions{Dial=true};}}
    public override string ToString(){return "v1|"+Hours+"|"+(Seconds?1:0)+"|"+(Dial?1:0);}
    public static ClockOptions Parse(string text){
        var fields=text.Trim().Split('|');int hours;
        if(fields.Length!=4 || fields[0]!="v1" || !Int32.TryParse(fields[1],out hours) || hours<0 || hours>2)return Default;
        return new ClockOptions{Hours=hours,Seconds=fields[2]=="1",Dial=fields[3]!="0"};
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
    public ClockOptions Options {set{options=value;Beat();}}
    // Wake once for the next change that can be seen: a second or a minute.
    void Beat(){
        if(Gone)return;
        tick.Stop();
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
        var at=now();var culture=CultureInfo.CurrentCulture;
        bool full=options.TwentyFour(culture);
        float room=options.Dial?186:290;
        using(var line=WidgetKit.Line())using(var strong=new SolidBrush(Card.Ink(WidgetKit.Primary)))using(var soft=new SolidBrush(Card.Ink(WidgetKit.Secondary))){
            g.DrawString(at.ToString("dddd",culture),Fonts.Get(WidgetKit.Title,WidgetKit.Strong),strong,new RectangleF(GlassCard.Padding-1,18,room,28),line);
            string time=at.ToString(full?"HH:mm":"h:mm",CultureInfo.InvariantCulture);
            string seconds=options.Seconds?at.ToString("ss",CultureInfo.InvariantCulture):null;
            string half=full?null:at.ToString("tt",culture);
            var small=Fonts.Get(options.Dial?13:16,1);
            float side=Math.Max(Measure(g,seconds,small),Measure(g,half,small));
            // The largest size that leaves room for the seconds and AM or PM.
            float size=options.Dial?56:72,wide=Measure(g,"00:00",Fonts.Get(size,1)),free=room-(side>0?side+9:0);
            if(wide>free)size=(float)Math.Floor(size*free/wide);
            var big=Fonts.Get(size,1);
            g.DrawString(time,big,strong,new RectangleF(GlassCard.Padding-size*.045f,46,room+20,68),line);
            float x=GlassCard.Padding+Measure(g,time,big)+7;
            if(half!=null)g.DrawString(half,small,soft,new RectangleF(x,seconds==null?86-size*.12f:62,60,20),line);
            if(seconds!=null)g.DrawString(seconds,small,soft,new RectangleF(x,half==null?86-size*.12f:82,60,20),line);
            g.DrawString(at.ToString("d MMMM yyyy",culture),Fonts.Get(WidgetKit.Caption,WidgetKit.Regular),soft,new RectangleF(GlassCard.Padding,WidgetKit.Footer-10,room,20),line);
        }
        if(options.Dial)Dial(g,at,WidgetKit.Width-GlassCard.Padding-52,WidgetKit.Height/2f,52);
    }
    static float Measure(Graphics g,string text,Font font){
        return String.IsNullOrEmpty(text)?0:g.MeasureString(text,font,Int32.MaxValue,StringFormat.GenericTypographic).Width;
    }
    void Dial(Graphics g,DateTime at,float x,float y,float r){
        using(var plate=new SolidBrush(Card.Ink(20)))g.FillEllipse(plate,x-r,y-r,2*r,2*r);
        using(var ring=new Pen(Card.Ink(46),1))g.DrawEllipse(ring,x-r,y-r,2*r,2*r);
        for(int i=0;i<12;i++)Hand(g,x,y,i*30,r-(i%3==0?12:9),r-5,i%3==0?2.2f:1.3f,Card.Ink(i%3==0?225:125));
        double minute=at.Minute+(options.Seconds?at.Second/60.0:0),hour=at.Hour%12+minute/60;
        Hand(g,x,y,hour*30,0,r*.50f,4.4f,Card.Ink(250));
        Hand(g,x,y,minute*6,0,r*.76f,3.1f,Card.Ink(250));
        var accent=Card.Light?Color.FromArgb(30,97,202):Tone;
        if(options.Seconds)Hand(g,x,y,at.Second*6,-r*.16f,r*.80f,1.5f,accent);
        using(var hub=new SolidBrush(options.Seconds?accent:Card.Ink(250)))g.FillEllipse(hub,x-3.4f,y-3.4f,6.8f,6.8f);
    }
    static void Hand(Graphics g,float x,float y,double degrees,float from,float to,float width,Color color){
        double a=(degrees-90)*Math.PI/180;float c=(float)Math.Cos(a),s=(float)Math.Sin(a);
        using(var pen=new Pen(color,width){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(pen,x+c*from,y+s*from,x+c*to,y+s*to);
    }
    protected override void Dispose(bool disposing){if(disposing)tick.Dispose();base.Dispose(disposing);}
}
