using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {

// A reusable 32-bit, premultiplied DIB. It has the same layout as UpdateLayeredWindow.
public sealed class Surface:IDisposable {
    [StructLayout(LayoutKind.Sequential)]struct Header {
        public uint size; public int width,height; public ushort planes,bits;
        public uint compression,bytes; public int x,y;public uint colors,used;
    }
    [StructLayout(LayoutKind.Sequential,Pack=1)]struct Blend {public byte op,flags,opacity,alpha;}
    [DllImport("gdi32")]static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32")]static extern IntPtr CreateDIBSection(IntPtr dc,ref Header header,int mode,out IntPtr bits,IntPtr section,int offset);
    [DllImport("gdi32")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32")]static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dc,ref Point pos,ref Size size,IntPtr src,ref Point p,int key,ref Blend blend,uint flags);
    readonly IntPtr dc,dib,old;
    public readonly Bitmap Pixels;
    public Surface(int w,int h){
        dc=CreateCompatibleDC(IntPtr.Zero);
        var header=new Header{size=40,width=w,height=-h,planes=1,bits=32};
        IntPtr pointer;
        dib=CreateDIBSection(dc,ref header,0,out pointer,IntPtr.Zero,0);
        if(dib==IntPtr.Zero)throw new InvalidOperationException("Could not allocate widget surface.");
        old=SelectObject(dc,dib);
        Pixels=new Bitmap(w,h,w*4,PixelFormat.Format32bppPArgb,pointer);
    }
    public void Show(IntPtr handle,Point origin,byte opacity=255){
        var blend=new Blend{opacity=opacity,alpha=1};
        var size=Pixels.Size;var zero=Point.Empty;
        if(!UpdateLayeredWindow(handle,IntPtr.Zero,ref origin,ref size,dc,ref zero,0,ref blend,2))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    public void Dispose(){Pixels.Dispose();SelectObject(dc,old);DeleteObject(dib);DeleteDC(dc);}
}

public static class Desktop {
    [DllImport("user32")]public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32")]public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32")]static extern IntPtr GetShellWindow();
    [DllImport("user32")]static extern IntPtr SetWindowLongPtrW(IntPtr h,int i,IntPtr ptr);
    [DllImport("user32")]static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int size,uint flags);
    [DllImport("user32")]static extern bool ReleaseCapture();
    [DllImport("user32")]static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("user32")]static extern bool SystemParametersInfo(uint action,uint unused,out int result,uint flags);
    public static int Limit;
    public static bool Reduced;
    // Off while the app quits, when nothing is left to draw a closing effect.
    public static bool Closing=true;
    public static bool Animations{get{int value;return !Reduced && SystemParametersInfo(0x1042,0,out value,0)&&value!=0;}}
    public static void Layer(IntPtr h,bool top,bool normal=false){
        SetWindowLongPtrW(h,-8,top||normal?IntPtr.Zero:GetShellWindow());
        SetWindowPos(h,new IntPtr(top?-1:-2),0,0,0,0,0x13);
        if(normal)SetWindowPos(h,IntPtr.Zero,0,0,0,0,0x13);
        else if(!top)Bottom(h);
    }
    public static void Bottom(IntPtr h){SetWindowPos(h,new IntPtr(1),0,0,0,0,0x13);}
    public static void Drag(IntPtr h){ReleaseCapture();SendMessage(h,0xA1,new IntPtr(2),IntPtr.Zero);}
}


}