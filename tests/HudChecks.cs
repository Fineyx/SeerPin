using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    internal static class HudChecks
    {
        // Specify the regions in screen pixels independently of HudLayout's math.
        private static void Exercise(Bitmap src,Rectangle grid,Board board,Action<bool,string> check,
            Rectangle content,Rectangle face,Rectangle bar,string label)
        {
            face.Offset(content.Location);
            bar.Offset(content.Location);
            var cfg=new Profile();
            using(var shot=new Bitmap(content.Width+content.X*2,content.Height+content.Y*2,PixelFormat.Format32bppRgb))
            {
                using(var g=Graphics.FromImage(shot))
                {
                    g.Clear(Color.Black);
                    using(var bg=new SolidBrush(Color.FromArgb(24,36,77))) g.FillRectangle(bg,content);
                    g.DrawImage(src,face,Images.Face(grid,0),GraphicsUnit.Pixel);
                }
                check(Battle.Read(shot,board,cfg).Health==Vital.Unknown,label+" navy background is not a gauge");
                foreach(int fill in new[]{bar.Width,bar.Width/2,1,0})
                {
                    using(var g=Graphics.FromImage(shot))
                    {
                        using(var track=new SolidBrush(Color.FromArgb(14,22,55))) g.FillRectangle(track,bar);
                        if(fill>0) g.FillRectangle(Brushes.OrangeRed,bar.Right-fill,bar.Top,fill,bar.Height);
                        // Percentage readout on the far left should not interfere.
                        g.FillRectangle(Brushes.White,bar.Left+10,bar.Top,bar.Width/6,bar.Height);
                    }
                    var result=Battle.Read(shot,board,cfg);
                    var expected=fill>0?Vital.Filled:Vital.Empty;
                    check(result.Face.Confident && result.Face.Index==0 && result.Health==expected,
                        label+" HP pixels="+fill+" found "+result.Health+" slot "+result.Face.Index);
                }
                var userFace=new Rectangle(245,140,90,90);
                var userBar=new Rectangle(51,192,173,9);
                using(var g=Graphics.FromImage(shot))
                {
                    g.DrawImage(src,userFace,Images.Face(grid,3),GraphicsUnit.Pixel);
                    g.FillRectangle(Brushes.LimeGreen,userBar);
                }
                var manual=new Profile {
                    Face=new RegionBox(userFace,shot.Size), Hp=new RegionBox(userBar,shot.Size)
                };
                var chosen=Battle.Read(shot,board,manual);
                check(chosen.Face.Confident && chosen.Face.Index==3 && chosen.Health==Vital.Filled,
                    label+" manual regions take priority");
                using(var g=Graphics.FromImage(shot)) g.FillRectangle(Brushes.Black,face);
                check(!Battle.Read(shot,board,cfg).Face.Confident && Battle.Read(shot,board,cfg).Health==Vital.Unknown,
                    label+" blocked face");
            }
        }

        internal static void Run(Bitmap src,Rectangle grid,Board board,Action<bool,string> check)
        {
            Exercise(src,grid,board,check,new Rectangle(0,0,1244,702),
                new Rectangle(1123,13,117,117),new Rectangle(769,40,350,11),"standard");
            Exercise(src,grid,board,check,new Rectangle(144,77,1280,720),
                new Rectangle(1156,13,120,120),new Rectangle(793,41,359,11),"windowboxed");
            Exercise(src,grid,board,check,new Rectangle(0,0,1920,1080),
                new Rectangle(1711,38,180,180),new Rectangle(1166,80,538,17),"offset 1080p");
            Exercise(src,grid,board,check,new Rectangle(0,45,960,540),
                new Rectangle(869,2,90,90),new Rectangle(597,23,269,8),"letterboxed 540p");
            Exercise(src,grid,board,check,new Rectangle(0,0,2152,968),
                new Rectangle(1892,17,144,144),new Rectangle(1296,53,588,20),"wide centre");
            Exercise(src,grid,board,check,new Rectangle(76,0,2160,968),
                new Rectangle(1993,18,161,161),new Rectangle(1505,55,483,15),"wide edge");
            check(Battle.Read(src,board,new Profile()).Health==Vital.Unknown,"BP is not a battle");
        }
    }
}
