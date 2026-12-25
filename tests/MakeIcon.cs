using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Draws the application icon: a friendly Seer-style robot head with a golden
// antenna light, glowing visor eyes and a small card-grid badge. Every size in
// the .ico is rendered from the same vector drawing so small icons stay crisp.
internal static class MakeIcon
{
    private static readonly int[] Sizes={16,24,32,48,64,128,256};

    public static void Main()
    {
        var images=new List<byte[]>();
        foreach(int size in Sizes)
        {
            using(var pic=new Bitmap(size,size,PixelFormat.Format32bppArgb))
            {
                using(var g=Graphics.FromImage(pic))
                {
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    g.ScaleTransform(size/256f,size/256f);
                    Draw(g,size<=24);
                }
                using(var stream=new MemoryStream())
                {
                    pic.Save(stream,ImageFormat.Png);
                    images.Add(stream.ToArray());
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

    private static void Draw(Graphics g,bool compact)
    {
        if(compact) { DrawCompact(g); return; }
        // Rounded deep-space tile with a soft blue glow in the upper half.
        using(var tile=Rounded(new RectangleF(6,6,244,244),56))
        {
            using(var fill=new LinearGradientBrush(new PointF(22,14),new PointF(236,244),
                Color.FromArgb(255,45,72,148),Color.FromArgb(255,9,15,42)))
                g.FillPath(fill,tile);
            var clip=g.Clip;
            g.SetClip(tile,CombineMode.Intersect);
            using(var glowPath=new GraphicsPath())
            {
                glowPath.AddEllipse(26,4,204,170);
                using(var glow=new PathGradientBrush(glowPath))
                {
                    glow.CenterPoint=new PointF(128,72);
                    glow.CenterColor=Color.FromArgb(150,92,174,255);
                    glow.SurroundColors=new[]{Color.FromArgb(0,92,174,255)};
                    g.FillPath(glow,glowPath);
                }
            }
            // Tiny stars.
            using(var star=new SolidBrush(Color.FromArgb(170,205,228,255)))
            {
                g.FillEllipse(star,44,50,7,7);
                g.FillEllipse(star,204,62,5,5);
                g.FillEllipse(star,34,186,5,5);
                g.FillEllipse(star,212,176,7,7);
            }
            using(var spark=new SolidBrush(Color.FromArgb(220,255,255,255)))
            {
                g.FillPolygon(spark,new[]{new PointF(196,34),new PointF(199,42),new PointF(207,45),
                    new PointF(199,48),new PointF(196,56),new PointF(193,48),new PointF(185,45),
                    new PointF(193,42)});
            }
            g.Clip=clip;

            // Antenna stalk and glowing golden orb.
            using(var stalkEdge=new Pen(Color.FromArgb(255,9,28,78),13f))
            using(var stalk=new Pen(Color.FromArgb(255,216,235,255),6f))
            {
                stalkEdge.StartCap=stalkEdge.EndCap=LineCap.Round;
                stalk.StartCap=stalk.EndCap=LineCap.Round;
                g.DrawLine(stalkEdge,128,70,128,36);
                g.DrawLine(stalk,128,70,128,36);
            }
            using(var halo=new SolidBrush(Color.FromArgb(70,255,205,90)))
                g.FillEllipse(halo,103,3,50,50);
            using(var orb=Rounded(new RectangleF(113,13,30,30),15))
            using(var orbFill=new LinearGradientBrush(new PointF(116,14),new PointF(142,42),
                Color.FromArgb(255,255,246,186),Color.FromArgb(255,255,166,36)))
            {
                g.FillPath(orbFill,orb);
                using(var orbEdge=new Pen(Color.FromArgb(255,122,62,8),4f)) g.DrawPath(orbEdge,orb);
                using(var shine=new SolidBrush(Color.FromArgb(200,255,255,255)))
                    g.FillEllipse(shine,120,19,9,9);
            }

            // Side ear pods.
            foreach(int x in new[]{36,194})
            {
                using(var pod=Rounded(new RectangleF(x,122,26,52),13))
                using(var podFill=new LinearGradientBrush(new PointF(x,122),new PointF(x+26,174),
                    Color.FromArgb(255,255,219,116),Color.FromArgb(255,236,134,26)))
                {
                    g.FillPath(podFill,pod);
                    using(var podEdge=new Pen(Color.FromArgb(255,112,56,8),5f)) g.DrawPath(podEdge,pod);
                }
            }

            // Helmet.
            using(var head=Rounded(new RectangleF(56,64,144,138),60))
            {
                using(var headFill=new LinearGradientBrush(new PointF(66,66),new PointF(196,206),Color.White,Color.Black))
                {
                    headFill.InterpolationColors=new ColorBlend
                    {
                        Colors=new[]{Color.FromArgb(255,178,238,255),Color.FromArgb(255,64,146,246),
                            Color.FromArgb(255,24,66,176)},
                        Positions=new[]{0f,.48f,1f}
                    };
                    g.FillPath(headFill,head);
                }
                var headClip=g.Clip;
                g.SetClip(head,CombineMode.Intersect);
                using(var gloss=new SolidBrush(Color.FromArgb(110,255,255,255)))
                    g.FillEllipse(gloss,70,62,112,42);
                using(var shade=new SolidBrush(Color.FromArgb(70,10,32,104)))
                    g.FillEllipse(shade,52,176,152,58);
                g.Clip=headClip;
                using(var headEdge=new Pen(Color.FromArgb(255,10,34,92),7f)) g.DrawPath(headEdge,head);
            }

            // Visor with two friendly glowing eyes.
            using(var visor=Rounded(new RectangleF(72,102,112,64),30))
            using(var visorFill=new LinearGradientBrush(new PointF(72,102),new PointF(184,166),
                Color.FromArgb(255,15,32,74),Color.FromArgb(255,5,10,28)))
            {
                g.FillPath(visorFill,visor);
                using(var visorEdge=new Pen(Color.FromArgb(255,38,84,166),5f)) g.DrawPath(visorEdge,visor);
            }
            DrawEye(g,92,118);
            DrawEye(g,136,118);

            // Golden forehead gem.
            var gem=new[]{new PointF(128,74),new PointF(141,88),new PointF(128,102),new PointF(115,88)};
            using(var gemFill=new LinearGradientBrush(new PointF(118,76),new PointF(138,100),
                Color.FromArgb(255,255,247,196),Color.FromArgb(255,255,178,48)))
            {
                g.FillPolygon(gemFill,gem);
                using(var gemEdge=new Pen(Color.FromArgb(255,134,70,8),3.5f)) g.DrawPolygon(gemEdge,gem);
                using(var glint=new SolidBrush(Color.FromArgb(220,255,255,255)))
                    g.FillEllipse(glint,121,81,5,7);
            }

            // Small 4-slot roster badge under the chin, echoing the panel grid.
            using(var badge=Rounded(new RectangleF(96,204,64,32),12))
            {
                using(var badgeFill=new SolidBrush(Color.FromArgb(235,8,18,46))) g.FillPath(badgeFill,badge);
                using(var badgeEdge=new Pen(Color.FromArgb(200,110,170,255),3f)) g.DrawPath(badgeEdge,badge);
                for(int i=0;i<4;i++)
                {
                    var cell=new RectangleF(104+(i%2)*24,211+(i/2)*13,19,10);
                    using(var cellPath=Rounded(cell,3.5f))
                    using(var cellFill=new SolidBrush(i==3 ? Color.FromArgb(255,255,197,86) : Color.FromArgb(255,126,216,255)))
                        g.FillPath(cellFill,cellPath);
                }
            }
        }
    }

    // Small sizes drop the gem, stars and badge and use bolder shapes instead.
    private static void DrawCompact(Graphics g)
    {
        using(var tile=Rounded(new RectangleF(6,6,244,244),56))
        {
            using(var fill=new LinearGradientBrush(new PointF(22,14),new PointF(236,244),
                Color.FromArgb(255,52,86,172),Color.FromArgb(255,10,18,52)))
                g.FillPath(fill,tile);
            using(var rim=new Pen(Color.FromArgb(230,126,190,255),8f)) g.DrawPath(rim,tile);
        }
        using(var stalk=new Pen(Color.FromArgb(255,220,238,255),18f))
        {
            stalk.StartCap=stalk.EndCap=LineCap.Round;
            g.DrawLine(stalk,128,76,128,44);
        }
        using(var orb=new SolidBrush(Color.FromArgb(255,255,204,80)))
            g.FillEllipse(orb,98,6,60,60);
        using(var shine=new SolidBrush(Color.FromArgb(235,255,250,214)))
            g.FillEllipse(shine,112,19,19,19);
        using(var ear=new SolidBrush(Color.FromArgb(255,244,158,44)))
        {
            g.FillEllipse(ear,12,118,40,68);
            g.FillEllipse(ear,204,118,40,68);
        }
        using(var head=Rounded(new RectangleF(40,60,176,166),76))
        {
            using(var fill=new LinearGradientBrush(new PointF(52,62),new PointF(204,226),
                Color.FromArgb(255,156,230,255),Color.FromArgb(255,32,92,210)))
                g.FillPath(fill,head);
            using(var edge=new Pen(Color.FromArgb(255,9,28,80),12f)) g.DrawPath(edge,head);
        }
        using(var visor=Rounded(new RectangleF(62,100,132,84),40))
        {
            using(var fill=new SolidBrush(Color.FromArgb(255,8,18,46))) g.FillPath(fill,visor);
            using(var edge=new Pen(Color.FromArgb(255,42,92,178),6f)) g.DrawPath(edge,visor);
        }
        DrawBigEye(g,84,116);
        DrawBigEye(g,136,116);
    }

    private static void DrawBigEye(Graphics g,int x,int y)
    {
        using(var eye=Rounded(new RectangleF(x,y,36,52),18))
        {
            using(var fill=new SolidBrush(Color.FromArgb(255,244,253,255))) g.FillPath(fill,eye);
            using(var edge=new Pen(Color.FromArgb(255,16,48,116),4f)) g.DrawPath(edge,eye);
        }
        using(var pupil=new SolidBrush(Color.FromArgb(255,8,22,64)))
            g.FillEllipse(pupil,x+9,y+16,18,22);
        using(var shine=new SolidBrush(Color.FromArgb(240,255,255,255)))
            g.FillEllipse(shine,x+11,y+18,7,7);
    }

    private static void DrawEye(Graphics g,int x,int y)
    {
        using(var eye=Rounded(new RectangleF(x,y,28,34),14))
        using(var eyeFill=new LinearGradientBrush(new PointF(x,y),new PointF(x+28,y+34),
            Color.FromArgb(255,255,255,255),Color.FromArgb(255,170,238,255)))
        {
            g.FillPath(eyeFill,eye);
            using(var eyeEdge=new Pen(Color.FromArgb(255,24,70,152),3.5f)) g.DrawPath(eyeEdge,eye);
        }
        using(var pupil=new SolidBrush(Color.FromArgb(255,9,26,72)))
            g.FillEllipse(pupil,x+7,y+10,15,17);
        using(var shine=new SolidBrush(Color.FromArgb(235,255,255,255)))
        {
            g.FillEllipse(shine,x+9,y+12,6,6);
            g.FillEllipse(shine,x+16,y+21,3,3);
        }
    }
}
