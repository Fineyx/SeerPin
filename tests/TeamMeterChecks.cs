using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SeerPin
{
    internal static class TeamMeterChecks
    {
        private static readonly Color Blue=Color.FromArgb(50,190,249);
        private static readonly Color Faded=Color.FromArgb(93,102,113);

        private static Bitmap Row(Rectangle area,int count,int alive,Color active,Color inactive)
        {
            Bitmap bmp=new Bitmap(area.Right+13,area.Bottom+7);
            using(var g=Graphics.FromImage(bmp))
            using(var lit=new SolidBrush(active))
            using(var off=new SolidBrush(inactive))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(16,32,63));
                float pitch=area.Width/(float)count;
                for(int i=0;i<count;i++)
                    g.FillEllipse(i<alive?lit:off,area.Left+pitch*(i+.14f),area.Top+area.Height*.05f,
                        pitch*.72f,area.Height*.90f);
            }
            return bmp;
        }

        internal static void Run(Action<bool,string> check)
        {
            foreach(int n in new[]{3,6})
            {
                Rectangle area=new Rectangle(13,8,n*20,16);
                byte[] model;
                using(var full=Row(area,n,n,Blue,Faded))
                {
                    model=TeamMeter.Calibrate(full,area,n);
                    check(model!=null && TeamMeter.Read(full,area,model)==n,"meter fully lit "+n);
                    check(TeamMeter.Calibrate(full,area,4)==null,"meter unsupported count");
                    check(TeamMeter.Read(full,area,new byte[]{6,1})==-1,"meter bad baseline");
                    check(TeamMeter.Read(full,new Rectangle(-1,0,area.Width,area.Height),model)==-1,
                        "meter outside frame");
                }
                foreach(int step in new[]{9,16,27})
                {
                    Rectangle resized=new Rectangle(4,5,(int)Math.Round(n*step*1.25),step);
                    using(var live=Row(resized,n,n-1,Blue,Faded))
                        check(TeamMeter.Read(live,resized,model)==n-1,"meter resized "+n+" @ "+step);
                }
                using(var grey=Row(area,n,1,Blue,Color.FromArgb(166,166,166)))
                {
                    check(TeamMeter.Read(grey,area,model)==1,"meter grey icons");
                    check(TeamMeter.Calibrate(grey,area,n)==null,"meter rejected partial calibration");
                }
                using(var occluded=Row(area,n,n,Blue,Faded))
                {
                    using(var g=Graphics.FromImage(occluded))
                        g.FillRectangle(Brushes.Black,area.Right-20,area.Top,20,area.Height);
                    check(TeamMeter.Read(occluded,area,model)==-1,"meter partial obstruction");
                }
                using(var black=new Bitmap(area.Right,area.Bottom))
                {
                    check(TeamMeter.Read(black,area,model)==-1,"meter missing HUD");
                    check(TeamMeter.Calibrate(black,area,n)==null,"meter invalid blank calibration");
                }
                using(var dim=Row(area,n,0,Blue,Faded))
                    check(TeamMeter.Read(dim,area,model)==-1,"meter fully dimmed");
                using(var changed=Row(area,n,n,Color.Orange,Faded))
                    check(TeamMeter.Read(changed,area,model)==-1,"meter wrong active colour");
                using(var transition=Row(area,n,n-1,Blue,Color.FromArgb(38,124,160)))
                    check(TeamMeter.Read(transition,area,model)==-1,"meter ambiguous transition");
            }
        }
    }
}
