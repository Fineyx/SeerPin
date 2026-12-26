using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    // Counts the opponent's surviving pets from the six flame icons on the right
    // of the turn counter ("第 N 回合"). Located automatically from screen
    // geometry; requires no manual framing. Returns -1 when the row is absent.
    internal static unsafe class TurnIcons
    {
        // Measured on 1600x939: right group centres x=862.2 + k*20.84 (y core 125..140).
        private const double BaseInner=62.2, BasePitch=20.84, BaseY=131.0, BaseH=939.0;

        // Lit-pixel counts shrink with the square of the render scale. Keep the
        // gate proportional so a small game window with fewer surviving icons
        // is still recognised.
        private static double Gate(double scale)
        {
            return Math.Max(30,85*scale*scale);
        }

        private static int Glow(byte* px)
        {
            int b=px[0], g=px[1], r=px[2];
            // Ice-blue glow of lit icons (grey or dimmed icons lose this).
            return b>=160 && r>=120 && b-r>=14 ? 1 : 0;
        }

        private static int IconGlow(byte* data,int stride,int width,int height,int cx,int cy,double scale)
        {
            int halfW=Math.Max(3,(int)Math.Round(8.5*scale)), halfH=Math.Max(5,(int)Math.Round(13*scale));
            int x0=Math.Max(0,cx-halfW), x1=Math.Min(width-1,cx+halfW);
            int y0=Math.Max(0,cy-halfH), y1=Math.Min(height-1,cy+halfH);
            int count=0;
            // Stride 1 on x, 2 on y keeps sampling cheap and representative.
            for(int y=y0;y<=y1;y+=2)
            {
                byte* row=data+y*stride;
                for(int x=x0;x<=x1;x++) if(Glow(row+x*4)!=0) count++;
            }
            return count*2;
        }

        private static int LatticeScore(byte* data,int stride,int width,int height,
            double inner,double pitch,double cy,double scale,bool right)
        {
            int sum=0;
            double cx=width*0.5;
            for(int k=0;k<6;k++)
            {
                double x=cx+(inner+k*pitch)*(right?1:-1);
                sum+=IconGlow(data,stride,width,height,(int)Math.Round(x),(int)Math.Round(cy),scale);
            }
            return sum;
        }

        private static int cacheW, cacheH, cacheY, cacheScore;
        private static double cacheInner, cachePitch;

        internal static bool Locate(Bitmap frame,out Rectangle[] icons)
        {
            icons=new Rectangle[0];
            if(frame==null || frame.Width<480 || frame.Height<240) return false;
            PixelFormat format=Image.GetPixelFormatSize(frame.PixelFormat)==32 ? frame.PixelFormat : PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(new Rectangle(0,0,frame.Width,frame.Height),ImageLockMode.ReadOnly,format);
            try
            {
                return Locate((byte*)data.Scan0,data.Stride,frame.Width,frame.Height,out icons);
            }
            finally { frame.UnlockBits(data); }
        }

        private static bool Locate(byte* ptr,int stride,int w,int h,out Rectangle[] icons)
        {
            icons=new Rectangle[0];
            if(w<480 || h<240) return false;
            double scale=h/BaseH;
            if(cacheW==w && cacheH==h)
            {
                int score=LatticeScore(ptr,stride,w,h,cacheInner,cachePitch,cacheY,scale,true);
                if(score>0 && score*4>=cacheScore*3)
                {
                    int glow;
                    Rectangle[] cached=IconsAt(ptr,stride,w,h,cacheInner,cachePitch,cacheY,out glow);
                    if(glow>=Gate(scale)) { icons=cached; return true; }
                }
            }
            int baseY=(int)Math.Round(BaseY*scale);
            double basePitch=BasePitch*scale, baseInner=BaseInner*scale;
            int bestY=baseY, bestScore=0;
            double bestInner=baseInner, bestPitch=basePitch;
            // Coarse vertical band around the turn-counter icons (handles title bars / offsets).
            int yStart=Math.Max(10,(int)Math.Round(BaseY*0.45*scale)), yEnd=Math.Min(h-12,(int)Math.Round(BaseY*1.70*scale));
            for(int y=yStart;y<=yEnd;y+=3)
            {
                for(int io=-3;io<=3;io++)
                {
                    double inner=baseInner+io*2.0*scale;
                    int sc=LatticeScore(ptr,stride,w,h,inner,basePitch,y,scale,true);
                    if(sc>bestScore) { bestScore=sc; bestY=y; bestInner=inner; }
                }
            }
            // Refine pitch and inner offset around the coarse winner.
            double coarseInner=bestInner; int coarseY=bestY;
            for(int y=coarseY-3;y<=coarseY+3;y++)
            {
                for(int io=-3;io<=3;io++)
                {
                    double inner=coarseInner+io*0.8*scale;
                    for(int pi=-3;pi<=3;pi++)
                    {
                        double pitch=basePitch*(1.0+pi*0.02);
                        int sc=LatticeScore(ptr,stride,w,h,inner,pitch,y,scale,true);
                        if(sc>bestScore) { bestScore=sc; bestY=y; bestInner=inner; bestPitch=pitch; }
                    }
                }
            }
            int maxGlow;
            Rectangle[] found=IconsAt(ptr,stride,w,h,bestInner,bestPitch,bestY,out maxGlow);
            if(maxGlow<Gate(scale)) return false;
            cacheW=w; cacheH=h; cacheY=bestY; cacheScore=bestScore;
            cacheInner=bestInner; cachePitch=bestPitch;
            icons=found;
            return true;
        }

        private static Rectangle[] IconsAt(byte* data,int stride,int width,int height,
            double inner,double pitch,int cy,out int maxGlow)
        {
            var found=new Rectangle[6];
            double cx=width*0.5;
            double foundScale=pitch/BasePitch;
            maxGlow=0;
            for(int k=0;k<6;k++)
            {
                int nominalX=(int)Math.Round(cx+inner+k*pitch);
                int bestX=nominalX, bestLocal=-1;
                for(int dx=-3;dx<=3;dx++)
                {
                    int g=IconGlow(data,stride,width,height,nominalX+dx,cy,foundScale);
                    if(g>bestLocal) { bestLocal=g; bestX=nominalX+dx; }
                }
                if(bestLocal>maxGlow) maxGlow=bestLocal;
                int half=(int)Math.Max(6,Math.Round(9.5*foundScale)), vhalf=(int)Math.Max(8,Math.Round(14*foundScale));
                found[k]=new Rectangle(bestX-half,cy-vhalf,half*2,vhalf*2);
            }
            return found;
        }

        // Returns remaining opponent pets (1..6), or -1 when not on battle HUD.
        internal static int ReadCount(Bitmap frame)
        {
            Rectangle[] icons;
            if(frame==null || frame.Width<480 || frame.Height<240) return -1;
            PixelFormat format=Image.GetPixelFormatSize(frame.PixelFormat)==32 ? frame.PixelFormat : PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(new Rectangle(0,0,frame.Width,frame.Height),ImageLockMode.ReadOnly,format);
            try
            {
                byte* ptr=(byte*)data.Scan0;
                if(!Locate(ptr,data.Stride,frame.Width,frame.Height,out icons)) return -1;
                return Count(ptr,data.Stride,frame.Width,frame.Height,icons,frame.Height/BaseH);
            }
            finally { frame.UnlockBits(data); }
        }

        internal static int CountFromIcons(Bitmap frame,Rectangle[] icons)
        {
            if(frame==null || icons==null || icons.Length!=6) return -1;
            PixelFormat format=Image.GetPixelFormatSize(frame.PixelFormat)==32 ? frame.PixelFormat : PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(new Rectangle(0,0,frame.Width,frame.Height),ImageLockMode.ReadOnly,format);
            try
            {
                return Count((byte*)data.Scan0,data.Stride,frame.Width,frame.Height,icons,frame.Height/BaseH);
            }
            finally { frame.UnlockBits(data); }
        }

        private static int Count(byte* ptr,int stride,int width,int height,Rectangle[] icons,double scale)
        {
            var scores=new int[6];
            for(int k=0;k<6;k++)
                scores[k]=IconGlow(ptr,stride,width,height,icons[k].X+icons[k].Width/2,icons[k].Y+icons[k].Height/2,scale);
            // Self-normalising against the brightest icon (always the on-field icon).
            // Works whether 1 or all 6 pets remain; cap keeps an over-bright artefact harmless.
            int reference=0;
            for(int k=0;k<6;k++) if(scores[k]>reference) reference=scores[k];
            if(reference<Gate(scale)) return -1;
            double threshold=Math.Max(26*scale*scale,Math.Min(62*scale*scale,reference*0.46));
            int alive=0;
            for(int k=0;k<6;k++)
                if(scores[k]>=threshold) alive++;
            // The last pet at 1 HP or a KO animation can briefly dim an icon, but
            // a zero alive count on a visible battle bar is almost certainly UI fade.
            return alive==0 ? -1 : alive;
        }
    }
}
