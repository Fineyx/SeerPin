using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class MakeIcon
{
    public static void Main()
    {
        using(var stream=new MemoryStream())
        using(var pic=new Bitmap(128,128))
        using(var g=Graphics.FromImage(pic))
        using(var output=new BinaryWriter(File.Create(@"build\app.ico")))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=SeerPin.Theme.Path(new Rectangle(2,2,124,124),28))
            using(var b=new LinearGradientBrush(new Point(0,0),new Point(125,125),Color.FromArgb(38,56,87),SeerPin.Theme.Base))
                g.FillPath(b,p);
            for(int i=0;i<4;i++)
                SeerPin.Theme.Round(g,new Rectangle(23+(i%2)*45,23+(i/2)*45,37,37),i==3?Color.FromArgb(84,128,235):SeerPin.Theme.Accent,9);
            pic.Save(stream,ImageFormat.Png);
            output.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});
            output.Write((int)stream.Length);
            output.Write(22); output.Write(stream.ToArray());
        }
    }
}
