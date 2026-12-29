using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Windows.Devices.Geolocation;
using Windows.Foundation;

enum Sky {Clear,Partly,Cloud,Fog,Drizzle,Rain,Snow,Storm}

sealed class Place {
    public string Name;
    public double Latitude,Longitude;
    // One decimal is about 11 km. That is enough for weather and does not say
    // where you live.
    public string Query {get{return "latitude="+Latitude.ToString("0.0",CultureInfo.InvariantCulture)+"&longitude="+Longitude.ToString("0.0",CultureInfo.InvariantCulture);}}
    public override string ToString(){
        return "v1|"+Latitude.ToString("R",CultureInfo.InvariantCulture)+"|"+Longitude.ToString("R",CultureInfo.InvariantCulture)+"|"+Name.Replace('|',' ');
    }
    public static Place Parse(string text){
        var fields=text.Trim().Split('|');double x,y;
        if(fields.Length!=4 || fields[0]!="v1" || !Double.TryParse(fields[1],NumberStyles.Float,CultureInfo.InvariantCulture,out x) ||
           !Double.TryParse(fields[2],NumberStyles.Float,CultureInfo.InvariantCulture,out y) || !(Math.Abs(x)<=90) || !(Math.Abs(y)<=180))return null;
        return new Place{Latitude=x,Longitude=y,Name=fields[3]};
    }
}

sealed class Weather {
    public double Celsius;
    public int Code;
    public bool Day;
    public DateTime At;
    // World Meteorological Organization weather codes.
    public Sky Sky {get{
        return Code<=1?Sky.Clear:Code==2?Sky.Partly:Code==3?Sky.Cloud:Code<=48?Sky.Fog:Code<=57?Sky.Drizzle:
            Code<=67?Sky.Rain:Code<=77?Sky.Snow:Code<=82?Sky.Rain:Code<=86?Sky.Snow:Sky.Storm;
    }}
    public string Words {get{
        switch(Sky){
            case Sky.Clear:return Day?"Sunny":"Clear";
            case Sky.Partly:return "Partly cloudy";
            case Sky.Cloud:return "Cloudy";
            case Sky.Storm:return "Thunderstorm";
            default:return Sky.ToString();
        }
    }}
    public string Degrees(bool metric){
        return Math.Round(metric?Celsius:Celsius*9/5+32,MidpointRounding.AwayFromZero).ToString("0;-0;0",CultureInfo.InvariantCulture)+"\u00b0";
    }

    [DataContract] sealed class Reply {[DataMember(Name="current")] public Now Current=null;[DataMember(Name="results")] public Match[] Results=null;}
    [DataContract] sealed class Now {
        [DataMember(Name="temperature_2m",IsRequired=true)] public double Temperature=0;
        [DataMember(Name="weather_code",IsRequired=true)] public int Code=0;
        [DataMember(Name="is_day")] public int Day=1;
    }
    [DataContract] sealed class Match {
        [DataMember(Name="name",IsRequired=true)] public string Name=null;
        [DataMember(Name="admin1")] public string Region=null;
        [DataMember(Name="country")] public string Country=null;
        [DataMember(Name="latitude",IsRequired=true)] public double Latitude=0;
        [DataMember(Name="longitude",IsRequired=true)] public double Longitude=0;
    }
    static Reply Decode(string json){
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))
            return (Reply)new DataContractJsonSerializer(typeof(Reply)).ReadObject(stream);
    }
    public static Weather Read(string json){
        var now=Decode(json).Current;
        if(now==null || !(Math.Abs(now.Temperature)<100))throw new SerializationException("No current weather in the reply.");
        return new Weather{Celsius=now.Temperature,Code=now.Code,Day=now.Day!=0,At=DateTime.UtcNow};
    }
    public static List<Place> Cities(string json){
        var list=new List<Place>();
        foreach(var item in Decode(json).Results??new Match[0]){
            var parts=new List<string>{item.Name};
            if(!String.IsNullOrEmpty(item.Region) && item.Region!=item.Name)parts.Add(item.Region);
            if(!String.IsNullOrEmpty(item.Country))parts.Add(item.Country);
            list.Add(new Place{Name=String.Join(", ",parts),Latitude=item.Latitude,Longitude=item.Longitude});
        }
        return list;
    }
    public static string Fetch(string url){
        // The .NET Framework can still start with older, refused versions of TLS.
        ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;
        var request=(HttpWebRequest)WebRequest.Create(url);
        request.UserAgent="Glasshouse (https://github.com/rishi-t-99/glasshouse)";
        request.AllowAutoRedirect=false;request.Timeout=10000;request.ReadWriteTimeout=8000;
        using(var response=(HttpWebResponse)request.GetResponse()){
            if(response.StatusCode!=HttpStatusCode.OK)throw new WebException("Weather service returned "+(int)response.StatusCode+".");
            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                var text=new char[65536];int n=reader.ReadBlock(text,0,text.Length);
                return new string(text,0,n);
            }
        }
    }
    public static bool Failure(Exception e){
        return e is WebException || e is IOException || e is SerializationException || e is FormatException || e is System.Security.SecurityException;
    }
}

// Checks every 20 minutes while the clock shows the weather, and not at all otherwise.
sealed class WeatherFeed : IDisposable {
    const int Every=20*60000,Retry=2*60000;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Func<string,string> fetch;
    readonly Action<Action<Place>> locate;
    Control owner;
    Action changed;
    Place chosen,found;
    DateTime foundAt;
    Weather last;
    int round;
    bool on,disposed;
    // Windows would not say where this PC is, so a city has to be chosen.
    public bool Lost {get;private set;}
    public WeatherFeed(Place place,Func<string,string> source=null,Action<Action<Place>> finder=null){
        chosen=place;fetch=source??Weather.Fetch;locate=finder??Locate;
        timer.Tick+=delegate{Refresh();};
    }
    // An old reading is worse than none.
    public Weather Latest {get{return last!=null && DateTime.UtcNow-last.At<TimeSpan.FromHours(3)?last:null;}}
    public void Attach(Control window,Action update){owner=window;changed=update;}
    public Place Chosen {set{chosen=value;found=null;last=null;Lost=false;if(on)Refresh();}}
    public bool On {set{if(on==value)return;on=value;if(on)Refresh();else{round++;timer.Stop();}}}
    // The PC may have travelled while it slept.
    public void Woke(){found=null;if(on){timer.Stop();timer.Interval=5000;timer.Start();}}
    void Next(int wait){if(on && !disposed){timer.Stop();timer.Interval=wait;timer.Start();}}
    void Post(int mine,Action action){
        try{owner.BeginInvoke((Action)delegate{if(!disposed && on && mine==round)action();});}
        catch(InvalidOperationException){}
    }
    void Refresh(){
        if(disposed || !on)return;
        int mine=++round;Next(Retry);
        if(found!=null && DateTime.UtcNow-foundAt>TimeSpan.FromHours(6))found=null;
        var place=chosen??found;
        if(place!=null){Read(place,mine);return;}
        locate(delegate(Place here){Post(mine,delegate{
            Lost=here==null;found=here;foundAt=DateTime.UtcNow;
            if(here!=null)Read(here,mine);else{Next(Every);changed();}
        });});
    }
    void Read(Place place,int mine){
        ThreadPool.QueueUserWorkItem(delegate{
            Weather next;
            try{next=Weather.Read(fetch("https://api.open-meteo.com/v1/forecast?"+place.Query+"&current=temperature_2m,weather_code,is_day"));}
            catch(Exception e){if(!Weather.Failure(e))throw;Post(mine,changed);return;}
            Post(mine,delegate{last=next;Next(Every);changed();});
        });
    }
    static void Locate(Action<Place> done){
        try{Finder.Start(done);}
        // Location can be turned off, blocked by policy or missing altogether.
        catch(Exception e){System.Diagnostics.Trace.WriteLine("Location unavailable: "+e.Message);done(null);}
    }
    static class Finder {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Start(Action<Place> done){
            Geolocator.RequestAccessAsync().Completed=delegate(IAsyncOperation<GeolocationAccessStatus> asked,AsyncStatus state){
                try{
                    if(state!=AsyncStatus.Completed || asked.GetResults()!=GeolocationAccessStatus.Allowed){done(null);return;}
                    var finder=new Geolocator{DesiredAccuracy=PositionAccuracy.Default};
                    finder.GetGeopositionAsync(TimeSpan.FromHours(1),TimeSpan.FromSeconds(30)).Completed=delegate(IAsyncOperation<Geoposition> read,AsyncStatus end){
                        try{
                            if(end!=AsyncStatus.Completed){done(null);return;}
                            var at=read.GetResults().Coordinate.Point.Position;
                            done(new Place{Name="",Latitude=at.Latitude,Longitude=at.Longitude});
                        }catch(Exception){done(null);}
                    };
                }catch(Exception){done(null);}
            };
        }
    }
    public void Dispose(){disposed=true;on=false;round++;timer.Dispose();}
}

// Line icons on the same 24 unit grid as the menu glyphs. The cloud uses the
// text colour, and the sun, moon, rain and lightning use the accent.
static class WeatherIcon {
    public static void Draw(Graphics g,Sky sky,bool day,float x,float y,float size,Color ink,Color accent){
        var saved=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);
        using(var cloud=Pen(ink))using(var tone=Pen(accent)){
            if(sky==Sky.Clear){if(day)Sun(g,tone,12,12,4.4f,2.7f,2.6f);else Moon(g,tone,12,12,8.6f);}
            else if(sky==Sky.Partly){
                using(var shape=Cloud(4.6f,7.3f,.82f)){
                    var inner=g.Save();
                    g.SetClip(shape,CombineMode.Exclude);
                    if(day)Sun(g,tone,8.6f,8.4f,3.7f,2.1f,2);else Moon(g,tone,9,8,5.6f);
                    g.Restore(inner);
                    g.DrawPath(cloud,shape);
                }
            }else if(sky==Sky.Cloud)using(var shape=Cloud(0,0,1))g.DrawPath(cloud,shape);
            else{
                using(var shape=Cloud(1.2f,-2.6f,.9f))g.DrawPath(cloud,shape);
                if(sky==Sky.Fog){g.DrawLine(tone,4,18.3f,20,18.3f);g.DrawLine(tone,7,22,17,22);}
                else if(sky==Sky.Storm)g.DrawLines(tone,new[]{new PointF(12.8f,11.5f),new PointF(9.4f,17),new PointF(14,17),new PointF(10.8f,22.6f)});
                else for(int i=0;i<3;i++){
                    float at=7+i*5,top=i==1?19:17.8f;
                    if(sky==Sky.Snow)using(var dot=new SolidBrush(accent))g.FillEllipse(dot,at-1.4f,top-.2f,2.8f,2.8f);
                    else g.DrawLine(tone,at,top,at-(sky==Sky.Rain?1.7f:.7f),top+(sky==Sky.Rain?4:1.6f));
                }
            }
        }
        g.Restore(saved);
    }
    static Pen Pen(Color color){return new Pen(color,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};}
    static GraphicsPath Cloud(float x,float y,float scale){
        var path=new GraphicsPath();
        path.AddArc(2,5,14,14,90,253.4f);path.AddArc(13,10,9,9,270,180);path.CloseFigure();
        using(var move=new Matrix(scale,0,0,scale,x,y))path.Transform(move);
        return path;
    }
    static void Sun(Graphics g,Pen pen,float x,float y,float r,float gap,float ray){
        g.DrawEllipse(pen,x-r,y-r,2*r,2*r);
        for(int i=0;i<8;i++){
            double a=i*Math.PI/4;float c=(float)Math.Cos(a),s=(float)Math.Sin(a),from=r+gap,to=from+ray;
            g.DrawLine(pen,x+c*from,y+s*from,x+c*to,y+s*to);
        }
    }
    static void Moon(Graphics g,Pen pen,float x,float y,float r){
        using(var path=new GraphicsPath()){
            path.AddArc(x-r,y-r,2*r,2*r,0,270);
            path.AddBezier(x,y-r,x-r*.62f,y-r*.1f,x+r*.1f,y+r*.62f,x+r,y);
            path.CloseFigure();g.DrawPath(pen,path);
        }
    }
}
