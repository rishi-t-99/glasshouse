using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Windows.Forms;

sealed partial class Editor {
    void FocusPart(int id){
        if(focused!=id)typed="";
        focused=id;
        if(id==Title)title.Focus();
        else if(id==Note)note.Focus();
        else{ActiveControl=null;Focus();}
        PaintPanel();
    }
    int Hit(PointF p){
        if(popup>=0)return PopupHit(p);
        for(int i=areas.Length-1;i>=0;i--)if(areas[i].Contains(p))return i;
        if(kind==0 && new RectangleF(240,256,150,36).Contains(p))return p.X<279?Hour:p.X<312?Minute:Period;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        int id=Hit(Local(e.Location));
        if(id==hot)return;
        hot=id;Cursor=id<0?Cursors.Default:id==Title||id==Note?Cursors.IBeam:Cursors.Hand;
        PaintPanel();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=-1;PaintPanel();}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        keyboard=false;
        var p=Local(e.Location);
        pressed=Hit(p);
        if(popup>=0){
            if(pressed<0 && !popupBox.Contains(p))ClosePopup();
            return;
        }
        if(pressed<0){
            if(p.Y<48){
                Desktop.Drag(Handle);
                Location=ClampTo(Location,Screen.FromControl(this).WorkingArea);
                PaintPanel(true);
            }
            return;
        }
        typed="";
        if(pressed>=Up)FocusPart(NumberPart());
        else FocusPart(pressed);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        int id=pressed;pressed=-1;
        if(id>=0 && id==Hit(Local(e.Location))){
            if(popup>=0)Pick(id);
            else if(id==Up||id==Down)Adjust(id==Up?1:-1);
            else if(id==Period)Adjust(1);
            else if(id!=Hour && id!=Minute && id!=Year && id!=Months)ActivatePart(id);
        }
        if(!IsDisposed && Visible)PaintPanel();
    }
    void ActivatePart(int id){
        if(id==Kind || id==Date || id==Month){OpenPopup(id);return;}
        if(id==Exit||id==Cancel){DialogResult=DialogResult.Cancel;Close();return;}
        if(id==Save || id==Title || id==Note || (id>=Hour && id<=Months)){SaveCountdown();return;}
        if(id==Delete && original!=null){
            if(MessageBox.Show(this,"Delete this countdown?","Glasshouse",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                DialogResult=DialogResult.OK;
            return;
        }
        if(id>=Swatch && id<Custom)colour=ColorTranslator.FromHtml(palette[id-Swatch]);
        if(id==Custom){
            using(var picker=new ColorDialog{FullOpen=true,Color=colour})
                if(picker.ShowDialog(this)==DialogResult.OK)colour=picker.Color;
        }
        PaintPanel();
    }
    int NumberPart(){
        if(kind==0)return focused==Minute||focused==Period?focused:Hour;
        return kind==5?Months:Year;
    }
    void DateChanged(){
        changed=true;error=null;PaintPanel();
    }
    void Adjust(int delta){
        typed="";
        switch(focused){
            case Hour:hour=(hour+delta+24)%24;break;
            case Minute:minute=(minute+delta+60)%60;break;
            case Period:hour=(hour+12)%24;break;
            case Year:year=Math.Max(1900,Math.Min(9998,year+delta));break;
            case Months:months=Math.Max(1,Math.Min(1200,months+delta));break;
            case Date:date=MoveDate(date,delta,0);break;
            default:return;
        }
        DateChanged();
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        base.OnMouseWheel(e);
        int id=Hit(Local(e.Location));
        if(popup>=0){PopupKey(e.Delta>0?Keys.Up:Keys.Down);return;}
        if(id==Up||id==Down)id=NumberPart();
        if(id>=Date && id<=Months && id!=Month){FocusPart(id);Adjust(Math.Sign(e.Delta));}
    }
    void TypeDigit(int digit){
        long now=DateTime.UtcNow.Ticks;
        int limit=focused==Hour||focused==Minute?2:4;
        if(now-lastKey>TimeSpan.TicksPerSecond*2 || typed.Length>=limit)typed="";
        lastKey=now;typed+=digit.ToString();
        int n=int.Parse(typed);
        if(focused==Hour || focused==Minute){
            if(n>(focused==Hour?12:59)){n=digit;typed=digit.ToString();}
            if(focused==Hour && n>0)hour=hour/12*12+n%12;
            if(focused==Minute)minute=n;
            if(typed.Length==2 || n>(focused==Hour?1:5))FocusPart(focused+1);
        }else if(focused==Year && n>=1900 && n<=9998)year=n;
        else if(focused==Months && n>0 && n<=1200)months=n;
        else {
            if(typed.Length==limit || (focused==Months && n>1200))typed="";
            PaintPanel();return;
        }
        DateChanged();
    }
    internal bool HandleKey(Keys keyData){
        Keys key=keyData&Keys.KeyCode;
        keyboard=true;
        if(popup>=0)return PopupKey(key);
        if(key==Keys.Escape){ActivatePart(Cancel);return true;}
        if(key==Keys.Tab){
            int dir=(keyData&Keys.Shift)!=0?-1:1;
            FocusPart(order[(order.IndexOf(focused)+dir+order.Count)%order.Count]);
            return true;
        }
        if(key==Keys.Enter || (key==Keys.Space && focused>Note)){
            if(key==Keys.Space && focused==Period)Adjust(1);else ActivatePart(focused);
            return true;
        }
        if(focused<=Note)return false;
        if(focused==Kind||focused==Month||focused==Date){
            if(key==Keys.F4||key==Keys.Down||key==Keys.Up){OpenPopup(focused);return true;}
        }
        if(focused>=Swatch && focused<Custom && (key==Keys.Left||key==Keys.Right)){
            FocusPart(Swatch+(focused-Swatch+(key==Keys.Left?6:1))%7);
            ActivatePart(focused);return true;
        }
        if(focused>=Hour && focused<=Period){
            if(key==Keys.OemSemicolon){FocusPart(Minute);return true;}
            if(key==Keys.Left || key==Keys.Right){
                FocusPart(Hour+(focused-Hour+(key==Keys.Left?2:1))%3);return true;
            }
            if(key==Keys.A||key==Keys.P){
                hour=hour%12+(key==Keys.P?12:0);DateChanged();return true;
            }
        }
        if(focused==Year || focused==Months || (focused>=Hour && focused<=Period)){
            if(key==Keys.Up||key==Keys.Down){Adjust(key==Keys.Up?1:-1);return true;}
            if(focused!=Period){
                if(key>=Keys.D0&&key<=Keys.D9){TypeDigit(key-Keys.D0);return true;}
                if(key>=Keys.NumPad0&&key<=Keys.NumPad9){TypeDigit(key-Keys.NumPad0);return true;}
                if(key==Keys.Back){typed=typed.Length==0?"":typed.Substring(0,typed.Length-1);PaintPanel();return true;}
            }
        }
        return false;
    }
    protected override bool ProcessCmdKey(ref Message m,Keys keyData){
        return HandleKey(keyData)||base.ProcessCmdKey(ref m,keyData);
    }
}