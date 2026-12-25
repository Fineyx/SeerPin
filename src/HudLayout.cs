using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    // Locate both HUD elements from the same strip. No last-frame coordinates
    // survive a resize, a changed aspect ratio or a different letterbox.
    internal static unsafe class HudLayout
    {
        internal static void Estimate(Rectangle view,bool wide,out Rectangle face,out Rectangle hp)
        {
            if(wide)
            {
                // On wide screens the two teams can stay near the centre.
                double u=view.Height/242.0;
                int x=view.Left+view.Width/2;
                face=new Rectangle(x+(int)Math.Round(202*u),view.Top+(int)Math.Round(2*u),
                    (int)Math.Round(36*u),(int)Math.Round(36*u));
                hp=new Rectangle(x+(int)Math.Round(53*u),view.Top+(int)Math.Round(11*u),
                    (int)Math.Round(147*u),Math.Max(3,(int)Math.Round(5*u)));
                return;
            }
            double unit=Math.Min(view.Width/1244.0,view.Height/702.0);
            face=new Rectangle(view.Right-(int)Math.Round(121*unit),view.Top+(int)Math.Round(13*unit),
                (int)Math.Round(117*unit),(int)Math.Round(117*unit));
            hp=new Rectangle(view.Right-(int)Math.Round(475*unit),view.Top+(int)Math.Round(40*unit),
                (int)Math.Round(350*unit),Math.Max(3,(int)Math.Round(11*unit)));
        }

        private static bool BlackLine(BitmapData data,bool horizontal,int line)
        {
            for(int i=3;i<=15;i++)
            {
                int x=horizontal ? data.Width*i/18 : line;
                int y=horizontal ? line : data.Height*i/18;
                byte* p=(byte*)data.Scan0+y*data.Stride+x*4;
                if(p[0]>11 || p[1]>11 || p[2]>11) return false;
            }
            return true;
        }

        private static int Padding(BitmapData data,bool horizontal)
        {
            int n=horizontal?data.Height:data.Width;
            int start=0,end=0;
            while(start<n/3 && BlackLine(data,horizontal,start)) start++;
            if(start<2 || start>=n/3) return 0;
            while(end<n/3 && BlackLine(data,horizontal,n-1-end)) end++;
            // Do not trim a single dark edge from a battle animation.
            return end>=2 && Math.Abs(end-start)<=Math.Max(3,n/250) ? start : 0;
        }

        internal static bool Find(Bitmap frame,out Rectangle face,out Rectangle hp)
        {
            Rectangle view=new Rectangle(Point.Empty,frame.Size);
            PixelFormat format=frame.PixelFormat;
            if(Image.GetPixelFormatSize(format)!=32) format=PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(view,ImageLockMode.ReadOnly,format);
            try
            {
                view.Inflate(-Padding(data,false),-Padding(data,true));
                bool wide=view.Width>=2*view.Height;
                Estimate(view,wide,out face,out hp);
                double score=Align(data,ref face,ref hp);
                if(view.Width>=view.Height*1.90)
                {
                    Rectangle otherFace,otherBar;
                    Estimate(view,!wide,out otherFace,out otherBar);
                    double other=Align(data,ref otherFace,ref otherBar);
                    if(other>score)
                    {
                        face=otherFace;
                        hp=otherBar;
                        score=other;
                    }
                }
                return score>0;
            }
            finally { frame.UnlockBits(data); }
        }

        private static int Difference(byte* a,byte* b)
        {
            return Math.Abs(a[0]-b[0])+Math.Abs(a[1]-b[1])+Math.Abs(a[2]-b[2]);
        }

        // A dark blue screen alone is not evidence of zero HP. Require an interior
        // band (uniform over +-3 rows, so thin name-banner borders are rejected)
        // with contrasting top and bottom edges over many columns.
        private static bool OnStrip(byte* pixel,int step,int thin)
        {
            return (Battle.IsTrack(pixel[2],pixel[1],pixel[0]) || Battle.IsFill(pixel[2],pixel[1],pixel[0]))
                && Difference(pixel,pixel-step)>=24 && Difference(pixel,pixel+step)>=24
                && Difference(pixel,pixel-thin)<40 && Difference(pixel,pixel+thin)<40;
        }

        private static double Align(BitmapData data,ref Rectangle face,ref Rectangle hp)
        {
            if(hp.Width<55 || face.Width<24 || face.Right>data.Width || face.Top<0) return 0;
            int height=hp.Height, center=hp.Y+height/2;
            // The top HUD can sit higher than a proportional estimate when the
            // game client is short or its top edge is clipped. Search a wider
            // vertical band around the estimate; OnStrip still rejects rows
            // that lack a uniform interior band with contrasting outer edges.
            int limit=Math.Max(3,face.Width/3);
            // Step beyond the full estimated bar height so the contrast check
            // always samples outside the gauge even when the bar is thin.
            int pad=Math.Max(4,height);
            int step=data.Stride*pad, thin=data.Stride*3;
            int y0=Math.Max(pad,center-limit),y1=Math.Min(data.Height-pad-1,center+limit);
            int x0=hp.Right-limit-2,x1=Math.Min(data.Width-1,hp.Right+limit);
            if(hp.Left<0 || x0<0 || x0>=x1) return 0;
            double best=0;
            int line=center;
            for(int y=y0;y<=y1;y++)
            {
                byte* row=(byte*)data.Scan0+y*data.Stride;
                int hits=0;
                // Avoid the percentage at the left of the gauge and the join
                // between the gauge and portrait at the right.
                for(int i=16;i<46;i++)
                {
                    int x=hp.Left+hp.Width*i/50;
                    if(OnStrip(row+x*4,step,thin)) hits++;
                }
                if(hits<22) continue;
                double score=hits-2.0*Math.Abs(y-center)/limit;
                if(score>best) { best=score; line=y; }
            }
            if(best<=0) return 0;
            // Track the last coloured column all the way to the portrait end.
            // Stopping at the nominal x would discard the sliver left at 1 HP.
            byte* scan=(byte*)data.Scan0+line*data.Stride;
            int end=x0;
            while(end<=x1 && OnStrip(scan+end*4,step,thin)) end++;
            if(end<=x0+1 || end>x1) return 0;
            int dx=end-hp.Right,dy=line-center;
            face.Offset(dx,dy);
            int width=hp.Width*3/5;
            int half=Math.Max(1,height/4);
            hp=new Rectangle(end-width,line-half,width,half*2+1);
            return best;
        }
    }
}
