using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Glasshouse.Search {

struct InstalledApp {public string Name,Id;}

// The two things only the Windows shell knows: which apps are installed, Store
// apps included, and what icon belongs to an app or file.
static class Shell32 {
    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(IntPtr context,ref Guid handler,ref Guid type,[MarshalAs(UnmanagedType.IUnknown)]out object result);
        void GetParent(out IShellItem parent);
        [PreserveSig]int GetDisplayName(uint form,out IntPtr name);
        void GetAttributes(uint mask,out uint attributes);
        void Compare(IShellItem other,uint hint,out int order);
    }
    [ComImport,Guid("70629033-e363-4a28-a567-0db78006e6d7"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumShellItems {
        [PreserveSig]int Next(uint count,out IShellItem item,out uint fetched);
        void Skip(uint count);void Reset();void Clone(out IEnumShellItems copy);
    }
    [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory {[PreserveSig]int GetImage(Size size,int flags,out IntPtr bitmap);}
    [DllImport("shell32",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid type,[MarshalAs(UnmanagedType.IUnknown)]out object item);
    [DllImport("gdi32")]static extern bool DeleteObject(IntPtr handle);
    [StructLayout(LayoutKind.Sequential)]struct BitmapHeader {public int type,width,height,stride;public short planes,depth;public IntPtr bits;}
    [DllImport("gdi32",EntryPoint="GetObjectW")]static extern int GetObject(IntPtr handle,int size,out BitmapHeader header);

    static IShellItem Item(string path){
        var type=typeof(IShellItem).GUID;object item;
        SHCreateItemFromParsingName(path,IntPtr.Zero,ref type,out item);
        return (IShellItem)item;
    }
    static string Name(IShellItem item,uint form){
        IntPtr text;
        if(item.GetDisplayName(form,out text)!=0)return null;
        try{return Marshal.PtrToStringUni(text);}finally{Marshal.FreeCoTaskMem(text);}
    }
    const string AppsFolder="shell:AppsFolder";
    public static List<InstalledApp> Apps(){
        var list=new List<InstalledApp>();
        try{list=Children(AppsFolder);}catch(Exception e){Log.Error("Listing apps",e);}
        if(list.Count>0)return list;
        // Fall back to Start menu shortcuts, which miss Store apps.
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var place in new[]{Environment.SpecialFolder.CommonPrograms,Environment.SpecialFolder.Programs})
            try{
                foreach(string file in Directory.GetFiles(Environment.GetFolderPath(place),"*.lnk",SearchOption.AllDirectories)){
                    string name=Path.GetFileNameWithoutExtension(file);
                    if(seen.Add(name))list.Add(new InstalledApp{Name=name,Id=file});
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        return list;
    }
    internal static List<InstalledApp> Children(string folder){
        var list=new List<InstalledApp>();
        Guid handler=new Guid("94f60519-2850-4924-aa5a-d15e84868039"),type=typeof(IEnumShellItems).GUID;object result;
        Item(folder).BindToHandler(IntPtr.Zero,ref handler,ref type,out result);
        var items=(IEnumShellItems)result;
        IShellItem item;uint got;
        while(items.Next(1,out item,out got)==0 && got==1){
            string name=Name(item,0),id=Name(item,0x80018001);
            Marshal.ReleaseComObject(item);
            if(!String.IsNullOrEmpty(name) && !String.IsNullOrEmpty(id))list.Add(new InstalledApp{Name=name,Id=folder+"\\"+id});
        }
        return list;
    }
    public static Bitmap Icon(string path,int size,bool thumbnail=false){
        object item=null;IntPtr handle=IntPtr.Zero;
        try{
            item=Item(path);
            if(((IShellItemImageFactory)item).GetImage(new Size(size,size),thumbnail?0:4,out handle)!=0)return null;
            BitmapHeader header;
            if(GetObject(handle,Marshal.SizeOf(typeof(BitmapHeader)),out header)==0 || header.width<8)return null;
            if(header.depth!=32 || header.bits==IntPtr.Zero)return Image.FromHbitmap(handle);
            // FromHbitmap drops transparency. Rows are stored bottom first.
            var copy=new Bitmap(header.width,header.height,PixelFormat.Format32bppPArgb);
            var data=copy.LockBits(new Rectangle(Point.Empty,copy.Size),ImageLockMode.WriteOnly,copy.PixelFormat);
            try{
                var row=new byte[header.width*4];bool clear=true;
                for(int y=0;y<header.height;y++){
                    Marshal.Copy(IntPtr.Add(header.bits,(header.height-1-y)*header.stride),row,0,row.Length);
                    for(int i=3;clear && i<row.Length;i+=4)clear=row[i]==0;
                    Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),row.Length);
                }
                // Some thumbnails leave the transparency channel empty. Treat those as solid.
                if(clear)for(int y=0;y<header.height;y++){
                    var line=IntPtr.Add(data.Scan0,y*data.Stride);
                    for(int x=0;x<header.width;x++)Marshal.WriteByte(line,x*4+3,255);
                }
            }finally{copy.UnlockBits(data);}
            return copy;
        }catch(Exception e){
            if(e is OutOfMemoryException)throw;
            return null;
        }finally{
            if(handle!=IntPtr.Zero)DeleteObject(handle);
            if(item!=null)Marshal.ReleaseComObject(item);
        }
    }
}
}
