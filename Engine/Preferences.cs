using System;
using System.IO;
using System.Globalization;

namespace Glasshouse.Rendering {

public struct Preferences {
    public GlassStyle Style;
    public bool Manual,ShowLabel,HideEmpty;
    public bool AutoCycle,ReturnFirst,PinUrgent,RotateLabel;
    public int IdleMinutes,SwitchSeconds;
    internal static readonly int[] IdleChoices={1,3,5,10},SwitchChoices={10,30,60};
    public int Marquee;
    public bool Reduced,Normal,Top,Locked,Snap,Startup;
    public int RateMode,Custom;
    // 0 slow, 1 normal, 2 fast. Only the glass opening and closing effects follow it.
    public int Speed;
    // Zero follows the wallpaper. Anything else is an opaque colour.
    public int Accent;
    public int Limit {get{return RateMode==0?0:RateMode==1?60:RateMode==2?30:Custom;}}
    public static Preferences Default {
        get{return new Preferences{Style=new GlassStyle(false,60,100,true),Snap=true,Custom=90,
            IdleMinutes=3,SwitchSeconds=30,RotateLabel=true,Speed=1};}
    }
    public static string FileName(string glass){return Path.Combine(Path.GetDirectoryName(glass),"settings.txt");}
    public static Preferences Read(string glass,bool locked=false,bool top=false){
        var p=Default;
        var legacy=GlassPreferences.Read(glass);
        p.Style=new GlassStyle(false,legacy.Level,legacy.Percent,true);
        p.Locked=locked;p.Top=top;
        try{
            var file=FileName(glass);
            if(!File.Exists(file))return p;
            var parts=File.ReadAllText(file).Trim().Split('|');
            if((parts.Length!=9 && parts.Length!=12 && parts.Length!=13 && parts.Length!=19 && parts.Length!=20 && parts.Length!=21) || parts[0]!="v1")return p;
            int[] v=new int[8];
            for(int i=0;i<v.Length;i++)if(!int.TryParse(parts[i+1],NumberStyles.None,CultureInfo.InvariantCulture,out v[i]))return p;
            if(v[0]>2||v[1]>100||v[2]<75||v[2]>150||v[3]>3||v[4]<10||v[4]>500||v[5]>1||v[6]>1||v[7]>1)return p;
            p.Style=new GlassStyle(v[0]==1,v[1],v[2],v[0]==0);
            if(parts.Length>=12){
                p.HideEmpty=parts.Length>=13 && parts[12]=="1";
                p.Manual=parts[9]=="1";p.ShowLabel=parts[10]=="1";
                p.Marquee=parts[11]=="2"?2:parts[11]=="1"?1:0;
            }
            if(parts.Length>=20)p.Speed=parts[19]=="0"?0:parts[19]=="2"?2:1;
            int accent;
            if(parts.Length==21 && int.TryParse(parts[20],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out accent) && accent!=0)
                p.Accent=accent|unchecked((int)0xff000000);
            if(parts.Length>=19){
                int idle,period;
                if(int.TryParse(parts[14],out idle) && Array.IndexOf(IdleChoices,idle)>=0)p.IdleMinutes=idle;
                if(int.TryParse(parts[15],out period) && Array.IndexOf(SwitchChoices,period)>=0)p.SwitchSeconds=period;
                p.AutoCycle=parts[13]=="1";p.ReturnFirst=parts[16]=="1";p.PinUrgent=parts[17]=="1";p.RotateLabel=parts[18]!="0";
            }
            p.RateMode=v[3];p.Custom=v[4];p.Reduced=v[5]==1;p.Snap=v[6]==1;p.Normal=!p.Top && v[7]==1;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return p;
    }
    // The host application continues to own lock and topmost. Startup is read
    // from the actual Windows entry to reflect changes outside the application.
    public void Write(string glass){
        var file=FileName(glass);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string data=String.Format(CultureInfo.InvariantCulture,"v1|{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}",
            Style.Auto?0:Style.Light?1:2,Style.Level,Style.Percent,RateMode,Custom,Reduced?1:0,Snap?1:0,Normal?1:0);
        bool extra=AutoCycle || IdleMinutes!=3 || SwitchSeconds!=30 || ReturnFirst || PinUrgent || !RotateLabel || Speed!=1 || Accent!=0;
        if(Manual || ShowLabel || Marquee!=0 || HideEmpty || extra)data+=String.Format(CultureInfo.InvariantCulture,"|{0}|{1}|{2}",Manual?1:0,ShowLabel?1:0,Marquee);
        if(HideEmpty || extra)data+=HideEmpty?"|1":"|0";
        if(extra)data+=String.Format(CultureInfo.InvariantCulture,"|{0}|{1}|{2}|{3}|{4}|{5}",
            AutoCycle?1:0,IdleMinutes,SwitchSeconds,ReturnFirst?1:0,PinUrgent?1:0,RotateLabel?1:0);
        if(Speed!=1 || Accent!=0)data+="|"+Speed.ToString(CultureInfo.InvariantCulture);
        if(Accent!=0)data+="|"+Accent.ToString("x8",CultureInfo.InvariantCulture);
        string temp=file+".new";
        File.WriteAllText(temp,data);
        if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
    }
}
}
