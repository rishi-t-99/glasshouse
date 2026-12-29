using Glasshouse.Rendering;
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

public sealed class Countdown {
    public string title,note,color,kind,month,year,n,label;
    public long start,target;
    public bool detail;
    public const long Day=86400000;
    public static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}}
    public static long Epoch(DateTime date){return new DateTimeOffset(date).ToUnixTimeMilliseconds();}
    public DateTime Local(){return DateTimeOffset.FromUnixTimeMilliseconds(target).LocalDateTime;}
    public long Left(long now){return Math.Max(0,target-now);}
    public long Days(long now){return (Left(now)+Day-1)/Day;}
    public long Seconds(long now){return (Left(now)+999)/1000;}
    public double Progress(long now){
        return Left(now)==0?1:Math.Max(0,1-(double)Left(now)/Math.Max(1,target-start));
    }
    // One wake-up for the next visible digit. No heartbeat after expiry.
    public int Next(long now){
        long left=Left(now);
        if(left==0)return 0;
        long quantum=detail?1000:Day;
        return (int)((left-1)%quantum+1);
    }
    public static DateTime Estimate(string kind,int y,int m,int months,DateTime today){
        DateTime noon=today.Date.AddHours(12);
        if(kind=="months")return noon.AddMonths(months);
        if(kind=="summer"){
            DateTime may=new DateTime(today.Year,5,15,12,0,0);
            return may<=today?may.AddYears(1):may;
        }
        return new DateTime(y,kind=="year"?2:m,kind=="early"?5:kind=="late"?25:15,12,0,0);
    }
    public string DateLabel(){
        if(!String.IsNullOrEmpty(kind)&&!String.IsNullOrEmpty(label))return label;
        var when=Local();
        var culture=CultureInfo.CurrentCulture;
        string date=when.ToString("ddd",culture)+", "+when.ToString("d",culture);
        return when.TimeOfDay==TimeSpan.Zero?date:date+"  ·  "+when.ToString("t",culture);
    }
}
public sealed class Position {public int x,y;}
public sealed class Settings {
    public List<Countdown> items;
    public int index;
    public bool @lock,top;
    public Position pos;
    public Countdown Current(){return items.Count==0?null:items[index];}
    public void Step(int n){if(items.Count>0)index=(index+items.Count+n)%items.Count;}
    public static Settings Sample(){
        return new Settings{items=new List<Countdown>{new Countdown{title="New Year",note="A fresh start",color="#a0dfff",start=Countdown.Now,target=Countdown.Epoch(new DateTime(DateTime.Now.Year+1,1,1))}}};
    }
}
sealed class Store {
    // Keep an existing profile in place so upgrades never rewrite user data.
    // Prefer a Glasshouse profile if both versions have already been used.
    public static string Profile(string appData){
        string current=Path.Combine(appData,"Glasshouse");
        string previous=Path.Combine(appData,"Luma");
        if(HasProfile(current) || !HasProfile(previous))return current;
        return previous;
    }
    static bool HasProfile(string folder){
        return File.Exists(Path.Combine(folder,"countdowns.json")) ||
            File.Exists(Path.Combine(folder,"settings.txt")) ||
            File.Exists(Path.Combine(folder,"glass.txt")) ||
            File.Exists(Path.Combine(folder,"glass.size.txt"));
    }
    public string Folder {get{return Path.GetDirectoryName(file);}}
    readonly string file;
    string previous;
    readonly DataContractJsonSerializer codec=new DataContractJsonSerializer(typeof(Settings));
    public Store(string path){file=path;}
    public Settings Load(){
        if(!File.Exists(file))return Settings.Sample();
        previous=File.ReadAllText(file);
        return Parse(previous);
    }
    Settings Parse(string text){
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(text))){
            Settings s=(Settings)codec.ReadObject(stream);
            if(s==null||s.items==null)throw new InvalidDataException("Invalid countdown list.");
            foreach(var c in s.items){if(c==null||String.IsNullOrEmpty(c.title))throw new InvalidDataException("Invalid event."); c.Local();}
            s.index=Math.Max(0,Math.Min(s.items.Count-1,s.index));return s;
        }
    }
    static bool Damaged(Exception e){
        return e is SerializationException || e is InvalidDataException || e is ArgumentException ||
            e is FormatException || e is System.Xml.XmlException;
    }
    // An unreadable event list must not stop the app from opening. Keep a copy
    // of the damaged file, then use the last good backup or start fresh.
    // Access errors still propagate, since the events themselves may be fine.
    public Settings LoadOrRecover(out string notice){
        notice=null;
        try{return Load();}
        catch(Exception e){
            if(!Damaged(e))throw;
            Log.Error("Reading countdowns",e);
        }
        string name=Path.GetFileName(file)+".damaged-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture);
        File.Copy(file,Path.Combine(Folder,name),true);
        Settings recovered=null;
        foreach(string backup in new[]{Backup,Original}){
            if(!File.Exists(backup))continue;
            try{recovered=Parse(File.ReadAllText(backup));break;}
            catch(Exception e){if(!Damaged(e) && !(e is IOException) && !(e is UnauthorizedAccessException))throw;}
        }
        notice="Your countdown list was damaged and could not be read.\n\n"+
            (recovered!=null?"Glasshouse restored the last backup. Your most recent change may be missing.":
                "There was no backup to restore, so Glasshouse started a new list.")+
            "\n\nThe damaged file was kept as "+name+" in\n"+Folder;
        recovered=recovered??Settings.Sample();
        // Replace the damaged file without letting it overwrite the good backup.
        Write(Encode(recovered),null);
        return recovered;
    }
    string Backup {get{return file+".bak";}}
    string Original {get{return file+".before-native";}}
    string Encode(Settings s){
        using(var stream=new MemoryStream()){
            codec.WriteObject(stream,s);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }
    void Write(string next,string backup){
        string tmp=file+".native.tmp";
        File.WriteAllText(tmp,next,new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(tmp,file,backup);
        else File.Move(tmp,file);
        previous=next;
    }
    public void Save(Settings s){
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string next=Encode(s);
        if(next==previous)return;
        if((File.Exists(file)?File.ReadAllText(file):null)!=previous)
            throw new IOException("Countdowns changed in another window. Quit Glasshouse and reopen it to load those changes.");
        // The first save keeps the original file. Later saves keep the version before this one.
        Write(next,File.Exists(Original)?Backup:Original);
    }
}
