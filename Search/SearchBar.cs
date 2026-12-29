using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Glasshouse.Rendering;

namespace Glasshouse.Search {

// The bar and its results. Opens empty, grows with the list and closes when
// anything else is clicked. The text field is drawn here because the glass
// window has per-pixel transparency, which standard text boxes cannot share.
sealed class SearchBar : GlassPanel {
    const int W=640,Bar=60,Row=46,TextX=58;
    const float TextSize=21;
    readonly SearchService service;
    readonly TypeKit fonts;
    readonly Action<SearchResult,bool> open;
    readonly Timer blink=new Timer{Interval=530};
    List<SearchResult> results=new List<SearchResult>();
    string text="",answered="";
    int caret,anchor,selected,pressed=-1;
    float scroll;
    bool lit=true,selecting,finished;
    Point pointer;
    internal List<SearchResult> Results {get{return results;}}
    internal string Answered {get{return answered;}}
    internal string Query {get{return text;}}
    internal int Selected {get{return selected;}}

    public SearchBar(SearchService source,TypeKit type,Frost map,float dpi,GlassStyle style,Color accent,Action<SearchResult,bool> launch)
        :base(type,map,dpi,style,accent,W,Bar,24){
        service=source;fonts=type;open=launch;
        Text=Application.ProductName+" search";AccessibleRole=AccessibleRole.Dialog;AccessibleName="Search apps and files";
        service.IconReady+=IconReady;
        blink.Tick+=delegate{lit=!lit;PaintPanel();};
    }
    internal static float Fit(Rectangle work,float dpi){
        return Math.Min(dpi,Math.Min(work.Width/(float)(W+2*GlassCard.P),work.Height*.78f/(Bar+8*Row+14+2*GlassCard.P)));
    }
    public void Place(Rectangle work){Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(int)(work.Height*.2f));}
    void IconReady(){
        try{if(!finished && IsHandleCreated)BeginInvoke((Action)delegate{if(!finished)PaintPanel();});}
        catch(InvalidOperationException){}
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);pointer=Cursor.Position;
        blink.Start();Activate();Focus();
    }
    protected override void OnDeactivate(EventArgs e){base.OnDeactivate(e);Finish();}
    internal void Finish(){
        if(finished)return;
        finished=true;blink.Stop();service.IconReady-=IconReady;Close();
    }
    protected override void OnFormClosed(FormClosedEventArgs e){finished=true;service.IconReady-=IconReady;base.OnFormClosed(e);}
    protected override void Dispose(bool disposing){
        if(disposing){finished=true;blink.Dispose();}
        base.Dispose(disposing);
    }

    // Text field
    static StringFormat Format(){
        return new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,
            FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoClip};
    }
    float Measure(Graphics g,int length){
        if(length==0)return 0;
        using(var format=Format())return g.MeasureString(text.Substring(0,length),fonts.Get(TextSize,0),Int32.MaxValue,format).Width;
    }
    int IndexAt(float x){
        using(var probe=new Bitmap(1,1))using(var g=Graphics.FromImage(probe)){
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            float before=0;x+=scroll-TextX;
            for(int i=1;i<=text.Length;i++){
                float next=Measure(g,i);
                if(x<(before+next)/2)return i-1;
                before=next;
            }
            return text.Length;
        }
    }
    void Insert(string value){
        var clean=new System.Text.StringBuilder();
        foreach(char c in value)clean.Append(c=='\r'||c=='\n'||c=='\t'?' ':Char.IsControl(c)?'\0':c);
        value=clean.Replace("\0","").ToString();
        int from=Math.Min(caret,anchor),to=Math.Max(caret,anchor);
        value=value.Substring(0,Math.Min(value.Length,Math.Max(0,200-text.Length+to-from)));
        Edit(text.Substring(0,from)+value+text.Substring(to),from+value.Length);
    }
    void Edit(string next,int at){
        bool changed=next!=text;
        text=next;caret=anchor=at;Steady();
        if(changed)Lookup();
        PaintPanel();
    }
    void Lookup(){
        if(text.Trim().Length==0){service.Find("",delegate{});Show("",new List<SearchResult>());return;}
        service.Find(text,delegate(string query,List<SearchResult> list){
            try{BeginInvoke((Action)delegate{if(!finished && query==text)Show(query,list);});}
            catch(InvalidOperationException){}
        });
    }
    void Show(string query,List<SearchResult> list){
        answered=query;results=list;selected=0;pressed=-1;
        int rows=query.Length==0?0:Math.Max(1,list.Count);
        SetHeight(rows==0?Bar:Bar+rows*Row+14);
        if(list.Count>0)AccessibleName=Describe(0);
        PaintPanel();
    }
    void Steady(){lit=true;blink.Stop();if(!finished)blink.Start();}
    void CaretTo(int to,bool extend){caret=Math.Max(0,Math.Min(text.Length,to));if(!extend)anchor=caret;Steady();PaintPanel();}
    int WordLeft(){int i=caret;while(i>0 && text[i-1]==' ')i--;while(i>0 && text[i-1]!=' ')i--;return i;}
    int WordRight(){int i=caret;while(i<text.Length && text[i]!=' ')i++;while(i<text.Length && text[i]==' ')i++;return i;}

    protected override void DrawControls(Graphics g){
        Glyphs.Draw(g,Glyph.Search,21,19,22,Ink(200),1.8f);
        var clip=g.Save();
        g.SetClip(new RectangleF(TextX-1,0,W-TextX-20,Bar));
        if(text.Length==0)Label(g,"Search apps and files",new RectangleF(TextX,0,420,Bar),TextSize,Ink(175));
        else{
            float at=Measure(g,caret),room=W-TextX-30;
            if(at-scroll>room)scroll=at-room;else if(at<scroll)scroll=at;
            if(caret!=anchor){
                float a=Measure(g,Math.Min(caret,anchor)),b=Measure(g,Math.Max(caret,anchor));
                Fill(g,new RectangleF(TextX-scroll+a,16,b-a,28),4,Color.FromArgb(90,Emphasis));
            }
            using(var ink=new SolidBrush(Ink()))using(var format=Format())
                g.DrawString(text,fonts.Get(TextSize,0),ink,new RectangleF(TextX-scroll,0,4000,Bar),format);
        }
        if(lit && caret==anchor)using(var pen=new Pen(Emphasis,1.8f)){
            float x=TextX-scroll+(text.Length==0?0:Measure(g,caret))+.5f;
            g.DrawLine(pen,x,17,x,43);
        }
        g.Restore(clip);
        if(answered.Length==0)return;
        Hairline(g,18,Bar,W-18);
        if(results.Count==0){
            Label(g,service.Indexing?"Nothing yet. Still reading your folders...":"No results",new RectangleF(24,Bar+7,W-48,Row),14,Ink(190));return;
        }
        for(int i=0;i<results.Count;i++){
            var item=results[i];float y=Bar+7+i*Row;
            if(i==selected)Fill(g,new RectangleF(8,y,W-16,Row),13,Color.FromArgb(Light?58:64,Emphasis));
            Picture(g,item,y);
            string kind=item.Kind==ResultKind.App?"App":item.Kind==ResultKind.Folder?"Folder":item.Kind==ResultKind.Command?"Glasshouse":"";
            float right=kind.Length>0?100:24;
            bool two=item.Kind==ResultKind.File || item.Kind==ResultKind.Folder || item.Kind==ResultKind.Answer;
            Label(g,item.Title,new RectangleF(TextX,two?y+5:y,W-TextX-right,two?20:Row),item.Kind==ResultKind.Answer?16:14,Ink(),i==0);
            if(two)Label(g,Shorten(item.Detail),new RectangleF(TextX,y+24,W-TextX-right,17),11.5f,Ink(190));
            if(kind.Length>0)Label(g,kind,new RectangleF(W-124,y,100,Row),11.5f,Ink(190),false,StringAlignment.Far);
        }
    }
    static readonly string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    // Leave out the user folder and keep both ends of a long path.
    static string Shorten(string path){
        if(home.Length>3 && FileIndex.Inside(path,home))path=path.Length==home.Length?Path(home):path.Substring(home.Length+1);
        path=path.Replace("\\"," › ");
        return path.Length<=78?path:path.Substring(0,30)+" ... "+path.Substring(path.Length-43);
    }
    static string Path(string value){return System.IO.Path.GetFileName(value);}
    void Picture(Graphics g,SearchResult item,float y){
        bool drawn=item.Target!=null && item.Kind!=ResultKind.Answer && service.WithIcon(item.Target,delegate(Bitmap image){
            var mode=g.InterpolationMode;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,new RectangleF(20,y+9,28,28));g.InterpolationMode=mode;
        });
        if(drawn)return;
        var glyph=item.Icon!=Glyph.None?item.Icon:item.Kind==ResultKind.App?Glyph.Widgets:item.Kind==ResultKind.Folder?Glyph.Folder:Glyph.File;
        Glyphs.Draw(g,glyph,23,y+12,22,Ink(200),1.7f);
    }

    string Describe(int i){
        var item=results[i];
        return item.Title+", "+(item.Kind==ResultKind.Answer?item.Detail:item.Kind.ToString()+(item.Kind==ResultKind.File||item.Kind==ResultKind.Folder?" in "+item.Detail:""));
    }
    void Select(int i){
        if(results.Count==0)return;
        selected=(i+results.Count)%results.Count;AccessibleName=Describe(selected);PaintPanel();
    }
    void Execute(int i,bool reveal){
        // Results for older text could open the wrong thing.
        if(i<0 || i>=results.Count || answered!=text)return;
        var item=results[i];
        Finish();open(item,reveal);
    }
    internal bool HandleKey(Keys keys){
        Keys key=keys&Keys.KeyCode;
        bool control=(keys&Keys.Control)!=0,shift=(keys&Keys.Shift)!=0;
        if((keys&Keys.Alt)!=0)return false;
        switch(key){
            case Keys.Escape:if(text.Length>0)Edit("",0);else Finish();return true;
            case Keys.Enter:Execute(selected,control);return true;
            case Keys.Down:Select(selected+1);return true;
            case Keys.Up:Select(selected-1);return true;
            case Keys.Tab:Select(selected+(shift?-1:1));return true;
            case Keys.Left:CaretTo(control?WordLeft():!shift&&caret!=anchor?Math.Min(caret,anchor):caret-1,shift);return true;
            case Keys.Right:CaretTo(control?WordRight():!shift&&caret!=anchor?Math.Max(caret,anchor):caret+1,shift);return true;
            case Keys.Home:CaretTo(0,shift);return true;
            case Keys.End:CaretTo(text.Length,shift);return true;
            case Keys.Back:case Keys.Delete:
                if(caret==anchor)anchor=key==Keys.Back?(control?WordLeft():Math.Max(0,caret-1)):control?WordRight():Math.Min(text.Length,caret+1);
                Insert("");return true;
        }
        if(!control)return false;
        switch(key){
            case Keys.A:anchor=0;caret=text.Length;PaintPanel();return true;
            case Keys.C:case Keys.X:
                if(caret!=anchor){
                    Copy(text.Substring(Math.Min(caret,anchor),Math.Abs(caret-anchor)));
                    if(key==Keys.X)Insert("");
                }
                return true;
            case Keys.V:
                try{if(Clipboard.ContainsText())Insert(Clipboard.GetText());}catch(System.Runtime.InteropServices.ExternalException){}
                return true;
        }
        return false;
    }
    internal static void Copy(string value){try{Clipboard.SetText(value);}catch(System.Runtime.InteropServices.ExternalException){}}
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){return HandleKey(keys)||base.ProcessCmdKey(ref msg,keys);}
    protected override void OnKeyPress(KeyPressEventArgs e){
        base.OnKeyPress(e);
        if(!Char.IsControl(e.KeyChar)){Insert(e.KeyChar.ToString());e.Handled=true;}
    }
    internal void Type(string value){Insert(value);}

    int Hit(Point point){
        var p=Local(point);
        if(answered.Length==0 || p.X<8 || p.X>W-8 || p.Y<Bar+7)return -1;
        int i=(int)((p.Y-Bar-7)/Row);
        return i<results.Count?i:-1;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(selecting){CaretTo(IndexAt(Local(e.Location).X),true);return;}
        // The list can move under a resting pointer. That must not change the choice.
        if(pointer==Cursor.Position)return;
        pointer=Cursor.Position;
        int i=Hit(e.Location);
        Cursor=i>=0?Cursors.Hand:Local(e.Location).Y<Bar && Local(e.Location).X>TextX-4?Cursors.IBeam:Cursors.Default;
        if(i>=0 && i!=selected)Select(i);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        pressed=Hit(e.Location);
        if(pressed<0 && Local(e.Location).Y<Bar){selecting=true;CaretTo(IndexAt(Local(e.Location).X),(ModifierKeys&Keys.Shift)!=0);}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);selecting=false;
        int i=pressed;pressed=-1;
        if(e.Button==MouseButtons.Left && i>=0 && i==Hit(e.Location))Execute(i,(ModifierKeys&Keys.Control)!=0);
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e){
        base.OnMouseDoubleClick(e);
        if(Local(e.Location).Y<Bar){anchor=0;caret=text.Length;PaintPanel();}
    }
}
}
