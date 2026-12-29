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
        string[] names={"Follow Windows","12-hour","24-hour"};
        var hours=new List<MenuEntry>();
        for(int i=0;i<names.Length;i++){
            int n=i;
            hours.Add(new MenuEntry{Title=names[n],Kind=MenuKind.Choice,State=delegate{return clock.Hours==n;},
                Invoke=delegate{var next=clock;next.Hours=n;SetClock(slot,next);}});
        }
        var list=new List<MenuEntry>{
            new MenuEntry{Title="Time format",Icon=Glyph.Clock,Widest="Follow Windows",Value=delegate{return names[clock.Hours];},Items=delegate{return hours;}},
            new MenuEntry{Title="Show seconds",Icon=Glyph.Hourglass,Kind=MenuKind.Switch,State=delegate{return clock.Seconds;},
                Invoke=delegate{var next=clock;next.Seconds=!next.Seconds;SetClock(slot,next);}},
            new MenuEntry{Title="Clock face",Icon=Glyph.Find,Kind=MenuKind.Switch,State=delegate{return clock.Dial;},
                Invoke=delegate{var next=clock;next.Dial=!next.Dial;SetClock(slot,next);}}
        };
        list.AddRange(WidgetCommands(slot));
        return list;
    }
}
