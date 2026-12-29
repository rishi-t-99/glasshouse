using Glasshouse.Rendering;
using System;
using System.Drawing;
using System.Globalization;

static class ClockTests {
    static void Require(bool ok,string name){if(!ok)throw new Exception("Clock: "+name);}
    // One shared Windows format is easy to change by accident. Doing so centred
    // or hid text in unrelated windows.
    static void SharedFormat(){
        using(var format=StringFormat.GenericTypographic)Require(format.Alignment==StringAlignment.Near && format.LineAlignment==StringAlignment.Near,"shared text format was changed");
    }
    public static void Fonts(){
        using(var kit=new TypeKit()){
            Require(kit.Get(20,1).FontFamily.Name=="Inter Strong" && !kit.Get(20,1).Bold && kit.Get(20,0).FontFamily.Name=="Inter","true bold");
            SharedFormat();
        }
    }
    static void Sky(){
        var now=Weather.Read("{\"latitude\":12.9,\"current_units\":{\"temperature_2m\":\"C\"},\"current\":{\"time\":\"2026-12-29T22:30\",\"interval\":900,\"temperature_2m\":-0.4,\"weather_code\":2,\"is_day\":0}}");
        Require(now.Sky==global::Sky.Partly && !now.Day && now.Degrees(true)=="0\u00b0" && now.Degrees(false)=="31\u00b0","reading");
        var kinds=new object[]{0,global::Sky.Clear,1,global::Sky.Clear,3,global::Sky.Cloud,45,global::Sky.Fog,55,global::Sky.Drizzle,65,global::Sky.Rain,75,global::Sky.Snow,81,global::Sky.Rain,86,global::Sky.Snow,95,global::Sky.Storm,99,global::Sky.Storm};
        for(int i=0;i<kinds.Length;i+=2)Require(new Weather{Code=(int)kinds[i]}.Sky==(global::Sky)kinds[i+1],"code "+kinds[i]);
        foreach(string bad in new[]{"","{}","<html>","{\"current\":{\"weather_code\":1}}"}){
            bool refused=false;try{Weather.Read(bad);}catch(Exception e){refused=Weather.Failure(e);}
            Require(refused,"bad reply is refused");
        }
        var cities=Weather.Cities("{\"results\":[{\"name\":\"Bengaluru\",\"latitude\":12.97194,\"longitude\":77.59369,\"admin1\":\"Karnataka\",\"country\":\"India\"}]}");
        Require(cities.Count==1 && cities[0].Name=="Bengaluru, Karnataka, India" && Weather.Cities("{}").Count==0,"cities");
        var back=Place.Parse(cities[0].ToString());
        Require(back.Name==cities[0].Name && back.Query=="latitude=13.0&longitude=77.6" && Place.Parse("v1|200|0|x")==null,"place is saved, and rounded when sent");
    }
    static void Accents(){
        // Every accent has to be readable on any glass, and keep its hue where it can.
        foreach(bool light in new[]{false,true})foreach(string tone in new[]{"#a0dfff","#ff928d","#ffbf74","#1040ff","#ffffff","#000000"}){
            var glass=light?Color.FromArgb(178,184,204):Color.FromArgb(76,87,107);
            Require(Palette.Ratio(Palette.Readable(ColorTranslator.FromHtml(tone),light,glass),glass)>=4.5,"contrast of "+tone);
        }
        using(var picture=new Bitmap(200,100)){
            Color? soft,accent;
            using(var g=Graphics.FromImage(picture)){g.Clear(Color.Gray);Palette.Read(picture,14,out soft,out accent);Require(accent==null,"grey has no accent");
                g.Clear(Color.FromArgb(40,60,45));g.FillRectangle(Brushes.OrangeRed,120,20,60,50);}
            Palette.Read(picture,42,out soft,out accent);
            Require(accent.HasValue && accent.Value.R>200 && accent.Value.B<100,"strongest colour");
        }
    }
    static void Saved(){
        string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"Glasshouse-accent-"+Guid.NewGuid().ToString("N"));
        string glass=System.IO.Path.Combine(folder,"glass.txt");
        try{
            foreach(int accent in new[]{0,Palette.Presets[3].ToArgb(),Color.FromArgb(1,2,3).ToArgb()}){
                var p=Preferences.Default;p.Accent=accent;p.Speed=accent==0?2:1;p.HideEmpty=true;p.Write(glass);
                var back=Preferences.Read(glass);
                Require(back.Accent==accent && back.Speed==p.Speed && back.HideEmpty,"accent and speed are saved");
            }
        }finally{System.IO.Directory.Delete(folder,true);}
        Require(Palette.Name(0)=="Wallpaper" && Palette.Name(Palette.Presets[1].ToArgb())=="Violet" && Palette.Name(-1)=="Custom","accent names");
    }
    public static void Run(){
        Fonts();Saved();
        var at=new DateTime(2026,12,31,23,59,59,400);
        Require(ClockWindow.Wait(at,true)==608 && ClockWindow.Wait(at,false)==608,"next second and minute");
        Require(ClockWindow.Wait(new DateTime(2026,1,1,8,0,0),false)==60008,"idle for a whole minute");
        foreach(int hours in new[]{0,1,2})foreach(bool seconds in new[]{false,true})foreach(ClockFace face in Enum.GetValues(typeof(ClockFace))){
            var o=new ClockOptions{Hours=hours,Seconds=seconds,Face=face,Weather=seconds,Units=hours,Accent=hours==0?0:Color.FromArgb(10*hours,200,30).ToArgb()};
            Require(ClockOptions.Parse(o.ToString()).Equals(o),"round trip");
        }
        Require(ClockOptions.Parse("damaged").Equals(ClockOptions.Default) && ClockOptions.Parse("v1|9|0|1").Equals(ClockOptions.Default) && ClockOptions.Parse("v1|1|0|77").Equals(ClockOptions.Default),"damaged options");
        var old=ClockOptions.Parse("v1|2|1|4");
        Require(old.Hours==2 && old.Seconds && old.Face==ClockFace.Dots && old.Weather && old.Accent==0,"older settings");
        Sky();Accents();
        var auto=ClockOptions.Default;
        Require(auto.TwentyFour(new CultureInfo("de-DE")) && !auto.TwentyFour(new CultureInfo("en-US")),"follow Windows");
        Console.WriteLine("Clock timing, options and formats passed.");
    }
}
