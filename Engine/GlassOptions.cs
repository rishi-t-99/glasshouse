using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

// Import size and tint from earlier installations.
public static class GlassPreferences {
    static string SizeFile(string path){return Path.ChangeExtension(path,"size.txt");}
    public static GlassStyle Read(string path) {
        try {
            if (File.Exists(path)) {
                var fields=File.ReadAllLines(path);
                int amount;
                if (fields.Length==2 && (fields[0]=="light" || fields[0]=="dark") &&
                    Int32.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out amount) &&
                    amount<=100){
                    int percent=100;
                    try{
                        string size=SizeFile(path);
                        if(File.Exists(size) && (!Int32.TryParse(File.ReadAllText(size),out percent) || percent<75 || percent>150))percent=100;
                    }catch(IOException){percent=100;}catch(UnauthorizedAccessException){percent=100;}
                    return new GlassStyle(fields[0]=="light",amount,percent);
                }
            }
        } catch (IOException) {} catch (UnauthorizedAccessException) {} catch (System.Security.SecurityException) {}
        return GlassStyle.Default;
    }
    public static void Write(string path, GlassStyle value) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(SizeFile(path),value.Percent.ToString(CultureInfo.InvariantCulture));
        File.WriteAllLines(path,new[]{value.Light?"light":"dark",value.Level.ToString(CultureInfo.InvariantCulture)});
    }
}

public sealed class GlassOptions : GlassPanel {
    // Every page shares these lines: a heading, its control 28 below, and the
    // next block 24 after that. Rows with a hint are 54 tall, single rows 40.
    internal const int W=460,H=538;
    const int Edge=22,Inner=W-2*Edge,Head=112,Foot=476;
    internal const int Appearance=0,Motion=1,Behaviour=2,Auto=3,Day=4,Night=5,Tint=6,
        Small=7,Medium=8,Large=9,Zoom=10,Match=11,Sixty=12,Thirty=13,Custom=14,
        Minus=15,Number=16,Plus=17,Reduce=18,Startup=19,Lock=20,Snap=21,Normal=22,Desk=23,TopLayer=24,
        Reset=25,Cancel=26,Apply=27,Exit=28,MusicTab=29,CountdownTab=30,Follow=31,Manual=32,ShowLabel=33,Always=34,Hover=35,Off=36,HideEmpty=37,Speed=49;
    internal const int Cycle=38,Idle=39,Period=43,Return=46,Pin=47,Rotate=48,Colour=52,OwnColour=60;
    static readonly int[] Tabs={Appearance,Motion,Behaviour,CountdownTab,MusicTab};
    static readonly string[] TabNames={"Appearance","Motion","Behaviour","Countdown","Music"};
    static readonly float[] TabWidths={100,70,90,90,66};
    // Arrow keys move within a group. Tab stops at each group once.
    static readonly int[][] Groups={Tabs,new[]{Auto,Day,Night},new[]{Small,Medium,Large},new[]{Match,Sixty,Thirty,Custom},
        new[]{Normal,Desk,TopLayer},new[]{Follow,Manual},new[]{Always,Hover,Off},new[]{Idle,Idle+1,Idle+2,Idle+3},new[]{Period,Period+1,Period+2},new[]{Speed,Speed+1,Speed+2},new[]{Colour,Colour+1,Colour+2,Colour+3,Colour+4,Colour+5,Colour+6,Colour+7,OwnColour}};
    readonly Timer pending=new Timer{Interval=32};
    readonly Action<Preferences> preview;
    readonly RectangleF[] areas=new RectangleF[61];
    readonly bool startupAvailable;
    Preferences value;
    int tab,hot=-1,pressed=-1,focused=Tint;
    bool keyboard;
    string typed="";
    long lastDigit;
    public GlassStyle Value {get{return value.Style;}}
    public Preferences Choices {get{return value;}}
    public GlassOptions(Preferences initial,float dpi,Action<Preferences> apply,TypeKit fonts,Frost wallpaper,bool available=true)
        :base(fonts,wallpaper,dpi,initial.Style,W,H,23){
        Text=Application.ProductName+" settings";preview=apply;value=initial;startupAvailable=available;
        pending.Tick+=delegate{pending.Stop();preview(value);};
        LayoutControls();
    }
    public void ShowNear(Rectangle widget,Rectangle work){
        int y=widget.Bottom+Px(2);
        if(y+Height>work.Bottom)y=widget.Top-Height-Px(2);
        int x=widget.Left+(widget.Width-Width)/2;
        if(y<work.Top){
            y=widget.Top;
            x=widget.Right+Width<=work.Right?widget.Right:widget.Left-Width;
        }
        Location=ClampTo(new Point(x,y),work);
    }
    void LayoutControls(){
        Array.Clear(areas,0,areas.Length);
        float at=Edge;
        for(int i=0;i<Tabs.Length;i++){areas[Tabs[i]]=new RectangleF(at,58,TabWidths[i],36);at+=TabWidths[i];}
        if(tab==Appearance){
            Group(Auto,3,Head+28);
            for(int i=0;i<9;i++)areas[Colour+i]=new RectangleF(W-Edge-9*31+i*31,192,31,34);
            areas[Tint]=new RectangleF(Edge,270,Inner,32);
            Group(Small,3,376);
            areas[Zoom]=new RectangleF(Edge,422,Inner,28);
        }else if(tab==Motion){
            areas[Match]=new RectangleF(Edge,Head+28,146,36);
            for(int i=0;i<3;i++)areas[Sixty+i]=new RectangleF(Edge+146+i*90,Head+28,90,36);
            if(value.RateMode==3){
                areas[Minus]=new RectangleF(W-Edge-172,184,38,34);
                areas[Number]=new RectangleF(W-Edge-130,184,88,34);
                areas[Plus]=new RectangleF(W-Edge-38,184,38,34);
            }
            Beside(Speed,240);Tall(Reduce,284);Beside(Always,364);
        }else if(tab==CountdownTab){
            Tall(Cycle,Head-6);
            Group(Idle,4,198);Group(Period,3,286);
            areas[Return]=new RectangleF(Edge-10,336,Inner+20,40);
            areas[Pin]=new RectangleF(Edge-10,378,Inner+20,40);
        }else if(tab==MusicTab){
            Group(Follow,2,Head+28);
            Tall(ShowLabel,200);Tall(Rotate,258);Tall(HideEmpty,316);
        }else{
            Tall(Startup,Head-6);Tall(Lock,Head+52);Tall(Snap,Head+110);
            Group(Normal,3,330);
        }
        areas[Reset]=new RectangleF(Edge-8,Foot+13,122,36);
        areas[Cancel]=new RectangleF(W-Edge-188,Foot+13,90,36);
        areas[Apply]=new RectangleF(W-Edge-90,Foot+13,90,36);
        areas[Exit]=new RectangleF(W-Edge-28,17,28,28);
    }
    void Tall(int i,int y){areas[i]=new RectangleF(Edge-10,y,Inner+20,54);}
    // Three choices on the same line as their name.
    void Beside(int start,int y){for(int i=0;i<3;i++)areas[start+i]=new RectangleF(W-Edge-294+i*98,y,98,36);}
    void Group(int start,int count,int y){
        float width=Inner/(float)count;
        for(int i=0;i<count;i++)areas[start+i]=new RectangleF(Edge+i*width,y,width,36);
    }
    void Commit(bool slider=false){
        bool recolour=style.Light!=Value.Light || style.Auto!=Value.Auto || Palette.Chosen!=value.Accent;
        Palette.Chosen=value.Accent;
        bool glass=recolour || style.Level!=Value.Level;
        style=Value;
        if(!slider){pending.Stop();preview(value);}
        else if(!pending.Enabled)pending.Start();
        LayoutControls();PaintPanel(glass);
    }
    internal void SetForTest(GlassStyle next){value.Style=next;Commit();}
    void Line(Graphics g,string name,int y,string right=""){
        Label(g,name,new RectangleF(Edge,y,220,22),13,Ink(250),true);
        Label(g,right,new RectangleF(W-Edge-220,y,220,22),12.5f,Ink(205),false,StringAlignment.Far);
    }
    void Hint(Graphics g,string text,int y){
        Label(g,text,new RectangleF(Edge,y,Inner,20),12,Ink(190));
    }
    protected override void DrawControls(Graphics g){
        Label(g,"Settings",new RectangleF(Edge,14,240,34),21,Ink(),true);
        Fill(g,areas[Exit],14,Ink(pressed==Exit?58:hot==Exit?45:22));
        using(var p=new Pen(Ink(205),1.55f)){
            p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            float x=areas[Exit].X+10,y=areas[Exit].Y+10;
            g.DrawLine(p,x,y,x+8,y+8);g.DrawLine(p,x+8,y,x,y+8);
        }
        Segment(g,Appearance,tab,TabNames);
        if(Turning)DrawTurn(g);else DrawPage(g);
        Hairline(g,Edge,Foot,W-Edge);
        Button(g,Reset,"Reset defaults");Button(g,Cancel,"Cancel");Button(g,Apply,"Apply");
        if(keyboard || focused==Number){
            var box=areas[focused];box.Inflate(2,2);Outline(g,box,14,Emphasis,1.5f);
        }
    }
    // Changing page. Old pages are kept as pictures and the new one stays live.
    const int PageTop=Head-14;
    readonly PageMotion turn=new PageMotion();
    readonly System.Diagnostics.Stopwatch turning=new System.Diagnostics.Stopwatch();
    readonly System.Collections.Generic.Dictionary<int,Bitmap> leaves=new System.Collections.Generic.Dictionary<int,Bitmap>();
    LiquidPages liquid;
    // The speed setting stretches time rather than the movement itself.
    double TurnTime {get{return turning.Elapsed.TotalMilliseconds*PageMotion.Duration/GlassMorph.Timed((int)PageMotion.Duration);}}
    bool Turning {get{return turn.Active;}}
    protected override bool InnerMotion {get{return turn.Active || Array.Exists(pills,pill=>pill!=null && pill.Moving);}}
    Bitmap Leaf(int slot){
        Bitmap page;
        if(!leaves.TryGetValue(slot,out page)){
            page=new Bitmap(Width,Px(Foot-PageTop),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);leaves[slot]=page;
        }
        return page;
    }
    void PaintLeaf(int slot){
        using(var layer=Graphics.FromImage(Leaf(slot))){
            layer.Clear(Color.Transparent);
            layer.ScaleTransform(ScaleFactor,ScaleFactor);layer.TranslateTransform(GlassCard.P,-PageTop);
            layer.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            layer.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            DrawPage(layer);
        }
    }
    void OpenTab(int next){
        bool animate=Animates && next!=tab;
        if(animate){
            if(!turn.Active){DropLeaves();turning.Restart();}
            PaintLeaf(turn.Target);
            turn.Step(Array.IndexOf(Tabs,next)>Array.IndexOf(Tabs,tab)?1:-1,TurnTime);
        }
        // Rows on another page are not the same row, so nothing glides between them.
        for(int i=1;i<pills.Length;i++)if(pills[i]!=null)pills[i].Forget();
        tab=next;hot=-1;LayoutControls();
    }
    void DropLeaves(){
        foreach(var page in leaves.Values)page.Dispose();
        leaves.Clear();turn.Reset();turning.Reset();
    }
    void DrawTurn(Graphics g){
        double ms=TurnTime;
        if(turn.Finished(ms) || !Animates){DropLeaves();DrawPage(g);return;}
        PaintLeaf(turn.Target);
        if(liquid==null)liquid=new LiquidPages(Leaf(turn.Target).Size,ScaleFactor);
        var saved=g.Save();g.ResetTransform();g.TranslateTransform(0,Px(GlassCard.P+PageTop));
        liquid.Draw(g,turn.At(ms),Leaf,Light);
        g.Restore(saved);
        RequestInner();
    }
    void DrawPage(Graphics g){
        if(tab==Appearance){
            Line(g,"Theme",Head,Value.Auto?"Follows wallpaper":"");
            Segment(g,Auto,Value.Auto?Auto:Value.Light?Day:Night,"Auto","Light","Dark");
            Colours(g);
            Line(g,"Tint and blur",244,String.Format("{0:0.#}%  ·  {1:0.#} px",Value.Tint*100,Value.Radius));
            Track(g,Tint,Value.Level/100f,"Clear","Tinted");
            Line(g,"Widget size",348,Value.Percent+"%");
            Segment(g,Small,Value.Percent==75?Small:Value.Percent==100?Medium:Value.Percent==150?Large:-1,"Small","Medium","Large");
            Track(g,Zoom,(Value.Percent-75)/75f,"75%","150%");
        }else if(tab==Motion){
            int hz=DragClock.Rate(Screen.FromControl(this));
            Line(g,"Frame rate",Head,value.RateMode==0?hz+" Hz display":DisplayFrames.Target(value.Limit,hz)+" of "+hz+" fps");
            Segment(g,Match,Match+value.RateMode,"Match display","60 fps","30 fps","Custom");
            if(value.RateMode==3){
                Label(g,"Type 10 to 500",new RectangleF(Edge,184,170,34),12.5f,Ink(205));
                Button(g,Minus,"−");Button(g,Plus,"+");
                Button(g,Number,typed.Length>0?typed+"|":value.Custom+" fps");
            }else Hint(g,value.RateMode==0?"Recommended for smooth motion.":"Applies to slides, digits, popups and dragging.",188);
            Hairline(g,Edge,228,W-Edge);
            Label(g,"Animation speed",new RectangleF(Edge,240,120,36),13,Ink(250),true);
            Segment(g,Speed,Speed+value.Speed,"Slow","Normal","Fast");
            Toggle(g,Reduce,"Reduce motion","Skip transitions and popup effects.",value.Reduced);
            Hairline(g,Edge,351,W-Edge);
            Label(g,"Long text",new RectangleF(Edge,364,116,36),13,Ink(250),true);
            Segment(g,Always,Always+value.Marquee,"Always","Hover only","Off");
        }else if(tab==CountdownTab){
            Toggle(g,Cycle,"Auto cycle","Move through your events when the widget is idle.",value.AutoCycle);
            Line(g,"Start after",170);
            Segment(g,Idle,Idle+Array.IndexOf(Preferences.IdleChoices,value.IdleMinutes),"1 min","3 min","5 min","10 min");
            Line(g,"Switch every",258);
            Segment(g,Period,Period+Array.IndexOf(Preferences.SwitchChoices,value.SwitchSeconds),"10 sec","30 sec","60 sec");
            CompactToggle(g,Return,"Return to first after each loop",value.ReturnFirst);
            CompactToggle(g,Pin,"Stay on events due within 24 hours",value.PinUrgent);
        }else if(tab==MusicTab){
            Line(g,"Sources",Head);
            Segment(g,Follow,value.Manual?Manual:Follow,"Auto follow","Manual");
            Hairline(g,Edge,190,W-Edge);
            Toggle(g,ShowLabel,"Show record label","Sends album and artist to MusicBrainz.",value.ShowLabel);
            Toggle(g,Rotate,"Rotate album and label","Alternate them at the bottom of the card.",value.RotateLabel);
            Toggle(g,HideEmpty,"Hide when nothing is playing","Fade out after 5 seconds. Paused music stays.",value.HideEmpty);
        }else{
            Toggle(g,Startup,"Start with Windows",startupAvailable?"Open "+Application.ProductName+" when you sign in.":"Windows has disabled this option.",value.Startup);
            Toggle(g,Lock,"Lock position","Prevent accidental dragging.",value.Locked);
            Toggle(g,Snap,"Snap to desktop","Top centre and corners. Hold Shift to bypass.",value.Snap);
            Hairline(g,Edge,286,W-Edge);
            Line(g,"Window position",302);
            Segment(g,Normal,value.Top?TopLayer:value.Normal?Normal:Desk,"Normal","Desktop only","Always on top");
            Hint(g,value.Top?"Keep the widgets above other windows.":value.Normal?"Allow other windows to cover the widgets.":"Keep the widgets behind other windows.",378);
        }
    }
    void Colours(Graphics g){
        Label(g,"Accent colour",new RectangleF(Edge,190,130,20),13,Ink(250),true);
        Label(g,Palette.Name(value.Accent),new RectangleF(Edge,209,130,18),12,Ink(200));
        int chosen=ColourPart();
        for(int i=0;i<9;i++){
            var box=areas[Colour+i];float x=box.X+box.Width/2,y=box.Y+box.Height/2;
            bool own=i==8,filled=!own || chosen==OwnColour;
            var tone=i==0?Automatic:own?Tone:Palette.Presets[i-1];
            if(chosen==Colour+i || hot==Colour+i)using(var ring=new Pen(Ink(chosen==Colour+i?246:120),1.65f))g.DrawEllipse(ring,x-13.5f,y-13.5f,27,27);
            if(filled)using(var dot=new SolidBrush(tone))g.FillEllipse(dot,x-10,y-10,20,20);
            using(var rim=new Pen(Ink(filled?60:150),1))g.DrawEllipse(rim,x-10,y-10,20,20);
            // A stands for automatic, from the wallpaper.
            if(i==0)Label(g,"A",new RectangleF(x-10,y-10,20,20),11,Palette.Over(tone),true,StringAlignment.Center);
            if(own)Label(g,"+",new RectangleF(x-10,y-11,20,20),14,filled?Palette.Over(tone):Ink(),false,StringAlignment.Center);
        }
    }
    int ColourPart(){
        int i=Array.FindIndex(Palette.Presets,tone=>tone.ToArgb()==value.Accent);
        return value.Accent==0?Colour:i<0?OwnColour:Colour+1+i;
    }
    void PickColour(){
        using(var picker=new ColorDialog{FullOpen=true,Color=Tone})
            if(picker.ShowDialog(this)==DialogResult.OK)value.Accent=picker.Color.ToArgb();
    }
    void Button(Graphics g,int i,string name){
        var box=areas[i];
        if(i==Apply)Fill(g,box,12,Emphasis);
        if(hot==i || (i!=Reset&&i!=Apply))Fill(g,box,12,Ink(pressed==i?32:hot==i?25:16));
        Label(g,name,box,i==Plus||i==Minus?18:12.5f,i==Apply?(Light?Color.White:Color.FromArgb(17,37,64)):Ink(250),i==Apply,StringAlignment.Center);
    }
    void CompactToggle(Graphics g,int i,string name,bool on){
        var box=areas[i];
        if(hot==i)Fill(g,box,12,Ink(14));
        Label(g,name,new RectangleF(Edge,box.Y,Inner-60,box.Height),13,Ink());
        Pill(g,new RectangleF(W-Edge-41,box.Y+(box.Height-23)/2,41,23),on);
    }
    void Toggle(Graphics g,int i,string name,string hint,bool on){
        var box=areas[i];
        if(hot==i)Fill(g,box,14,Ink(14));
        Label(g,name,new RectangleF(Edge,box.Y+7,Inner-60,20),13,Ink(EnabledAt(i)?250:Contrast.MinimumInk),true);
        Label(g,hint,new RectangleF(Edge,box.Y+27,Inner-60,20),12,Ink(hot==i?221:190));
        Pill(g,new RectangleF(W-Edge-41,box.Y+15.5f,41,23),on,EnabledAt(i));
    }
    void Segment(Graphics g,int start,int selected,params string[] labels){
        var first=areas[start];
        Fill(g,new RectangleF(first.X,first.Y,W-Edge-first.X,first.Height),12,Color.FromArgb(Light?25:55,0,0,0));
        var pill=pills[start]??(pills[start]=new LiquidPill());
        if(selected<0)pill.Forget();
        else{
            var place=areas[selected];place.Inflate(-3,-3);
            pill.Place(place,Animates && !(Turning && start!=Appearance));
            // The frosted pill clears as it lifts.
            float rest=1-pill.Lift;var at=pill.Box;
            Fill(g,at,9,Color.FromArgb((int)((Light?218:40)*rest),Color.White));
            Outline(g,at,9,Color.FromArgb((int)(60*rest),Color.White),.8f);
        }
        if(pill.Moving){
            var strip=new RectangleF(first.X-14,first.Y-14,W-Edge-first.X+28,first.Height+28);
            pill.Draw(g,strip,ScaleFactor,Light,layer=>Names(layer,start,Nearest(start,labels.Length,pill.Box),labels));
            RequestInner();
        }else Names(g,start,selected,labels);
    }
    readonly LiquidPill[] pills=new LiquidPill[61];
    int Item(int start,int n){return start==Appearance?Tabs[n]:start+n;}
    // The name under the drop is the bold one while it moves.
    int Nearest(int start,int count,RectangleF box){
        int best=0;float least=Single.MaxValue;
        for(int n=0;n<count;n++){
            var area=areas[Item(start,n)];float away=Math.Abs(area.X+area.Width/2-box.X-box.Width/2);
            if(away<least){least=away;best=Item(start,n);}
        }
        return best;
    }
    void Names(Graphics g,int start,int selected,string[] labels){
        for(int n=0;n<labels.Length;n++){
            int i=Item(start,n);
            var box=areas[i];box.Inflate(-3,-3);
            bool current=i==selected;
            if(!current && hot==i)Fill(g,box,9,Ink(22));
            Label(g,labels[n],box,12.5f,Ink(current?255:hot==i?236:218),current,StringAlignment.Center);
        }
    }
    void Track(Graphics g,int id,float progress,string low,string high){
        float y=areas[id].Y+areas[id].Height/2,x=TrackLeft+TrackLength*progress;
        Fill(g,new RectangleF(Edge,y-3,Inner,6),3,Ink(44));
        Fill(g,new RectangleF(Edge,y-3,x-Edge,6),3,Emphasis);
        using(var shadow=new SolidBrush(Color.FromArgb(44,0,0,0)))g.FillEllipse(shadow,x-10,y-9,20,21);
        g.FillEllipse(Brushes.White,x-9,y-9,18,18);
        if(hot==id||pressed==id)using(var pen=new Pen(Emphasis,1.6f))g.DrawEllipse(pen,x-10,y-10,20,20);
        Label(g,low,new RectangleF(Edge,y+10,110,20),12,Ink(190));
        Label(g,high,new RectangleF(W-Edge-110,y+10,110,20),12,Ink(190),false,StringAlignment.Far);
    }
    const float TrackLeft=Edge+9,TrackLength=Inner-18;
    bool EnabledAt(int i){return !areas[i].IsEmpty && (i!=Startup||startupAvailable);}
    int Hit(Point point){
        var p=Local(point);
        for(int i=0;i<areas.Length;i++)if(EnabledAt(i)&&areas[i].Contains(p))return i;
        return -1;
    }
    void UpdateSlider(Point point){
        double t=Math.Max(0,Math.Min(1,(Local(point).X-TrackLeft)/TrackLength));
        value.Style=new GlassStyle(Value.Light,focused==Tint?(int)Math.Round(t*100):Value.Level,
            focused==Zoom?75+(int)Math.Round(t*75):Value.Percent,Value.Auto);
        Commit(true);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(pressed==Tint||pressed==Zoom)UpdateSlider(e.Location);
        int next=Hit(e.Location);
        if(hot==next)return;
        hot=next;Cursor=hot>=0?Cursors.Hand:Cursors.Default;PaintPanel();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=-1;PaintPanel();}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        keyboard=false;pressed=Hit(e.Location);typed="";
        if(pressed<0){
            if(Local(e.Location).Y<50){
                Desktop.Drag(Handle);
                Location=ClampTo(Location,Screen.FromControl(this).WorkingArea);
                PaintPanel(true);
            }
            return;
        }
        Capture=true;focused=pressed;
        if(pressed==Tint||pressed==Zoom)UpdateSlider(e.Location);
        PaintPanel();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        int i=pressed;pressed=-1;Capture=false;
        if(i==Tint||i==Zoom)UpdateSlider(e.Location);
        else if(i>=0 && i==Hit(e.Location))Execute(i);
        if(!IsDisposed && Visible)PaintPanel();
    }
    void Execute(int i){
        if(i==Apply || i==Cancel || i==Exit){
            pending.Stop();
            DialogResult=i==Apply?DialogResult.OK:DialogResult.Cancel;
            Close();return;
        }
        if(i==Follow || i==Manual)value.Manual=i==Manual;
        if(i==ShowLabel)value.ShowLabel=!value.ShowLabel;
        if(i==Rotate)value.RotateLabel=!value.RotateLabel;
        if(i==Cycle)value.AutoCycle=!value.AutoCycle;
        if(i==Pin)value.PinUrgent=!value.PinUrgent;
        if(i==Return)value.ReturnFirst=!value.ReturnFirst;
        if(i>=Idle && i<Period)value.IdleMinutes=Preferences.IdleChoices[i-Idle];
        if(i>=Period && i<Return)value.SwitchSeconds=Preferences.SwitchChoices[i-Period];
        if(i==HideEmpty)value.HideEmpty=!value.HideEmpty;
        if(i>=Always && i<=Off)value.Marquee=i-Always;
        if(Array.IndexOf(Tabs,i)>=0){OpenTab(i);focused=i;PaintPanel();return;}
        if(i==Reset){value=Preferences.Default;typed="";}
        if(i>=Auto && i<=Night)value.Style=new GlassStyle(i==Day,Value.Level,Value.Percent,i==Auto);
        if(i==Colour)value.Accent=0;
        if(i>Colour && i<OwnColour)value.Accent=Palette.Presets[i-Colour-1].ToArgb();
        if(i==OwnColour)PickColour();
        if(i>=Small && i<=Large)value.Style=new GlassStyle(Value.Light,Value.Level,i==Small?75:i==Large?150:100,Value.Auto);
        if(i>=Match && i<=Custom){value.RateMode=i-Match;if(i==Custom && !keyboard)focused=Number;}
        if(i==Minus||i==Plus)value.Custom=Math.Max(10,Math.Min(500,value.Custom+(i==Plus?1:-1)));
        if(i>=Speed && i<=Speed+2)value.Speed=i-Speed;
        if(i==Reduce)value.Reduced=!value.Reduced;
        if(i==Lock)value.Locked=!value.Locked;
        if(i==Snap)value.Snap=!value.Snap;
        if(i==Startup&&startupAvailable)value.Startup=!value.Startup;
        if(i>=Normal && i<=TopLayer){value.Top=i==TopLayer;value.Normal=i==Normal;}
        Commit();
        if(i>=Speed && i<=Speed+2)Replay();
    }
    // A group is reached through its current choice.
    int Representative(int i){
        var group=Array.Find(Groups,g=>Array.IndexOf(g,i)>=0);
        if(group==null)return i;
        int chosen=group==Tabs?tab:group[0]==Auto?(Value.Auto?Auto:Value.Light?Day:Night):
            group[0]==Small?(Value.Percent==75?Small:Value.Percent==150?Large:Medium):group[0]==Match?Match+value.RateMode:
            group[0]==Normal?(value.Top?TopLayer:value.Normal?Normal:Desk):group[0]==Follow?(value.Manual?Manual:Follow):
            group[0]==Colour?ColourPart():group[0]==Speed?Speed+value.Speed:group[0]==Always?Always+value.Marquee:group[0]==Idle?Idle+Array.IndexOf(Preferences.IdleChoices,value.IdleMinutes):
            Period+Array.IndexOf(Preferences.SwitchChoices,value.SwitchSeconds);
        return chosen;
    }
    // Follow the page from top to bottom, then the buttons, then close.
    System.Collections.Generic.List<int> Stops(){
        var list=new System.Collections.Generic.List<int>();
        for(int i=0;i<areas.Length;i++)if(EnabledAt(i) && Representative(i)==i)list.Add(i);
        list.Sort((a,b)=>{
            if(a==Exit || b==Exit)return a==b?0:a==Exit?1:-1;
            int rows=areas[a].Y.CompareTo(areas[b].Y);
            return rows!=0?rows:areas[a].X.CompareTo(areas[b].X);
        });
        return list;
    }
    // Checks name the control instead of counting key presses.
    internal void Go(int control){
        if(Array.IndexOf(Tabs,control)>=0)Execute(control);
        if(!EnabledAt(control))throw new InvalidOperationException("Settings control "+control+" is not on this page");
        focused=control;keyboard=true;
    }
    internal bool HandleKey(Keys keys){
        Keys key=keys&Keys.KeyCode;
        keyboard=true;
        if(key==Keys.Escape){Execute(Cancel);return true;}
        if(focused==Number){
            int digit=key>=Keys.D0&&key<=Keys.D9?key-Keys.D0:key>=Keys.NumPad0&&key<=Keys.NumPad9?key-Keys.NumPad0:-1;
            if(digit>=0 || key==Keys.Back){
                long now=DateTime.UtcNow.Ticks;
                if(key==Keys.Back)typed=typed.Length==0?"":typed.Substring(0,typed.Length-1);
                else{
                    if(now-lastDigit>15000000 || typed.Length>=3)typed="";
                    typed+=digit;
                }
                lastDigit=now;
                if(typed.Length>0)value.Custom=Math.Max(10,Math.Min(500,int.Parse(typed)));
                Commit();return true;
            }
            if(key==Keys.Enter){typed="";PaintPanel();return true;}
        }
        typed="";
        if(key==Keys.Enter || key==Keys.Space){
            Execute(focused==Tint||focused==Zoom?Apply:focused);return true;
        }
        bool shift=(keys&Keys.Shift)!=0;
        if(key==Keys.Tab && (keys&Keys.Control)!=0)Execute(Tabs[(Array.IndexOf(Tabs,tab)+(shift?Tabs.Length-1:1))%Tabs.Length]);
        else if(key==Keys.Tab){
            var stops=Stops();
            int at=stops.IndexOf(Representative(focused));
            focused=stops[(at+(shift?stops.Count-1:1)+stops.Count)%stops.Count];
        }else if(key==Keys.Left||key==Keys.Down||key==Keys.Right||key==Keys.Up||key==Keys.Home||key==Keys.End){
            int dir=key==Keys.Left||key==Keys.Down?-1:1;
            if(focused==Tint||focused==Zoom){
                int delta=dir*(shift?(focused==Zoom?5:10):1);
                int level=focused==Tint?(key==Keys.Home?0:key==Keys.End?100:Value.Level+delta):Value.Level;
                int size=focused==Zoom?(key==Keys.Home?75:key==Keys.End?150:Value.Percent+delta):Value.Percent;
                value.Style=new GlassStyle(Value.Light,level,size,Value.Auto);Commit(true);
            }else if(focused==Number){
                value.Custom=key==Keys.Home?10:key==Keys.End?500:Math.Max(10,Math.Min(500,value.Custom+dir*(shift?10:1)));
                Commit();
            }else{
                var group=Array.Find(Groups,g=>Array.IndexOf(g,focused)>=0);
                if(group==null)return false;
                int count=group.Length,at=Array.IndexOf(group,focused);
                focused=group[key==Keys.Home?0:key==Keys.End?count-1:(at+dir+count)%count];
                // Passing over the custom colour must not open its dialog.
                if(focused!=OwnColour)Execute(focused);
            }
        }else return false;
        PaintPanel();return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        return HandleKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            pending.Dispose();DropLeaves();
            if(liquid!=null){liquid.Dispose();liquid=null;}
            foreach(var pill in pills)if(pill!=null)pill.Dispose();
        }
        base.Dispose(disposing);
    }
}
}
