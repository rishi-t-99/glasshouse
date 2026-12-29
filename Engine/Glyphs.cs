using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Glasshouse.Rendering {

public enum Glyph {None,Plus,Edit,Clock,Repeat,Music,Text,Layers,Hide,Widgets,Gear,Power,Source,Sliders,Reset,Hourglass,Find,Start,Search,File,Folder,Sum,Cloud,Pin,Drop}

// Line icons on a 24 unit grid, drawn as strokes so they stay sharp at any scale.
public static class Glyphs {
    public static void Draw(Graphics g,Glyph id,float x,float y,float size,Color color,float stroke=1.5f){
        if(id==Glyph.None)return;
        var saved=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);
        using(var p=new Pen(color,stroke*24/size)){
            p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            Paint(g,id,p);
        }
        g.Restore(saved);
    }
    static void Line(Graphics g,Pen p,params float[] v){
        var points=new PointF[v.Length/2];
        for(int i=0;i<points.Length;i++)points[i]=new PointF(v[2*i],v[2*i+1]);
        g.DrawLines(p,points);
    }
    static void Loop(Graphics g,Pen p,params float[] v){
        var points=new PointF[v.Length/2];
        for(int i=0;i<points.Length;i++)points[i]=new PointF(v[2*i],v[2*i+1]);
        g.DrawPolygon(p,points);
    }
    static void Ring(Graphics g,Pen p,float x,float y,float r){g.DrawEllipse(p,x-r,y-r,2*r,2*r);}
    static void Box(Graphics g,Pen p,float x,float y,float w,float h,float r){
        using(var path=new GraphicsPath()){
            float d=2*r;
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();g.DrawPath(p,path);
        }
    }
    static void Paint(Graphics g,Glyph id,Pen p){
        switch(id){
            case Glyph.Plus:Line(g,p,12,5,12,19);Line(g,p,5,12,19,12);break;
            case Glyph.Edit:Loop(g,p,4,20,5,15.5f,16.5f,4,20,7.5f,8.5f,19);Line(g,p,14,6.5f,17.5f,10);break;
            case Glyph.Clock:Ring(g,p,12,12,9);Line(g,p,12,7,12,12,15.5f,14);break;
            case Glyph.Repeat:
                Line(g,p,17,2.5f,20.5f,6,17,9.5f);Line(g,p,20.5f,6,7,6);g.DrawArc(p,3.5f,6,7,7,180,90);Line(g,p,3.5f,9.5f,3.5f,11);
                Line(g,p,7,21.5f,3.5f,18,7,14.5f);Line(g,p,3.5f,18,17,18);g.DrawArc(p,13.5f,11,7,7,0,90);Line(g,p,20.5f,14.5f,20.5f,13);break;
            case Glyph.Music:Line(g,p,9,18,9,5,20,3,20,16);Ring(g,p,6,18,3);Ring(g,p,17,16,3);break;
            case Glyph.Text:Line(g,p,4,6,20,6);Line(g,p,4,12,20,12);Line(g,p,4,18,13,18);break;
            case Glyph.Layers:Loop(g,p,12,3,21,8,12,13,3,8);Line(g,p,3,12.5f,12,17.5f,21,12.5f);Line(g,p,3,17,12,22,21,17);break;
            case Glyph.Hide:
                g.DrawBezier(p,2.5f,12,6.5f,4.2f,17.5f,4.2f,21.5f,12);g.DrawBezier(p,2.5f,12,6.5f,19.8f,17.5f,19.8f,21.5f,12);
                Ring(g,p,12,12,2.8f);Line(g,p,4,20.5f,20,3.5f);break;
            case Glyph.Widgets:
                Box(g,p,3.5f,3.5f,7,7,2);Box(g,p,13.5f,3.5f,7,7,2);Box(g,p,3.5f,13.5f,7,7,2);Box(g,p,13.5f,13.5f,7,7,2);break;
            case Glyph.Gear:
                Ring(g,p,12,12,6.3f);Ring(g,p,12,12,2.2f);
                for(int i=0;i<8;i++){
                    double a=i*Math.PI/4;float c=(float)Math.Cos(a),s=(float)Math.Sin(a);
                    Line(g,p,12+6.3f*c,12+6.3f*s,12+9.6f*c,12+9.6f*s);
                }
                break;
            case Glyph.Power:Line(g,p,12,3,12,11.5f);g.DrawArc(p,4,4.5f,16,16,-52,284);break;
            case Glyph.Source:
                Ring(g,p,12,12,2);g.DrawArc(p,7,7,10,10,-45,90);g.DrawArc(p,7,7,10,10,135,90);
                g.DrawArc(p,2.5f,2.5f,19,19,-45,90);g.DrawArc(p,2.5f,2.5f,19,19,135,90);break;
            case Glyph.Sliders:
                Line(g,p,3.5f,7,12.5f,7);Ring(g,p,15.5f,7,3);Line(g,p,18.5f,7,20.5f,7);
                Line(g,p,3.5f,17,5.5f,17);Ring(g,p,8.5f,17,3);Line(g,p,11.5f,17,20.5f,17);break;
            case Glyph.Reset:g.DrawArc(p,3.5f,3.5f,17,17,-150,300);Line(g,p,4,3.5f,4.6f,8,9.2f,7.4f);break;
            case Glyph.Hourglass:
                Line(g,p,5.5f,3,18.5f,3);Line(g,p,5.5f,21,18.5f,21);
                Line(g,p,7.5f,3,7.5f,7,12,12,16.5f,7,16.5f,3);Line(g,p,7.5f,21,7.5f,17,12,12,16.5f,17,16.5f,21);break;
            case Glyph.Find:Ring(g,p,12,12,6);Line(g,p,12,2.5f,12,6);Line(g,p,12,18,12,21.5f);Line(g,p,2.5f,12,6,12);Line(g,p,18,12,21.5f,12);break;
            case Glyph.Search:Ring(g,p,10.5f,10.5f,7);Line(g,p,15.7f,15.7f,21,21);break;
            case Glyph.File:Loop(g,p,5,3,14,3,19,8,19,21,5,21);Line(g,p,14,3,14,8,19,8);break;
            case Glyph.Folder:Loop(g,p,3,5.5f,9.5f,5.5f,11.5f,8,21,8,21,19,3,19);break;
            case Glyph.Cloud:
                using(var path=new GraphicsPath()){path.AddArc(2,5,14,14,90,253.4f);path.AddArc(13,10,9,9,270,180);path.CloseFigure();g.DrawPath(p,path);}break;
            case Glyph.Pin:
                using(var path=new GraphicsPath()){path.AddArc(4.5f,2.5f,15,15,145,250);path.AddLine(18.1f,14.3f,12,21.5f);path.CloseFigure();g.DrawPath(p,path);}
                Ring(g,p,12,10,2.6f);break;
            case Glyph.Drop:
                using(var path=new GraphicsPath()){path.AddArc(5,8,14,14,-30,240);path.AddLine(5.9f,11.5f,12,2.5f);path.CloseFigure();g.DrawPath(p,path);}break;
            case Glyph.Sum:Line(g,p,5,9,19,9);Line(g,p,5,15,19,15);break;
            case Glyph.Start:Box(g,p,3,4,18,13,2.5f);Line(g,p,8,21,16,21);Line(g,p,12,17,12,21);break;
        }
    }
}
}
