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
    const int W=380,H=478;
    const int Appearance=0,Motion=1,Behaviour=2,Auto=3,Day=4,Night=5,Tint=6,
        Small=7,Medium=8,Large=9,Zoom=10,Match=11,Sixty=12,Thirty=13,Custom=14,
        Minus=15,Number=16,Plus=17,Reduce=18,Startup=19,Lock=20,Snap=21,Normal=22,Desk=23,TopLayer=24,
        Reset=25,Cancel=26,Apply=27,Exit=28,Extra=29,Widgets=30,Follow=31,Manual=32,ShowLabel=33,Always=34,Hover=35,Off=36,HideEmpty=37;
    const int Cycle=38,Idle=39,Period=43,Return=46,Pin=47,Rotate=48;
    static readonly int[] Tabs={Appearance,Motion,Behaviour,Widgets};
    public string ExtraLabel {get;set;}
    public bool ExtraEnabled {get;set;}
    readonly Timer pending=new Timer{Interval=32};
    readonly Action<Preferences> preview;
    readonly RectangleF[] areas=new RectangleF[49];
    readonly bool startupAvailable;
    Preferences value;
    int tab,hot=-1,pressed=-1,focused=Tint;
    bool keyboard;
    string typed="";
    long lastDigit;
    public GlassStyle Value {get{return value.Style;}}
    public Preferences Choices {get{return value;}}
    public GlassOptions(Preferences initial,float dpi,Action<Preferences> apply,TypeKit fonts,Frost wallpaper,Color accent,bool available=true)
        :base(fonts,wallpaper,dpi,initial.Style,accent,W,H,23){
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
        for(int i=0;i<Tabs.Length;i++)areas[Tabs[i]]=new RectangleF(20+i*85,59,85,35);
        if(tab==Appearance){
            Group(Auto,3,139);Group(Small,3,316);
            areas[Tint]=new RectangleF(19,222,342,32);
            areas[Zoom]=new RectangleF(19,359,342,32);
        }else if(tab==Motion){
            areas[Match]=new RectangleF(20,125,118,35);
            areas[Sixty]=new RectangleF(138,125,71,35);
            areas[Thirty]=new RectangleF(209,125,71,35);
            areas[Custom]=new RectangleF(280,125,80,35);
            if(value.RateMode==3){
                areas[Minus]=new RectangleF(195,163,38,34);
                areas[Number]=new RectangleF(235,163,85,34);
                areas[Plus]=new RectangleF(322,163,38,34);
            }
            areas[Reduce]=new RectangleF(20,198,340,34);
            areas[Cycle]=new RectangleF(20,236,340,34);
            Group(Idle,4,271,128);Group(Period,3,308,128);
            areas[Return]=new RectangleF(20,344,340,33);
            areas[Pin]=new RectangleF(20,377,340,33);
        }else if(tab==Widgets){
            Group(Always,3,135);Group(Follow,2,218);
            areas[ShowLabel]=new RectangleF(20,256,340,55);
            areas[Rotate]=new RectangleF(20,316,340,35);
            areas[HideEmpty]=new RectangleF(20,353,340,55);
        }else{
            for(int i=Startup;i<=Snap;i++)areas[i]=new RectangleF(20,106+(i-Startup)*58,340,55);
            Group(Normal,3,322);
            areas[Extra]=new RectangleF(20,358,340,53);
        }
        areas[Reset]=new RectangleF(16,426,116,35);
        areas[Cancel]=new RectangleF(178,426,86,35);
        areas[Apply]=new RectangleF(272,426,88,35);
        areas[Exit]=new RectangleF(332,16,28,28);
    }
    void Group(int start,int count,int y,int left=20){
        float width=(360f-left)/count;
        for(int i=0;i<count;i++)areas[start+i]=new RectangleF(left+i*width,y,width,35);
    }
    void Commit(bool slider=false){
        bool recolour=style.Light!=Value.Light || style.Auto!=Value.Auto;
        bool glass=recolour || style.Level!=Value.Level;
        style=Value;
        if(!slider){pending.Stop();preview(value);}
        else if(!pending.Enabled)pending.Start();
        LayoutControls();PaintPanel(glass);
    }
    internal void SetForTest(GlassStyle next){value.Style=next;Commit();}
    void Line(Graphics g,string name,int y,string right=""){
        Label(g,name,new RectangleF(21,y,158,23),13,Ink(248),true);
        Label(g,right,new RectangleF(154,y,205,23),12.5f,Ink(205),false,StringAlignment.Far);
    }
    void Hint(Graphics g,string text,int y){
        Label(g,text,new RectangleF(21,y,338,22),12,Ink(186));
    }
    protected override void DrawControls(Graphics g){
        Label(g,"Settings",new RectangleF(21,13,240,34),21,Ink(),true);
        Fill(g,areas[Exit],14,Ink(pressed==Exit?58:hot==Exit?45:22));
        using(var p=new Pen(Ink(205),1.55f)){
            p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            g.DrawLine(p,342,26,350,34);g.DrawLine(p,350,26,342,34);
        }
        Segment(g,Appearance,tab,"Appearance","Motion","Behaviour","Widgets");
        if(tab==Appearance){
            Line(g,"Appearance",111,Value.Auto?"Follows wallpaper":"");
            Segment(g,Auto,Value.Auto?Auto:Value.Light?Day:Night,"Auto","Light","Dark");
            Line(g,"Tint and blur",195,String.Format("{0:0.#}%  ·  {1:0.#} px",Value.Tint*100,Value.Radius));
            Track(g,Tint,Value.Level/100f,238,"Clear","Tinted");
            Hairline(g,21,280,359);
            Line(g,"Widget size",288,Value.Percent+"%");
            Segment(g,Small,Value.Percent==75?Small:Value.Percent==100?Medium:Value.Percent==150?Large:-1,"Small","Medium","Large");
            Track(g,Zoom,(Value.Percent-75)/75f,375,"75%","150%");
        }else if(tab==Motion){
            int hz=DragClock.Rate(Screen.FromControl(this));
            Line(g,"Frame rate",100,hz+" Hz display");
            Segment(g,Match,Match+value.RateMode,"Match display","60 fps","30 fps","Custom");
            if(value.RateMode==3){
                Label(g,"Custom rate (10–500 fps)",new RectangleF(21,165,171,28),12,Ink(),true);
                Button(g,Minus,"−");Button(g,Plus,"+");
                Button(g,Number,typed.Length>0?typed+"|":value.Custom+" fps");
            }else{
                Hint(g,value.RateMode==0?"Recommended for your monitor's refresh rate.":"Applies to slides, digits, popups and dragging.",166);
            }
            CompactToggle(g,Reduce,"Reduce motion",value.Reduced);
            Hairline(g,21,234,359);
            CompactToggle(g,Cycle,"Auto cycle",value.AutoCycle);
            Label(g,"Start after",new RectangleF(22,271,102,35),12.5f,Ink());
            Segment(g,Idle,Idle+Array.IndexOf(Preferences.IdleChoices,value.IdleMinutes),"1m","3m","5m","10m");
            Label(g,"Switch every",new RectangleF(22,308,102,35),12.5f,Ink());
            Segment(g,Period,Period+Array.IndexOf(Preferences.SwitchChoices,value.SwitchSeconds),"10s","30s","60s");
            CompactToggle(g,Return,"Return to first and repeat the idle delay",value.ReturnFirst);
            CompactToggle(g,Pin,"Stay on countdowns due within 24 hours",value.PinUrgent);
        }else if(tab==Widgets){
            Line(g,"Long text",107,"Both widgets");
            Segment(g,Always,Always+value.Marquee,"Always scroll","Hover only","Off");
            Line(g,"Music sources",190);
            Segment(g,Follow,value.Manual?Manual:Follow,"Auto follow","Manual");
            Toggle(g,ShowLabel,"Show record label","Sends album and artist to MusicBrainz.",value.ShowLabel);
            CompactToggle(g,Rotate,"Rotate album and label",value.RotateLabel);
            Toggle(g,HideEmpty,"Hide when nothing is playing","Fade out after 5 seconds. Paused music stays.",value.HideEmpty);
        }else{
            Toggle(g,Startup,"Start with Windows",startupAvailable?"Open "+Application.ProductName+" when you sign in.":"Windows has disabled this option.",value.Startup);
            Toggle(g,Lock,"Lock position","Prevent accidental dragging.",value.Locked);
            Toggle(g,Snap,"Snap to desktop","Top centre and corners. Hold Shift to bypass.",value.Snap);
            Hairline(g,21,285,359);
            Line(g,"Window position",294);
            Segment(g,Normal,value.Top?TopLayer:value.Normal?Normal:Desk,"Normal","Desktop only","Always on top");
            if(ExtraLabel!=null)Toggle(g,Extra,ExtraLabel,"Show this widget on the desktop.",ExtraEnabled);
            else Hint(g,value.Top?"Keep the widget above other windows.":value.Normal?"Allow other windows to cover the widget.":"Keep the widget behind other windows.",369);
        }
        Hairline(g,21,413,359);
        Button(g,Reset,"Reset defaults");Button(g,Cancel,"Cancel");Button(g,Apply,"Apply");
        if(keyboard || focused==Number){
            var box=areas[focused];box.Inflate(2,2);Outline(g,box,12,Emphasis,1.5f);
        }
    }
    void Button(Graphics g,int i,string name){
        var box=areas[i];
        if(i==Apply)Fill(g,box,12,Emphasis);
        if(hot==i || (i!=Reset&&i!=Apply))Fill(g,box,12,Ink(pressed==i?32:hot==i?25:16));
        Label(g,name,box,i==Plus||i==Minus?18:12.5f,i==Apply?(Light?Color.White:Color.FromArgb(17,37,64)):Ink(250),i==Apply,StringAlignment.Center);
    }
    void CompactToggle(Graphics g,int i,string name,bool on){
        var box=areas[i];
        if(hot==i)Fill(g,box,10,Ink(14));
        Label(g,name,new RectangleF(22,box.Y,290,box.Height),12.5f,Ink(),i==Cycle);
        Switch(g,on,box.Y+(box.Height-23)/2);
    }
    void Toggle(Graphics g,int i,string name,string hint,bool on){
        var box=areas[i];
        if(hot==i)Fill(g,box,12,Ink(14));
        int y=(int)box.Y;
        Label(g,name,new RectangleF(22,y+5,265,22),13,Ink(EnabledAt(i)?250:Contrast.MinimumInk),true);
        Label(g,hint,new RectangleF(22,y+26,287,22),11.5f,Ink(hot==i?221:190));
        Switch(g,on,y+16);
    }
    void Switch(Graphics g,bool on,float y){
        Fill(g,new RectangleF(317,y,41,23),12,on?Emphasis:Ink(56));
        using(var b=new SolidBrush(on&&!Light?Color.FromArgb(29,49,78):Color.White))
            g.FillEllipse(b,on?337:320,y+3,17,17);
    }
    void Segment(Graphics g,int start,int selected,params string[] labels){
        Fill(g,new RectangleF(areas[start].X,areas[start].Y,360-areas[start].X,35),12,Color.FromArgb(Light?25:55,0,0,0));
        for(int n=0;n<labels.Length;n++){
            int i=start==Appearance?Tabs[n]:start+n;
            var box=areas[i];box.Inflate(-3,-3);
            bool current=i==selected;
            if(current){
                Fill(g,box,9,Color.FromArgb(Light?218:40,Color.White));
                Outline(g,box,9,Color.FromArgb(60,Color.White),.8f);
            }else if(hot==i)Fill(g,box,9,Ink(22));
            Label(g,labels[n],box,12.5f,Ink(current?255:hot==i?236:218),current,StringAlignment.Center);
        }
    }
    void Track(Graphics g,int id,float progress,float y,string low,string high){
        float x=30+320*progress;
        Fill(g,new RectangleF(27,y-3,326,6),3,Ink(44));
        Fill(g,new RectangleF(27,y-3,x-24,6),3,Emphasis);
        using(var shadow=new SolidBrush(Color.FromArgb(44,0,0,0)))g.FillEllipse(shadow,x-10,y-9,20,21);
        g.FillEllipse(Brushes.White,x-9,y-9,18,18);
        if(hot==id||pressed==id)using(var pen=new Pen(Emphasis,1.6f))g.DrawEllipse(pen,x-10,y-10,20,20);
        Label(g,low,new RectangleF(21,y+9,110,22),12,Ink(180));
        Label(g,high,new RectangleF(245,y+9,114,22),12,Ink(180),false,StringAlignment.Far);
    }
    bool EnabledAt(int i){return (i!=Extra || ExtraLabel!=null) && !areas[i].IsEmpty && (i!=Startup||startupAvailable);}
    int Hit(Point point){
        var p=Local(point);
        for(int i=0;i<areas.Length;i++)if(EnabledAt(i)&&areas[i].Contains(p))return i;
        return -1;
    }
    void UpdateSlider(Point point){
        double t=Math.Max(0,Math.Min(1,(Local(point).X-30)/320));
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
        if(i<=Behaviour || i==Widgets){tab=i;focused=i;LayoutControls();PaintPanel();return;}
        if(i==Reset){value=Preferences.Default;typed="";}
        if(i>=Auto && i<=Night)value.Style=new GlassStyle(i==Day,Value.Level,Value.Percent,i==Auto);
        if(i>=Small && i<=Large)value.Style=new GlassStyle(Value.Light,Value.Level,i==Small?75:i==Large?150:100,Value.Auto);
        if(i>=Match && i<=Custom){value.RateMode=i-Match;if(i==Custom && !keyboard)focused=Number;}
        if(i==Minus||i==Plus)value.Custom=Math.Max(10,Math.Min(500,value.Custom+(i==Plus?1:-1)));
        if(i==Extra)ExtraEnabled=!ExtraEnabled;
        if(i==Reduce)value.Reduced=!value.Reduced;
        if(i==Lock)value.Locked=!value.Locked;
        if(i==Snap)value.Snap=!value.Snap;
        if(i==Startup&&startupAvailable)value.Startup=!value.Startup;
        if(i>=Normal && i<=TopLayer){value.Top=i==TopLayer;value.Normal=i==Normal;}
        Commit();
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
        if(key==Keys.Tab && (keys&Keys.Control)!=0)Execute(Tabs[(Array.IndexOf(Tabs,tab)+(shift?3:1))%4]);
        else if(key==Keys.Tab){
            do{
                if(tab==Motion && focused==(shift?Reset:Reduce))focused=shift?Pin:Cycle;
                else if(tab==Motion && focused==(shift?Cycle:Pin))focused=shift?Reduce:Reset;
                else if(tab==Motion && focused==(shift?Appearance:Exit))focused=shift?Exit:Appearance;
                else focused=(focused+(shift?areas.Length-1:1))%areas.Length;
            }while(!EnabledAt(focused));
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
                if(focused<=Behaviour || focused==Widgets){
                    Execute(Tabs[key==Keys.Home?0:key==Keys.End?3:(Array.IndexOf(Tabs,focused)+dir+4)%4]);return true;
                }
                int first=focused>=Idle && focused<Period?Idle:focused>=Period && focused<Return?Period:
                    focused==Follow||focused==Manual?Follow:focused>=Always && focused<=Off?Always:focused<=Night?Auto:focused<=Large?Small:
                    focused<=Custom?Match:focused>=Normal && focused<=TopLayer?Normal:-1;
                if(first<0)return false;
                int count=first==Match || first==Idle?4:first==Follow?2:3;
                focused=key==Keys.Home?first:key==Keys.End?first+count-1:first+(focused-first+dir+count)%count;
                Execute(focused);
            }
        }else return false;
        PaintPanel();return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        return HandleKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void Dispose(bool disposing){
        if(disposing)pending.Dispose();
        base.Dispose(disposing);
    }
}
}
