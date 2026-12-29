using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

// Type a city, press Enter and pick one of the matches.
sealed class CityBox : GlassPanel {
    const int W=372,H=316,Rows=5,Row=34,First=104;
    readonly TextBox field=new TextBox();
    readonly Func<string,string> fetch;
    List<Place> places=new List<Place>();
    string message="Type a city and press Enter.",asked;
    int selected=-1;
    int round;
    public Place Result;
    protected override bool NativeInputs {get{return true;}}
    Color FieldColour {get{return Light?Color.FromArgb(239,241,245):Color.FromArgb(33,38,48);}}
    protected override void InkChanged(){field.BackColor=FieldColour;field.ForeColor=Ink();}
    public CityBox(TypeKit fonts,Frost frost,float scale,GlassStyle style,Color accent,Func<string,string> source)
        :base(fonts,frost,scale,style,accent,W,H,23){
        fetch=source;Text="Weather city";DoubleBuffered=true;
        field.BorderStyle=BorderStyle.None;field.MaxLength=80;field.AccessibleName="City";
        field.Font=fonts.Get(14*ScaleFactor,0);
        field.SetBounds(Px(GlassCard.P+34),Px(GlassCard.P+76)-field.PreferredHeight/2,Px(W-68),field.PreferredHeight);
        Controls.Add(field);ActiveControl=field;
    }
    public void Center(Rectangle work){Location=ClampTo(new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2),work);}
    void Find(){
        string name=field.Text.Trim();
        if(name.Length<2)return;
        int mine=++round;asked=name;places.Clear();selected=-1;message="Looking...";PaintPanel();
        ThreadPool.QueueUserWorkItem(delegate{
            List<Place> list=null;
            try{list=Weather.Cities(fetch("https://geocoding-api.open-meteo.com/v1/search?count="+Rows+"&name="+Uri.EscapeDataString(name)));}
            catch(Exception e){if(!Weather.Failure(e))throw;}
            try{BeginInvoke((Action)delegate{
                if(IsDisposed || mine!=round)return;
                if(list!=null)places=list;
                if(places.Count>Rows)places.RemoveRange(Rows,places.Count-Rows);
                selected=places.Count>0?0:-1;
                message=list==null?"Could not reach the weather service.":"No city with that name.";
                PaintPanel();
            });}catch(InvalidOperationException){}
        });
    }
    void Take(int i){
        if(i<0 || i>=places.Count)return;
        Result=places[i];DialogResult=DialogResult.OK;
    }
    protected override void DrawControls(Graphics g){
        Label(g,Text,new RectangleF(22,14,280,32),18,Ink(),true);
        Fill(g,Exit,14,Ink(22));
        using(var p=new Pen(Ink(210),1.55f)){g.DrawLine(p,W-40,26,W-32,34);g.DrawLine(p,W-32,26,W-40,34);}
        var box=new RectangleF(22,58,W-44,36);
        Fill(g,box,11,FieldColour);Outline(g,box,11,Emphasis,1.55f);
        if(places.Count==0){Label(g,message,new RectangleF(24,First,W-48,Row),13,Ink(200));return;}
        for(int i=0;i<places.Count;i++){
            var row=new RectangleF(16,First+i*Row,W-32,Row);
            if(i==selected)Fill(g,row,11,Color.FromArgb(Light?46:60,Emphasis));
            Label(g,places[i].Name,new RectangleF(row.X+14,row.Y,row.Width-28,Row),13.5f,Ink());
        }
    }
    static readonly RectangleF Exit=new RectangleF(W-50,16,28,28);
    int Hit(PointF p){
        int i=(int)Math.Floor((p.Y-First)/Row);
        return p.X>16 && p.X<W-16 && i>=0 && i<places.Count?i:-1;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        var p=Local(e.Location);int i=Hit(p);
        Cursor=i>=0 || Exit.Contains(p)?Cursors.Hand:Cursors.Default;
        if(i>=0 && i!=selected){selected=i;PaintPanel();}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        if(Exit.Contains(Local(e.Location)))DialogResult=DialogResult.Cancel;else Take(Hit(Local(e.Location)));
    }
    protected override bool ProcessCmdKey(ref Message m,Keys keys){
        if(keys==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
        if(keys==Keys.Enter){if(places.Count>0 && field.Text.Trim()==asked)Take(selected);else Find();return true;}
        if((keys==Keys.Down || keys==Keys.Up) && places.Count>0){
            selected=(selected+(keys==Keys.Down?1:places.Count-1))%places.Count;PaintPanel();return true;
        }
        return base.ProcessCmdKey(ref m,keys);
    }
}
