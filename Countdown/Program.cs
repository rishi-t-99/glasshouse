using Glasshouse.Rendering;
using System;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly:AssemblyTitle("Glasshouse")]
[assembly:AssemblyProduct("Glasshouse")]
[assembly:AssemblyVersion("2.2.0.0")]

static class Program {
    [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string name);
    [DllImport("user32")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    [STAThread] static int Main(string[] args){
#if CHECKS
        bool drag=args.Length==1&&args[0]=="--drag-test";
        bool test=drag || (args.Length==1&&args[0]=="--test");
        bool preview=args.Length==1&&args[0]=="--preview";
#else
        const bool test=false,preview=false;
#endif
        try{
            Desktop.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string profile=Store.Profile(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
            // Lets .NET prepare the same methods in parallel at the next start.
            try{
                Directory.CreateDirectory(profile);
                System.Runtime.ProfileOptimization.SetProfileRoot(profile);
                System.Runtime.ProfileOptimization.StartProfile("startup.cache");
            }catch(IOException){}catch(UnauthorizedAccessException){}
            string data=Path.Combine(profile,"countdowns.json");
#if CHECKS
            if(preview){Preview.Make();return 0;}
            if(drag){Widget.BenchDrag();return 0;}
            if(test){Tests.Run(data);return 0;}
#endif
            bool first;
            // Share the session lock with the previous release during upgrades.
            using(var instance=new Mutex(true,@"Local\LumaNativeCountdown2",out first)){
                if(!first){
                    var hwnd=FindWindow(null,"Glasshouse");
                    if(hwnd==IntPtr.Zero)hwnd=FindWindow(null,"Luma");
                    if(hwnd!=IntPtr.Zero)PostMessage(hwnd,0x8123,IntPtr.Zero,IntPtr.Zero);
                    return 0;
                }
                var store=new Store(data);
                Log.Start(store.Folder);
                string notice;
                var state=store.LoadOrRecover(out notice);
                if(notice!=null)MessageBox.Show(notice,"Glasshouse",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                using(var fonts=new TypeKit())
                using(var shell=new Shell(state,store,fonts,false)){
                    shell.Start();Application.Run(shell);
                }
            }
            return 0;
        }catch(Exception e){
#pragma warning disable 162
            if(test||preview)File.WriteAllText("failure.txt",e.ToString());
            else{
                Log.Error("Glasshouse stopped",e);
                MessageBox.Show(e.Message,"Glasshouse",MessageBoxButtons.OK,MessageBoxIcon.Error);
            }
#pragma warning restore 162
            return 1;
        }
    }
}
