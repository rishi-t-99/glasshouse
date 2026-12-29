using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

sealed partial class Shell {
    ClockOptions clock=ClockOptions.Default;
    string ClockFile {get{return Path.Combine(store.Folder,"clock-options.txt");}}
    WidgetSlot ClockSlot(){
        try{if(!testing && File.Exists(ClockFile))clock=ClockOptions.Parse(File.ReadAllText(ClockFile));}
        catch(IOException){}catch(UnauthorizedAccessException){}
        var slot=new WidgetSlot{Key="clock",Title="Clock",Description="Shows the time and date",Icon=Glyph.Clock};
        slot.Create=delegate{
            return new ClockWindow(fonts,Frost,delegate{return ClockMenu(slot);},
                delegate(Point p){slot.Position=p;SaveSlot(slot);},delegate{SetOpen(slot,false);},clock);
        };
        return slot;
    }
    void SetClock(WidgetSlot slot,ClockOptions next){
        clock=next;
        var window=slot.Window as ClockWindow;
        if(window!=null)window.Options=clock;
        if(testing)return;
        try{File.WriteAllText(ClockFile,clock.ToString());}
        catch(Exception e){MessageBox.Show(e.Message,"Could not save clock settings");}
    }
    List<MenuEntry> ClockMenu(WidgetSlot slot){
        var faces=new List<MenuEntry>();
        foreach(ClockFace face in Enum.GetValues(typeof(ClockFace))){
            var choice=face;
            faces.Add(new MenuEntry{Title=choice.ToString(),Kind=MenuKind.Choice,State=delegate{return clock.Face==choice;},
                Invoke=delegate{var next=clock;next.Face=choice;SetClock(slot,next);}});
        }
        var list=new List<MenuEntry>{
            new MenuEntry{Title="24-hour time",Icon=Glyph.Clock,Kind=MenuKind.Switch,
                State=delegate{return clock.TwentyFour(System.Globalization.CultureInfo.CurrentCulture);},
                Invoke=delegate{var next=clock;next.Hours=clock.TwentyFour(System.Globalization.CultureInfo.CurrentCulture)?1:2;SetClock(slot,next);}},
            new MenuEntry{Title="Show seconds",Icon=Glyph.Hourglass,Kind=MenuKind.Switch,State=delegate{return clock.Seconds;},
                Invoke=delegate{var next=clock;next.Seconds=!next.Seconds;SetClock(slot,next);}},
            new MenuEntry{Title="Clock face",Icon=Glyph.Find,Widest="Numbers",Value=delegate{return clock.Face.ToString();},Items=delegate{return faces;}}
        };
        list.AddRange(WidgetCommands(slot));
        return list;
    }
}
