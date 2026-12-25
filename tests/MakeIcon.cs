using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Builds build\app.ico from the official 雷伊 artwork in assets\ray.png.
// Large sizes show the full character on a deep blue tile; small sizes crop
// to the head so the face stays readable in the taskbar.
internal static class MakeIcon
{
    private static readonly int[] Sizes={16,24,32,48,64,128,256};

    public static void Main()
    {
        var images=new List<byte[]>();
        using(var ray=new Bitmap(@"assets\ray.png"))
        {
            foreach(int size in Sizes)
            {
                using(var pic=new Bitmap(size,size,PixelFormat.Format32bppArgb))
                {
                    using(var g=Graphics.FromImage(pic))
                    {
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.ScaleTransform(size/256f,size/256f);
                        Draw(g,ray,size<=32);
                    }
                    using(var stream=new MemoryStream())
                    {
                        pic.Save(stream,ImageFormat.Png);
                        images.Add(stream.ToArray());
                    }
                }
            }
        }
        using(var output=new BinaryWriter(File.Create(@"build\app.ico")))
        {
            output.Write((ushort)0); output.Write((ushort)1); output.Write((ushort)Sizes.Length);
            int offset=6+16*Sizes.Length;
            for(int i=0;i<Sizes.Length;i++)
            {
                int size=Sizes[i];
                output.Write((byte)(size>=256 ? 0 : size));
                output.Write((byte)(size>=256 ? 0 : size));
                output.Write((byte)0); output.Write((byte)0);
                output.Write((ushort)1); output.Write((ushort)32);
                output.Write((uint)images[i].Length);
                output.Write((uint)offset);
                offset+=images[i].Length;
            }
            for(int i=0;i<images.Count;i++) output.Write(images[i]);
        }
    }

    private static GraphicsPath Rounded(RectangleF r,float radius)
    {
        float d=radius*2;
        var path=new GraphicsPath();
        path.AddArc(r.X,r.Y,d,d,180,90);
        path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }

    private static void Draw(Graphics g,Bitmap ray,bool compact)
    {
        using(var tile=Rounded(new RectangleF(6,6,244,244),56))
        {
            // Plain white tile with a faint cool edge so it stays visible on white surfaces.
            using(var fill=new SolidBrush(Color.FromArgb(255,255,255,255)))
                g.FillPath(fill,tile);
            using(var edge=new Pen(Color.FromArgb(255,198,216,242),7f))
                g.DrawPath(edge,tile);

            RectangleF source,target;
            if(compact)
            {
                // Head and shoulders from the original artwork.
                source=new RectangleF(ray.Width*.19f,ray.Height*.17f,ray.Width*.72f,ray.Width*.72f);
                target=new RectangleF(12,14,232,232);
            }
            else
            {
                source=new RectangleF(0,0,ray.Width,ray.Height);
                float h=234, w=h*ray.Width/ray.Height;
                target=new RectangleF(128-w/2,11,w,h);
            }
            using(var attributes=new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(ray,Rectangle.Round(target),source.X,source.Y,source.Width,source.Height,
                    GraphicsUnit.Pixel,attributes);
            }
        }
    }
}
