using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    // Spatial RGB correlation with the badge corners and border left out.
    // Samples always use BP orientation, even when the HUD art is mirrored.
    internal sealed class FacePrint
    {
        internal const int Size=16;
        private static readonly int[] X,Y;
        private readonly float[] vector;
        internal double Contrast;
        static FacePrint()
        {
            var xs=new System.Collections.Generic.List<int>();
            var ys=new System.Collections.Generic.List<int>();
            for (int y=1;y<Size-1;++y)
                for (int x=1;x<Size-1;++x)
                {
                    if ((x<=4 || x>=Size-5) && (y<=4 || y>=Size-5)) continue;
                    xs.Add(x); ys.Add(y);
                }
            X=xs.ToArray(); Y=ys.ToArray();
        }
        internal FacePrint() { vector=new float[X.Length*3]; }
        internal static FacePrint Create(Bitmap face)
        {
            var f=new FacePrint();
            for(int i=0;i<X.Length;i++)
            {
                Color c=face.GetPixel(X[i],Y[i]);
                f.vector[3*i]=c.R; f.vector[3*i+1]=c.G; f.vector[3*i+2]=c.B;
            }
            f.Normalize();
            return f;
        }

        internal unsafe void Sample(BitmapData data,double cx,double cy,double span,bool mirror)
        {
            double step=span/Size;
            for(int i=0;i<X.Length;i++)
            {
                int x=(int)(cx+(mirror?-1:1)*(X[i]-7.5)*step);
                int y=(int)(cy+(Y[i]-7.5)*step);
                x=Math.Max(0,Math.Min(data.Width-1,x));
                y=Math.Max(0,Math.Min(data.Height-1,y));
                byte* p=(byte*)data.Scan0 + data.Stride*y+x*4;
                vector[3*i]=p[2]; vector[3*i+1]=p[1]; vector[3*i+2]=p[0];
            }
            Normalize();
        }
        private void Normalize()
        {
            double r=0,g=0,b=0;
            for (int i=0;i<vector.Length;i+=3)
            { r+=vector[i]; g+=vector[i+1]; b+=vector[i+2]; }
            r/=X.Length; g/=X.Length; b/=X.Length;
            double energy=0;
            for (int i=0;i<vector.Length;i+=3)
            {
                float a=vector[i]-=(float)r, v=vector[i+1]-=(float)g, c=vector[i+2]-=(float)b;
                energy+=a*a+v*v+c*c;
            }
            Contrast=Math.Sqrt(energy/vector.Length);
            float norm=(float)(1/Math.Sqrt(Math.Max(energy,1)));
            for(int i=0;i<vector.Length;i++)vector[i]*=norm;
        }
        internal double Correlation(FacePrint other)
        {
            float total=0;
            float[] rhs=other.vector;
            for(int i=0;i<vector.Length;++i) total+=vector[i]*rhs[i];
            return total;
        }
    }

    internal struct Match
    {
        internal int Index;
        internal double Best, Margin;
        internal bool Confident { get { return Index>=0 && Best>=.69 && Margin>=.095; } }
    }

    internal static class Matcher
    {
        internal static Match Identify(Bitmap frame,Rectangle area,Board board)
        {
            var result=new Match { Index=-1 };
            if(area.Width<24 || area.Height<24) return result;
            double[] scores = new double[12];
            // Work from a small blurred copy so the scale/offset search is cheap.
            var sample=new FacePrint();
            Rectangle expanded=Rectangle.Inflate(area,area.Width/5,area.Height/5);
            using (Bitmap patch=Images.Slice(frame,expanded,56,56))
            {
                BitmapData data=patch.LockBits(new Rectangle(0,0,56,56),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                try
                {
                    for(int d=0;d<2;d++)
                    for(int width=32;width<=48;width+=4)
                    for(int y=24;y<=32;y+=2)
                    for(int x=24;x<=32;x+=2)
                    {
                        sample.Sample(data,x,y,width,d==1);
                        if(sample.Contrast<15) continue;
                        for(int i=0;i<12;i++)
                        {
                            Card c=board.Cards[i];
                            if(!c.Present || c.Banned)continue;
                            double similarity=c.Print.Correlation(sample);
                            if(similarity>scores[i])scores[i]=similarity;
                        }
                    }
                }
                finally { patch.UnlockBits(data); }
            }
            double second=0;
            for(int i=0;i<12;i++)
            {
                if (scores[i]>result.Best)
                { second=result.Best; result.Best=scores[i]; result.Index=i; }
                else if (scores[i]>second) second=scores[i];
            }
            result.Margin=result.Best-second;
            return result;
        }
    }
}
