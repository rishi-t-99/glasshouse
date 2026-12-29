using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Glasshouse.Rendering {


public sealed class TypeKit:IDisposable {
    readonly PrivateFontCollection local=new PrivateFontCollection();
    readonly Dictionary<string,Font> cache=new Dictionary<string,Font>();
    // Bold is its own family, not a style of the first. Windows can overlook a
    // linked bold and thicken the regular letters instead.
    static readonly string[] Files={"Inter-Regular.gz","Inter-Bold.gz"};
    readonly IntPtr[] buffers=new IntPtr[2],registrations=new IntPtr[2];
    [DllImport("gdi32")] static extern IntPtr AddFontMemResourceEx(IntPtr data,uint length,IntPtr reserved,ref uint count);
    [DllImport("gdi32")] static extern bool RemoveFontMemResourceEx(IntPtr handle);
    public readonly FontFamily Display,Text,Strong;
    public TypeKit(){
        try{
            for(int i=0;i<Files.Length;i++)using(var packed=typeof(TypeKit).Assembly.GetManifestResourceStream(Files[i])){
                if(packed==null)throw new InvalidOperationException("Missing embedded "+Files[i]+" resource.");
                using(var stream=new GZipStream(packed,CompressionMode.Decompress))using(var plain=new MemoryStream(196608)){
                    stream.CopyTo(plain);
                    int length=(int)plain.Length;
                    buffers[i]=Marshal.AllocHGlobal(length);
                    Marshal.Copy(plain.GetBuffer(),0,buffers[i],length);
                    uint count=0;
                    registrations[i]=AddFontMemResourceEx(buffers[i],(uint)length,IntPtr.Zero,ref count);
                    local.AddMemoryFont(buffers[i],length);
                }
            }
            foreach(var family in local.Families)if(family.Name=="Inter Strong")Strong=family;else Text=family;
            if(Text==null || Strong==null)throw new InvalidOperationException("The embedded fonts could not be loaded.");
            Display=Text;
        }catch{Dispose();throw;}
    }
    public Font Get(float size,int type){
        return GetStyle(size,type!=0?FontStyle.Bold:FontStyle.Regular);
    }
    public Font GetStyle(float size,FontStyle style){
        string key=(int)style+"_"+size;
        Font f;
        if(!cache.TryGetValue(key,out f)){
            f=new Font((style&FontStyle.Bold)!=0?Strong:Text,size,style&~FontStyle.Bold,GraphicsUnit.Pixel);
            cache.Add(key,f);
        }
        return f;
    }
    bool disposed;
    public void Dispose(){
        if(disposed)return;disposed=true;
        foreach(var f in cache.Values)f.Dispose();
        if(Text!=null)Text.Dispose();if(Strong!=null)Strong.Dispose();local.Dispose();
        foreach(var item in registrations)if(item!=IntPtr.Zero)RemoveFontMemResourceEx(item);
        foreach(var item in buffers)Marshal.FreeHGlobal(item);
    }
}
}
