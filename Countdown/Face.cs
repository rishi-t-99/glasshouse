using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
sealed class Face:GlassCard {
    public const int W=336,H=160;
    public Face(TypeKit fonts,float scale):base(fonts,scale,W,H){}
    public static Color Accent(Countdown e){
        try{if(e!=null&&!String.IsNullOrEmpty(e.color))return ColorTranslator.FromHtml(e.color);}catch(ArgumentException){}
        return Color.FromArgb(161,199,255);
    }
    public void Glass(Frost frost,Rectangle monitor,Point origin,Countdown item){
        Glass(frost,monitor,origin,item,GlassStyle.Default);
    }
    public void Glass(Frost frost,Rectangle monitor,Point origin,Countdown item,GlassStyle style,bool animate=false){
        RenderGlass(frost,monitor,origin,Accent(item),style,animate);
    }
    readonly StringFormat format=new StringFormat(StringFormat.GenericTypographic){FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center};
    void Text(Graphics g,string text,Font f,float x,float cy,float width,int alpha,bool centered=false){
        if(String.IsNullOrEmpty(text))return;
        format.Alignment=centered?StringAlignment.Center:StringAlignment.Near;
        float h=f.Size*1.65f;
        using(var brush=new SolidBrush(Ink(Math.Max(alpha,Contrast.MinimumInk))))g.DrawString(text,f,brush,new RectangleF(x,cy-h*.5f,width,h),format);
    }
    const float Pad=23, FooterY=130, NavX=268, NavGap=41;
    static int FirstDot(Settings s){return Math.Max(0,Math.Min(s.index-2,s.items.Count-5));}
    static float DotX(int count,int i){return NavX+(i-(count-1)*.5f)*11;}
    public int Hit(Settings s,float x,float y,float zoom){
        if(x<0||y<0||x>=W||y>=H)return -1;
        float half=Math.Max(16,14/zoom);
        if(Math.Abs(y-33)<=half && Math.Abs(x-255)<=half)return 1;
        if(Math.Abs(y-33)<=half && Math.Abs(x-298)<=half)return 2;
        if(s.items.Count>1 && Math.Abs(y-FooterY)<=half){
            int count=Math.Min(5,s.items.Count);
            for(int i=0;i<count;i++)
                if(Math.Abs(x-DotX(count,i))<=5.5f)return 10+FirstDot(s)+i;
            if(Math.Abs(x-(NavX-NavGap))<=half)return 4;
            if(Math.Abs(x-(NavX+NavGap))<=half)return 5;
        }
        return y>=55 && y<118?3:0;
    }
    void Pages(Graphics g,Settings s,bool hover){
        if(s.items.Count<2)return;
        int count=Math.Min(5,s.items.Count),first=FirstDot(s);
        for(int i=0;i<count;i++){
            bool on=first+i==s.index;
            float radius=on?3:2.35f;
            using(var b=new SolidBrush(Ink(on?248:hover?165:123)))
                g.FillEllipse(b,DotX(count,i)-radius,FooterY-radius,2*radius,2*radius);
        }
        if(!hover)return;
        using(var pen=new Pen(Ink(229),1.65f)){
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            foreach(int dir in new[]{-1,1}){
                float x=NavX+dir*NavGap;
                g.DrawLines(pen,new[]{new PointF(x-dir*2,FooterY-4),new PointF(x+dir*2,FooterY),new PointF(x-dir*2,FooterY+4)});
            }
        }
    }
    void Tools(Graphics g){
        using(var b=new SolidBrush(Ink(39)))using(var p=new Pen(Ink(248),1.8f)){
            p.StartCap=p.EndCap=LineCap.Round;
            g.FillEllipse(b,240,18,30,30);g.FillEllipse(b,283,18,30,30);
            g.DrawLine(p,249,33,261,33);g.DrawLine(p,255,27,255,39);
            using(var ink=new SolidBrush(Ink(250)))for(int i=-1;i<=1;i++)g.FillEllipse(ink,296.5f+i*6,31.5f,3,3);
        }
    }
    public readonly Dictionary<Rectangle,char> Cells=new Dictionary<Rectangle,char>();
    public Rectangle SecondClip {get{return Rectangle.FromLTRB(Px(P+253),Px(P+62),Px(P+322),Px(P+97));}}
    double lastProgress;
    Countdown measuredEvent;
    int daySlots;
    bool measuredDetail;
    public bool CanPatch(Countdown c,long now){
        return c.Left(now)>0 && Math.Abs(c.Progress(now)-lastProgress)<.008;
    }

    // Fixed digit advances keep neighbouring cells stationary at a rollover.
    void Field(Graphics g,string value,Font font,float x,float y,float advance,
               Dictionary<Rectangle,char> cells,bool detail){
        float top=detail?62:60,bottom=detail?97:118;
        for(int i=0;i<value.Length;i++){
            float left=x+i*advance;
            var bounds=Rectangle.FromLTRB(Px(P+left),Px(P+top),Px(P+left+advance),Px(P+bottom));
            if(cells!=null && Char.IsDigit(value[i]))cells[bounds]=value[i];
            Text(g,value[i].ToString(),font,left-3,y,advance+6,255,true);
        }
    }
    void Digits(Graphics g,Countdown c,long now,Dictionary<Rectangle,char> cells,bool secondsOnly){
        bool approx=!String.IsNullOrEmpty(c.kind);
        if(cells!=null && (measuredEvent!=c || measuredDetail!=c.detail)){
            measuredEvent=c;measuredDetail=c.detail;daySlots=0;
        }
        if(!c.detail){
            long days=c.Days(now);
            string number=(approx?"~":"")+days;
            int count=number.Length;
            if(cells!=null){daySlots=Math.Max(daySlots,count);count=daySlots;}
            float advance=Math.Min(37.5f,151f/count);
            var font=Fonts.Get(advance/.655f,2);
            float width=advance*count;
            Field(g,number,font,20+advance*(count-number.Length),87,advance,cells,false);
            Text(g,days==1?"day":"days",Fonts.Get(count>4?19:23,0),26+width,87+(font.Size-22)*.335f,66,187);
            return;
        }
        long v=c.Seconds(now);
        string[] values={(approx?"~":"")+(v/86400),(v/3600%24).ToString("00"),(v/60%60).ToString("00"),(v%60).ToString("00")};
        string[] units={"DAYS","HOURS","MINUTES","SECONDS"};
        int slots=values[0].Length;
        if(cells!=null){daySlots=Math.Max(daySlots,slots);slots=daySlots;}
        float extra=Math.Min(42,Math.Max(0,slots-3)*11);
        float widthUnit=(310-extra)/4f;
        for(int i=secondsOnly?3:0;i<4;i++){
            float w=widthUnit+(i==0?extra:0),x=13+i*widthUnit+(i==0?0:extra);
            int count=i==0?slots:2;
            float step=Math.Min(21,(w-4)/count);
            var font=Fonts.Get(Math.Min(32,step/.66f),2);
            Field(g,values[i],font,x+(w-count*step)/2+(count-values[i].Length)*step,78,step,cells,true);
            if(!secondsOnly)Text(g,units[i],Fonts.Get(9.5f,1),x,104,w,178,true);
        }
    }
    public void Compose(bool patch){ComposeRegion(patch?SecondClip:Rectangle.Empty);}
    public void Second(Countdown c,long now){
        using(var g=Graphics.FromImage(Content)){
            g.SetClip(SecondClip);
            g.CompositingMode=CompositingMode.SourceCopy;
            g.FillRectangle(Brushes.Transparent,SecondClip);
            g.CompositingMode=CompositingMode.SourceOver;
            Setup(g);
            Digits(g,c,now,Cells,true);
        }
        Compose(true);
    }
    public void PaintContent(Bitmap dest,Countdown c,long now,bool multiple,bool hover,Dictionary<Rectangle,char> cells){
        using(var g=Graphics.FromImage(dest)){
            g.Clear(Color.Transparent);Setup(g);
            if(c==null){
                Text(g,"Your countdown",Fonts.Get(17,1),Pad,28,209,255);
                Text(g,"Add event",Fonts.Get(32,2),Pad,86,292,255);
                return;
            }
            string note=c.note;
            if(c.Left(now)<Countdown.Day){
                string status=c.Left(now)==0?"Time reached":"Less than a day left";
                note=status+(String.IsNullOrEmpty(note)?"":"  ·  "+note);
            }
            float titleWidth=hover?210:290;
            Text(g,c.title,Fonts.Get(17,1),Pad-1,String.IsNullOrEmpty(note)?32:27,titleWidth,253);
            Text(g,note,Fonts.Get(12.5f,0),Pad-.5f,45,Math.Min(225,titleWidth),185);
            Digits(g,c,now,cells,false);
            float limit=multiple?209:313;
            if(!String.IsNullOrEmpty(c.kind)){
                using(var p=Shape(Pad,FooterY-8,53,16,6))using(var b=new SolidBrush(Ink(Contrast.BadgeFill)))g.FillPath(b,p);
                Text(g,"APPROX",Fonts.Get(9,1),Pad,FooterY,53,Contrast.BadgeInk,true);
                Text(g,c.DateLabel(),Fonts.Get(12,0),82,FooterY,limit-82,203);
            }else Text(g,c.DateLabel(),Fonts.Get(12,0),Pad,FooterY,limit-Pad,203);
        }
    }
    public void Draw(Settings s,long now,bool hover){
        var c=s.Current();
        Cells.Clear();
        PaintContent(Content,c,now,s.items.Count>1,hover,Cells);
        lastProgress=c==null?0:c.Progress(now);
        using(var g=Graphics.FromImage(Chrome)){
            g.Clear(Color.Transparent);Setup(g);
            if(hover)Tools(g);
            Pages(g,s,hover);
        }
        Compose(false);
    }
    public void ClipPages(Graphics g,bool hover,float zoom=1){
        // Glyphs stay in the vertically padded band, away from the corner arcs.
        // A rectangular region keeps GDI+ on its fast clip path during a slide.
        int edge=Px(P+3+W*(1-zoom)*.5f);
        g.SetClip(new Rectangle(edge,Px(P+8),Frame.Width-2*edge,Frame.Height-2*Px(P+8)));
        g.ExcludeClip(new Rectangle(Px(P+212),Px(P+117),Px(124),Px(43)));
        if(hover)g.ExcludeClip(new Rectangle(Px(P+237),Px(P),Px(99),Px(52)));
    }
    public override void Dispose(){format.Dispose();base.Dispose();}
}
