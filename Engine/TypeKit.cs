using System;
using System.IO;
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
    readonly IntPtr buffer,registration;
    [DllImport("gdi32")] static extern IntPtr AddFontMemResourceEx(IntPtr data,uint length,IntPtr reserved,ref uint count);
    [DllImport("gdi32")] static extern bool RemoveFontMemResourceEx(IntPtr handle);
    public readonly FontFamily Display,Text,Strong;
    public TypeKit(){
        try{
            using(var stream=typeof(TypeKit).Assembly.GetManifestResourceStream("Inter.ttf")){
                if(stream==null)throw new InvalidOperationException("Missing embedded Inter.ttf resource.");
                int length=checked((int)stream.Length);
                buffer=Marshal.AllocHGlobal(length);
                var chunk=new byte[32768];
                for(int offset=0;offset<length;){
                    int read=stream.Read(chunk,0,Math.Min(length-offset,chunk.Length));
                    if(read==0)throw new EndOfStreamException();
                    Marshal.Copy(chunk,0,IntPtr.Add(buffer,offset),read);
                    offset+=read;
                }
                uint count=0;
                registration=AddFontMemResourceEx(buffer,(uint)length,IntPtr.Zero,ref count);
                local.AddMemoryFont(buffer,length);
                Display=Text=Strong=local.Families[0];
            }
        }catch{Dispose();throw;}
    }
    public Font Get(float size,int type){
        return GetStyle(size,type!=0?FontStyle.Bold:FontStyle.Regular);
    }
    public Font GetStyle(float size,FontStyle style){
        string key=(int)style+"_"+size;
        Font f;
        if(!cache.TryGetValue(key,out f)){
            f=new Font(Text,size,style,GraphicsUnit.Pixel);
            cache.Add(key,f);
        }
        return f;
    }
    bool disposed;
    public void Dispose(){
        if(disposed)return;disposed=true;
        foreach(var f in cache.Values)f.Dispose();
        if(Text!=null)Text.Dispose();local.Dispose();
        if(registration!=IntPtr.Zero)RemoveFontMemResourceEx(registration);
        Marshal.FreeHGlobal(buffer);
    }
}
}
