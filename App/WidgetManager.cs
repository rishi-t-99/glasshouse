using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// One place to show, hide, find and reset every widget. It is built from the
// shell's list of slots, so a new widget appears here without extra work.
// Changes apply immediately, so there is nothing to confirm or cancel.
sealed class WidgetManager : GlassPanel {
    const int W=400,Top0=62,CardHeight=98,Gap=8,Corner=17;
    const int Toggle=0,Find=1,Reset=2,PerCard=3;
    readonly Shell shell;
    readonly List<WidgetSlot> slots;
    readonly RectangleF[] areas;
    readonly int find,start,settings,done,exit;
    readonly bool startupAvailable;
    readonly Timer watch=new Timer{Interval=1000};
    bool startup,keyboard;
    int hot=-1,pressed=-1,focused;
    string shown;

    static int HeightFor(int count){return Top0+count*(CardHeight+Gap)+174;}
    public WidgetManager(Shell host,List<WidgetSlot> list,TypeKit fonts,Frost map,float dpi,GlassStyle style,Color accent)
        :base(fonts,map,dpi,style,accent,W,HeightFor(list.Count),23){
        shell=host;slots=list;
        Text=Application.ProductName+" widgets";AccessibleRole=AccessibleRole.Dialog;
        startup=shell.Startup(out startupAvailable);
        int n=slots.Count*PerCard;
        find=n;start=n+1;settings=n+2;done=n+3;exit=n+4;
        areas=new RectangleF[n+5];
        for(int i=0;i<slots.Count;i++){
            float y=CardTop(i);
            areas[i*PerCard+Toggle]=new RectangleF(20,y,W-40,54);
            areas[i*PerCard+Find]=new RectangleF(82,y+57,92,29);
            areas[i*PerCard+Reset]=new RectangleF(182,y+57,120,29);
        }
        float foot=HeightFor(slots.Count);
        areas[find]=new RectangleF(20,foot-168,W-40,52);
        areas[start]=new RectangleF(20,foot-116,W-40,42);
        areas[settings]=new RectangleF(20,foot-52,104,35);
        areas[done]=new RectangleF(W-108,foot-52,88,35);
        areas[exit]=new RectangleF(W-48,16,28,28);
        shown=Summary();
        // The music status changes by itself. Repaint only when the text does.
        watch.Tick+=delegate{if(Summary()!=shown)Reload();};
        watch.Start();
    }
    internal static float Fit(int count,Rectangle work,float scale){
        return Math.Min(scale,Math.Min(work.Width/(float)(W+2*GlassCard.P),work.Height/(float)(HeightFor(count)+2*GlassCard.P)));
    }
    public void Center(Rectangle work){
        Location=ClampTo(new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2),work);
    }
    static float CardTop(int i){return Top0+i*(CardHeight+Gap);}
    static string StatusOf(WidgetSlot slot){return slot.Window==null?slot.Description:slot.Window.Status;}
    string Summary(){
        var text=new System.Text.StringBuilder();
        foreach(var slot in slots)text.Append(slot.Window!=null).Append(StatusOf(slot)).Append('\n');
        return text.Append(shell.SearchStatus).ToString();
    }
    public void Reload(){
        shown=Summary();
        bool available;
        startup=shell.Startup(out available);
        if(focused>=0 && !EnabledAt(focused))focused=focused/PerCard*PerCard;
        if(IsHandleCreated)PaintPanel();
    }

    bool EnabledAt(int i){
        if(i==start)return startupAvailable;
        return i>=slots.Count*PerCard || i%PerCard==Toggle || slots[i/PerCard].Window!=null;
    }
    protected override void DrawControls(Graphics g){
        Label(g,"Widgets",new RectangleF(21,13,240,34),21,Ink(),true);
        Fill(g,areas[exit],14,Ink(pressed==exit?58:hot==exit?45:22));
        using(var p=new Pen(Ink(205),1.55f)){
            p.StartCap=p.EndCap=LineCap.Round;
            float x=areas[exit].X+10,y=areas[exit].Y+10;
            g.DrawLine(p,x,y,x+8,y+8);g.DrawLine(p,x+8,y,x,y+8);
        }
        for(int i=0;i<slots.Count;i++)Card(g,i);
        var line=areas[find];
        if(hot==find)Fill(g,line,12,Ink(14));
        Glyphs.Draw(g,Glyph.Search,42,line.Y+16,19,Ink(215));
        Label(g,"Search bar",new RectangleF(82,line.Y+5,220,22),13,Ink(250),true);
        Label(g,shell.SearchStatus,new RectangleF(82,line.Y+26,W-82-75-10,20),12,Ink(196));
        Pill(g,new RectangleF(W-20-14-41,line.Y+14.5f,41,23),shell.SearchOn);
        var row=areas[start];
        if(hot==start)Fill(g,row,12,Ink(14));
        Glyphs.Draw(g,Glyph.Start,42,row.Y+12,18,Ink(startupAvailable?215:120));
        Label(g,"Start with Windows",new RectangleF(82,row.Y,220,row.Height),13,Ink(startupAvailable?250:Contrast.MinimumInk),true);
        Pill(g,new RectangleF(W-20-14-41,row.Y+9.5f,41,23),startup,startupAvailable);
        Hairline(g,21,areas[settings].Y-12,W-21);
        Button(g,settings,"Settings...",Glyph.None);
        Button(g,done,"Done",Glyph.None);
        if(keyboard && focused>=0){
            var box=areas[focused];box.Inflate(2,2);Outline(g,box,focused==exit?16:focused%PerCard==Toggle && focused<find?Corner:12,Emphasis,1.5f);
        }
    }
    void Card(Graphics g,int i){
        var slot=slots[i];
        bool on=slot.Window!=null;
        float y=CardTop(i);
        int first=i*PerCard;
        Fill(g,new RectangleF(20,y,W-40,CardHeight),Corner,Ink(hot==first+Toggle?21:14));
        var tile=new RectangleF(32,y+11,38,38);
        Fill(g,tile,11,on?Color.FromArgb(Light?38:52,Emphasis):Ink(18));
        Glyphs.Draw(g,slot.Icon,tile.X+9,tile.Y+9,20,on?Emphasis:Ink(150),1.7f);
        Label(g,slot.Title,new RectangleF(82,y+9,220,22),14,Ink(),true);
        Label(g,StatusOf(slot),new RectangleF(82,y+30,W-82-75-10,20),12,Ink(196));
        Pill(g,new RectangleF(W-20-14-41,y+18.5f,41,23),on);
        Button(g,first+Find,"Find",Glyph.Find);
        Button(g,first+Reset,"Reset position",Glyph.None);
    }
    void Button(Graphics g,int i,string name,Glyph icon){
        var box=areas[i];
        bool enabled=EnabledAt(i),primary=i==done;
        if(primary)Fill(g,box,12,Emphasis);
        if(enabled)Fill(g,box,i<find?10:12,Ink(pressed==i?34:hot==i?27:i==settings?14:17));
        var ink=primary?(Light?Color.White:Color.FromArgb(17,37,64)):Ink(enabled?250:Contrast.MinimumInk);
        if(icon!=Glyph.None){
            Glyphs.Draw(g,icon,box.X+17,box.Y+7,15,enabled?ink:Ink(110));
            Label(g,name,new RectangleF(box.X+39,box.Y,box.Width-42,box.Height),12.5f,ink);
        }else Label(g,name,box,12.5f,ink,primary,StringAlignment.Center);
    }

    int Hit(Point point){
        var p=Local(point);
        for(int i=0;i<areas.Length;i++)if(areas[i].Contains(p))return EnabledAt(i)?i:-1;
        return -1;
    }
    internal void Execute(int i){
        if(i<0 || !EnabledAt(i))return;
        if(i==done || i==exit){Close();return;}
        if(i==settings){Close();shell.OpenSettings();return;}
        if(i==find){shell.EnableSearch(!shell.SearchOn);return;}
        if(i==start){
            shell.ToggleStartup();Reload();return;
        }
        var slot=slots[i/PerCard];
        switch(i%PerCard){
            case Toggle:shell.SetOpen(slot,slot.Window==null);break;
            case Find:shell.Locate(slot);break;
            case Reset:shell.ResetPosition(slot);shell.Locate(slot);break;
        }
        if(!IsDisposed)Activate();
    }
    string Describe(int i){
        if(i==find)return "Search bar, "+(shell.SearchOn?"on, ":"off, ")+shell.SearchStatus;
        if(i==start)return "Start with Windows, "+(startup?"on":"off");
        if(i==settings)return "Settings";
        if(i==done || i==exit)return "Close";
        var slot=slots[i/PerCard];
        return i%PerCard==Toggle?slot.Title+", "+(slot.Window!=null?"shown, ":"hidden, ")+StatusOf(slot):
            i%PerCard==Find?"Find "+slot.Title:"Reset "+slot.Title+" position";
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        int next=Hit(e.Location);
        if(hot==next)return;
        hot=next;Cursor=hot>=0?Cursors.Hand:Cursors.Default;PaintPanel();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=-1;PaintPanel();}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        keyboard=false;pressed=Hit(e.Location);
        if(pressed>=0){focused=pressed;PaintPanel();return;}
        if(Local(e.Location).Y<Top0-6){
            Desktop.Drag(Handle);
            Location=ClampTo(Location,Screen.FromControl(this).WorkingArea);
            PaintPanel(true);
        }
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        int i=pressed;pressed=-1;
        if(i>=0 && i==Hit(e.Location))Execute(i);
        if(!IsDisposed && Visible)PaintPanel();
    }
    internal bool HandleKey(Keys keys){
        Keys key=keys&Keys.KeyCode;
        if(key==Keys.Escape){Close();return true;}
        if(key==Keys.Enter || key==Keys.Space){Execute(keyboard?focused:-1);return true;}
        int dir=key==Keys.Tab?((keys&Keys.Shift)!=0?-1:1):key==Keys.Down||key==Keys.Right?1:key==Keys.Up||key==Keys.Left?-1:0;
        if(dir==0)return false;
        if(!keyboard){keyboard=true;focused=dir>0?-1:areas.Length;}
        do{focused=(focused+dir+areas.Length)%areas.Length;}while(!EnabledAt(focused));
        AccessibleName=Describe(focused);
        PaintPanel();return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        return HandleKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void Dispose(bool disposing){
        if(disposing)watch.Dispose();
        base.Dispose(disposing);
    }
}

// A ring drawn around a widget for a moment by Find. Clicks pass through it.
sealed class Beacon : Form {
    const double Length=1700;
    readonly Surface surface;
    readonly Timer timer=new Timer{Interval=15};
    readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
    readonly Point origin;
    public Beacon(Rectangle widget,Color accent){
        // Window bounds include the shadow margin around the visible card.
        float scale=widget.Width/(float)(WidgetKit.Width+2*GlassCard.P);
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;Bounds=widget;origin=widget.Location;
        Text="Glasshouse locator";
        surface=new Surface(widget.Width,widget.Height);
        using(var g=Graphics.FromImage(surface.Pixels)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(scale,scale);
            const float edge=GlassCard.P-4;
            using(var path=GlassCard.Shape(edge,edge,WidgetKit.Width+8,widget.Height/scale-2*edge,GlassCard.Corner+4))
            using(var glow=new Pen(Color.FromArgb(70,accent),7))using(var line=new Pen(accent,2.6f)){
                g.DrawPath(glow,path);g.DrawPath(line,path);
            }
        }
        timer.Tick+=delegate{Present();};
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x20|0x8|0x08000000;return p;}
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){}
    protected override void OnShown(EventArgs e){base.OnShown(e);Present();timer.Start();}
    void Present(){
        double t=clock.Elapsed.TotalMilliseconds/Length;
        if(t>=1){timer.Stop();Close();return;}
        // Two pulses, or a steady ring when motion is reduced.
        double light=Desktop.Animations?Math.Pow(Math.Sin(t*2*Math.PI),2):1;
        surface.Show(Handle,origin,(byte)Math.Round(255*light));
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();surface.Dispose();}
        base.Dispose(disposing);
    }
}
