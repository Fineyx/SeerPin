using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace SeerPin
{
    // Generated from basic shapes so the demo and the offline checks can run
    // without shipping a screenshot, a game installation or player data.
    internal static class Sample
    {
        private static readonly string[] Names = {
            "月牙", "火箭", "青蛙", "赤狐", "探针", "星环",
            "水母", "风车", "夜蛾", "鲸鱼", "太阳", "闪电"
        };
        private static readonly int[] Palette = {
            0x8592ff, 0xff806b, 0x6bde92, 0xff9854, 0x53dedc, 0xc698ff,
            0xff8ac2, 0xffc651, 0x65c3ff, 0x50dbad, 0xfdce74, 0xff837b
        };
        private static Color Rgb(int hex) { return Color.FromArgb(255,hex>>16,(hex>>8)&255,hex&255); }

        internal static Bitmap Create()
        {
            var screen=new Bitmap(1349,720);
            using(var g=Graphics.FromImage(screen))
            using(var bg=new LinearGradientBrush(new Rectangle(0,0,1349,720),Rgb(0x17244c),Rgb(0x090f22),65))
            {
                g.FillRectangle(bg,0,0,1349,720);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Label(g,226,false);
                Label(g,1103,true);
                Center(g,"BP   /   阵容示例",new Rectangle(430,80,470,88),30);
                Center(g,"VS",new Rectangle(606,369,118,78),28);
                for(int i=0;i<12;i++)
                {
                    int x=(int)Math.Round(i%4*148.5),y=215+i/4*173;
                    DrawCard(g,746+x,y,i,i==1 || i==2 || i==10);
                    DrawCard(g,11+x,y,11-i,false);
                }
            }
            return screen;
        }

        private static void Center(Graphics g,string caption,Rectangle box,int size)
        {
            using(var font=new Font("Microsoft YaHei UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var format=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center })
                g.DrawString(caption,font,Brushes.White,box,format);
        }

        // Draw the two vertical labels with strokes so their extents stay
        // constant with different installed fonts and system DPI settings.
        private static void Label(Graphics g,int x,bool opponent)
        {
            var state=g.Save();
            g.TranslateTransform(x-10,100);
            using(var brush=new SolidBrush(Rgb(0x354cba)))
                g.FillRectangle(brush,-19,-26,58,102);
            using(var p=new Pen(Color.White,2.5f))
            {
                if(opponent)
                {
                    g.DrawLines(p,new[]{new Point(0,3),new Point(8,3),new Point(5,13),new Point(0,19)});
                    g.DrawLine(p,1,7,9,17);
                    g.DrawLine(p,9,7,20,7);
                    g.DrawLines(p,new[]{new Point(17,0),new Point(17,19),new Point(13,19)});
                    g.DrawLine(p,10,10,13,14);
                }
                else
                {
                    g.DrawLines(p,new[]{new Point(1,2),new Point(18,2),new Point(18,10),new Point(2,10),
                        new Point(2,19),new Point(18,19),new Point(19,15)});
                }
                g.DrawLine(p,8,29,11,32);
                g.DrawLine(p,0,33,20,33);
                g.DrawLines(p,new[]{new Point(7,33),new Point(6,42),new Point(1,49)});
                g.DrawLines(p,new[]{new Point(7,39),new Point(17,39),new Point(16,49),new Point(11,49)});
            }
            g.Restore(state);
        }

        private static void DrawCard(Graphics g,int x,int y,int i,bool banned)
        {
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.SmoothingMode=SmoothingMode.None;
            using(var edge=new SolidBrush(Rgb(0x448df2)))g.FillRectangle(edge,0,0,128,158);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var label=new SolidBrush(Rgb(0x132645)))g.FillRectangle(label,3,123,122,32);
            Color colour=Rgb(Palette[i]);
            var box=new Rectangle(3,3,122,121);
            using(var bg=new LinearGradientBrush(box,Color.FromArgb(255,244,238),colour,65))
            using(var ink=new SolidBrush(Rgb(0x192342)))
            using(var accent=new SolidBrush(colour))
            {
                g.FillRectangle(bg,box);
                g.FillPolygon(accent,new[]{new Point(3,86),new Point(124,27),new Point(124,124),new Point(3,124)});
                Shape(g,i,ink,accent);
            }
            Center(g,(i+1).ToString("00")+"  "+Names[i],new Rectangle(3,123,122,32),18);
            if(banned)
            {
                using(var dim=new SolidBrush(Color.FromArgb(180,3,7,20))) g.FillRectangle(dim,0,0,128,158);
                var tag=new Rectangle(69,97,54,26);
                using(var red=new SolidBrush(Rgb(0xdf431f)))g.FillRectangle(red,tag);
                Center(g,"禁用",tag,18);
            }
            g.Restore(state);
        }

        private static void Poly(Graphics g,Brush brush,params int[] xy)
        {
            var points=new Point[xy.Length/2];
            for(int j=0;j<points.Length;j++)points[j]=new Point(xy[2*j],xy[2*j+1]);
            g.FillPolygon(brush,points);
        }

        private static void Eye(Graphics g,int x,int y,Brush ink)
        {
            g.FillEllipse(Brushes.White,x-11,y-11,22,22);
            g.FillEllipse(ink,x-4,y-7,12,13);
        }

        private static void Shape(Graphics g,int i,Brush ink,Brush accent)
        {
            var white=Brushes.White;
            switch(i)
            {
                case 0:
                    g.FillEllipse(ink,16,18,90,90);
                    g.FillEllipse(accent,46,11,72,72);
                    Poly(g,white,85,25,91,41,108,47,91,52,85,69,79,52,62,47,79,41);
                    Eye(g,36,65,ink);
                    break;
                case 1:
                    Poly(g,ink,20,65,46,51,79,82,63,109,57,77);
                    Poly(g,white,32,70,58,97,84,75,103,26,55,46);
                    Poly(g,ink,70,40,102,26,90,58);
                    g.FillEllipse(ink,54,53,22,22);
                    Poly(g,white,30,78,47,97,15,110);
                    break;
                case 2:
                    g.FillEllipse(ink,17,39,94,62);
                    for(int x=40;x<=88;x+=48)
                    {
                        g.FillEllipse(ink,x-19,21,38,42);
                        Eye(g,x,40,ink);
                    }
                    g.FillPie(accent,38,55,52,34,0,180);
                    break;
                case 3:
                    Poly(g,ink,13,15,46,36,82,36,115,15,106,76,64,113,22,76);
                    Poly(g,white,20,70,48,75,64,91,80,75,108,70,64,111);
                    Poly(g,accent,30,48,53,57,51,64,40,63);
                    Poly(g,accent,98,48,75,57,77,64,88,63);
                    Poly(g,ink,56,87,72,87,64,96);
                    break;
                case 4:
                    g.FillRectangle(ink,60,15,8,22);
                    g.FillEllipse(ink,55,9,18,18);
                    Poly(g,ink,11,47,31,31,96,31,116,47,116,83,95,102,30,102,11,83);
                    g.FillEllipse(white,31,35,64,64);
                    g.FillEllipse(ink,42,45,42,42);
                    g.FillEllipse(accent,54,52,22,22);
                    g.FillEllipse(white,70,46,12,12);
                    break;
                case 5:
                    g.TranslateTransform(64,64);
                    g.RotateTransform(-32);
                    g.FillEllipse(ink,-41,-41,82,82);
                    using(var orbit=new Pen(white,7))g.DrawEllipse(orbit,-60,-12,120,25);
                    g.FillPie(ink,-41,-41,82,82,180,180);
                    g.FillEllipse(accent,5,-27,13,13);
                    g.FillEllipse(white,-53,-37,12,12);
                    g.RotateTransform(32);
                    g.TranslateTransform(-64,-64);
                    break;
                case 6:
                    using(var leg=new Pen(ink,8) {EndCap=LineCap.Round})
                    {
                        for(int x=35;x<104;x+=20)
                            g.DrawBezier(leg,x,61,x+18,89,x-20,88,x-4,100+x%13);
                    }
                    g.FillPie(ink,15,17,98,103,180,180);
                    Eye(g,49,48,ink); Eye(g,79,48,ink);
                    break;
                case 7:
                    for(int j=0;j<4;j++)
                    {
                        g.TranslateTransform(64,64);
                        g.RotateTransform(90);
                        g.TranslateTransform(-64,-64);
                        Poly(g,ink,64,64,14,12,58,12,80,47);
                        Poly(g,white,64,64,58,12,80,47);
                    }
                    g.FillEllipse(accent,52,52,24,24);
                    break;
                case 8:
                    Poly(g,ink,10,24,45,29,64,57,83,29,118,24,107,63,87,69,106,87,92,108,64,78,36,108,22,87,41,69,21,63);
                    g.FillEllipse(white,24,38,20,20); g.FillEllipse(white,84,38,20,20);
                    Poly(g,white,64,43,72,65,64,98,56,65);
                    break;
                case 9:
                    g.FillEllipse(ink,15,39,78,65);
                    Poly(g,ink,58,104,91,90,108,51,116,34,97,43,80,27,87,53,67,70);
                    Eye(g,36,67,ink);
                    g.FillPie(white,21,72,50,25,0,180);
                    g.FillEllipse(white,45,14,16,16); g.FillEllipse(white,20,27,9,9);
                    break;
                case 10:
                    for(int k=0;k<8;k++)
                    {
                        g.TranslateTransform(64,64);
                        g.RotateTransform(45);
                        g.TranslateTransform(-64,-64);
                        Poly(g,ink,51,34,64,8,77,34);
                    }
                    g.FillEllipse(ink,30,30,68,68);
                    Eye(g,52,62,ink); Eye(g,76,62,ink);
                    break;
                case 11:
                    Poly(g,ink,55,13,101,13,73,50,111,50,35,115,49,72,16,72);
                    Poly(g,white,61,24,77,24,54,58,85,58,53,87,62,65,32,65);
                    break;
            }
        }
    }
}
