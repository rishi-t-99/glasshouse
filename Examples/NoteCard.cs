using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Glasshouse.Rendering;

// An off-screen widget example. It links only to the rendering assembly and
// uses a generated background, so running it never opens or edits Glasshouse.
static class NoteCard {
    [STAThread]
    static void Main(){
        var screen=new Rectangle(0,0,640,380);
        var origin=new Point(32,38);
        using(var fonts=new TypeKit())
        using(var backdrop=new Frost())
        using(var card=new GlassCard(fonts,2,268,132,25)){
            var paper=new Bitmap(screen.Width,screen.Height);
            using(var g=Graphics.FromImage(paper))
            using(var gradient=new LinearGradientBrush(screen,Color.FromArgb(38,42,99),Color.FromArgb(180,68,97),31f)){
                g.FillRectangle(gradient,screen);
                g.FillEllipse(Brushes.Coral,402,-95,420,340);
            }
            backdrop.SetTestMap(paper); // backdrop now owns the bitmap
            card.RenderGlass(backdrop,screen,origin,Color.MediumPurple,new GlassStyle(false,34,100,true));
            using(var g=Graphics.FromImage(card.Content))
            using(var muted=new SolidBrush(card.Ink(211)))
            using(var ink=new SolidBrush(card.Ink(255))){
                card.Setup(g);
                g.DrawString("QUICK NOTE",fonts.Get(10,1),muted,19,17);
                g.DrawString("Pack the camera",fonts.Get(23,1),ink,17,47);
                g.DrawString("Battery, lens and SD card",fonts.Get(13,0),muted,18,86);
            }
            card.Compose();
            if(card.Frame.GetPixel(0,0).A!=0 || card.Frame.GetPixel(170,100).A!=255)
                throw new Exception("Unexpected card bounds");
            card.Frame.Save("NoteCard.png",ImageFormat.Png);
            Console.WriteLine("Rendered NoteCard.png with "+card.Renderer);
        }
    }
}