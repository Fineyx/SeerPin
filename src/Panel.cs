using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace SeerPin
{
    internal sealed partial class PinForm
    {
        int hover=-1;
        const int Header=46, Gap=5, Pad=11;
        static readonly Color ActiveColor=Color.FromArgb(82,236,175);
        static readonly Color SeenColor=Color.FromArgb(255,196,72);
        static readonly Color DeadColor=Color.FromArgb(255,123,130);
        static readonly Color ReviveColor=Color.FromArgb(191,151,255);
        int CardHeight {get {return (int)Math.Round(WidthPerCard*158/128.0);}}
        int InfoBar { get { return infoName!=null ? 38 : 0; } }
        Rectangle InfoStrip() { return new Rectangle(Pad,Header,ClientSize.Width-2*Pad,32); }
        Rectangle Tile(int i)
        {
            return new Rectangle(Pad+(i%4)*(WidthPerCard+Gap), Header+InfoBar+(i/4)*(CardHeight+Gap),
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
            {
                if(infoName!=null && InfoStrip().Contains(pt)) return 19;
                for(int i=0;i<12;i++)
                    if(Tile(i).Contains(pt) && board.Cards[i].Present && !board.Cards[i].Banned)return i;
            }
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
                if((Control.ModifierKeys & Keys.Shift)!=0)
                {
                    tracker.HintCurrent(hit,Now);
                    Notify("已指定 "+(hit+1)+" 号位为当前出战",2200);
                }
                else { tracker.Toggle(hit); until=0; Invalidate(); }
                return;
            }
            switch(hit)
            {
                case 12: TogglePause(); break;
                case 14: Close(); break;
                case 15: Queue(Request.Capture); break;
                case 16: Import(false); break;
                case 17: Queue(Request.SetBattle); break;
                case 18: Demo(); break;
                case 19: CopyId(); break;
            }
        }
        private void CopyId()
        {
            if(infoDigits.Length==0) { Notify("未识别出米米号，可查看上方小图",2600); return; }
            try
            {
                Clipboard.SetText(infoDigits);
                Notify("已复制米米号  "+infoDigits,2600);
            }
            catch(Exception) { Notify("复制失败，请稍后重试",2600); }
        }
        private string SummaryText()
        {
            var sb=new StringBuilder("SeerPin 对局摘要");
            if(infoDigits.Length>0) sb.AppendLine().Append("米米号: ").Append(infoDigits);
            if(board==null) return sb.ToString();
            sb.AppendLine().Append("候选 ").Append(board.Total)
                .Append(" · 禁用 ").Append(board.Bans)
                .Append(" · 登场 ").Append(tracker.SeenCount)
                .Append(" · 阵亡 ").Append(tracker.Count);
            if(tracker.Remaining>=1) sb.Append(" · 剩余 ").Append(tracker.Remaining);
            for(int i=0;i<12;i++)
            {
                Card c=board.Cards[i];
                if(!c.Present) continue;
                sb.AppendLine().Append(i+1).Append("号: ");
                if(c.Banned) sb.Append("禁用");
                else if(tracker.Dead[i]) sb.Append(tracker.Manual[i]?"阵亡(手动)":"阵亡");
                else if(i==tracker.Current) sb.Append("当前出战");
                else sb.Append("未阵亡");
                if(tracker.Appearances[i]>0) sb.Append(" · 登场").Append(tracker.Appearances[i]).Append("次");
                if(tracker.ReviveCount[i]>0) sb.Append(" · 复活").Append(tracker.ReviveCount[i]).Append("次");
            }
            return sb.ToString();
        }
        private void CopySummary()
        {
            if(board==null && infoDigits.Length==0) { Notify("暂无可复制的对局摘要",2600); return; }
            try { Clipboard.SetText(SummaryText()); Notify("已复制对局摘要",2600); }
            catch(Exception) { Notify("复制失败，请稍后重试",2600); }
        }
        private string DiagnosticsText()
        {
            var sb=new StringBuilder();
            sb.AppendLine("SeerPin "+Application.ProductVersion);
            sb.AppendLine("状态: "+status);
            sb.AppendLine("诊断: "+diagnosis);
            sb.AppendLine("取景: "+(mode.Length>0?mode:"无"));
            Rectangle client=source.ClientBounds;
            sb.AppendLine("游戏区域: "+(client.IsEmpty?"未知":client.ToString()));
            sb.AppendLine("窗口: "+ClientSize.Width+"x"+ClientSize.Height+"  透明度: "+profile.OpacityPercent+"%");
            sb.AppendLine("BP: "+(board==null?"未钉住":"候选 "+board.Total+" / 禁用 "+board.Bans));
            sb.AppendLine("追踪: "+tracker.DebugState+" 剩余="+tracker.Remaining);
            sb.AppendLine("配置: "+Profile.PathName);
            sb.AppendLine("日志: "+(Trace.Enabled?Trace.Path:"未开启（"+Trace.DefaultPath+"）"));
            return sb.ToString();
        }
        private void CopyDiagnostics()
        {
            try { Clipboard.SetText(DiagnosticsText()); Notify("已复制诊断信息",2600); }
            catch(Exception) { Notify("复制失败，请稍后重试",2600); }
        }
        private void ShowDiagnostics()
        {
            MessageBox.Show(this,DiagnosticsText(),"识别诊断",MessageBoxButtons.OK,MessageBoxIcon.Information);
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
            if(infoName!=null) DrawInfo(g);
            bool notifying=until>Now;
            bool remaining=tracker.Remaining>=1;
            string message=notifying?notice:demo?(w<315?"示例  ·  点 ▶ 返回":"示例  ·  点 ▶ 返回自动识别"):paused?"已暂停":status;
            if(!notifying && passThrough && w<326) message="穿透  ·  Ctrl+Alt+L";
            if(!notifying && !demo && !paused && remaining && w<320) message="剩余 "+tracker.Remaining+" · "+message;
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
            int stats=notifying?0:(remaining && w>=320?158:106);
            Theme.Text(g,message,new Rectangle(28,h-38,w-39-stats,34),Theme.Sub,12);
            if(stats>0)
            {
                if(remaining && w>=320)
                {
                    Theme.Text(g,"剩余 "+tracker.Remaining,new Rectangle(w-169,h-38,52,34),Theme.Accent,12,true,true);
                    Theme.Text(g,"禁用 "+board.Bans,new Rectangle(w-116,h-38,52,34),Theme.Light,12,true,true);
                    Theme.Text(g,"阵亡 "+tracker.Count,new Rectangle(w-63,h-38,52,34),tracker.Count>0?DeadColor:Theme.Light,12,true,true);
                }
                else
                {
                    Theme.Text(g,"禁用 "+board.Bans,new Rectangle(w-117,h-38,51,34),Theme.Light,12,true,true);
                    Theme.Text(g,"阵亡 "+tracker.Count,new Rectangle(w-62,h-38,51,34),tracker.Count>0?DeadColor:Theme.Light,12,true,true);
                }
            }
        }
        // The opponent card: the cropped nickname on the left and either the
        // recognized 米米号 or its cropped pixels on the right.
        void DrawInfo(Graphics g)
        {
            Rectangle strip=InfoStrip();
            Theme.Round(g,strip,Theme.Panel,7);
            int x=strip.X+6;
            if(infoName!=null)
            {
                int nh=26, nw=Math.Min(strip.Width/2,infoName.Width*nh/Math.Max(1,infoName.Height));
                var target=new Rectangle(x,strip.Y+(strip.Height-nh)/2,nw,nh);
                using(GraphicsPath clip=Theme.Path(target,4))
                {
                    GraphicsState state=g.Save(); g.SetClip(clip,CombineMode.Intersect);
                    g.DrawImage(infoName,target);
                    g.Restore(state);
                }
                x=target.Right+8;
            }
            int room=strip.Right-x-6;
            if(room<=10) return;
            if(infoDigits.Length>0)
            {
                string label=room<infoDigits.Length*9+44 ? infoDigits : "米米号 "+infoDigits;
                Theme.Text(g,label,new Rectangle(x,strip.Y,room,strip.Height),Theme.Gold,13,true);
            }
            else if(infoId!=null)
            {
                int ih=20, iw=Math.Min(room,infoId.Width*ih/Math.Max(1,infoId.Height));
                g.DrawImage(infoId,new Rectangle(x,strip.Y+(strip.Height-ih)/2,iw,ih));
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
            // Border tiers distinguish appeared cards from untouched candidates:
            // active = thick mint, seen alive = thick gold, appeared then died = coral,
            // dead without recorded appearance = muted red, never appeared = dim thin.
            Color frameColor=Theme.Border; float frameWidth=1.4f;
            if(active) { frameColor=ActiveColor; frameWidth=3.2f; }
            else if(seen) { frameColor=SeenColor; frameWidth=3f; }
            else if(dead)
            {
                frameColor=count>0?DeadColor:Color.FromArgb(148,76,86);
                frameWidth=count>0?2.4f:1.8f;
            }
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
                if(tracker.ReviveCount[i]>0)
                {
                    int r=tracker.ReviveCount[i];
                    int rw=r<10?22:r<100?28:34;
                    int rh=box.Width<70?17:19;
                    Rectangle badge=new Rectangle(box.Right-rw-2,box.Y+2,rw,rh);
                    Theme.Round(g,badge,ReviveColor,5);
                    Theme.Text(g,"复"+r,badge,Theme.Base,11,true,true);
                }
                g.Restore(state);
                using(Pen p=new Pen(hover==i?Theme.Light:frameColor,hover==i?Math.Max(2.2f,frameWidth):frameWidth))
                    g.DrawPath(p,path);
            }
        }
    }
}
