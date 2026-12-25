using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SeerPin
{
    internal sealed partial class PinForm
    {
        int hover=-1;
        const int Header=46, Gap=5, Pad=11;
        static readonly Color ActiveColor=Color.FromArgb(82,236,175);
        static readonly Color SeenColor=Color.FromArgb(116,184,255);
        static readonly Color DeadColor=Color.FromArgb(255,123,130);
        int CardHeight {get {return (int)Math.Round(WidthPerCard*158/128.0);}}
        Rectangle Tile(int i)
        {
            return new Rectangle(Pad+(i%4)*(WidthPerCard+Gap), Header+(i/4)*(CardHeight+Gap),
                WidthPerCard,CardHeight);
        }
        private Rectangle ActionArea(int i)
        {
            int w=ClientSize.Width;
            if(i<=14) return new Rectangle(w-102+32*(i-12),7,32,32);
            if(i<=16) return new Rectangle(13+(i-15)*((w-32)/2+6),106,(w-32)/2,34);
            return new Rectangle(13+(i-17)*((w-32)/2+6),145,(w-32)/2,30);
        }
        int Hit(Point pt)
        {
            for(int i=12;i<=(board==null?18:14);i++)
                if(ActionArea(i).Contains(pt))return i;
            if(board!=null)
                for(int i=0;i<12;i++)
                    if(Tile(i).Contains(pt) && board.Cards[i].Present && !board.Cards[i].Banned)return i;
            return -1;
        }
        void ResizeCards(int amount)
        {
            profile.CardWidth=Math.Min(130,Math.Max(58,profile.CardWidth+amount));
            PanelSize();
            if(placed)Save();
        }
        void PanelSize()
        {
            int w=WidthPerCard*4+Gap*3+2*Pad;
            int h=board==null?183:Tile(11).Bottom+42;
            ClientSize=new Size(w,h);
            using(var path=Theme.Path(new Rectangle(0,0,w,h),15))
            {
                Region old=Region;
                Region=new Region(path);
                if(old!=null)old.Dispose();
            }
            ClampLocation();
            Invalidate();
        }
        void PlaceNear(Rectangle client)
        {
            Rectangle area=Screen.FromRectangle(client).WorkingArea;
            int x=client.Right+10;
            if(x+Width>area.Right)x=client.Left-Width-10;
            if(x<area.Left)x=area.Left+12;
            Location=new Point(x,Math.Max(area.Top+8,client.Top+(client.Height-Height)/2));
            ClampLocation();
            placed=true;
        }
        void ClampLocation()
        {
            Rectangle area=Screen.FromRectangle(Bounds).WorkingArea;
            Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int cur=Hit(e.Location);
            if(hover!=cur){hover=cur; Invalidate();}
            Cursor=hover>=0 ? Cursors.Hand : Cursors.SizeAll;
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            hover=-1; Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ResizeCards(Math.Sign(e.Delta)*6);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int hit=Hit(e.Location);
            if(e.Button==MouseButtons.Right || hit==13)
            {
                menu.Show(this,e.Location); return;
            }
            if(e.Button!=MouseButtons.Left)return;
            if(hit<0)
            {
                ReleaseCapture();
                SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
                placed=true; ClampLocation(); Save(); return;
            }
            if(hit<12)
            {
                tracker.Toggle(hit); until=0; Invalidate(); return;
            }
            switch(hit)
            {
                case 12: TogglePause(); break;
                case 14: Close(); break;
                case 15: Queue(Request.Capture); break;
                case 16: Import(false); break;
                case 17: Queue(Request.SetBattle); break;
                case 18: Demo(); break;
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g=e.Graphics;
            int w=ClientSize.Width, h=ClientSize.Height;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            using(Pen outline=new Pen(Theme.Border,2))
            using(GraphicsPath shape=Theme.Path(new Rectangle(0,0,w-1,h-1),15)) g.DrawPath(outline,shape);
            for(int i=0;i<4;i++)
                Theme.Round(g,new Rectangle(15+10*(i%2),14+10*(i/2),8,8),i==3?Color.FromArgb(80,121,187):Theme.Accent,2);
            Theme.Text(g,"对方阵容",new Rectangle(43,5,72,35),Theme.Light,16,true);
            if(board!=null)
            {
                // Candidate cards are not necessarily members of the actual team.
                // Keep the count of confirmed participants visible at minimum width.
                int end=ActionArea(12).Left;
                int left=116;
                if(end-left>=108)
                {
                    string label=passThrough?"穿透":demo?"示例":paused?"暂停":"候选 "+board.Total;
                    Theme.Text(g,label,new Rectangle(left,9,53,27),paused || passThrough?Theme.Gold:Theme.Sub,12);
                    left+=56;
                }
                int badge=Math.Min(63,end-left-2);
                Theme.Round(g,new Rectangle(left,12,badge,22),Color.FromArgb(28,49,75),6);
                Theme.Text(g,"登场 "+tracker.SeenCount,new Rectangle(left,12,badge,22),SeenColor,12,true,true);
            }
            DrawActions(g);
            bool notifying=until>Now;
            string message=notifying?notice:demo?(w<315?"示例  ·  点 ▶ 返回":"示例  ·  点 ▶ 返回自动识别"):paused?"已暂停":status;
            if(!notifying && passThrough && w<326) message="穿透  ·  Ctrl+Alt+L";
            Color indicator=paused?Theme.Gold:mode.Length==0?Theme.Sub:Theme.Accent;
            if(board==null)
            {
                Theme.Round(g,new Rectangle(13,46,8,8),indicator,4);
                Theme.Text(g,message,new Rectangle(29,39,w-44,24),Theme.Light,14,true);
                Theme.Text(g,passThrough?"Ctrl+Alt+L 关闭鼠标穿透":paused?"点右上角播放键继续":"进入 BP 后自动钉住右侧 12 格",new Rectangle(13,65,w-24,25),Theme.Sub,13);
                Theme.Round(g,ActionArea(15),hover==15?Color.FromArgb(146,250,220):Theme.Accent,8);
                Theme.Round(g,ActionArea(16),hover==16?Theme.Border:Theme.Panel,8);
                Theme.Text(g,"立即截取 BP",ActionArea(15),Theme.Base,14,true,true);
                Theme.Text(g,"导入截图",ActionArea(16),Theme.Light,14,true,true);
                Theme.Text(g,"战斗校准",ActionArea(17),hover==17?Theme.Accent:Theme.Sub,13,false,true);
                Theme.Text(g,"查看示例",ActionArea(18),hover==18?Theme.Accent:Theme.Sub,13,false,true);
                return;
            }
            for(int i=0;i<12;i++) PaintCard(g,i);
            Theme.Round(g,new Rectangle(13,h-25,8,8),indicator,4);
            int stats=notifying?0:106;
            Theme.Text(g,message,new Rectangle(28,h-38,w-39-stats,34),Theme.Sub,12);
            if(stats>0)
            {
                Theme.Text(g,"禁用 "+board.Bans,new Rectangle(w-117,h-38,51,34),Theme.Light,12,true,true);
                Theme.Text(g,"阵亡 "+tracker.Count,new Rectangle(w-62,h-38,51,34),tracker.Count>0?DeadColor:Theme.Light,12,true,true);
            }
        }
        void DrawActions(Graphics g)
        {
            for(int i=12;i<=14;i++)
            {
                Rectangle area=ActionArea(i);
                if(hover==i)Theme.Round(g,area,i==14?Color.FromArgb(133,55,65):Theme.Border,7);
                int x=area.X+16,y=area.Y+16;
                using(var p=new Pen(hover==i?Theme.Light:Theme.Sub,1.8f))
                using(var b=new SolidBrush(hover==i?Theme.Light:Theme.Sub))
                {
                    p.StartCap=p.EndCap=LineCap.Round;
                    if(i==14)
                    {
                        g.DrawLine(p,x-5,y-5,x+5,y+5);
                        g.DrawLine(p,x+5,y-5,x-5,y+5);
                    }
                    else if(i==13)
                    {
                        for(int j=-1;j<=1;j++)g.FillEllipse(b,x+6*j-1.7f,y-1.7f,3.4f,3.4f);
                    }
                    else if(paused)
                        g.FillPolygon(b,new Point[]{new Point(x-4,y-7),new Point(x+6,y),new Point(x-4,y+7)});
                    else
                    {
                        p.Width=2.8f;
                        g.DrawLine(p,x-3,y-5,x-3,y+5);g.DrawLine(p,x+3,y-5,x+3,y+5);
                    }
                }
            }
        }
        void PaintCard(Graphics g,int i)
        {
            Rectangle box=Tile(i);
            var c=board.Cards[i];
            if(!c.Present)
            {
                Theme.Round(g,box,Theme.Panel,6);
                Theme.Text(g,"—",box,Theme.Border,18,false,true);
                return;
            }
            bool dead=!c.Banned && tracker.Dead[i];
            bool active=!c.Banned && i==tracker.Current && !dead;
            int count=tracker.Appearances[i];
            bool seen=!c.Banned && count>0 && !dead;
            Color accent=active?ActiveColor:SeenColor;
            using (var path=Theme.Path(box,6))
            {
                GraphicsState state=g.Save(); g.SetClip(path);
                g.DrawImage(dead?c.Gray:c.Photo,box);
                if(dead)
                {
                    int band=Math.Min(22,box.Height/4);
                    int y=box.Y+(int)(box.Height*.77)-band;
                    using(Brush b=new SolidBrush(Color.FromArgb(221,22,26,34)))
                        g.FillRectangle(b,box.X,y,box.Width,band);
                    int x=box.X+box.Width/2-14, mid=y+band/2;
                    using(var p=new Pen(DeadColor,2.3f))
                    {
                        p.StartCap=p.EndCap=LineCap.Round;
                        g.DrawLine(p,x-4,mid-4,x+4,mid+4);
                        g.DrawLine(p,x-4,mid+4,x+4,mid-4);
                    }
                    Theme.Text(g,"阵亡",new Rectangle(x+7,y,29,band),Theme.Light,12,true,true);
                }
                else if(active || seen)
                {
                    string label=active?"出战":count+" 次";
                    int width=active?34:count<10?30:count<100?37:44;
                    int height=box.Width<70?17:19;
                    Theme.Round(g,new Rectangle(box.X-2,box.Y-2,width+2,height+2),accent,5);
                    Theme.Text(g,label,new Rectangle(box.X,box.Y,width,height),Theme.Base,12,false,true);
                }
                g.Restore(state);
                if(hover==i || active || seen)
                    using(Pen p=new Pen(hover==i?Theme.Light:accent,active?2.7f:2f))g.DrawPath(p,path);
            }
        }
    }
}
