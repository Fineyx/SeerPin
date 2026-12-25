using System;
using System.Drawing;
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
            }
        }
    }
}
