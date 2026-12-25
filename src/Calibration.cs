using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SeerPin
{
    internal static class Theme
    {
        public static readonly Color Base=Color.FromArgb(16,23,37), Panel=Color.FromArgb(24,34,52),
            Light=Color.FromArgb(237,242,252), Sub=Color.FromArgb(159,177,204), Accent=Color.FromArgb(91,229,203),
            Gold=Color.FromArgb(255,201,117), Border=Color.FromArgb(48,64,87);
        internal static Font Typeface(float pixels, bool bold=false)
        {
            return new Font("Microsoft YaHei UI",pixels,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        }
        internal static void Text(Graphics g,string text, Rectangle rect,Color color,float size,bool bold=false,bool center=false)
        {
            using(var font=Typeface(size,bold))
                TextRenderer.DrawText(g,text,font,rect,color,
                    TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                    (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
        }
        internal static GraphicsPath Path(Rectangle r,int corner)
        {
            int d=corner*2;
            GraphicsPath p=new GraphicsPath();
            p.AddArc(r.Left,r.Top,d,d,180,90); p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        internal static void Round(Graphics g, Rectangle r,Color color,int corner)
        {
            using (var p=Path(r,corner))
            using (Brush b=new SolidBrush(color)) g.FillPath(b,p);
        }
    }

    // The image is frozen. The player can continue the match while marking it.
    internal sealed class Calibration : Form
    {
        readonly Bitmap image;
        readonly bool battle;
        readonly bool pickInfo;
        readonly Board lineup;
        readonly int teamSize;
        byte[] sampleTeam;
        string faceStatus="";
        readonly Rectangle[] boxes=new Rectangle[2];
        int step;
        Rectangle view;
        Point start;
        bool drawing;
        readonly Button confirm, back, cancel;
        internal Profile Result;
        internal Rectangle Grid { get { return Images.ExpandGrid(boxes[0]); } }

        internal Calibration(Bitmap frame,bool isBattle, Profile saved,Board pin,int teamCount=0,bool info=false)
        {
            image=frame;
            battle=isBattle;
            pickInfo=info;
            teamSize=teamCount;
            lineup=pin;
            Result=saved.Copy();
            Text=battle ? "战斗校准  ·  巅峰阵容钉" : "BP 校准  ·  巅峰阵容钉";
            if(teamSize!=0) Text="剩余精灵标记校准  ·  巅峰阵容钉";
            if(pickInfo) Text="对方信息校准  ·  巅峰阵容钉";
            StartPosition=FormStartPosition.CenterScreen;
            MaximizeBox=true;
            TopMost=true; KeyPreview=true;
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true; ResizeRedraw=true;
            BackColor=Theme.Base;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize=new Size(660,425);
            ClientSize=new Size(Math.Min(area.Width-60,Math.Max(900,frame.Width+20)),
                Math.Min(area.Height-80,Math.Max(560,frame.Height+146)));
            confirm=ActionButton("下一步",true);
            back=ActionButton("上一步",false);
            cancel=ActionButton("取消",false);
            confirm.Click+=delegate { Advance(); };
            back.Click+=delegate { step=0; UpdateActions(); };
            cancel.DialogResult=DialogResult.Cancel;
            CancelButton=cancel; AcceptButton=confirm;
            if(pickInfo)
            {
                if(saved.HasInfo)
                {
                    boxes[0]=saved.InfoName.Fit(image.Size);
                    boxes[1]=saved.InfoId.Fit(image.Size);
                }
                else if(pin!=null)
                {
                    boxes[0]=OpponentInfo.NameBox(saved,pin.Grid,image.Size);
                    boxes[1]=OpponentInfo.IdBox(saved,pin.Grid,image.Size);
                }
            }
            else if(teamSize!=0)
            {
                if(saved.HasTeam) boxes[0]=saved.Team.Fit(image.Size);
            }
            else if(battle)
                Battle.GetRegions(image,saved,out boxes[0],out boxes[1]);
            else if(saved.HasMarker)
            {
                var all=saved.Grid.Fit(image.Size);
                boxes[0]=Rectangle.Union(Images.Card(all,0),Images.Card(all,11));
                boxes[1]=saved.Marker.Fit(image.Size);
            }
            UpdateActions();
        }
        private Button ActionButton(string label,bool primary)
        {
            Button b=new Button();
            b.Text=label; b.FlatStyle=FlatStyle.Flat;
            b.FlatAppearance.BorderSize=0;
            b.BackColor=primary?Theme.Accent:Theme.Panel;
            b.ForeColor=primary?Theme.Base:Theme.Light;
            b.Font=Theme.Typeface(14,true); b.Size=new Size(100,35);
            b.Cursor=Cursors.Hand;
            Controls.Add(b);
            return b;
        }
        private void Advance()
        {
            if(!Valid())return;
            if(pickInfo)
            {
                if(step==0){step++; UpdateActions(); return;}
                Result.InfoName=new RegionBox(boxes[0],image.Size);
                Result.InfoId=new RegionBox(boxes[1],image.Size);
                DialogResult=DialogResult.OK;
                return;
            }
            if(teamSize!=0)
            {
                if(sampleTeam==null)return;
                Result.Team=new RegionBox(boxes[0],image.Size);
                Result.TeamBaseline=sampleTeam;
                DialogResult=DialogResult.OK;
                return;
            }
            if(step==0){step++; UpdateActions(); return;}
            if (battle)
            {
                Result.Face=new RegionBox(boxes[0],image.Size);
                Result.Hp=new RegionBox(boxes[1],image.Size);
            }
            else
            {
                Result.Grid=new RegionBox(Grid,image.Size);
                Result.Marker=new RegionBox(boxes[1],image.Size);
                Result.MarkPixels=Profile.Signature(image,boxes[1]);
            }
            DialogResult=DialogResult.OK;
        }
        private bool Valid()
        {
            Rectangle r=boxes[step];
            if(!new Rectangle(Point.Empty,image.Size).Contains(r)) return false;
            if(pickInfo) return step==0 ? (r.Width>=24 && r.Height>=10 && r.Width<=image.Width/2 && r.Height<=image.Height/8) :
                (r.Width>=24 && r.Height>=6 && r.Width<=image.Width/2 && r.Height<=image.Height/10);
            if(teamSize!=0)return r.Width>=teamSize*6 && r.Height>=6 && r.Height<image.Height/5;
            if(battle) return step==0 ? (r.Width>=25 && r.Height>=25 && r.Width<r.Height*1.45 && r.Height<r.Width*1.45) :
                (r.Width>=30 && r.Height>=2 && r.Width>r.Height*3);
            if(step==0) return r.Width>=140 && r.Height>=120;
            return r.Width>=8 && r.Height>=10 && r.Width<image.Width*.3 && r.Height<image.Height*.3;
        }
        private void UpdateActions()
        {
            if (battle && step==0 && !drawing && Valid() && lineup!=null)
            {
                Match m=Matcher.Identify(image,boxes[0],lineup);
                faceStatus=m.Confident ? "匹配到阵容第 "+(m.Index+1)+" 格，请核对头像" : "未匹配，请检查头像或本局阵容";
            }
            confirm.Text=step==0?"下一步":"保存";
            confirm.Enabled=Valid() && !drawing;
            if(teamSize!=0)
            {
                sampleTeam=confirm.Enabled ? TeamMeter.Calibrate(image,boxes[0],teamSize) : null;
                confirm.Enabled=sampleTeam!=null;
                confirm.Text="保存";
            }
            back.Visible=step==1;
            Invalidate();
        }
        private Point ToImage(Point p)
        {
            return new Point(Math.Min(image.Width,Math.Max(0,(int)Math.Round((p.X-view.X)*image.Width/(double)view.Width))),
                Math.Min(image.Height,Math.Max(0,(int)Math.Round((p.Y-view.Y)*image.Height/(double)view.Height))));
        }
        private Rectangle ToView(Rectangle r)
        {
            float w=view.Width/(float)image.Width,h=view.Height/(float)image.Height;
            return Rectangle.Round(new RectangleF(view.X+r.X*w,view.Y+r.Y*h,r.Width*w,r.Height*h));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left || !view.Contains(e.Location)) return;
            drawing=true; Capture=true;
            start=ToImage(e.Location);
            boxes[step]=Rectangle.Empty; UpdateActions();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor=view.Contains(e.Location)?Cursors.Cross:Cursors.Default;
            if (!drawing) return;
            Point end=ToImage(e.Location);
            boxes[step]=Rectangle.FromLTRB(Math.Min(start.X,end.X),Math.Min(start.Y,end.Y),Math.Max(start.X,end.X),Math.Max(start.Y,end.Y));
            UpdateActions();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if(!drawing) return;
            OnMouseMove(e);
            drawing=false; Capture=false;
            UpdateActions();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g=e.Graphics;
            int w=ClientSize.Width,h=ClientSize.Height;
            if(w<180 || h<210) return;
            double s=Math.Min((w-20)/(double)image.Width,(h-144)/(double)image.Height);
            int pw=(int)(image.Width*s), ph=(int)(image.Height*s);
            view=new Rectangle((w-pw)/2,78+(h-144-ph)/2,pw,ph);
            string hint, title;
            if (pickInfo && step==0)
            {
                title="框选对方的名字";
                hint="框住 BP 界面对方横幅上的昵称，避开左侧段位和右侧「对方」标签。";
            }
            else if (pickInfo)
            {
                title="框选对方的米米号";
                hint="框住昵称下方的金色数字，整行全部包含，不要带入上下图标。";
            }
            else if (teamSize!=0)
            {
                title="框选对方的 "+teamSize+" 枚剩余精灵标记";
                hint="请在开局全部亮起时紧框整排，保留完整圆点，避开数字。每格中心应对准一枚亮点。";
            }
            else if (battle && step==0)
            {
                title="框选右上角的对方出战头像";
                hint="沿图像内缘拖出正方形，避开外框和名字。默认框已对准时，直接点下一步。";
            }
            else if (battle)
            {
                title="框选对方血条的填充区域";
                hint="紧贴血条右端，向左框到血条中部。只取彩色条的高度，避开边框、文字和数字。";
            }
            else if(step==0)
            {
                title="框选对方 4 列 × 3 行卡片";
                hint="从第一张卡片左上角拖到最后一格右下角，包含名字和空位。检查每个小框是否对齐。";
            }
            else
            {
                title="框选 BP 界面的固定标记";
                hint="只框竖排的「对方」两字和少量蓝色背景。避开玩家名称、段位、倒计时和精灵。";
            }
            Theme.Text(g,teamSize==0?(step+1)+" / 2":"1 / 1",new Rectangle(18,12,59,29),Theme.Accent,16,true);
            Theme.Text(g,title,new Rectangle(78,12,w-100,29),Theme.Light,19,true);
            Theme.Text(g,hint,new Rectangle(18,43,w-35,26),Theme.Sub,14);
            g.DrawImage(image,view);
            for(int i=0;i<=step;i++)
            {
                Rectangle r=boxes[i]; if (r.Width==0 || r.Height==0)continue;
                using(var pen=new Pen(i==step?Theme.Accent:Theme.Gold,2))
                {
                    g.DrawRectangle(pen,ToView(r));
                    if(teamSize!=0)
                    {
                        var strip=ToView(r);
                        for(int j=1;j<teamSize;j++)
                        {
                            int x=strip.Left+strip.Width*j/teamSize;
                            g.DrawLine(pen,x,strip.Top,x,strip.Bottom);
                        }
                    }
                    else if (i==0 && !battle && !pickInfo)
                        for(int j=0;j<12;j++) g.DrawRectangle(pen,ToView(Images.Card(Grid,j)));
                }
            }
            Rectangle sel=boxes[step];
            string info=sel.IsEmpty?"在画面上按住鼠标左键拖动":(sel.Width+" × "+sel.Height+" px   ·   "+(Valid()?"可重新拖动调整":"请按提示重新框选"));
            if(teamSize!=0 && !drawing && !sel.IsEmpty)
                info=sampleTeam!=null ? "已识别 "+teamSize+" 枚亮点，请核对位置" : "无法确认整排亮点，请在满员时重新框选";
            if(!drawing && Valid() && pickInfo && step==1)
            {
                string read=IdDigits.Read(image,sel);
                info=read!=null ? "识别到米米号  "+read : "未识别到完整数字，请紧框整行米米号";
            }
            if(!drawing && Valid() && battle && step==0 && lineup!=null) info=faceStatus;
            if(!drawing && Valid() && battle && step==1)
            {
                Vital status=Battle.ReadBar(image,sel);
                info=status==Vital.Filled?"已识别到彩色血条":status==Vital.Empty?"识别为空血条，请核对位置":"未识别到血条，请核对位置";
            }
            Theme.Text(g,info,new Rectangle(18,h-51,w-370,34),Theme.Sub,13);
            confirm.Location=new Point(w-118,h-51); back.Location=new Point(w-226,h-51); cancel.Location=new Point(w-(step==0?226:334),h-51);
        }
    }
}
