using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Glasshouse.Rendering {

// Windows desktop settings only. Never sample another window or the screen DC.
public sealed class Frost : IDisposable {
    internal enum Fit { Center, Tile, Stretch, Fit, Fill, Span }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int left, top, right, bottom; }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper {
        void SetWallpaper(IntPtr monitor, IntPtr path);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string path);
        void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetMonitorDevicePathCount(out uint count);
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string id, out Rect bounds);
        void SetBackgroundColor(uint color);
        void GetBackgroundColor(out int color);
        void SetPosition(Fit position);
        void GetPosition(out Fit position);
    }

    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern bool SystemParametersInfo(int action, int size, System.Text.StringBuilder path, int flags);

    sealed class Entry {
        public string Path, Stamp;
        public Bitmap Sheet;
        public float Dpi;
        public Blur Main, Panel;
        public bool Loaded,Read;
        public Color? Accent;
    }
    sealed class Blur {
        public byte[] Pixels;
        public float Radius;
        public string Renderer;
    }
    public int Blurs {get;private set;}
    public int MainBlurs {get;private set;}
    readonly Dictionary<Rectangle, Entry> screens = new Dictionary<Rectangle, Entry>();
    Color background = Color.FromArgb(59, 70, 94);
    Fit position;
    Bitmap sample;
    string fallback;
    public bool Loaded { get; private set; }
    public int Captures { get; private set; }
    public int MonitorCount { get { return screens.Count; } }
    public bool PerMonitor { get; private set; }

    public static readonly string ThemeFolder=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes");
    static readonly string Transcoded=Path.Combine(ThemeFolder,"TranscodedWallpaper");

    // Re-read the wallpaper selection independently of the pixel cache. A missed
    // shell message used to leave every subsequent crop on the previous photo.
    static string Stamp(string path) {
        if (String.IsNullOrEmpty(path)) return "";
        try {
            var file=new FileInfo(path);
            if (file.Exists) return path+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks+"|"+file.CreationTimeUtc.Ticks;
        } catch (IOException) {} catch (UnauthorizedAccessException) {} catch (System.Security.SecurityException) {}
        return path;
    }

    internal static string SelectPath(string shell, string system, bool single) {
        // Explorer may still report the preceding slide. On one screen SPI
        // identifies the current desktop. A global path cannot select display 2.
        if (single && File.Exists(system)) return system;
        if (File.Exists(shell)) return shell;
        if (single && File.Exists(Transcoded) && (!String.IsNullOrEmpty(shell) || !String.IsNullOrEmpty(system)))
            return Transcoded;
        return shell ?? system;
    }

    Dictionary<Rectangle,string> ReadPaths() {
        var paths=new Dictionary<Rectangle,string>();
        PerMonitor=false;
        position=Fit.Fill;
        background=SystemColors.Desktop;
        IDesktopWallpaper desktop = null;
        try {
            Guid cls = new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");
            desktop = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(cls));
            int color;
            desktop.GetBackgroundColor(out color);
            background = ColorTranslator.FromWin32(color);
            desktop.GetPosition(out position);
            uint count;
            desktop.GetMonitorDevicePathCount(out count);
            for (uint i=0; i<count; i++) {
                string id, path;
                Rect b;
                desktop.GetMonitorDevicePathAt(i, out id);
                desktop.GetMonitorRECT(id, out b);
                if (b.right<=b.left || b.bottom<=b.top) continue;
                desktop.GetWallpaper(id, out path);
                paths[Rectangle.FromLTRB(b.left,b.top,b.right,b.bottom)] = path;
            }
            PerMonitor = paths.Count>0;
        } catch (Exception ex) {
            paths.Clear();
            System.Diagnostics.Trace.WriteLine("Desktop wallpaper unavailable: " + ex.Message);
        } finally { if (desktop!=null) Marshal.ReleaseComObject(desktop); }
        // The shell can be unavailable at login. Use the system image in that case.
        var name = new System.Text.StringBuilder(32768);
        string systemPath=SystemParametersInfo(0x73,name.Capacity,name,0) ? name.ToString() : null;
        if (!PerMonitor) {
            const string key = @"HKEY_CURRENT_USER\Control Panel\Desktop";
            try {
                string style = Registry.GetValue(key,"WallpaperStyle","10") as string;
                switch (style) {
                    case "0": position = (string)Registry.GetValue(key,"TileWallpaper","0")=="1" ? Fit.Tile : Fit.Center; break;
                    case "2": position=Fit.Stretch; break;
                    case "6": position=Fit.Fit; break;
                    case "22": position=Fit.Span; break;
                }
            } catch (System.Security.SecurityException) {} catch (UnauthorizedAccessException) {}
        }
        var displays=Screen.AllScreens;
        foreach (var display in displays) {
            string shell;
            paths.TryGetValue(display.Bounds,out shell);
            paths[display.Bounds]=SelectPath(shell,systemPath,displays.Length==1);
        }
        fallback=systemPath;
        return paths;
    }

    // Tests can supply an isolated desktop without touching Windows preferences.
    internal Func<string> TestPath {get;set;}
    public bool Reload(bool force=true) {
        var oldPosition=position;
        var oldBackground=background;
        Dictionary<Rectangle,string> paths;
        if (TestPath!=null) {
            position=Fit.Fill;
            paths=new Dictionary<Rectangle,string>{{Screen.PrimaryScreen.Bounds,TestPath()}};
        } else paths=ReadPaths();
        bool all=force || position!=oldPosition || background!=oldBackground ||
            (position==Fit.Span && paths.Count!=screens.Count);
        bool change=all || paths.Count!=screens.Count;
        var next=new Dictionary<Rectangle,Entry>();
        foreach (var pair in paths) {
            Entry old;
            string stamp=Stamp(pair.Value);
            if(!all && screens.TryGetValue(pair.Key,out old) && old.Stamp==stamp &&
                (old.Sheet==null || old.Loaded || String.IsNullOrEmpty(pair.Value))){
                // A different monitor changing its picture should not discard this one.
                next[pair.Key]=old;
            }else{
                change=true;
                next[pair.Key]=new Entry{Path=pair.Value,Stamp=stamp};
            }
        }
        if(!change)return false;
        foreach(var pair in screens){
            Entry saved;
            if(pair.Value.Sheet!=null && (!next.TryGetValue(pair.Key,out saved)||saved!=pair.Value))
                pair.Value.Sheet.Dispose();
        }
        screens.Clear();
        if(sample!=null){sample.Dispose();sample=null;}
        Loaded=false;
        foreach(var pair in next)screens.Add(pair.Key,pair.Value);
        return true;
    }

    public void DpiChanged(Rectangle monitor,float dpi){
        Entry entry;
        if(screens.TryGetValue(monitor,out entry))entry.Dpi=dpi;
    }
    public void SetTestMap(Bitmap image) {
        Dispose();
        sample=image;
        position=Fit.Fill;
    }

    internal void SetTestScreen(Rectangle bounds, Bitmap sheet) {
        using(sheet){
            var small=Small(bounds);
            using(var g=Graphics.FromImage(small)){
                g.ScaleTransform(.25f,.25f);
                Paint(g,sheet,Fit.Stretch,bounds,bounds);
            }
            screens.Add(bounds,new Entry { Sheet=small, Loaded=true,Dpi=1 });
            Captures++;
        }
    }

    static Bitmap Small(Rectangle bounds){
        return new Bitmap((bounds.Width+3)/4,(bounds.Height+3)/4,PixelFormat.Format32bppPArgb);
    }
    Entry Display(Rectangle monitor) {
        Entry entry;
        if(!screens.TryGetValue(monitor,out entry)){
            entry=new Entry {Path=fallback};
            screens.Add(monitor,entry);
        }
        if (entry.Sheet==null) {
            entry.Sheet=Small(monitor);Captures++;
            using (var g=Graphics.FromImage(entry.Sheet)) {
                g.Clear(background);
                g.ScaleTransform(.25f,.25f);
                Rectangle canvas=position==Fit.Span ? SystemInformation.VirtualScreen : monitor;
                if (sample!=null) {
                    Paint(g,sample,position,canvas,monitor);
                    entry.Loaded=true;
                } else if (!String.IsNullOrEmpty(entry.Path)) {
                    string path=entry.Path;
                    try {
                        using (var stream=new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite|FileShare.Delete))
                        using (Image image=Image.FromStream(stream,false,false))
                            Paint(g,image,position,canvas,monitor);
                        entry.Loaded=true;
                    } catch (Exception ex) {
                        System.Diagnostics.Trace.WriteLine("Wallpaper read failed: "+ex.Message);
                        g.Clear(background);
                    }
                }
            }
        }
        return entry;
    }
    // Physical wallpaper coordinates are quartered before Direct2D. Blur remains
    // specified in DIPs, including on a second monitor with different scaling.
    Blur Ensure(Rectangle monitor,float radius,bool panel,float fallbackScale){
        var entry=Display(monitor);
        if(entry.Dpi==0)entry.Dpi=TestPath!=null||sample!=null?fallbackScale:
            GlassPanel.ScaleAt(new Point(monitor.Left+monitor.Width/2,monitor.Top+monitor.Height/2),fallbackScale);
        float px=radius*entry.Dpi;
        if(panel && entry.Main!=null && entry.Main.Radius==px)return entry.Main;
        var blur=panel?entry.Panel:entry.Main;
        if(blur!=null && blur.Radius==px)return blur;
        if(blur==null)blur=new Blur{Pixels=new byte[entry.Sheet.Width*entry.Sheet.Height*4]};
        blur.Radius=px;Blurs++;if(!panel)MainBlurs++;
        for(int attempt=0;attempt<2;attempt++){
            try{
                using(var device=new DirectGlass(attempt==0)){
                    device.Render(entry.Sheet,px/12f,blur.Pixels);
                    blur.Renderer=device.Software?"Direct2D WARP":"Direct2D hardware";
                }
                break;
            }catch(Exception ex){
                if(!(ex is ExternalException || ex is NotSupportedException || ex is ArgumentException ||
                     ex is DllNotFoundException || ex is EntryPointNotFoundException ||
                     ex is UnauthorizedAccessException || ex is InvalidOperationException))throw;
                blur.Renderer="Solid fallback: "+ex.Message;
                if(attempt==1)for(int i=0;i<blur.Pixels.Length;i+=4){
                    blur.Pixels[i]=112;blur.Pixels[i+1]=83;blur.Pixels[i+2]=69;blur.Pixels[i+3]=255;
                }
            }
        }
        if(panel)entry.Panel=blur;else entry.Main=blur;
        return blur;
    }

    // Warm the other screens before any pointer travel. Separate popup blur
    // settings never invalidate the widget's cache.
    public void Warm(float radius,float scale){
        foreach(var monitor in screens.Keys)Ensure(monitor,radius,false,scale);
    }

    public string Sample(Rectangle primary,Point grid,int columns,int rows,byte[] tile,float radius,bool panel,float scale){
        var map=Ensure(primary,radius,panel,scale);
        Loaded=screens[primary].Loaded;
        CopyGrid(primary,map,grid,columns,rows,tile,true);
        if(screens.Count>1){
            var area=new Rectangle(grid.X,grid.Y,columns*4,rows*4);
            foreach(var bounds in screens.Keys){
                if(bounds!=primary && bounds.IntersectsWith(area))
                    CopyGrid(bounds,Ensure(bounds,radius,panel,scale),grid,columns,rows,tile,false);
            }
        }
        return map.Renderer;
    }
    // The strongest colour in this monitor's wallpaper, or null when it is grey.
    // Muted pictures get a second, more sensitive look.
    internal Color? Accent(Rectangle monitor){
        if(monitor.Width<4 || monitor.Height<4)return null;
        var entry=Display(monitor);
        if(!entry.Read){
            Color? soft;entry.Read=true;
            Palette.Read(entry.Sheet,42,out soft,out entry.Accent);
            if(entry.Accent==null)Palette.Read(entry.Sheet,14,out soft,out entry.Accent);
        }
        return entry.Accent;
    }
    public Color Automatic(Rectangle monitor){return Accent(monitor)??Palette.Neutral;}
    // The app accent on this monitor, before any adjustment for contrast.
    public Color Tone(Rectangle monitor){return Palette.Chosen!=0?Color.FromArgb(Palette.Chosen):Automatic(monitor);}
    // The unblurred wallpaper behind an area, at a quarter of its size and with
    // room around it for refraction. X and y give the first pixel's place
    // relative to the area. Null when this monitor has not been read yet.
    internal int[] Clear(Rectangle monitor,Rectangle area,out int width,out int height,out int x,out int y){
        width=height=x=y=0;
        Entry entry;
        if(!screens.TryGetValue(monitor,out entry) || entry.Sheet==null)return null;
        var sheet=entry.Sheet;
        int left=Math.Max(0,Math.Min(sheet.Width-2,(area.Left-monitor.Left)/4-10)),top=Math.Max(0,Math.Min(sheet.Height-2,(area.Top-monitor.Top)/4-10));
        int right=Math.Max(left+2,Math.Min(sheet.Width,(area.Right-monitor.Left)/4+11)),bottom=Math.Max(top+2,Math.Min(sheet.Height,(area.Bottom-monitor.Top)/4+11));
        width=right-left;height=bottom-top;
        x=monitor.Left+left*4-area.Left;y=monitor.Top+top*4-area.Top;
        var pixels=new int[width*height];
        var data=sheet.LockBits(new Rectangle(left,top,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{for(int row=0;row<height;row++)Marshal.Copy(IntPtr.Add(data.Scan0,row*data.Stride),pixels,row*width,width);}
        finally{sheet.UnlockBits(data);}
        return pixels;
    }
    // Copy contiguous rows on the common path. At a seam each monitor fills
    // its own portion. Clamp uncovered pixels to the nearest physical edge.
    static void CopyGrid(Rectangle bounds,Blur map,Point grid,int w,int h,byte[] tile,bool extend){
        int width=(bounds.Width+3)/4,height=(bounds.Height+3)/4;
        int x0=(grid.X-bounds.Left+2)>>2,y0=(grid.Y-bounds.Top+2)>>2;
        int start=Math.Min(w,Math.Max(0,-x0)),end=Math.Max(0,Math.Min(w,width-x0));
        for(int y=0;y<h;y++){
            int sy=y0+y;
            if(!extend && (sy<0||sy>=height))continue;
            int src=Math.Max(0,Math.Min(height-1,sy))*width*4,dst=y*w*4;
            if(end>start)Buffer.BlockCopy(map.Pixels,src+(x0+start)*4,tile,dst+start*4,(end-start)*4);
            if(!extend)continue;
            for(int x=0;x<start;x++)Buffer.BlockCopy(map.Pixels,src,tile,dst+x*4,4);
            for(int x=end;x<w;x++)Buffer.BlockCopy(map.Pixels,src+(width-1)*4,tile,dst+x*4,4);
        }
    }

    internal static void Paint(Graphics g, Image source, Fit style, Rectangle canvas, Rectangle region) {
        if (style==Fit.Tile) {
            using (var brush=new TextureBrush(source,WrapMode.Tile)) {
                // Windows tiles start at the primary display origin.
                brush.TranslateTransform(-region.X,-region.Y);
                g.FillRectangle(brush,0,0,region.Width,region.Height);
            }
            return;
        }
        double sx=(double)canvas.Width/source.Width, sy=(double)canvas.Height/source.Height;
        if (style==Fit.Center) sx=sy=1;
        else if (style!=Fit.Stretch) sx=sy=style==Fit.Fit ? Math.Min(sx,sy) : Math.Max(sx,sy);
        int w=Math.Max(1,(int)Math.Round(sx*source.Width)), h=Math.Max(1,(int)Math.Round(sy*source.Height));
        var dest=new Rectangle(canvas.Left+(canvas.Width-w)/2-region.X,canvas.Top+(canvas.Height-h)/2-region.Y,w,h);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using (var attr=new ImageAttributes()) {
            attr.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source,dest,0,0,source.Width,source.Height,GraphicsUnit.Pixel,attr);
        }
    }

    void ClearImages() {
        foreach (var item in screens.Values) {
            if (item.Sheet!=null) item.Sheet.Dispose();
        }
        screens.Clear();
        if (sample!=null) sample.Dispose();
        sample=null; Loaded=false;
    }
    public void Dispose() {
        ClearImages(); fallback=null; PerMonitor=false;
    }
}

}