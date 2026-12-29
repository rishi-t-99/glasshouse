using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using System.Collections.Generic;

sealed partial class Editor:GlassPanel {
    const int W=412,H=506,Title=0,Note=1,Kind=2,Date=3,Hour=4,Minute=5,Period=6,Month=7,Year=8,Months=9,
        Swatch=10,Custom=17,Delete=18,Cancel=19,Save=20,Exit=21,Up=22,Down=23;
    readonly Countdown original;
    readonly TextBox title=new TextBox(),note=new TextBox();
    readonly string[] types={"","early","mid","late","year","months","summer"};
    readonly string[] names={"Exact date and time","Early in a month","Middle of a month","Late in a month","Early in a year","In a few months","Next summer"};
    readonly RectangleF[] areas=new RectangleF[24];
    readonly List<int> order=new List<int>();
    static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
    static readonly DateTime minDate=new DateTime(1753,1,1),maxDate=new DateTime(9998,12,31);
    DateTime date;
    int kind,year,month,months,hour,minute;
    int focused=Title,hot=-1,pressed=-1;
    string error,typed="";
    long lastKey;
    bool changed,keyboard;
    Color colour;
    public Countdown Result;
    protected override bool NativeInputs {get{return true;}}
    Color FieldColour {get{return Light?Color.FromArgb(239,241,245):Color.FromArgb(33,38,48);}}
    protected override void InkChanged(){
        title.BackColor=note.BackColor=FieldColour;
        title.ForeColor=note.ForeColor=Ink();
    }
    Color Warning {get{return Light?Color.FromArgb(99,5,26):Color.FromArgb(255,219,220);}}
    static int Number(string value,int fallback,int min,int max){
        int n;return Int32.TryParse(value,out n)&&n>=min&&n<=max?n:fallback;
    }
    public Editor(Countdown old,TypeKit fonts,Icon icon,float scale,GlassStyle appearance,Frost frost,Size work)
        :base(fonts,frost,Math.Min(scale,Math.Min(work.Width/(W+20f),work.Height/(H+20f))),appearance,W,H,23){
        original=old;Icon=icon;Text=old==null?"New countdown":"Edit countdown";
        DoubleBuffered=true;
        var value=old??new Countdown{color="#a0dfff",target=Countdown.Epoch(DateTime.Now.AddDays(30))};
        var d=value.Local();
        date=d<minDate?minDate:d>maxDate?maxDate:d.Date;
        hour=d.Hour;minute=d.Minute;
        kind=Math.Max(0,Array.IndexOf(types,value.kind));
        month=Number(value.month,d.Month,1,12);
        year=Number(value.year,Math.Min(9998,Math.Max(1900,d.Year)),1900,9998);
        months=Number(value.n,3,1,1200);
        colour=Face.Accent(value);
        LayoutParts();
        Input(title,Title,value.title,80,fonts);
        Input(note,Note,value.note,120,fonts);
        ActiveControl=title;
    }
    void Input(TextBox field,int part,string value,int limit,TypeKit fonts){
        var box=areas[part];
        field.Text=value??"";field.MaxLength=limit;
        field.AccessibleName=part==Title?"Event":"Note";
        field.BorderStyle=BorderStyle.None;
        field.Font=fonts.Get(14*ScaleFactor,0);
        field.BackColor=FieldColour;field.ForeColor=Ink();
        field.SetBounds(Px(Face.P+box.X+12),Px(Face.P+box.Y+box.Height/2)-field.PreferredHeight/2,
            Px(box.Width-24),field.PreferredHeight);
        Controls.Add(field);
        field.GotFocus+=delegate{popup=-1;focused=part;typed="";PaintPanel();};
        field.MouseDown+=delegate{if(popup>=0)ClosePopup();};
        field.TextChanged+=delegate{if(error!=null){error=null;PaintPanel();}};
    }
    void Part(int id,float x,float y,float w,float h=36){
        areas[id]=new RectangleF(x,y,w,h);
        if(id<Up)order.Add(id);
    }
    void LayoutParts(){
        order.Clear();Array.Clear(areas,0,areas.Length);
        Part(Title,22,76,368);Part(Note,22,143,368);Part(Kind,22,210,368);
        if(kind==0){
            Part(Date,22,256,208);
            Part(Hour,248,261,28,26);Part(Minute,282,261,28,26);Part(Period,313,261,38,26);
        }else if(kind<=4){
            if(kind<4)Part(Month,22,256,208);
            Part(Year,kind==4?22:240,256,150);
        }else if(kind==5)Part(Months,22,256,125);
        if(kind!=6){
            int x=kind==4?138:kind==5?113:356;
            Part(Up,x,257,32,17);Part(Down,x,274,32,17);
        }
        for(int i=0;i<7;i++)Part(Swatch+i,21+i*37,365,34,34);
        Part(Custom,291,365,99,34);
        if(original!=null)Part(Delete,15,449,78,36);
        Part(Cancel,193,449,92,36);Part(Save,294,449,96,36);Part(Exit,362,15,28,28);
    }
    static RectangleF Pad(RectangleF r,float n){r.Inflate(-n,0);return r;}
    void Caption(Graphics g,string text,int y){
        Label(g,text,new RectangleF(23,y,365,19),12,Ink(197),true);
    }
    void Field(Graphics g,int id,string text=null,bool drop=false){
        var r=areas[id];
        bool focus=focused==id;
        Fill(g,r,11,FieldColour);
        Outline(g,r,11,focus?Emphasis:Ink(hot==id?76:33),focus?1.55f:1);
        if(text==null)return;
        var label=Pad(r,12);label.Width-=26;
        Label(g,text,label,14,Ink());
        if(drop)Chevron(g,r.Right-18,r.Y+18,1);
    }
    void Chevron(Graphics g,float x,float y,int dir){
        using(var p=new Pen(Ink(209),1.55f)){
            p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            g.DrawLines(p,new[]{new PointF(x-4,y-2*dir),new PointF(x,y+2*dir),new PointF(x+4,y-2*dir)});
        }
    }
    void ButtonAt(Graphics g,int id,string text){
        var r=areas[id];bool primary=id==Save;
        if(primary)Fill(g,r,12,Emphasis);
        if(hot==id || (!primary && id!=Delete))Fill(g,r,12,Ink(pressed==id?32:hot==id?26:16));
        var colourText=primary?(Light?Color.White:Color.FromArgb(17,37,64)):id==Delete&&hot!=id?Warning:Ink(252);
        Label(g,text,r,13,colourText,primary,StringAlignment.Center);
    }
    void DrawTime(Graphics g){
        var r=new RectangleF(240,256,150,36);
        Fill(g,r,11,FieldColour);
        bool active=focused>=Hour && focused<=Period;
        Outline(g,r,11,active?Emphasis:Ink(40),active?1.55f:1);
        // Separate centred runs keep both hour digits inside their own cell.
        for(int i=Hour;i<=Period;i++){
            if(focused==i || hot==i)Fill(g,areas[i],7,Color.FromArgb(focused==i?66:28,Emphasis));
            string value=i==Hour?((hour+11)%12+1).ToString("00"):i==Minute?minute.ToString("00"):hour<12?"AM":"PM";
            Label(g,value,areas[i],14,Ink(),false,StringAlignment.Center);
        }
        Label(g,":",new RectangleF(274,261,10,26),14,Ink(),false,StringAlignment.Center);
    }
    protected override void DrawControls(Graphics g){
        Label(g,Text,new RectangleF(22,12,330,34),20,Ink(),true);
        Fill(g,areas[Exit],14,Ink(pressed==Exit?58:hot==Exit?45:22));
        using(var p=new Pen(Ink(210),1.55f)){
            p.StartCap=p.EndCap=LineCap.Round;
            g.DrawLine(p,372,25,380,33);g.DrawLine(p,380,25,372,33);
        }
        Caption(g,"Event",52);Field(g,Title);
        Caption(g,"Note (optional)",119);Field(g,Note);
        // Render the picker on the clean glass, without field text behind it.
        if(popup==Date){DrawPopup(g);return;}
        Caption(g,"When",186);Field(g,Kind,names[kind],true);
        if(popup==Kind){DrawPopup(g);return;}
        if(kind==0){
            Field(g,Date,date.ToString("ddd, dd MMM yyyy",Culture),true);DrawTime(g);
        }else if(kind<5){
            if(kind<4)Field(g,Month,Culture.DateTimeFormat.GetMonthName(month),true);
            Field(g,Year,focused==Year && typed!=""?typed:year.ToString());
        }else if(kind==5){
            Field(g,Months,focused==Months && typed!=""?typed:months.ToString());
            Label(g,"months from today",new RectangleF(160,256,226,36),14,Ink(220));
        }
        for(int i=Up;i<=Down && kind!=6;i++){
            var r=areas[i];
            if(hot==i)Fill(g,r,6,Ink(36));
            Chevron(g,r.X+16,r.Y+8.5f,i==Up?-1:1);
        }
        if(popup==Month){DrawPopup(g);return;}
        string hint=error??(kind==0?"Local time":"Estimated for "+Target().ToString("d MMMM yyyy 'at noon'",Culture));
        Label(g,hint,new RectangleF(23,kind==6?256:298,365,22),12,error==null?Ink(188):Warning);
        Caption(g,"Glass accent",337);
        bool preset=false;
        for(int i=0;i<7;i++){
            var r=areas[Swatch+i];var tone=Palette.Presets[i];
            bool chosen=tone.ToArgb()==colour.ToArgb();preset|=chosen;
            // The first one follows the app accent.
            if(i==0)tone=Tone;
            if(chosen||hot==Swatch+i)Outline(g,new RectangleF(r.X+1,r.Y+1,32,32),16,Ink(chosen?246:120),1.65f);
            using(var b=new SolidBrush(tone))g.FillEllipse(b,r.X+4,r.Y+4,26,26);
            using(var p=new Pen(Ink(48),1))g.DrawEllipse(p,r.X+4,r.Y+4,26,26);
            if(i==0)Label(g,"A",new RectangleF(r.X+4,r.Y+4,26,26),12,Palette.Over(tone),true,StringAlignment.Center);
        }
        ButtonAt(g,Custom,"Custom");
        if(!preset)Outline(g,areas[Custom],12,colour,2.4f);
        Hairline(g,22,428,390);
        if(original!=null)ButtonAt(g,Delete,"Delete");
        ButtonAt(g,Cancel,"Cancel");ButtonAt(g,Save,"Save");
        if(keyboard && focused>=Swatch && popup<0){
            var r=areas[focused];r.Inflate(2,2);Outline(g,r,focused<Custom?19:12,Emphasis,1.5f);
        }
    }
    DateTime Target(){
        if(!changed&&original!=null)return original.Local();
        if(kind==0)return date.Date.AddHours(hour).AddMinutes(minute);
        return Countdown.Estimate(types[kind],year,month,months,DateTime.Now);
    }
    void SaveCountdown(){
        if(title.Text.Trim().Length==0){error="Enter an event name.";FocusPart(Title);return;}
        DateTime target=Target();
        if(TimeZoneInfo.Local.IsInvalidTime(target)){error="Choose a valid local time.";PaintPanel();return;}
        long epoch=!changed && original!=null?original.target:Countdown.Epoch(target);int i=kind;
        string label=null;
        if(i>0){
            string ym=target.ToString("MMMM yyyy",CultureInfo.InvariantCulture);
            label=i<=3?new[]{"","Early ","Mid ","Late "}[i]+ym:i==4?"Early "+target.Year:i==6?"Summer "+target.Year:ym;
        }
        Result=new Countdown{title=title.Text.Trim(),note=note.Text.Trim(),color=ColorTranslator.ToHtml(colour),
            kind=i==0?null:types[i],month=month.ToString(),year=year.ToString(),n=months.ToString(),label=label,
            target=epoch,start=original!=null&&original.target==epoch?original.start:Countdown.Now,detail=original!=null&&original.detail};
        DialogResult=DialogResult.OK;
    }
}
