using Glasshouse.Music;
using Glasshouse.Rendering;
using System.Collections.Generic;
using System.Drawing;

// Music has no reference to the countdown model, its window or its serializer.
sealed partial class Shell {
    WidgetSlot MusicSlot(){
        var slot=new WidgetSlot{Key="music",Title="Music",Description="Shows and controls what is playing",Icon=Glyph.Music};
        slot.Create=delegate{
            return new MusicWindow(fonts,Frost,delegate{OpenSettings(slot.Window);},delegate{SetOpen(slot,false);},
                delegate(Point p){slot.Position=p;SaveSlot(slot);},delegate{return MusicMenu(slot);});
        };
        return slot;
    }
    List<MenuEntry> MusicMenu(WidgetSlot slot){
        var list=new List<MenuEntry>{
            new MenuEntry{Title="Sources",Icon=Glyph.Source,Widest="Auto follow",Value=delegate{return prefs.Manual?"Manual":"Auto follow";},
                Items=delegate{return new List<MenuEntry>{
                    Choice("Auto follow",delegate{return !prefs.Manual;},delegate(ref Preferences p){p.Manual=false;}),
                    Choice("Manual",delegate{return prefs.Manual;},delegate(ref Preferences p){p.Manual=true;})
                };}},
            new MenuEntry{Title="Display",Icon=Glyph.Sliders,Items=delegate{return new List<MenuEntry>{
                ScrollSwitch(),
                Switch("Rotate album and label",delegate{return prefs.RotateLabel;},delegate(ref Preferences p){p.RotateLabel=!p.RotateLabel;}),
                Switch("Hide when nothing is playing",delegate{return prefs.HideEmpty;},delegate(ref Preferences p){p.HideEmpty=!p.HideEmpty;})
            };}}
        };
        list.AddRange(WidgetCommands(slot));
        return list;
    }
}
