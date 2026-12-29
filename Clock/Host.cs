using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

sealed partial class Shell {
    ClockOptions clock=ClockOptions.Default;
    string ClockFile {get{return Path.Combine(store.Folder,"clock-options.txt");}}
    // Null means the location Windows reports.
    Place city;
    string CityFile {get{return Path.Combine(store.Folder,"weather-city.txt");}}
    WidgetSlot ClockSlot(){
        try{if(!testing && File.Exists(ClockFile))clock=ClockOptions.Parse(File.ReadAllText(ClockFile));
            if(!testing && File.Exists(CityFile))city=Place.Parse(File.ReadAllText(CityFile));}
        catch(IOException){}catch(UnauthorizedAccessException){}
        if(clock.Accent!=0){
            // Chosen when the accent was only for the clock.
            if(prefs.Accent==0){prefs.Accent=Palette.Chosen=clock.Accent;SavePreferences();}
            clock.Accent=0;SetClock(null,clock);
        }
        var slot=new WidgetSlot{Key="clock",Title="Clock",Description="Shows the time and date",Icon=Glyph.Clock};
        slot.Create=delegate{
            return new ClockWindow(fonts,Frost,delegate{return ClockMenu(slot);},
                delegate(Point p){slot.Position=p;SaveSlot(slot);},delegate{SetOpen(slot,false);},clock,null,new WeatherFeed(city),delegate{ChooseCity(slot);});
        };
        return slot;
    }
    void SetClock(WidgetSlot slot,ClockOptions next){
        clock=next;
        var window=slot==null?null:slot.Window as ClockWindow;
        if(window!=null)window.Options=clock;
        if(testing)return;
        try{File.WriteAllText(ClockFile,clock.ToString());}
        catch(Exception e){MessageBox.Show(e.Message,"Could not save clock settings");}
    }
    void SetCity(WidgetSlot slot,Place next){
        city=next;
        var window=slot.Window as ClockWindow;
        if(window!=null && window.Feed!=null)window.Feed.Chosen=city;
        if(testing)return;
        try{if(city==null)File.Delete(CityFile);else File.WriteAllText(CityFile,city.ToString());}
        catch(Exception e){MessageBox.Show(e.Message,"Could not save the weather location");}
    }
    CityBox cityBox;
    void ChooseCity(WidgetSlot slot){
        if(closing || SettingsOpen())return;
        if(cityBox!=null){cityBox.Activate();return;}
        var bounds=slot.Window==null?new Rectangle(Cursor.Position,Size.Empty):slot.Window.Bounds;
        var work=Screen.FromRectangle(bounds).WorkingArea;
        using(cityBox=new CityBox(fonts,Frost,GlassPanel.ScaleAt(new Point(work.Left+1,work.Top+1),1),prefs.Style,Weather.Fetch)){
            cityBox.Center(work);
            bool keep=cityBox.ShowDialog()==DialogResult.OK;
            var place=cityBox.Result;cityBox=null;
            if(keep && !closing){
                SetCity(slot,place);
                if(!clock.Weather){var next=clock;next.Weather=true;SetClock(slot,next);}
            }
        }
    }
    List<MenuEntry> PlaceMenu(WidgetSlot slot){
        var window=slot.Window as ClockWindow;var feed=window==null?null:window.Feed;var now=feed==null?null:feed.Latest;
        var list=new List<MenuEntry>{
            new MenuEntry{Title=!clock.Weather?"Weather is off":now!=null?now.Words+", updated "+now.At.ToLocalTime().ToString("t"):
                feed!=null && feed.Lost?"Windows location is off":"No weather yet",Kind=MenuKind.Caption},
            new MenuEntry{Title="Windows location",Kind=MenuKind.Choice,State=delegate{return city==null;},Invoke=delegate{SetCity(slot,null);}},
        };
        var chosen=city;
        if(chosen!=null)list.Add(new MenuEntry{Title=chosen.Name,Kind=MenuKind.Choice,State=delegate{return city==chosen;},Invoke=delegate{SetCity(slot,chosen);}});
        list.Add(new MenuEntry{Title="Choose city...",Invoke=delegate{ChooseCity(slot);}});
        list.Add(new MenuEntry());
        list.Add(new MenuEntry{Title="Fahrenheit",Kind=MenuKind.Switch,State=delegate{return !clock.Celsius;},
            Invoke=delegate{var next=clock;next.Units=clock.Celsius?2:1;SetClock(slot,next);}});
        list.Add(new MenuEntry{Title="Weather by Open-Meteo.com",Invoke=delegate{
            try{System.Diagnostics.Process.Start("https://open-meteo.com/");}catch(System.ComponentModel.Win32Exception){}
        }});
        return list;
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
            new MenuEntry{Title="Clock face",Icon=Glyph.Find,Widest="Numbers",Value=delegate{return clock.Face.ToString();},Items=delegate{return faces;}},
            new MenuEntry{Title="Accent colour",Icon=Glyph.Drop,Widest="Wallpaper",Value=delegate{return Palette.Name(prefs.Accent);},Items=ToneMenu},
            new MenuEntry(),
            new MenuEntry{Title="Show weather",Icon=Glyph.Cloud,Kind=MenuKind.Switch,State=delegate{return clock.Weather;},
                Invoke=delegate{var next=clock;next.Weather=!next.Weather;SetClock(slot,next);}},
            new MenuEntry{Title="Weather location",Icon=Glyph.Pin,Widest="Automatic",Value=delegate{return city==null?"Automatic":city.Name.Split(',')[0];},Items=delegate{return PlaceMenu(slot);}},
            new MenuEntry()
        };
        list.AddRange(WidgetCommands(slot));
        return list;
    }
}
