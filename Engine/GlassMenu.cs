using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glasshouse.Rendering {

// Command closes the menu. Switch and Choice apply at once and leave it open,
// so several options can be changed in one visit. Caption is a small heading.
public enum MenuKind {Command,Switch,Choice,Caption}

public sealed class MenuEntry {
    public string Title;
    public Glyph Icon;
    public MenuKind Kind;
    public Action Invoke;
    public bool Enabled=true;
    // Rows opening a submenu. Built when it opens, so it never shows stale items.
    public Func<List<MenuEntry>> Items;
    // Read on every paint. A menu that stays open follows the setting it changed.
    public Func<bool> State;
    public Func<string> Value;
    // The longest text Value can return. It reserves room before the menu opens.
    public string Widest;
    // A colour dot at the right of the row.
    public Func<Color> Swatch;
    bool check;
    public bool Checked {get{return State!=null?State():check;} set{check=value;}}
    public bool Separator {get{return Title==null;}}
    internal bool Selectable {get{return Title!=null && Kind!=MenuKind.Caption && Enabled;}}
}

public sealed class GlassMenu : GlassPanel,IMessageFilter {
    const int Row=32,Gap=13,Heading=28,Inset=7,Indent=46,Edge=17,Corner=19;
    const float TitleSize=13.5f,ValueSize=12.5f;
    readonly int PanelWidth,indent;
    readonly TypeKit fonts;
    readonly Frost frost;
    readonly List<MenuEntry> items;
    readonly GlassMenu owner;
    readonly Timer intent;
    GlassMenu child;
    int childRow=-1,waiting=-1;
    bool childKeys;
    int selected=-1,pressed=-1;
    bool dismissed,watching;
    IntPtr activating;
    Point lastPointer;
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr window);
    internal int Selected {get{return selected;}}
    internal GlassMenu Child {get{return child;}}

    static int HeightOf(MenuEntry item){return item.Separator?Gap:item.Kind==MenuKind.Caption?Heading:Row;}
    static int MenuHeight(List<MenuEntry> menu){
        int h=2*Inset;
        foreach(var item in menu)h+=HeightOf(item);
        return h;
    }
    // Text starts further right when any row has an icon or a tick.
    static int TextLeft(List<MenuEntry> menu){
        return menu.Exists(item=>!item.Separator && (item.Icon!=Glyph.None || item.Kind==MenuKind.Choice ||
            item.Kind==MenuKind.Command && item.Checked))?Indent:Edge;
    }
    static float Measure(Graphics g,TypeKit type,string text,float size){
        return String.IsNullOrEmpty(text)?0:g.MeasureString(text,type.Get(size,0),Int32.MaxValue,StringFormat.GenericTypographic).Width;
    }
    static int MenuWidth(List<MenuEntry> menu,TypeKit type){
        float width=0;int left=TextLeft(menu);
        using(var probe=new Bitmap(1,1))using(var g=Graphics.FromImage(probe)){
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            foreach(var item in menu)if(!item.Separator){
                float w=Measure(g,type,item.Title,TitleSize)+4;
                if(item.Value!=null)w+=22+Math.Max(Measure(g,type,item.Value(),ValueSize),Measure(g,type,item.Widest,ValueSize));
                w+=item.Swatch!=null?28:0;w+=item.Items!=null?20:item.Kind==MenuKind.Switch?58:0;
                width=Math.Max(width,w);
            }
        }
        return Math.Max(208,Math.Min(360,(int)Math.Ceiling(left+width+Edge)));
    }
    internal static float Fit(List<MenuEntry> menu,TypeKit type,Rectangle work,float scale){
        return Math.Min(scale,Math.Min(work.Width/(float)(MenuWidth(menu,type)+2*GlassCard.P),
            work.Height/(float)(MenuHeight(menu)+2*GlassCard.P)));
    }
    public GlassMenu(List<MenuEntry> menu,TypeKit type,Frost map,float scale,GlassStyle appearance,Color accent)
        :this(menu,type,map,scale,appearance,accent,null){}
    GlassMenu(List<MenuEntry> menu,TypeKit type,Frost map,float scale,GlassStyle appearance,Color accent,GlassMenu parent)
        :base(type,map,scale,appearance,accent,MenuWidth(menu,type),MenuHeight(menu),Corner){
        PanelWidth=MenuWidth(menu,type);indent=TextLeft(menu);
        items=menu;fonts=type;frost=map;owner=parent;
        // A TopMost form takes focus when shown. A submenu gets the style bit instead.
        if(owner!=null)TopMost=false;
        Text=Application.ProductName+" menu";AccessibleRole=AccessibleRole.MenuPopup;
        // A short pause before switching lets the pointer cut across other rows
        // on its way into an open submenu.
        intent=new Timer{Interval=190};
        intent.Tick+=delegate{intent.Stop();Settle();};
    }
    protected override int OpeningTime {get{return 260;}}
    public void PositionAt(Point anchor,Rectangle work){PlaceBy(anchor,work,false);}
    protected override bool ShowWithoutActivation {get{return owner!=null;}}
    protected override CreateParams CreateParams {
        get{var p=base.CreateParams;if(owner!=null)p.ExStyle|=0x08000008;return p;}
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        lastPointer=Cursor.Position;
        // The first menu keeps the keyboard and watches for clicks elsewhere.
        if(owner!=null)return;
        Application.AddMessageFilter(this);watching=true;
        SetForegroundWindow(Handle);Activate();
    }
    public bool PreFilterMessage(ref Message m){
        if(!dismissed && (m.Msg==0x201||m.Msg==0x204||m.Msg==0x207||m.Msg==0xa1) && m.HWnd!=Handle &&
           (child==null || !child.IsHandleCreated || m.HWnd!=child.Handle))Dismiss();
        return false;
    }
    void Unwatch(){if(watching){Application.RemoveMessageFilter(this);watching=false;}}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x6)activating=m.LParam;
        if(m.Msg==0x84 && owner!=null){
            // The submenu's shadow overlaps the first menu. Let the pointer through it.
            int at=unchecked((int)m.LParam.ToInt64());
            var p=Local(new Point((short)(at&0xffff)-Left,(short)(at>>16)-Top));
            if(p.X<0 || p.Y<0 || p.X>=PanelWidth || p.Y>=MenuHeight(items)){m.Result=new IntPtr(-1);return;}
        }
        base.WndProc(ref m);
    }
    protected override void OnDeactivate(EventArgs e){
        base.OnDeactivate(e);
        if(dismissed || !Visible)return;
        var related=owner??child;
        if(related!=null && related.IsHandleCreated && related.Handle==activating)return;
        (owner??this).Dismiss();
    }
    void Dismiss(){
        if(dismissed)return;
        dismissed=true;Unwatch();CloseChild();Close();
    }
    // The owning widget can close the menu directly.
    protected override void OnFormClosed(FormClosedEventArgs e){
        dismissed=true;Unwatch();CloseChild();
        base.OnFormClosed(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing){dismissed=true;Unwatch();CloseChild();intent.Dispose();}
        base.Dispose(disposing);
    }
    public override void ApplyAppearance(GlassStyle next){
        base.ApplyAppearance(next);
        if(child!=null)child.ApplyAppearance(next);
    }
    public override void RefreshWallpaper(){
        base.RefreshWallpaper();
        if(child!=null)child.RefreshWallpaper();
    }

    // Submenus
    void CloseChild(){
        if(child==null)return;
        var old=child;child=null;childRow=-1;childKeys=false;
        old.Close();old.Dispose();
    }
    void OpenChild(int i,bool keys){
        intent.Stop();
        if(dismissed || i<0 || items[i].Items==null || !items[i].Enabled)return;
        if(childRow!=i){
            CloseChild();
            var list=items[i].Items();
            var work=Screen.FromControl(this).WorkingArea;
            var next=new GlassMenu(list,fonts,frost,Fit(list,fonts,work,ScaleFactor),style,Accent,this);
            int y=Inset;
            for(int n=0;n<i;n++)y+=HeightOf(items[n]);
            int right=Left+Px(PanelWidth+3);
            bool left=right+next.Width-Px(GlassCard.P)>work.Right;
            next.PlaceBeside(new Point(left?Left-next.Width+Px(2*GlassCard.P-3):right,Top+Px(y-Inset)),work,left);
            child=next;childRow=i;
            next.Show(this);
        }
        childKeys=keys;
        if(keys && child.selected<0)child.Step(1,-1);
        PaintPanel();
    }
    // The pointer rested on a row. Match the submenu to it.
    void Settle(){
        if(dismissed)return;
        if(waiting==childRow && child!=null)return;
        if(waiting>=0 && items[waiting].Items!=null)OpenChild(waiting,false);
        else{CloseChild();PaintPanel();}
    }
    void Await(int i){
        waiting=i;intent.Stop();
        if(i==childRow || i>=0 && !items[i].Selectable)return;
        if(child!=null || i>=0 && items[i].Items!=null)intent.Start();
    }
    void PointerInChild(){
        intent.Stop();childKeys=true;
        SelectRow(childRow);
    }

    protected override void DrawControls(Graphics g){
        int y=Inset;
        for(int i=0;i<items.Count;i++){
            MenuEntry item=items[i];
            if(item.Separator){Hairline(g,Edge,y+Gap/2f,PanelWidth-Edge);y+=Gap;continue;}
            if(item.Kind==MenuKind.Caption){
                Label(g,item.Title,new RectangleF(indent,y+6,PanelWidth-indent-Edge,Heading-6),12,Ink(190));
                y+=Heading;continue;
            }
            bool hot=(selected==i || childRow==i) && item.Enabled;
            if(hot){
                // Follow the theme, as the settings and search do. An accent
                // taken from album art could be hard to see on the glass.
                Fill(g,new RectangleF(Inset,y,PanelWidth-2*Inset,Row),Corner-Inset,Color.FromArgb((Light?46:60)+(pressed==i?22:0),Emphasis));
            }
            Color text=Ink(item.Enabled?255:Contrast.MinimumInk);
            bool tick=item.Kind!=MenuKind.Switch && item.Checked;
            if(tick)using(var p=new Pen(item.Kind==MenuKind.Choice?Emphasis:text,1.9f)){
                p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                g.DrawLines(p,new[]{new PointF(19.5f,y+16.5f),new PointF(23,y+20),new PointF(29.5f,y+12.5f)});
            }else Glyphs.Draw(g,item.Icon,Edge-.5f,y+7.5f,17,Ink(item.Enabled?(hot?255:205):120));
            float right=PanelWidth-Edge;
            if(item.Items!=null){
                using(var p=new Pen(Ink(hot?235:165),1.5f)){
                    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                    g.DrawLines(p,new[]{new PointF(right-5.5f,y+11.5f),new PointF(right-1,y+16),new PointF(right-5.5f,y+20.5f)});
                }
                right-=16;
            }else if(item.Kind==MenuKind.Switch){
                Pill(g,new RectangleF(right-35,y+6,35,20),item.Checked,item.Enabled);
                right-=46;
            }
            if(item.Swatch!=null){
                using(var dot=new SolidBrush(item.Swatch()))g.FillEllipse(dot,right-15,y+8.5f,15,15);
                using(var rim=new Pen(Ink(70),1))g.DrawEllipse(rim,right-15,y+8.5f,15,15);
                right-=23;
            }
            float split=right;
            if(item.Value!=null){
                string value=item.Value();
                split=right-Math.Min((PanelWidth-indent)*.55f,Measure(g,fonts,value,ValueSize)+6);
                Label(g,value,new RectangleF(split,y,right-split,Row),ValueSize,Ink(hot?225:190),false,StringAlignment.Far);
                split-=8;
            }
            Label(g,item.Title,new RectangleF(indent,y,split-indent,Row),TitleSize,text);
            y+=Row;
        }
    }
    int Hit(Point point){
        var p=Local(point);
        if(p.X<Inset||p.X>=PanelWidth-Inset)return -1;
        int y=Inset;
        for(int i=0;i<items.Count;i++){
            int height=HeightOf(items[i]);
            if(p.Y>=y && p.Y<y+height)return items[i].Selectable?i:-1;
            y+=height;
        }
        return -1;
    }
    string Describe(int i){
        if(i<0)return Text;
        var item=items[i];
        string name=item.Title;
        if(item.Kind==MenuKind.Switch)name+=item.Checked?", on":", off";
        else if(item.Checked)name+=", selected";
        if(item.Value!=null)name+=", "+item.Value();
        return item.Items!=null?name+", submenu":name;
    }
    void SelectRow(int i){
        if(selected==i)return;
        selected=i;AccessibleName=Describe(i);PaintPanel();
    }
    void Execute(int i){
        if(i<0 || !items[i].Selectable)return;
        var item=items[i];
        if(item.Items!=null){OpenChild(i,true);return;}
        var root=owner??this;
        if(item.Kind==MenuKind.Command){
            root.Dismiss();
            item.Invoke();return;
        }
        item.Invoke();
        // The command may have closed the widget that owns this menu.
        if(root.dismissed || dismissed)return;
        AccessibleName=Describe(selected);
        PaintPanel();
        if(owner!=null)owner.PaintPanel();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(lastPointer==Cursor.Position)return;
        lastPointer=Cursor.Position;
        Aim(Hit(e.Location));
    }
    internal void Aim(int i){
        if(owner!=null)owner.PointerInChild();
        else{childKeys=false;Await(i);}
        SelectRow(i);
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);
        if(dismissed)return;
        intent.Stop();
        SelectRow(child!=null?childRow:-1);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left){(owner??this).Dismiss();return;}
        pressed=Hit(e.Location);SelectRow(pressed);PaintPanel();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        int i=pressed;pressed=-1;
        if(i>=0 && i==Hit(e.Location))Execute(i);
        if(!dismissed)PaintPanel();
    }
    // Move from a row in either direction, skipping headings and disabled rows.
    void Step(int step,int index){
        for(int n=0;n<items.Count;n++){
            index=(index+step+items.Count)%items.Count;
            if(items[index].Selectable){SelectRow(index);return;}
        }
    }
    internal bool HandleKey(Keys key){
        if(child!=null && childKeys){
            if(key==Keys.Left || key==Keys.Escape){CloseChild();PaintPanel();return true;}
            return child.HandleKey(key);
        }
        if(key==Keys.Escape){Dismiss();return true;}
        if(key==Keys.Enter||key==Keys.Space){Execute(selected);return true;}
        if(key==Keys.Right){
            if(selected>=0 && items[selected].Items!=null)OpenChild(selected,true);
            return true;
        }
        if(key==Keys.Left)return true;
        if(key>=Keys.A && key<=Keys.Z){Jump((char)key);return true;}
        if(key!=Keys.Up&&key!=Keys.Down&&key!=Keys.Home&&key!=Keys.End)return false;
        intent.Stop();CloseChild();
        int step=(key==Keys.Up||key==Keys.End)?-1:1;
        Step(step,(selected<0 || key==Keys.Home || key==Keys.End)?(step>0?-1:0):selected);
        return true;
    }
    // Typing a letter selects the next row starting with it.
    void Jump(char letter){
        for(int n=1;n<=items.Count;n++){
            int i=(Math.Max(selected,-1)+n+items.Count)%items.Count;
            if(items[i].Selectable && Char.ToUpperInvariant(items[i].Title[0])==letter){
                intent.Stop();CloseChild();SelectRow(i);return;
            }
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        return (owner??this).HandleKey(keyData)||base.ProcessCmdKey(ref msg,keyData);
    }
}

}
