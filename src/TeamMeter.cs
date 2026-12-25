using System;
using System.Drawing;

namespace SeerPin
{
    // Optional supporting evidence only. Never turn a blank HUD into a death.
    internal static class TeamMeter
    {
        private const int Side=12, BytesPerDot=6;
        private const byte Version=1;

        private static bool Valid(Bitmap frame,Rectangle area,int count)
        {
            if(frame==null || (count!=3 && count!=6) || area.Width<count*6 || area.Height<6) return false;
            double pitch=area.Width/(double)count/area.Height;
            return pitch>=.60 && pitch<=2.30 && new Rectangle(Point.Empty,frame.Size).Contains(area);
        }

        // A baseline contains only two average colours per dot, never a screenshot.
        // Compare the middle to its own corners to distinguish a faded icon from
        // an unrelated dark patch covering the screen.
        private static byte[] Sample(Bitmap frame,Rectangle area,int count)
        {
            if(!Valid(frame,area,count)) return null;
            byte[] data=new byte[2+BytesPerDot*count];
            data[0]=(byte)count;
            data[1]=Version;
            using(var row=Images.Slice(frame,area,Side*count,Side))
            {
                for(int i=0;i<count;i++)
                {
                    int[] sums=new int[8];
                    for(int y=0;y<Side;y++)
                    for(int x=0;x<Side;x++)
                    {
                        int dx=2*x+1-Side, dy=2*y+1-Side;
                        int radius=dx*dx+dy*dy;
                        if(radius>50 && radius<146) continue;
                        int k=radius<=50 ? 0 : 4;
                        Color pixel=row.GetPixel(i*Side+x,y);
                        sums[k]+=pixel.R; sums[k+1]+=pixel.G; sums[k+2]+=pixel.B; sums[k+3]++;
                    }
                    for(int channel=0;channel<6;channel++)
                    {
                        int group=channel<3 ? 0 : 4;
                        data[2+i*BytesPerDot+channel]=(byte)(sums[group+channel%3]/sums[group+3]);
                    }
                }
            }
            return data;
        }

        private static int Peak(byte[] row,int k)
        {
            return Math.Max(row[k],Math.Max(row[k+1],row[k+2]));
        }

        private static int Chroma(byte[] row,int k)
        {
            return Peak(row,k)-Math.Min(row[k],Math.Min(row[k+1],row[k+2]));
        }

        private static int Distance(byte[] a,int i,byte[] b,int j)
        {
            return Math.Max(Math.Abs(a[i]-b[j]),Math.Max(Math.Abs(a[i+1]-b[j+1]),Math.Abs(a[i+2]-b[j+2])));
        }

        private static int Contrast(byte[] row,int k)
        {
            return Math.Max(row[k]-row[k+3],Math.Max(row[k+1]-row[k+4],row[k+2]-row[k+5]));
        }

        private static bool Consistent(byte[] row)
        {
            if(row==null || row.Length<2 || (row[0]!=3 && row[0]!=6) ||
               row[1]!=Version || row.Length!=2+row[0]*BytesPerDot) return false;
            for(int k=2;k<row.Length;k+=BytesPerDot)
            {
                if(Peak(row,k)<120 || Contrast(row,k)<42) return false;
                for(int j=2;j<k;j+=BytesPerDot)
                    if(Distance(row,k,row,j)>65) return false;
            }
            return true;
        }

        internal static byte[] Calibrate(Bitmap frame,Rectangle area,int count)
        {
            var baseline=Sample(frame,area,count);
            return Consistent(baseline) ? baseline : null;
        }

        // Unknown readings (-1) include a completely unlit row. Without another
        // visible live dot a full-screen fade cannot be distinguished from a KO.
        internal static int Read(Bitmap frame,Rectangle area,byte[] baseline)
        {
            if(!Consistent(baseline)) return -1;
            byte[] current=Sample(frame,area,baseline[0]);
            if(current==null) return -1;
            int alive=0;
            for(int k=2;k<current.Length;k+=BytesPerDot)
            {
                int peak=Peak(current,k), lit=Peak(baseline,k);
                int contrast=Contrast(current,k);
                if(contrast<10 || Distance(current,k+3,baseline,k+3)>74) return -1;
                if(contrast>=30 && peak>=lit*.76 && Distance(current,k,baseline,k)<=58)
                {
                    alive++;
                    continue;
                }
                // A dropped icon should be much dimmer, or visibly desaturated.
                // Leave the interval between those states and live as unknown.
                bool dark=peak<=lit*.56;
                bool grey=Chroma(baseline,k)>=60 && Chroma(current,k)<=Chroma(baseline,k)*.38 && peak<=lit*.83;
                if(!dark && !grey) return -1;
            }
            return alive==0 ? -1 : alive;
        }
    }
}
