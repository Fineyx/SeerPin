using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Xml.Serialization;

namespace SeerPin
{
    internal static class InfoChecks
    {
        private static readonly Rectangle Grid=new Rectangle(500,200,600,500);

        // Draws a synthetic BP opponent banner in the same layout as the game:
        // nickname on top, golden 米米号 below, everything else left blank.
        private static Bitmap Banner(string name,string id)
        {
            var bmp=new Bitmap(Grid.Right+420,Grid.Bottom+60);
            using(var g=Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(22,28,64));
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
                var p=new Profile();
                var nb=OpponentInfo.NameBox(p,Grid,bmp.Size);
                var ib=OpponentInfo.IdBox(p,Grid,bmp.Size);
                using(var bg=new SolidBrush(Color.FromArgb(52,62,150)))
                    g.FillRectangle(bg,Grid.X+Grid.Width*.365f,Grid.Y-Grid.Height*.270f,Grid.Width*.270f,Grid.Height*.262f);
                using(var nameFont=new Font("Microsoft YaHei",23,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var idFont=new Font("Microsoft YaHei",20,FontStyle.Regular,GraphicsUnit.Pixel))
                using(var white=new SolidBrush(Color.FromArgb(228,232,248)))
                using(var gold=new SolidBrush(Color.FromArgb(250,214,92)))
                using(var center=new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
                {
                    if(name.Length>0) g.DrawString(name,nameFont,white,nb,center);
                    if(id.Length>0) g.DrawString(id,idFont,gold,ib,center);
                }
            }
            return bmp;
        }

        internal static void Run(Action<bool,string> check)
        {
            var p=new Profile();
            using(var bmp=Banner("XX","135792468"))
            using(var changed=new Bitmap(bmp))
            {
                ulong board,info,board2,info2;
                Images.BpFingerprints(bmp,Grid,p,out board,out info);
                Images.BpFingerprints(changed,Grid,p,out board2,out info2);
                check(board!=0 && info!=0 && board==board2 && info==info2,
                    "BP fingerprints stable for identical frame");
                using(var g=Graphics.FromImage(changed))
                using(var ink=new SolidBrush(Color.Magenta))
                {
                    Rectangle card=Images.Card(Grid,0);
                    g.FillRectangle(ink,card.X+20,card.Y+20,24,24);
                    Rectangle nb=OpponentInfo.NameBox(p,Grid,changed.Size);
                    g.FillRectangle(ink,nb.X+2,nb.Y+2,16,16);
                }
                Images.BpFingerprints(changed,Grid,p,out board2,out info2);
                check(board!=board2 && info!=info2,
                    "BP fingerprint detects card and banner changes");
            }
            foreach(string id in new[]{"135792468","864209753","0123456789","24680","11111111"})
            {
                using(var bmp=Banner("XX",id))
                {
                    Bitmap name,idImage; string digits; int sig;
                    OpponentInfo.Capture(bmp,p,Grid,out name,out idImage,out digits,out sig);
                    check(name!=null && idImage!=null && digits==id && sig!=0,
                        "opponent 米米号 "+id+" read "+(digits??"null"));
                    if(name!=null) name.Dispose();
                    if(idImage!=null) idImage.Dispose();
                }
            }
            using(var bmp=Banner("XX",""))
            {
                Bitmap name,idImage; string digits; int sig;
                OpponentInfo.Capture(bmp,p,Grid,out name,out idImage,out digits,out sig);
                check(name!=null && idImage!=null && digits==null,"name without digits keeps the crop");
                check(IdDigits.Read(bmp,OpponentInfo.NameBox(p,Grid,bmp.Size))==null,"white name is not a 米米号");
                if(name!=null) name.Dispose();
                if(idImage!=null) idImage.Dispose();
            }
            using(var bmp=Banner("",""))
            {
                Bitmap name,idImage; string digits; int sig;
                OpponentInfo.Capture(bmp,p,Grid,out name,out idImage,out digits,out sig);
                check(name==null && idImage==null && digits==null && sig==0,"blank banner ignored");
            }
            // A banner shifted on screen is found again through calibrated boxes.
            using(var bmp=Banner("XX","135792468"))
            using(var shifted=new Bitmap(bmp.Width,bmp.Height))
            {
                using(var g=Graphics.FromImage(shifted))
                {
                    g.Clear(Color.FromArgb(22,28,64));
                    g.DrawImageUnscaled(bmp,12,0);
                }
                var moved=new Profile();
                var nb=OpponentInfo.NameBox(p,Grid,shifted.Size); nb.Offset(12,0);
                var ib=OpponentInfo.IdBox(p,Grid,shifted.Size); ib.Offset(12,0);
                moved.InfoName=new RegionBox(nb,shifted.Size);
                moved.InfoId=new RegionBox(ib,shifted.Size);
                Bitmap name,idImage; string digits; int sig;
                OpponentInfo.Capture(shifted,moved,Grid,out name,out idImage,out digits,out sig);
                check(digits=="135792468","calibrated boxes override the default");
                if(name!=null) name.Dispose();
                if(idImage!=null) idImage.Dispose();
                using(var stream=new MemoryStream())
                {
                    var serializer=new XmlSerializer(typeof(Profile));
                    serializer.Serialize(stream,moved);
                    stream.Position=0;
                    var back=(Profile)serializer.Deserialize(stream);
                    check(back.HasInfo && back.InfoId.Fit(shifted.Size)==ib,"info boxes survive profile xml");
                }
            }
        }
    }
}
