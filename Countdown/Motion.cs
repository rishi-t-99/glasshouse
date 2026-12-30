using Glasshouse.Rendering;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed partial class Widget {
    const double RollMs=VerticalRoll.Duration,FadeMs=520;
    readonly PageMotion pages=new PageMotion();
    readonly Dictionary<int,Bitmap> neighbors=new Dictionary<int,Bitmap>();
    readonly Dictionary<Rectangle,char> previousCells=new Dictionary<Rectangle,char>();
    readonly List<Rectangle> changedCells=new List<Rectangle>();
    readonly DisplayFrames display;
    LiquidPages strip;
    Func<int,double,Bitmap> pageSource;
    Bitmap oldDigits,rollingPage,oldGlass,pressedGlass;
    bool fading,rolling;
    double rollStart,fadeStart;
    long sampleStart,slideStart,slideTicks,slideSteps;
    static double Clock {get{return Stopwatch.GetTimestamp()*(1000.0/Stopwatch.Frequency);}}
    readonly FrostFill fill=new FrostFill();
    readonly GlassMorph morph=new GlassMorph();
    bool leaving;
    bool Moving {get{return revealing||titles.Moving||pages.Active||rolling||fading||fill.Active||morph.Active||(face!=null && face.Adapting);}}

    Bitmap LayerBitmap(){return new Bitmap(face.Frame.Width,face.Frame.Height,PixelFormat.Format32bppPArgb);}
    static void CopyLayer(Graphics g,Bitmap layer){
        g.CompositingMode=CompositingMode.SourceCopy;
        g.DrawImageUnscaled(layer,0,0);
        g.CompositingMode=CompositingMode.SourceOver;
    }
    static void BlendLayer(Graphics g,Bitmap layer,int x,float opacity){
        if(opacity>=.9999f){g.DrawImageUnscaled(layer,x,0);return;}
        if(opacity<=0)return;
        using(var attrs=new ImageAttributes()){
            attrs.SetColorMatrix(new ColorMatrix{Matrix33=opacity});
            g.DrawImage(layer,new Rectangle(x,0,layer.Width,layer.Height),0,0,layer.Width,layer.Height,GraphicsUnit.Pixel,attrs);
        }
    }
    void ClearPages(){
        foreach(var page in neighbors.Values)page.Dispose();
        neighbors.Clear();
    }
    void StopAnimation(){
        fill.Stop();pages.Reset();ClearPages();rolling=fading=false;
        display.Reset();sampleStart=slideStart=0;
        FreeSlide();Release(ref oldGlass);Release(ref rollingPage);Release(ref oldDigits);
    }
    static void Release(ref Bitmap image){
        if(image!=null){image.Dispose();image=null;}
    }
    void FreeSlide(){
        if(strip!=null){strip.Dispose();strip=null;}
        Release(ref pressedGlass);
    }
    void DisposeMotion(){
        StopAnimation();
    }
    void MotionPreference(bool enabled){
        animateEnabled=enabled;
        if(!enabled)morph.Stop();
        if(!enabled && Moving){StopAnimation();if(face.Adapting)Rebuild();else Present(Clock);}
    }

    // A wallpaper transition only interpolates the background. Never blend
    // two text frames, or leave a trail of the previous crop while dragging.
    void PrepareBackground(bool transition){
        if(transition){
            if(oldGlass==null)oldGlass=LayerBitmap();
            if(fading){
                using(var temp=LayerBitmap()){
                    using(var g=Graphics.FromImage(temp))DrawBackground(g,Clock,true);
                    using(var g=Graphics.FromImage(oldGlass))CopyLayer(g,temp);
                }
            }else using(var g=Graphics.FromImage(oldGlass))CopyLayer(g,face.Back);
        }
        if(!transition)Release(ref oldGlass);
        fading=false;
    }
    void DrawBackground(Graphics g,double ms,bool stationary=false){
        float scale=stationary?1:pages.GlassZoom(ms);
        if(scale<1){
            if(pressedGlass==null)pressedGlass=LayerBitmap();
            face.PressGlass(pressedGlass,scale);
            CopyLayer(g,pressedGlass);
        }else CopyLayer(g,face.Back);
        if(!fading)return;
        double t=Math.Max(0,Math.Min(1,(ms-fadeStart)/FadeMs));
        var stateBefore=g.Save();
        face.ClipGlass(g,scale);
        BlendLayer(g,oldGlass,0,(float)(1-t*t*(3-2*t)));
        g.Restore(stateBefore);
    }

    void CaptureDigits(){
        if(oldDigits==null)oldDigits=LayerBitmap();
        using(var g=Graphics.FromImage(oldDigits))CopyLayer(g,face.Content);
        previousCells.Clear();
        foreach(var pair in face.Cells)previousCells.Add(pair.Key,pair.Value);
    }
    void BeginRoll(){
        changedCells.Clear();
        char c;
        foreach(var pair in face.Cells)
            if(!previousCells.TryGetValue(pair.Key,out c)||c!=pair.Value)changedCells.Add(pair.Key);
        foreach(var pair in previousCells)
            if(!face.Cells.ContainsKey(pair.Key))changedCells.Add(pair.Key);
        rolling=changedCells.Count!=0;
        rollStart=Clock;
    }
    static void ShiftCell(Graphics g,Bitmap layer,Rectangle cell,int offset){
        var visible=cell;
        visible.Offset(0,offset);
        visible.Intersect(cell);
        if(visible.Height<=0)return;
        g.SetClip(visible);
        g.DrawImageUnscaled(layer,0,offset);
    }
    Bitmap CurrentPage(double ms){
        if(!rolling)return face.Content;
        if(rollingPage==null)rollingPage=LayerBitmap();
        using(var g=Graphics.FromImage(rollingPage)){
            CopyLayer(g,face.Content);
            PaintCells(g,ms,true);
        }
        return rollingPage;
    }
    void CacheDeparture(double ms){
        // Keep only pages near the visible strip during sustained clicking.
        double position=pages.At(ms);
        foreach(int key in new List<int>(neighbors.Keys)){
            if(Math.Abs(key-position)<=1.1)continue;
            neighbors[key].Dispose();neighbors.Remove(key);
        }
        int slot=pages.Target;
        if(Math.Abs(slot-position)>1.1){rolling=false;Release(ref rollingPage);Release(ref oldDigits);return;}
        Bitmap page;
        if(!neighbors.TryGetValue(slot,out page))neighbors[slot]=page=LayerBitmap();
        using(var g=Graphics.FromImage(page))CopyLayer(g,CurrentPage(ms));
        rolling=false;Release(ref rollingPage);Release(ref oldDigits);
    }
    Bitmap PageAt(int slot,double ms){
        if(slot==pages.Target)return CurrentPage(ms);
        Bitmap image;
        if(!neighbors.TryGetValue(slot,out image)){
            int count=state.items.Count;
            int index=((state.index+slot-pages.Target)%count+count)%count;
            image=LayerBitmap();
            face.PaintContent(image,state.items[index],Countdown.Now,true,hover,null);
            neighbors[slot]=image;
        }
        return image;
    }
    void DrawPages(Graphics g,double ms){
        var save=g.Save();
        try{
            face.ClipGlass(g,pages.GlassZoom(ms));
            if(strip==null)strip=new LiquidPages(face.Frame.Size,face.Scale);
            if(pageSource==null)pageSource=PageAt;
            strip.Draw(g,pages.At(ms),slot=>pageSource(slot,ms),face.Light,face.Fixed(hover));
        }finally{g.Restore(save);}
    }
    // A normal second changes only a few small rectangles. Restore the
    // wallpaper in those cells, then composite the two cropped glyphs.
    void PaintCells(Graphics g,double ms,bool transparent){
        double progress=VerticalRoll.At(ms-rollStart);
        foreach(Rectangle cell in changedCells){
            int offset=(int)Math.Round(progress*cell.Height);
            g.SetClip(cell);
            if(transparent){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.FillRectangle(Brushes.Transparent,cell);
            }else CopyLayer(g,face.Back);
            if(previousCells.ContainsKey(cell))ShiftCell(g,oldDigits,cell,-offset);
            if(face.Cells.ContainsKey(cell))ShiftCell(g,face.Content,cell,cell.Height-offset);
        }
    }
    void Present(double ms,bool patch=false){
        if(dragging&&!inDragFrame){dirtyDrag=true;return;}
        // Wait for the next compositor boundary while this frame is drawn.
        // One posted message allows other window input between frames.
        if(Moving && !dragging)display.Request();
        using(var g=Graphics.FromImage(surface.Pixels)){
            if(!Moving && !dragging)CopyLayer(g,face.Frame);
            else if(!dragging && !face.Adapting && rolling && !pages.Active && !fading && !fill.Active && !morph.Active){
                if(!patch)CopyLayer(g,face.Frame);
                PaintCells(g,ms,false);
            }
            else{
                DrawBackground(g,ms);
                if(pages.Active)DrawPages(g,ms);
                else g.DrawImageUnscaled(CurrentPage(ms),0,0);
                g.DrawImageUnscaled(face.Chrome,0,0);
            }
        }
        fill.Paint(surface.Pixels);
        if(morph.Active)morph.Paint(surface.Pixels,face.Back,frost,Screen.FromControl(this).Bounds,glassAt,face.Scale,GlassCard.Corner);
        updatingPosition=true;
        try{surface.Show(Handle,dragging?glassAt:Location);Frames++;}
        finally{updatingPosition=false;}
        if(Moving){
            if(testing && pages.Active && slideStart==0)slideStart=Stopwatch.GetTimestamp();
            if(testing && sampleStart==0)sampleStart=Stopwatch.GetTimestamp();
        }
    }
    void Animate(){
        if(!ready||closing||!Moving || (dragging&&!inDragFrame))return;
        double ms=Clock;
        if(!dragging && face.Adapting){
            SampleGlass(Screen.FromControl(this).Bounds,glassAt);
            face.Compose(false);
        }
        bool patch=rolling && !face.Adapting && !pages.Active && !fading && !fill.Active && !morph.Active;
        if(rolling && ms-rollStart>=RollMs){
            rolling=false;
            Release(ref rollingPage);
            var item=state.Current();
            if(item==null || !item.detail || item.Left(Countdown.Now)==0)Release(ref oldDigits);
        }
        if(fading && ms-fadeStart>=FadeMs){fading=false;Release(ref oldGlass);}
        bool finished=pages.Active && pages.Finished(ms);
        if(finished){pages.Reset();ClearPages();FreeSlide();titleAt=ms;}
        if(revealing || titles.Moving || finished){DrawCard(Countdown.Now);patch=false;}
        Present(ms,patch);
        if(testing){
            if(slideStart!=0){
                slideSteps++;
                if(!pages.Active){slideTicks+=Stopwatch.GetTimestamp()-slideStart;slideStart=0;}
            }
            AnimSteps++;
            if(!Moving && sampleStart!=0){AnimTicks+=Stopwatch.GetTimestamp()-sampleStart;sampleStart=0;}
        }
        if(!Moving)display.Reset();
    }
}
