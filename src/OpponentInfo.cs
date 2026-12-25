using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    // The opponent banner sits directly above the card grid: nickname on top and
    // the golden 米米号 below it. Defaults are measured in grid units so a resized
    // window or a letterboxed screen keeps the same layout. A calibrated box
    // overrides both.
    internal static class OpponentInfo
    {
        internal static Rectangle NameBox(Profile p,Rectangle grid,Size frame)
        {
            if(p.InfoName.Valid) return p.InfoName.Fit(frame);
            return Rectangle.Round(new RectangleF(grid.X+grid.Width*.365f,grid.Y-grid.Height*.205f,
                grid.Width*.220f,grid.Height*.060f));
        }

        internal static Rectangle IdBox(Profile p,Rectangle grid,Size frame)
        {
            if(p.InfoId.Valid) return p.InfoId.Fit(frame);
            return Rectangle.Round(new RectangleF(grid.X+grid.Width*.355f,grid.Y-grid.Height*.090f,
                grid.Width*.235f,grid.Height*.045f));
        }

        // Before the opponent finishes picking, the banner holds only background.
        private static unsafe bool Blank(Bitmap frame,Rectangle area)
        {
            int bright=0;
            PixelFormat format=frame.PixelFormat;
            if(Image.GetPixelFormatSize(format)!=32) format=PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(area,ImageLockMode.ReadOnly,format);
            try
            {
                for(int y=0;y<data.Height;y++)
                {
                    byte* row=(byte*)data.Scan0+y*data.Stride;
                    for(int x=0;x<data.Width;x++)
                    {
                        byte* p=row+x*4;
                        if(p[2]>170 && p[1]>170 && p[0]>190) bright++;
                    }
                }
            }
            finally { frame.UnlockBits(data); }
            return bright<25;
        }

        // The caller owns the two bitmaps. Both are null while the banner is blank.
        internal static unsafe void Capture(Bitmap frame,Profile p,Rectangle grid,
            out Bitmap name,out Bitmap id,out string digits,out int sig)
        {
            name=null; id=null; digits=null; sig=0;
            Rectangle bounds=new Rectangle(Point.Empty,frame.Size);
            Rectangle nb=Rectangle.Intersect(NameBox(p,grid,frame.Size),bounds);
            if(nb.Width<16 || nb.Height<8) return;
            if(Blank(frame,nb)) return;
            name=frame.Clone(nb,PixelFormat.Format32bppRgb);
            Rectangle ib=Rectangle.Intersect(IdBox(p,grid,frame.Size),bounds);
            if(ib.Width>=8 && ib.Height>=6)
            {
                id=frame.Clone(ib,PixelFormat.Format32bppRgb);
                digits=IdDigits.Read(frame,ib);
            }
            sig=Signature(name,digits);
        }

        // Cheap fingerprint so repeated scans of the same banner do not redraw.
        private static int Signature(Bitmap image,string digits)
        {
            int h=unchecked((int)2166136261);
            if(digits!=null)
                for(int i=0;i<digits.Length;i++) h=unchecked((h^digits[i])*16777619);
            for(int gy=0;gy<4;gy++)
                for(int gx=0;gx<8;gx++)
                {
                    Color c=image.GetPixel(image.Width*(gx*2+1)/16,image.Height*(gy*2+1)/8);
                    int v=(c.R*3+c.G*5+c.B*2)>>4;
                    h=unchecked((h^v)*16777619);
                }
            return h;
        }
    }
}
