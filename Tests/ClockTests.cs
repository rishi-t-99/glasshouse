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
    public static void Run(){
        Fonts();
        var at=new DateTime(2026,12,31,23,59,59,400);
        Require(ClockWindow.Wait(at,true)==608 && ClockWindow.Wait(at,false)==608,"next second and minute");
        Require(ClockWindow.Wait(new DateTime(2026,1,1,8,0,0),false)==60008,"idle for a whole minute");
        foreach(int hours in new[]{0,1,2})foreach(bool seconds in new[]{false,true})foreach(ClockFace face in Enum.GetValues(typeof(ClockFace))){
            var o=new ClockOptions{Hours=hours,Seconds=seconds,Face=face};
            Require(ClockOptions.Parse(o.ToString()).Equals(o),"round trip");
        }
        Require(ClockOptions.Parse("damaged").Equals(ClockOptions.Default) && ClockOptions.Parse("v1|9|0|1").Equals(ClockOptions.Default) && ClockOptions.Parse("v1|1|0|77").Equals(ClockOptions.Default),"damaged options");
        var auto=ClockOptions.Default;
        Require(auto.TwentyFour(new CultureInfo("de-DE")) && !auto.TwentyFour(new CultureInfo("en-US")),"follow Windows");
        Console.WriteLine("Clock timing, options and formats passed.");
    }
}
