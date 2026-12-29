using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

// A short error log beside the settings. Each problem is written once per run.
// Never pass track, album or event names here.
static class Log {
    const long Limit=65536;
    static readonly object gate=new object();
    static readonly HashSet<string> seen=new HashSet<string>();
    static string file;
    public static void Start(string folder){lock(gate)file=Path.Combine(folder,"errors.txt");}
    public static void Error(string context,Exception ex){
        lock(gate){
            if(file==null || !seen.Add(context+"|"+ex.GetType().Name+"|"+ex.HResult))return;
            string line=String.Format(CultureInfo.InvariantCulture,"{0:yyyy-MM-dd HH:mm:ss}  {1}: {2} (0x{3:X8}) {4}{5}",
                DateTime.Now,context,ex.GetType().Name,ex.HResult,ex.Message.Replace("\r"," ").Replace("\n"," "),Environment.NewLine);
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                if(File.Exists(file) && new FileInfo(file).Length>Limit)File.WriteAllText(file,line);
                else File.AppendAllText(file,line);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
