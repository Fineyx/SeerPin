using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;

namespace SeerPin
{
    // Reads the golden 米米号 digits under the opponent's nickname. Each of the
    // ten templates is a 20 x 24 normalized bitmap of a digit in the game UI font,
    // stored as quantized z-scores. Any uncertain glyph rejects the whole number
    // so the panel can show the cropped pixels instead of a wrong value.
    internal static unsafe class IdDigits
    {
        private const int GridW=20, GridH=24, Cut=45, MinDigits=5, MaxDigits=12;
        private const float MinScore=.50f, MinMargin=.05f;
        private static readonly string[] Packed=new string[10]
        {
            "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"
        };
        private static sbyte[][] templates;

        private static float Sample(float[] m,int sw,int sh,int x,int y)
        {
            if(y<0) y=0; else if(y>=sh) y=sh-1;
            if(x<0) x=0; else if(x>=sw) x=sw-1;
            return m[y*sw+x];
        }

        // Aspect-preserving resize to 24 px high, centred in a 20 px cell,
        // then a 3 x 3 blur.
        private static float[] Blurred(float[] mask,int sw,int sh)
        {
            int nw=(int)Math.Round(sw*(double)GridH/sh,MidpointRounding.AwayFromZero);
            if(nw<2) nw=2;
            if(nw>GridW) nw=GridW;
            float[] raw=new float[GridW*GridH];
            int off=(GridW-nw)/2;
            for(int y=0;y<GridH;y++)
            {
                double sy=(y+.5)*sh/GridH-.5;
                int y0=(int)Math.Floor(sy);
                float fy=(float)(sy-y0);
                for(int x=0;x<nw;x++)
                {
                    double sx=(x+.5)*sw/nw-.5;
                    int x0=(int)Math.Floor(sx);
                    float fx=(float)(sx-x0);
                    float a=Sample(mask,sw,sh,x0,y0), b=Sample(mask,sw,sh,x0+1,y0);
                    float c=Sample(mask,sw,sh,x0,y0+1), d=Sample(mask,sw,sh,x0+1,y0+1);
                    raw[y*GridW+off+x]=(a*(1-fx)+b*fx)*(1-fy)+(c*(1-fx)+d*fx)*fy;
                }
            }
            float[] blurred=new float[GridW*GridH];
            for(int y=0;y<GridH;y++)
                for(int x=0;x<GridW;x++)
                {
                    float sum=0; int n=0;
                    for(int dy=-1;dy<=1;dy++)
                        for(int dx=-1;dx<=1;dx++)
                        {
                            int yy=y+dy, xx=x+dx;
                            if(yy<0 || yy>=GridH || xx<0 || xx>=GridW) continue;
                            sum+=raw[yy*GridW+xx]; n++;
                        }
                    blurred[y*GridW+x]=sum/n;
                }
            return blurred;
        }

        // Zero mean and unit variance so the dot product is a normalized correlation.
        private static float[] ZScore(float[] source)
        {
            float mean=0;
            for(int i=0;i<source.Length;i++) mean+=source[i];
            mean/=source.Length;
            float variance=0;
            for(int i=0;i<source.Length;i++){ float d=source[i]-mean; variance+=d*d; }
            float sd=(float)Math.Sqrt(variance/source.Length);
            if(sd<1e-6f) sd=1f;
            float[] output=new float[source.Length];
            for(int i=0;i<source.Length;i++) output[i]=(source[i]-mean)/sd;
            return output;
        }

        private static sbyte[] Template(int digit)
        {
            if(templates==null)
            {
                templates=new sbyte[10][];
                for(int i=0;i<10;i++)
                {
                    byte[] raw=Convert.FromBase64String(Packed[i]);
                    sbyte[] values=new sbyte[raw.Length];
                    for(int k=0;k<raw.Length;k++) values[k]=unchecked((sbyte)raw[k]);
                    templates[i]=values;
                }
            }
            return templates[digit];
        }

        private static float Score(float[] glyph,int digit)
        {
            sbyte[] t=Template(digit);
            float sum=0;
            for(int i=0;i<t.Length;i++) sum+=glyph[i]*t[i];
            return sum/(t.Length*30f);
        }

        // Scores every digit at its best small offset (-1..1 px) so a one pixel
        // shift in segmentation does not make a correct glyph look like another.
        private static int Classify(float[] gold,int stride,int left,int top,int sw,int sh,float peak)
        {
            float[] mask=new float[sw*sh];
            float scale=peak>26f ? 1f/(peak-25f) : 0f;
            for(int y=0;y<sh;y++)
                for(int x=0;x<sw;x++)
                {
                    float v=(gold[(top+y)*stride+left+x]-25f)*scale;
                    mask[y*sw+x]=v<0 ? 0 : v>1 ? 1 : v;
                }
            float[] blurred=Blurred(mask,sw,sh);
            float[] scores=new float[10];
            for(int d=0;d<10;d++) scores[d]=-2f;
            float[] shifted=new float[GridW*GridH];
            for(int dy=-1;dy<=1;dy++)
                for(int dx=-1;dx<=1;dx++)
                {
                    for(int y=0;y<GridH;y++)
                        for(int x=0;x<GridW;x++)
                        {
                            int sx=x-dx, sy=y-dy;
                            shifted[y*GridW+x]=(sx>=0 && sx<GridW && sy>=0 && sy<GridH)
                                ? blurred[sy*GridW+sx] : 0f;
                        }
                    float[] glyph=ZScore(shifted);
                    for(int d=0;d<10;d++)
                    {
                        float s=Score(glyph,d);
                        if(s>scores[d]) scores[d]=s;
                    }
                }
            int best=-1;
            float first=-2, second=-2;
            for(int d=0;d<10;d++)
            {
                float s=scores[d];
                if(s>first){ second=first; first=s; best=d; }
                else if(s>second) second=s;
            }
            return first>=MinScore && first-second>=MinMargin ? best : -1;
        }

        // The area is expected to contain only the 米米号 row. Returns the digits
        // or null when the row is missing, cut off, noisy or uncertain.
        internal static string Read(Bitmap frame,Rectangle area)
        {
            Rectangle box=Rectangle.Intersect(area,new Rectangle(Point.Empty,frame.Size));
            if(box.Width<8 || box.Height<6) return null;
            int w=box.Width, h=box.Height;
            float[] gold=new float[w*h];
            PixelFormat format=frame.PixelFormat;
            if(Image.GetPixelFormatSize(format)!=32) format=PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(box,ImageLockMode.ReadOnly,format);
            try
            {
                for(int y=0;y<h;y++)
                {
                    byte* row=(byte*)data.Scan0+y*data.Stride;
                    for(int x=0;x<w;x++)
                    {
                        byte* p=row+x*4;
                        float v=(p[2]+p[1])*.5f-p[0];
                        gold[y*w+x]=v<=0 ? 0 : v>255 ? 255 : v;
                    }
                }
            }
            finally { frame.UnlockBits(data); }
            int top=-1, bottom=-1;
            for(int y=0;y<h;y++)
            {
                for(int x=0;x<w;x++)
                    if(gold[y*w+x]>Cut){ top=y; break; }
                if(top>=0) break;
            }
            if(top<0) return null;
            for(int y=h-1;y>=top;y--)
            {
                for(int x=0;x<w;x++)
                    if(gold[y*w+x]>Cut){ bottom=y; break; }
                if(bottom>=0) break;
            }
            int height=bottom-top+1;
            if(height<5) return null;
            var digits=new StringBuilder();
            int start=-1;
            for(int x=0;x<=w;x++)
            {
                bool ink=false;
                if(x<w)
                    for(int y=top;y<=bottom;y++)
                        if(gold[y*w+x]>Cut){ ink=true; break; }
                if(ink && start<0) start=x;
                else if(!ink && start>=0)
                {
                    int sw=x-start;
                    if(sw>=2)
                    {
                        // Two touching digits cannot be split reliably.
                        if(sw>height*1.05f) return null;
                        int gtop=-1, gbottom=-1;
                        float peak=0;
                        for(int y=top;y<=bottom;y++)
                            for(int gx=start;gx<x;gx++)
                            {
                                float v=gold[y*w+gx];
                                if(v>Cut){ if(gtop<0) gtop=y; gbottom=y; }
                                if(v>peak) peak=v;
                            }
                        if(gtop>=0 && gbottom-gtop+1>=height*.55f && peak>26f)
                        {
                            int digit=Classify(gold,w,start,gtop,sw,gbottom-gtop+1,peak);
                            if(digit<0) return null;
                            digits.Append((char)('0'+digit));
                            if(digits.Length>MaxDigits) return null;
                        }
                    }
                    start=-1;
                }
            }
            return digits.Length>=MinDigits ? digits.ToString() : null;
        }
    }
}
