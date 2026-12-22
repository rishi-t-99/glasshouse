using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Glasshouse.Rendering;
using Glasshouse.Music;

interface IDesktopWidget : IDisposable {
    void Open(Point position,Preferences preferences);
    void RefreshView(Preferences preferences);
}

// This partial owns the integration with the existing app window and tray.
// Music has no reference to the countdown model or its serializer.
sealed partial class Widget {
    IDesktopWidget companion;
    Point? musicPosition;
    string MusicPath { get { return Path.Combine(store.Folder,"music-v1.txt"); } }

    void RestoreCompanion(){
        try{
            if(!File.Exists(MusicPath))return;
            string[] fields=File.ReadAllText(MusicPath).Split('|');
            int x,y;
            if(fields.Length==3 && int.TryParse(fields[1],out x) && int.TryParse(fields[2],out y))
                musicPosition=new Point(x,y);
            if(fields[0]=="on")SetMusic(true,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void SaveMusic(){
        if(testing)return;
        try{
            Directory.CreateDirectory(store.Folder);
            var file=MusicPath;
            string value=companion==null?"off":"on";
            if(musicPosition.HasValue)value+="|"+musicPosition.Value.X+"|"+musicPosition.Value.Y;
            File.WriteAllText(file+".new",value);
            if(File.Exists(file))File.Replace(file+".new",file,null);
            else File.Move(file+".new",file);
        }catch(Exception ex){MessageBox.Show(ex.Message,"Could not save Music settings");}
    }
    void RefreshCompanion(){
        if(companion!=null)companion.RefreshView(prefs);
    }
    void SetMusic(bool enabled,bool save=true){
        if(testing || closing || enabled==(companion!=null))return;
        if(enabled){
            var work=Screen.FromControl(this).WorkingArea;
            int y=Bottom+Math.Round((WidgetKit.Height+2*GlassCard.P)*face.Scale)<=work.Bottom?Bottom:Top-(int)Math.Round((WidgetKit.Height+2*GlassCard.P)*face.Scale);
            companion=new MusicWindow(fonts,frost,CustomizeGlass,delegate{SetMusic(false);},
                delegate(Point p){musicPosition=p;SaveMusic();},MusicMenu);
            try{companion.Open(musicPosition??new Point(Left,y),prefs);}
            catch(Exception ex){
                companion.Dispose();companion=null;
                MessageBox.Show(ex.Message,"Could not open Music");return;
            }
        }else{
            var old=companion;companion=null;old.Dispose();
        }
        if(save)SaveMusic();
    }
}
