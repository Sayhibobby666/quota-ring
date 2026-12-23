using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Draw the original QuotaRing mark at each Windows icon size.
// No third-party image files or fonts are used in the mark.
static class Artwork {
    static Color Rgb(byte r,byte g,byte b) { return Color.FromRgb(r,g,b); }
    static byte[] Draw(int size) {
        var visual=new DrawingVisual();
        using(var pen=visual.RenderOpen()) {
            pen.PushTransform(new ScaleTransform(size/100.0,size/100.0));
            var background=new LinearGradientBrush(Rgb(113,104,255),Rgb(49,48,181),65);
            pen.DrawRoundedRectangle(background,null,new Rect(1,1,98,98),28,28);
            var white=new Pen(Brushes.White,11){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            var ring=new StreamGeometry();
            using(var shape=ring.Open()) {
                shape.BeginFigure(new Point(76,45),false,false);
                shape.ArcTo(new Point(64,71),new Size(29,29),0,true,SweepDirection.Counterclockwise,true,false);
            }
            pen.DrawGeometry(null,white,ring);
            var mint=new Pen(new SolidColorBrush(Rgb(123,250,215)),11){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            pen.DrawLine(mint,new Point(50,49),new Point(78,77));
            pen.Pop();
        }
        var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var m=new MemoryStream()) {encoder.Save(m);return m.ToArray();}
    }
    [STAThread] static void Main(string[] args) {
        int[] sizes={16,24,32,48,64,128,256};
        var images=sizes.Select(Draw).ToArray();
        File.WriteAllBytes(Path.Combine(args[0],"quotaring.png"),images[5]);
        using(var output=new BinaryWriter(File.Create(Path.Combine(args[0],"quotaring.ico")))) {
            output.Write((ushort)0); output.Write((ushort)1); output.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++) {
                byte n=(byte)(sizes[i]%256);
                output.Write(new byte[]{n,n,0,0,1,0,32,0});
                output.Write(images[i].Length);output.Write(offset);offset+=images[i].Length;
            }
            foreach(var image in images) output.Write(image);
        }
    }
}
