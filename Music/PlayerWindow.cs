using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Glasshouse.Music {
    // Brings the app that is playing to the front. Windows names the player by
    // its app id, which has to be matched with one of the open windows.
    static class PlayerWindow {
        delegate bool Visit(IntPtr window,IntPtr data);
        [DllImport("user32")]static extern bool EnumWindows(Visit visit,IntPtr data);
        [DllImport("user32")]static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32")]static extern bool IsIconic(IntPtr window);
        [DllImport("user32")]static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32")]static extern IntPtr GetWindow(IntPtr window,uint relation);
        [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr window,StringBuilder text,int size);
        [DllImport("user32")]static extern IntPtr GetWindowLongPtrW(IntPtr window,int index);
        [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("dwmapi")]static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
        [DllImport("kernel32")]static extern IntPtr OpenProcess(uint access,bool inherit,uint process);
        [DllImport("kernel32")]static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageNameW(IntPtr process,int flags,StringBuilder path,ref int size);
        [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern int GetApplicationUserModelId(IntPtr process,ref int size,StringBuilder id);
        [StructLayout(LayoutKind.Sequential)]struct Key {public Guid Format;public int Id;}
        [StructLayout(LayoutKind.Sequential)]struct Value {public ushort Type,A,B,C;public IntPtr First,Second;}
        [ComImport,Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            void GetCount(out uint count);void GetAt(uint index,out Key key);
            [PreserveSig]int GetValue(ref Key key,out Value value);
        }
        [DllImport("shell32")]static extern int SHGetPropertyStoreForWindow(IntPtr window,ref Guid type,[MarshalAs(UnmanagedType.Interface)]out IPropertyStore store);
        [DllImport("ole32")]static extern int PropVariantClear(ref Value value);

        // The program behind a player whose app id does not name it.
        internal static string Program(string id,MediaSource source){
            switch(source.Name){
                case "Firefox":return "firefox";
                case "Edge":return "msedge";
                case "Chrome":return "chrome";
                case "Brave":return "brave";
                case "Vivaldi":return "vivaldi";
                case "Opera":return "opera";
                case "Spotify":return "spotify";
                case "VLC":return "vlc";
            }
            string raw=id.Substring(Math.Max(id.LastIndexOf('/'),id.LastIndexOf('\\'))+1);
            return raw.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?raw.Substring(0,raw.Length-4):null;
        }
        static bool Same(string a,string b){return !String.IsNullOrEmpty(a) && String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        // 0 is another app. A browser names its window after the open tab, so
        // the window that shows this song wins over the browser's other windows.
        internal static int Rank(string id,string program,string windowId,string processId,string windowProgram,string caption,string song){
            int rank=Same(id,windowId)||Same(id,processId)?4:Same(program,windowProgram)?2:0;
            if(rank>0 && !String.IsNullOrEmpty(song) && caption.IndexOf(song,StringComparison.OrdinalIgnoreCase)>=0)rank+=4;
            return rank;
        }
        static string WindowId(IntPtr window){
            var type=typeof(IPropertyStore).GUID;IPropertyStore store=null;
            try{
                if(SHGetPropertyStoreForWindow(window,ref type,out store)!=0 || store==null)return null;
                var key=new Key{Format=new Guid("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"),Id=5};Value value;
                if(store.GetValue(ref key,out value)!=0)return null;
                try{return value.Type==31?Marshal.PtrToStringUni(value.First):null;}finally{PropVariantClear(ref value);}
            }catch(COMException){return null;}
            finally{if(store!=null)Marshal.ReleaseComObject(store);}
        }
        static void Describe(uint process,out string path,out string id){
            path=id=null;
            var handle=OpenProcess(0x1000,false,process);
            if(handle==IntPtr.Zero)return;
            try{
                var text=new StringBuilder(1024);int size=text.Capacity;
                if(QueryFullProcessImageNameW(handle,0,text,ref size))path=text.ToString();
                text=new StringBuilder(256);size=text.Capacity;
                if(GetApplicationUserModelId(handle,ref size,text)==0)id=text.ToString();
            }catch(EntryPointNotFoundException){
            }finally{CloseHandle(handle);}
        }
        internal static IntPtr Find(string id,MediaSource source,string song){
            string program=Program(id,source);
            IntPtr best=IntPtr.Zero;int top=0;
            var known=new Dictionary<uint,string[]>();
            uint self=(uint)Process.GetCurrentProcess().Id;
            // Front to back, so the most recently used window wins a tie. They are
            // examined afterwards, because an error must not pass through Windows' call.
            var windows=new List<IntPtr>();
            EnumWindows(delegate(IntPtr window,IntPtr data){windows.Add(window);return true;},IntPtr.Zero);
            foreach(var window in windows){
                // Leave out owned dialogs and tool windows.
                if(!IsWindowVisible(window) || GetWindow(window,4)!=IntPtr.Zero || (GetWindowLongPtrW(window,-20).ToInt64()&0x80)!=0)continue;
                var caption=new StringBuilder(512);
                if(GetWindowText(window,caption,caption.Capacity)==0)continue;
                // Suspended Store apps keep an invisible window. 2 is only on another desktop.
                int cloaked;
                if(DwmGetWindowAttribute(window,14,out cloaked,4)==0 && cloaked!=0 && cloaked!=2)continue;
                uint process;GetWindowThreadProcessId(window,out process);
                if(process==self)continue;
                string[] about;
                if(!known.TryGetValue(process,out about)){
                    string path,app;Describe(process,out path,out app);
                    known[process]=about=new[]{path==null?null:Path.GetFileNameWithoutExtension(path),app};
                }
                int rank=Rank(id,program,WindowId(window),about[1],about[0],caption.ToString(),song);
                if(rank>top){top=rank;best=window;}
            }
            return best;
        }
        public static bool Open(string id,MediaSource source,string song){
            if(String.IsNullOrEmpty(id) || source==null)return false;
            try{
                var window=Find(id,source,song);
                if(window!=IntPtr.Zero){
                    if(IsIconic(window))ShowWindow(window,9);
                    return SetForegroundWindow(window);
                }
                // Closed to the tray, so there is no window to raise. Starting a music
                // app again shows the one already running. Others would open a second copy.
                if(source.Glyph!=SourceGlyph.Music)return false;
                if(id.IndexOf('!')>0 && id.IndexOf('"')<0){
                    using(Process.Start("explorer.exe","\"shell:AppsFolder\\"+id+"\"")){}
                    return true;
                }
                string program=Program(id,source);
                if(program==null)return false;
                foreach(var process in Process.GetProcessesByName(program))using(process){
                    string path,app;Describe((uint)process.Id,out path,out app);
                    if(path==null)continue;
                    using(Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)})){}
                    return true;
                }
            }catch(Exception e){
                if(e is OutOfMemoryException)throw;
                Log.Error("Opening the player",e);
            }
            return false;
        }
    }
}
