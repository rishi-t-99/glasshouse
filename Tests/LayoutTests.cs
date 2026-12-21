using Glasshouse.Rendering;
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
sealed partial class Widget {
    public void CheckSizes(){
        if(!testing)return;
        var initial=glassStyle;var initialPoint=Location;
        bool animated=animateEnabled;
        var item=state.Current();
        bool detail=item.detail;
        var work=Screen.FromControl(this).WorkingArea;
        var title=item.title;
        MotionPreference(false);alarm.Stop();
        Location=new Point(work.Right-Width,work.Bottom-Height);
        sizeAnchor=Location;
        int reads=CropCount;
        foreach(int percent in new[]{75,150,113,100}){
            ChangeGlass(new GlassStyle(false,initial.Level,percent));
            float expected=FitScale(monitorScale,percent/100f,work);
            VerifyMotion(Math.Abs(face.Scale-expected)<.001f,"zoom and DPI");
            var card=Bounds;card.Inflate(-(int)Math.Ceiling(face.Scale*Face.P),-(int)Math.Ceiling(face.Scale*Face.P));
            VerifyMotion(work.Contains(card),"on screen at "+percent+"%");
            foreach(bool live in new[]{false,true}){
                item.detail=live;
                item.title=percent==113?new string('W',75):title;
                Redraw(false);alarm.Stop();
                face.Frame.Save("size-"+percent+(live?"-live":"-day")+".png",ImageFormat.Png);
                VerifyMotion(face.Cells.Count>=(live?7:1),"digits");
                foreach(var cell in face.Cells.Keys)VerifyMotion(new Rectangle(Point.Empty,Size).Contains(cell),"digit bounds");
                foreach(int control in new[]{1,2,3,4,5,10,11}){
                    int x=control==1?255:control==2?298:control==3?150:control==4?227:control==5?309:control==10?262:274;
                    int y=control<=2?33:control==3?80:130;
                    var pointer=new Point((int)Math.Round((Face.P+x)*expected),(int)Math.Round((Face.P+y)*expected));
                    VerifyMotion(Zone(pointer)==control,"hit at "+percent+"% control "+control);
                }
                if(percent==75 || percent==150){
                    long when=Countdown.Now;
                    face.Draw(state,when,hover);CaptureDigits();face.Draw(state,when+(live?1000:Countdown.Day),hover);BeginRoll();
                    VerifyMotion(CurrentPage(rollStart+135).Size==Size && changedCells.Count>0,"roll at "+percent+"%");
                    StopAnimation();
                }
            }
        }
        VerifyMotion(reads==CropCount,"resize preserves decoded wallpaper");
        item.title=title;item.detail=detail;
        sizeAnchor=null;Location=initialPoint;
        ChangeGlass(new GlassStyle(false,initial.Level,100));Redraw(false);
        int priorBlurs=GlassPasses;
        MotionPreference(true);
        ChangeGlass(new GlassStyle(true,initial.Level));
        VerifyMotion(fill.Active,"start frosting");
        using(var shot=LayerBitmap()){
            using(var g=Graphics.FromImage(shot))CopyLayer(g,face.Frame);
            fill.PaintAt(shot,.5);
            int x=shot.Width/2;
            VerifyMotion(shot.GetPixel(x,shot.Height/5)!=face.Frame.GetPixel(x,shot.Height/5) &&
               shot.GetPixel(x,shot.Height*4/5)==face.Frame.GetPixel(x,shot.Height*4/5),"frost rises");
        }
        AwaitChange(delegate{return !fill.Active;},"frost settles");
        ChangeGlass(new GlassStyle(false,initial.Level));
        VerifyMotion(fill.Active,"reverse theme");MotionPreference(false);
        VerifyMotion(!fill.Active,"motion disabled cancels transition");
        ChangeGlass(new GlassStyle(true,initial.Level));
        VerifyMotion(!fill.Active && !Moving && GlassPasses==priorBlurs,"instant theme and reuse blur");
        ChangeGlass(initial);MotionPreference(animated);
        Redraw(false);
        File.AppendAllText("metrics.txt","Small, Medium, Large and 113% day/live, roll, hit regions, edges, theme fill and reduced motion passed"+Environment.NewLine);
    }
}