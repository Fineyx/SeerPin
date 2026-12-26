using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Xml.Serialization;

namespace SeerPin
{
    public struct RegionBox
    {
        public double X, Y, W, H;
        public RegionBox(Rectangle r, Size frame)
        {
            X = r.X / (double)frame.Width;
            Y = r.Y / (double)frame.Height;
            W = r.Width / (double)frame.Width;
            H = r.Height / (double)frame.Height;
        }
        public bool Valid { get { return W > 0 && H > 0 && W <= 1.1 && H <= 1.1 && X >= -.1 && Y >= -.1 && X+W <= 1.1 && Y+H <= 1.1; } }
        public Rectangle Fit(Size frame)
        {
            return Rectangle.Round(new RectangleF((float)(frame.Width*X), (float)(frame.Height*Y),
                (float)(frame.Width*W), (float)(frame.Height*H)));
        }
    }

    public sealed class Profile
    {
        public RegionBox Grid, Marker, Face, Hp;
        public byte[] MarkPixels;
        public RegionBox Team;
        public byte[] TeamBaseline;
        public bool HasTeam { get { return Team.Valid && TeamBaseline!=null && TeamBaseline.Length>0; } }
        public RegionBox InfoName, InfoId;
        public bool HasInfo { get { return InfoName.Valid && InfoId.Valid; } }
        public bool ForceScreen;
        public bool FollowGame;
        public int CardWidth = 78;
        public int OpacityPercent = 100;
        public int Left = int.MinValue, Top;
        public bool HasMarker { get { return Grid.Valid && Marker.Valid && MarkPixels != null && MarkPixels.Length == 24*18*3; } }
        public bool CustomBattle { get { return Face.Valid && Hp.Valid; } }

        public static readonly string PathName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SeerPin", "profile.xml");
        public static Profile Load()
        {
            try { return LoadFrom(PathName); }
            catch { return new Profile(); }
        }
        public static Profile LoadFrom(string path)
        {
            using (FileStream f = File.OpenRead(path))
            {
                Profile p = (Profile)new XmlSerializer(typeof(Profile)).Deserialize(f);
                p.CardWidth = Math.Max(58, Math.Min(130, p.CardWidth));
                p.OpacityPercent = Math.Max(55, Math.Min(100, p.OpacityPercent));
                return p;
            }
        }
        public void Save() { SaveTo(PathName); }
        public void SaveTo(string path)
        {
            string folder = Path.GetDirectoryName(path);
            if (!String.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            string temp = path + ".new";
            using (FileStream f = File.Create(temp)) new XmlSerializer(typeof(Profile)).Serialize(f,this);
            if (File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
        public Profile Copy() { return (Profile)MemberwiseClone(); }

        public static byte[] Signature(Bitmap frame, Rectangle patch)
        {
            var bytes = new byte[24*18*3];
            using (Bitmap pic = Images.Slice(frame, patch, 24,18))
            {
                int k=0;
                for (int y=0;y<18;++y) for (int x=0;x<24;++x)
                {
                    Color c=pic.GetPixel(x,y);
                    bytes[k++]=c.R; bytes[k++]=c.G; bytes[k++]=c.B;
                }
            }
            return bytes;
        }

        public Rectangle Locate(Bitmap frame)
        {
            if (!HasMarker) return BpFinder.Find(frame);
            byte[] sample = Signature(frame,Marker.Fit(frame.Size));
            int diff=0;
            for (int i=0;i<sample.Length;++i) diff += Math.Abs(sample[i]-MarkPixels[i]);
            if (diff < sample.Length * 22) return Grid.Fit(frame.Size);
            return BpFinder.Find(frame);
        }
    }

    internal static class Images
    {
        internal static Bitmap Slice(Bitmap src, Rectangle area, int width, int height)
        {
            var pic = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(pic))
            using (var opt = new ImageAttributes())
            {
                g.Clear(Color.FromArgb(17,23,45));
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                opt.SetWrapMode(WrapMode.TileFlipXY);
                // Draw only the visible portion for partially cropped edge cells.
                Rectangle visible=Rectangle.Intersect(area, new Rectangle(Point.Empty,src.Size));
                if (visible.Width>0 && visible.Height>0)
                {
                    var target=Rectangle.Round(new RectangleF((visible.Left-area.Left)*width/(float)area.Width,
                        (visible.Top-area.Top)*height/(float)area.Height,visible.Width*width/(float)area.Width,visible.Height*height/(float)area.Height));
                    g.DrawImage(src,target,visible.X,visible.Y,visible.Width,visible.Height, GraphicsUnit.Pixel,opt);
                }
            }
            return pic;
        }
        internal static unsafe void BpFingerprints(Bitmap frame, Rectangle grid, Profile p,
            out ulong board, out ulong info)
        {
            board=0; info=0;
            Rectangle bounds=new Rectangle(Point.Empty,frame.Size);
            Rectangle name=Rectangle.Intersect(OpponentInfo.NameBox(p,grid,frame.Size),bounds);
            Rectangle id=Rectangle.Intersect(OpponentInfo.IdBox(p,grid,frame.Size),bounds);
            Rectangle area=Rectangle.Intersect(grid,bounds);
            area=Rectangle.Union(area,name);
            area=Rectangle.Union(area,id);
            if(area.Width<=0 || area.Height<=0) return;
            PixelFormat format=Image.GetPixelFormatSize(frame.PixelFormat)==32 ? frame.PixelFormat : PixelFormat.Format32bppRgb;
            BitmapData data=frame.LockBits(area,ImageLockMode.ReadOnly,format);
            try
            {
                ulong bh=14695981039346656037UL, ih=bh;
                Rectangle card=Rectangle.Intersect(grid,bounds);
                bh=Mix(bh,card.X); bh=Mix(bh,card.Y); bh=Mix(bh,card.Width); bh=Mix(bh,card.Height);
                bh=HashArea(bh,data,area,card,8);
                ih=Mix(ih,name.X); ih=Mix(ih,name.Y); ih=Mix(ih,name.Width); ih=Mix(ih,name.Height);
                ih=Mix(ih,id.X); ih=Mix(ih,id.Y); ih=Mix(ih,id.Width); ih=Mix(ih,id.Height);
                ih=HashArea(ih,data,area,name,4);
                ih=HashArea(ih,data,area,id,4);
                board=bh; info=ih;
            }
            finally { frame.UnlockBits(data); }
        }
        private static ulong Mix(ulong hash, int value)
        {
            return unchecked((hash ^ (uint)value) * 1099511628211UL);
        }
        private static unsafe ulong HashArea(ulong hash, BitmapData data, Rectangle lockArea, Rectangle area, int step)
        {
            area=Rectangle.Intersect(area,lockArea);
            if(area.Width<=0 || area.Height<=0) return hash;
            for(int y=area.Top;y<area.Bottom;y+=step)
            {
                byte* row=(byte*)data.Scan0+(y-lockArea.Top)*data.Stride;
                for(int x=area.Left;x<area.Right;x+=step)
                {
                    byte* pixel=row+(x-lockArea.Left)*4;
                    hash=Mix(hash,pixel[0]); hash=Mix(hash,pixel[1]); hash=Mix(hash,pixel[2]);
                }
            }
            return hash;
        }
        internal static Bitmap Gray(Bitmap src)
        {
            var pic = new Bitmap(src.Width, src.Height);
            using (Graphics g=Graphics.FromImage(pic))
            using (ImageAttributes attrs=new ImageAttributes())
            {
                var matrix = new ColorMatrix(new float[][] {
                    new float[]{.17f,.17f,.17f,0,0}, new float[]{.36f,.36f,.36f,0,0},
                    new float[]{.07f,.07f,.07f,0,0}, new float[]{0,0,0,1,0},new float[]{.035f,.035f,.035f,0,1} });
                attrs.SetColorMatrix(matrix);
                g.DrawImage(src,new Rectangle(Point.Empty,pic.Size),0,0,src.Width,src.Height,GraphicsUnit.Pixel,attrs);
            }
            return pic;
        }
        internal static Rectangle Cell(Rectangle grid,int i,float l,float t,float w,float h)
        {
            return Rectangle.Round(new RectangleF(grid.X+(i%4+l)*grid.Width/4f,grid.Y+(i/4+t)*grid.Height/3f,
                w*grid.Width/4f,h*grid.Height/3f));
        }
        internal static Rectangle Card(Rectangle grid, int i) { return Cell(grid,i,.068f,.04f,.864f,.914f); }
        internal static Rectangle Face(Rectangle grid, int i) { return Cell(grid,i,.09f,.058f,.82f,.704f); }
        internal static Rectangle ExpandGrid(Rectangle cards)
        {
            float w=cards.Width/3.864f,h=cards.Height/2.914f;
            return Rectangle.Round(new RectangleF(cards.X-.068f*w,cards.Y-.04f*h,w*4,h*3));
        }
    }

    internal sealed class Card : IDisposable
    {
        internal readonly Bitmap Photo, Gray;
        internal readonly bool Banned, Present;
        internal readonly FacePrint Print;
        internal Card(Bitmap frame, Rectangle grid,int i)
        {
            Photo=Images.Slice(frame,Images.Card(grid,i),128,158);
            Gray=Images.Gray(Photo);
            using (var face=Images.Slice(frame,Images.Face(grid,i),FacePrint.Size,FacePrint.Size))
                Print=FacePrint.Create(face);
            // The red 禁用 tag is on a darkened portrait. Red artwork alone is insufficient.
            int red=0,white=0,dim=0;
            for (int y=99;y<122;y+=2)
                for (int x=73;x<122;x+=2)
                {
                    Color c=Photo.GetPixel(x,y);
                    if(c.R>142 && c.G<115 && c.B<105 && c.R>c.G*1.65) ++red;
                    if(c.R>191 && c.G>165 && c.B>160) ++white;
                }
            for (int y=10;y<95;y+=4) for(int x=8;x<120;x+=4)
            {
                Color c=Photo.GetPixel(x,y);
                if(Math.Max(c.R,Math.Max(c.G,c.B))<125) ++dim;
            }
            Banned=red>86 && white>8 && dim>490;
            Present=Banned || Print.Contrast>18;
        }
        public void Dispose() { Photo.Dispose(); Gray.Dispose(); }
    }

    internal sealed class Board : IDisposable
    {
        internal readonly Card[] Cards = new Card[12];
        internal readonly Rectangle Grid;
        internal int Total, Bans, BanMask;
        internal Board(Bitmap frame,Rectangle grid)
        {
            Grid=grid;
            for (int i=0;i<12;i++)
            {
                var card = new Card(frame,grid,i);
                Cards[i]=card;
                if(card.Present) ++Total;
                if(card.Banned) { ++Bans; BanMask|=1<<i; }
            }
        }
        internal bool Similar(Board other)
        {
            if (other==null) return false;
            int similar=0, checkedSlots=0;
            for (int i=0;i<12;i++)
            {
                Card a=Cards[i], b=other.Cards[i];
                if(!a.Present && !b.Present) continue;
                ++checkedSlots;
                if(a.Print.Correlation(b.Print)>.69) ++similar;
            }
            return similar>=Math.Max(3,checkedSlots*2/3);
        }
        public void Dispose() { foreach (var c in Cards) if(c!=null)c.Dispose(); }
    }
}
