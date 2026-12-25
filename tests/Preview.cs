using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace SeerPin
{
    internal sealed partial class PinForm
    {
        private void RenderPreview(string name)
        {
            using (var img=new Bitmap(Width,Height,PixelFormat.Format32bppRgb))
            using (var g=Graphics.FromImage(img))
            {
                g.SetClip(Region,System.Drawing.Drawing2D.CombineMode.Replace);
                g.Clear(Color.Transparent);
                using(Brush b=new SolidBrush(Theme.Base)) g.FillRegion(b,Region);
                using(var evt=new PaintEventArgs(g,ClientRectangle)) OnPaint(evt);
                using(var output=new Bitmap(Width,Height))
                using(var clip=Graphics.FromImage(output))
                {
                    clip.SetClip(Region,System.Drawing.Drawing2D.CombineMode.Replace);
                    clip.DrawImageUnscaled(img,0,0);
                    output.Save(name,ImageFormat.Png);
                }
            }
        }
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            using(var panel=new PinForm())
            using(var img=args.Length==0 ? Sample.Create() : new Bitmap(args[0]))
            {
                panel.profile=new Profile();
                panel.PanelSize();
                panel.mode="窗口取景";
                panel.status="等待进入 BP";
                panel.RenderPreview(@"build\empty.png");
                var grid=BpFinder.Find(img);
                using(var framed=new Bitmap(img))
                {
                    using(var g=Graphics.FromImage(framed))
                    {
                        var p=new Profile();
                        Rectangle nb=OpponentInfo.NameBox(p,grid,framed.Size);
                        Rectangle ib=OpponentInfo.IdBox(p,grid,framed.Size);
                        var plate=new Rectangle(nb.X-12,nb.Y-8,Math.Max(nb.Width,ib.Width)+24,ib.Bottom-nb.Y+16);
                        g.SmoothingMode=SmoothingMode.AntiAlias;
                        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
                        using(var bg=new SolidBrush(Color.FromArgb(52,62,150))) g.FillRectangle(bg,plate);
                        using(var nameFont=new Font("Microsoft YaHei",23,FontStyle.Bold,GraphicsUnit.Pixel))
                        using(var idFont=new Font("Microsoft YaHei",20,FontStyle.Regular,GraphicsUnit.Pixel))
                        using(var white=new SolidBrush(Color.FromArgb(228,232,248)))
                        using(var gold=new SolidBrush(Color.FromArgb(250,214,92)))
                        using(var center=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center })
                        {
                            // Placeholders only: the published preview must not show any real player.
                            g.DrawString("XX",nameFont,white,nb,center);
                            g.DrawString("XXXXXXXX",idFont,gold,ib,center);
                        }
                    }
                    Bitmap infoName,infoId; string digits; int sig;
                    OpponentInfo.Capture(framed,new Profile(),grid,out infoName,out infoId,out digits,out sig);
                    panel.infoName=infoName; panel.infoId=infoId;
                    panel.infoDigits="XXXXXXXX"; panel.infoSig=sig;
                }
                panel.SetBoard(new Board(img,grid),true);
                panel.tracker.Appearances[0]=2;
                panel.tracker.Appearances[4]=1;
                panel.tracker.Appearances[5]=1;
                panel.tracker.Appearances[8]=2;
                panel.tracker.Toggle(4);
                panel.tracker.Current=8;
                panel.status="9 号位 · 第 2 次";
                panel.RenderPreview(@"build\preview.png");
                panel.board.Dispose();
                if(panel.infoName!=null) panel.infoName.Dispose();
                if(panel.infoId!=null) panel.infoId.Dispose();
            }
        }
    }
}
