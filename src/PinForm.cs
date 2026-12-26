using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SeerPin
{
    internal enum Request { Watch, Capture, SetBp, SetBattle, TeamSix, TeamThree, SetInfo }

    internal sealed class Observation : IDisposable
    {
        internal Request Request;
        internal Rectangle Client;
        internal string Status;
        internal Bitmap Frame;
        internal Board Candidate;
        internal Reading Reading;
        internal bool Measured;
        internal bool Captured;
        internal int Remaining=-1;
        internal Bitmap InfoName, InfoId;
        internal string InfoDigits;
        internal int InfoSig;
        internal ulong GridFingerprint, InfoFingerprint;
        internal bool BpUnchanged;
        internal string Diagnosis;
        internal long Time;
        public void Dispose()
        {
            if(Frame!=null) Frame.Dispose();
            if(Candidate!=null) Candidate.Dispose();
            if(InfoName!=null) InfoName.Dispose();
            if(InfoId!=null) InfoId.Dispose();
        }
    }

    internal sealed partial class PinForm : Form
    {
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr window,int id,uint mod,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int WindowStyle(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)] static extern int WindowStyle(IntPtr window,int index,int flags);
        private readonly Keys[] hotkeys={ Keys.B,Keys.G,Keys.H,Keys.U,Keys.L };
        private readonly bool[] registered=new bool[5];
        private bool passThrough;
        private Rectangle gameBounds;
        private string diagnosis="等待取景";
        private readonly NotifyIcon tray=new NotifyIcon();
        private readonly WindowSource source=new WindowSource();
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private readonly BpSession session=new BpSession();
        private DeathTracker tracker=new DeathTracker(), savedTracker;
        private Board savedBoard;
        private bool savedPause;
        private Bitmap infoName, infoId, savedInfoName, savedInfoId;
        private string infoDigits="", savedInfoDigits="";
        private int infoSig, savedInfoSig;
        private readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        private Profile profile=Profile.Load();
        private bool busy, paused, modal, placed, demo;
        private bool initialized, stopping;
        private Board board;
        private ulong bpGridFingerprint, bpInfoFingerprint;
        private Request request;
        private int revision;
        private long next, nextBp, until;
        private string status="正在查找赛尔号", notice="", mode="";
        private readonly ContextMenuStrip menu=new ContextMenuStrip();
        private ToolStripMenuItem pauseItem,screenItem,followItem,lockItem,traceItem;
        private int WidthPerCard { get { return profile.CardWidth; } }
        private long Now { get { return clock.ElapsedMilliseconds; } }

        internal PinForm()
        {
            Text="巅峰阵容钉";
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            TopMost=true; DoubleBuffered=true; ResizeRedraw=true;
            BackColor=Theme.Base;
            Opacity=profile.OpacityPercent/100.0;
            Location=new Point(Screen.PrimaryScreen.WorkingArea.Right-360,Screen.PrimaryScreen.WorkingArea.Top+75);
            if(profile.Left!=int.MinValue)
            {
                Location=new Point(profile.Left,profile.Top);
                placed=true;
            }
            PanelSize();
            source.ForceScreen=profile.ForceScreen;
            if(Environment.GetEnvironmentVariable("SEERPIN_TRACE")=="1") Trace.Set(true);
            CreateMenu();
            tray.Icon=Icon ?? SystemIcons.Application;
            tray.Text="巅峰阵容钉";
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=delegate { Show(); TopMost=true; };
            tray.Visible=true;
            timer.Interval=45;
            timer.Tick+=delegate { TickCapture(); };
            Shown+=delegate
            {
                initialized=true;
                bool ok=true;
                for(int i=0;i<hotkeys.Length;i++)
                {
                    registered[i]=RegisterHotKey(Handle,i+1,0x4003,(uint)hotkeys[i]);
                    ok &= registered[i];
                }
                timer.Start();
                if(!ok) Notify("部分快捷键被占用，可用菜单操作",5500);
            };
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x312 && !modal)
            {
                switch(m.WParam.ToInt32())
                {
                    case 1: Queue(Request.Capture); break;
                    case 2: Queue(Request.SetBp); break;
                    case 3: Queue(Request.SetBattle); break;
                    case 4: if(Visible) Hide(); else { Show(); TopMost=true; } break;
                    case 5: TogglePassThrough(); break;
                }
                return;
            }
            base.WndProc(ref m);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            stopping=true;
            timer.Stop(); timer.Dispose();
            tray.Visible=false; tray.Dispose();
            menu.Dispose(); source.Dispose();
            for(int i=0;i<registered.Length;i++) if(registered[i]) UnregisterHotKey(Handle,i+1);
            session.Discard();
            if(board!=null) board.Dispose();
            if(savedBoard!=null) savedBoard.Dispose();
            if(infoName!=null) infoName.Dispose();
            if(infoId!=null) infoId.Dispose();
            if(savedInfoName!=null) savedInfoName.Dispose();
            if(savedInfoId!=null) savedInfoId.Dispose();
            if(initialized) Save();
            base.OnFormClosed(e);
        }
        private void Save()
        {
            if(placed) { profile.Left=Left; profile.Top=Top; }
            try { profile.Save(); }
            catch { if(!stopping) Notify("设置未能保存，本次仍生效"); }
        }
        private void ExportProfile()
        {
            using(var dlg=new SaveFileDialog())
            {
                dlg.Title="导出设置";
                dlg.Filter="SeerPin 设置|*.xml";
                dlg.FileName="SeerPin-profile.xml";
                if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                try
                {
                    if(placed) { profile.Left=Left; profile.Top=Top; }
                    profile.SaveTo(dlg.FileName);
                    Notify("设置已导出",2600);
                }
                catch(Exception) { Notify("设置导出失败",3200); }
            }
        }
        private void ImportProfile()
        {
            using(var dlg=new OpenFileDialog())
            {
                dlg.Title="导入设置";
                dlg.Filter="SeerPin 设置|*.xml|所有文件|*.*";
                if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                try
                {
                    Profile next=Profile.LoadFrom(dlg.FileName);
                    revision++; session.Discard(); tracker.Forget(); ClearInfo();
                    profile=next;
                    Opacity=profile.OpacityPercent/100.0;
                    source.ForceScreen=profile.ForceScreen;
                    if(profile.Left!=int.MinValue) { Location=new Point(profile.Left,profile.Top); placed=true; }
                    else placed=false;
                    PanelSize();
                    Save();
                    Notify("设置已导入",3200);
                }
                catch(Exception) { Notify("设置文件无效",3200); }
            }
        }
        private void ResetAllSettings()
        {
            if(MessageBox.Show(this,"将恢复默认位置、大小、透明度、取景和所有校准设置，是否继续？",
                "恢复默认设置",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
            revision++; session.Discard(); tracker.Forget();
            profile=new Profile();
            ClearInfo();
            Opacity=1.0; source.ForceScreen=false; placed=false;
            Location=new Point(Screen.PrimaryScreen.WorkingArea.Right-360,Screen.PrimaryScreen.WorkingArea.Top+75);
            PanelSize();
            Save();
            Notify("已恢复默认设置",3200);
        }
        private void ShowRevivalReference()
        {
            using(var dlg=new Form())
            {
                dlg.Text="复活/免死资料";
                dlg.StartPosition=FormStartPosition.CenterParent;
                dlg.ClientSize=new Size(460,440);
                dlg.MinimumSize=new Size(380,340);
                dlg.BackColor=Theme.Base;
                dlg.ForeColor=Theme.Light;
                dlg.Font=Theme.Typeface(14);
                dlg.MaximizeBox=false;
                var tip=new Label {
                    Text="离线参考：仅说明精灵可能具有的能力，不代表本局实际发生。",
                    Bounds=new Rectangle(16,12,428,38), ForeColor=Theme.Sub };
                var filter=new TextBox {
                    Bounds=new Rectangle(16,54,428,28), BackColor=Theme.Panel,
                    ForeColor=Theme.Light, BorderStyle=BorderStyle.FixedSingle };
                var list=new ListBox {
                    Bounds=new Rectangle(16,90,428,334), BackColor=Theme.Panel,
                    ForeColor=Theme.Light, BorderStyle=BorderStyle.None, IntegralHeight=false,
                    Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
                Action refresh=delegate
                {
                    string q=filter.Text.Trim();
                    list.BeginUpdate();
                    try
                    {
                        list.Items.Clear();
                        foreach(RevivalInfo info in RevivalData.All)
                        {
                            string flags=RevivalFlagsText(info.Flags);
                            string text=info.Name+"  #"+info.Id+"  "+flags+
                                (info.Hint.Length>0?"  ·  "+info.Hint:"");
                            if(q.Length==0 || text.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)
                                list.Items.Add(text);
                        }
                    }
                    finally { list.EndUpdate(); }
                };
                filter.TextChanged+=delegate { refresh(); };
                dlg.Controls.AddRange(new Control[]{tip,filter,list});
                refresh();
                dlg.ShowDialog(this);
            }
        }
        private static string RevivalFlagsText(RevivalFlags flags)
        {
            if(flags==RevivalFlags.None) return "无特殊复活标记";
            string s="";
            if((flags&RevivalFlags.SelfRevive)!=0) s+="自我复活 ";
            if((flags&RevivalFlags.AllyRevive)!=0) s+="复活队友 ";
            if((flags&RevivalFlags.Undying)!=0) s+="免死锁血 ";
            if((flags&RevivalFlags.MultiLife)!=0) s+="双命/召唤 ";
            if((flags&RevivalFlags.SelfErase)!=0) s+="自我消失 ";
            return s.Trim();
        }
        private void Notify(string message,int ms=3200)
        {
            notice=message; until=Now+ms; Invalidate();
        }
        private void TogglePassThrough()
        {
            // Only enable this when we have a reliable keyboard route back.
            if(!registered[4]) return;
            if(!Visible) Show();
            const int extended=-20, layered=0x80000, transparent=0x20;
            int flags=WindowStyle(Handle,extended);
            int nextFlags=passThrough ? flags & ~transparent : flags | layered | transparent;
            if(passThrough && profile.OpacityPercent==100) nextFlags &= ~layered;
            if(!passThrough && profile.OpacityPercent==100) Opacity=.99;
            WindowStyle(Handle,extended,nextFlags);
            passThrough=(WindowStyle(Handle,extended)&transparent)!=0;
            if(!passThrough) Opacity=profile.OpacityPercent/100.0;
            Notify(passThrough?"已穿透  ·  Ctrl+Alt+L 解锁":"已恢复面板操作");
        }
        private void TogglePause()
        {
            if(demo) { EndDemo(); return; }
            paused=!paused;
            revision++; tracker.Forget(); session.Discard();
            next=0; nextBp=0;
            Invalidate();
        }
        private void Queue(Request action)
        {
            if (modal) return;
            if(!Visible) Show();
            request=action;
            next=0; revision++;
            TickCapture();
        }
        private void TickCapture()
        {
            long now=Now;
            if (until!=0 && now>until){until=0; Invalidate();}
            if (busy || modal || stopping || menu.Visible || now<next) return;
            Request action=request;
            if(action==Request.Watch && paused) return;
            busy=true; request=Request.Watch;
            int generation=revision;
            Board current=board;
            ulong seenGrid=bpGridFingerprint, seenInfo=bpInfoFingerprint;
            Profile snapshot=profile.Copy();
            bool scan=now>=nextBp || current==null;
            if(scan) nextBp=now+460;
            bool inBp=session.InBp(now);
            bool read=current!=null && !inBp;
            bool allowSkip=current!=null && inBp;
            next=now+(read?115:305);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var obs=new Observation { Request=action };
                try
                {
                    bool detach=action!=Request.Watch;
                    Bitmap frame=source.Grab(out obs.Status,detach);
                    obs.Frame=detach?frame:null;
                    obs.Captured=frame!=null;
                    obs.Client=source.ClientBounds;
                    obs.Time=Now;
                    if(frame!=null && action==Request.Watch)
                    {
                        Rectangle grid=scan?snapshot.Locate(frame):Rectangle.Empty;
                        if (!grid.IsEmpty)
                        {
                            ulong gridFp,infoFp;
                            Images.BpFingerprints(frame,grid,snapshot,out gridFp,out infoFp);
                            obs.GridFingerprint=gridFp;
                            obs.InfoFingerprint=infoFp;
                            bool rebuildBoard=current==null || !allowSkip || gridFp!=seenGrid;
                            bool rebuildInfo=rebuildBoard || infoFp!=seenInfo;
                            obs.BpUnchanged=!rebuildBoard;
                            if(rebuildBoard)
                            {
                                obs.Candidate=new Board(frame,grid);
                                obs.Diagnosis="BP 网格 "+grid+"，候选 "+obs.Candidate.Total+"，禁用 "+obs.Candidate.Bans;
                            }
                            else obs.Diagnosis="BP 画面未变化（网格 "+grid+"）";
                            if(rebuildInfo)
                            {
                                OpponentInfo.Capture(frame,snapshot,grid,
                                    out obs.InfoName,out obs.InfoId,out obs.InfoDigits,out obs.InfoSig);
                                obs.Diagnosis+=obs.InfoName!=null?"，对方信息已截取":"，对方信息未出现";
                            }
                        }
                        else
                        {
                            obs.Diagnosis=scan?"未定位到 BP 网格（检查己方/对方标记、右侧 4×3 卡片和遮挡）":"等待下次 BP 扫描";
                            if(read)
                            {
                                obs.Reading=Battle.Read(frame,current,snapshot);
                                // Automatic remaining-pet count from the turn-counter icons;
                                // a manually calibrated meter is only a fallback.
                                obs.Remaining=TurnIcons.ReadCount(frame);
                                if(obs.Remaining<0 && snapshot.HasTeam)
                                    obs.Remaining=TeamMeter.Read(frame,snapshot.Team.Fit(frame.Size),snapshot.TeamBaseline);
                                obs.Measured=true;
                                string remain=obs.Remaining>=1?obs.Remaining.ToString():"未知";
                                obs.Diagnosis="战斗：头像 "+(obs.Reading.Face.Confident?"#"+(obs.Reading.Face.Index+1)+" "+obs.Reading.Face.Best.ToString("0.00"):"不确定")+
                                    "，血条 "+obs.Reading.Bar+"，剩余 "+remain;
                            }
                        }
                    }
                }
                catch(Exception)
                {
                    obs.Dispose(); obs=new Observation { Status="取景失败，请检查窗口",Request=action };
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        try
                        {
                            if(!stopping && generation==revision && !modal) ProcessObservation(obs);
                        }
                        finally { busy=false; obs.Dispose(); }
                    });
                }
                catch(InvalidOperationException) { obs.Dispose(); }
            });
        }
        private void ProcessObservation(Observation obs)
        {
            if(!obs.Client.IsEmpty && (gameBounds.IsEmpty || obs.Client!=gameBounds))
            {
                gameBounds=obs.Client;
                if(!placed || profile.FollowGame) PlaceNear(obs.Client);
            }
            int before=tracker.Current, dead=tracker.Count;
            string previous=status;
            bool gotFrame=obs.Captured;
            mode=gotFrame?obs.Status:"";
            if(!gotFrame) diagnosis=obs.Status;
            else if(!String.IsNullOrEmpty(obs.Diagnosis)) diagnosis=obs.Diagnosis;
            if(obs.Request!=Request.Watch)
            {
                diagnosis="手动操作："+obs.Status;
                if(obs.Frame==null) Notify(obs.Status+"，请回游戏按快捷键",4200);
                else HandleFrame(obs.Frame,obs.Request);
                return;
            }
            if(!gotFrame)
            {
                status=obs.Status;
                tracker.Forget(); session.Discard();
                next=Now+540;
            }
            else if(obs.Candidate!=null || obs.BpUnchanged)
            {
                if(obs.BpUnchanged) session.Pinned(obs.Time);
                if(obs.Candidate!=null)
                {
                    bool fresh;
                    Board candidate=obs.Candidate; obs.Candidate=null;
                    if(session.Accept(candidate,board,obs.Time,out fresh))
                    {
                        bpGridFingerprint=obs.GridFingerprint;
                        SetBoard(candidate,fresh);
                        if(fresh) ClearInfo();
                    }
                }
                // The banner can load after the lineup is already pinned, so the
                // opponent card is refreshed on every BP scan until it settles.
                if(obs.InfoFingerprint!=0) bpInfoFingerprint=obs.InfoFingerprint;
                if(obs.InfoName!=null && obs.InfoSig!=infoSig) SetInfo(obs);
                status=board==null?"正在确认 BP":"已钉住对方阵容";
            }
            else if(obs.Measured)
            {
                int reviveBefore=tracker.ReviveVersion;
                tracker.Observe(obs.Reading,obs.Time,obs.Remaining);
                if(tracker.ReviveVersion!=reviveBefore) Notify("检测到对方复活",3200);
                if(Trace.Enabled)
                    Trace.Write("OBS t="+obs.Time+" face="+obs.Reading.Face.Index+
                        " best="+obs.Reading.Face.Best.ToString("0.00")+
                        " health="+obs.Reading.Health+" bar="+obs.Reading.Bar+
                        " remain="+obs.Remaining+" "+tracker.DebugState);
                if(tracker.Current>=0)
                {
                    int count=tracker.Appearances[tracker.Current];
                    status=(tracker.Current+1)+" 号位"+(count>0?" · 第 "+count+" 次":"");
                }
                else if(obs.Reading.Face.Confident && obs.Reading.Health==Vital.Unknown) status="请核对血条位置";
                else if(!obs.Reading.Face.Confident) status="Shift+点卡片指定出战";
                else status="等待对方出战";
            }
            else status=board==null?"等待进入 BP":"已钉住对方阵容";
            if(before!=tracker.Current || dead!=tracker.Count || previous!=status) Invalidate();
        }

        private void SetBoard(Board value,bool reset)
        {
            revision++;
            if(board!=null) board.Dispose();
            board=value;
            if(reset) tracker.Reset();
            else tracker.Forget();
            PanelSize(); Invalidate();
        }
        private void SetInfo(Observation obs)
        {
            if(infoName!=null) infoName.Dispose();
            if(infoId!=null) infoId.Dispose();
            infoName=obs.InfoName; infoId=obs.InfoId;
            infoDigits=obs.InfoDigits ?? ""; infoSig=obs.InfoSig;
            obs.InfoName=null; obs.InfoId=null;
            PanelSize(); Invalidate();
        }
        private void ClearInfo()
        {
            bpInfoFingerprint=0;
            if(infoName==null && infoId==null && infoDigits.Length==0 && infoSig==0) return;
            if(infoName!=null) infoName.Dispose();
            if(infoId!=null) infoId.Dispose();
            infoName=infoId=null; infoDigits=""; infoSig=0;
            PanelSize(); Invalidate();
        }
        private void ClearBoard()
        {
            if(demo) { EndDemo(); return; }
            session.Discard(); SetBoard(null,true); ClearInfo();
            bpGridFingerprint=bpInfoFingerprint=0;
            status="等待进入 BP";
            next=nextBp=0;
        }
        private void Import(bool battle)
        {
            if(modal) return;
            revision++; modal=true;
            try
            {
                using(var dlg=new OpenFileDialog())
                {
                    dlg.Title=battle?"导入战斗截图进行校准":"导入 BP 截图";
                    dlg.Filter="游戏截图|*.png;*.jpg;*.jpeg;*.bmp";
                    if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                    using(var frame=new Bitmap(dlg.FileName)) HandleFrame(frame,battle?Request.SetBattle:Request.Capture);
                }
            }
            catch (Exception){ Notify("图片读取失败，请选择原图"); }
            finally { modal=false; }
        }
        private void Demo()
        {
            if(demo) { EndDemo(); return; }
            try
            {
                using (var pic=Sample.Create())
                {
                    var rect=BpFinder.Find(pic);
                    if(rect.IsEmpty){Notify("未能定位示例阵容"); return;}
                    Board sample=new Board(pic,rect);
                    savedBoard=board; savedTracker=tracker; savedPause=paused;
                    savedInfoName=infoName; savedInfoId=infoId; savedInfoDigits=infoDigits; savedInfoSig=infoSig;
                    infoName=infoId=null; infoDigits=""; infoSig=0;
                    board=null; tracker=new DeathTracker();
                    paused=demo=true;
                    session.Discard();
                    SetBoard(sample,true);
                    tracker.Appearances[0]=2; tracker.Appearances[4]=1;
                    tracker.Appearances[5]=1; tracker.Appearances[8]=2;
                    tracker.Toggle(4);
                    tracker.Current=8;
                    status="示例画面";
                    Notify("示例  ·  点击头像切换阵亡",4000);
                }
            }
            catch (Exception) { if(demo) EndDemo(); Notify("未能创建示例，请重新打开面板"); }
        }
        private void EndDemo()
        {
            if(!demo) return;
            demo=false;
            paused=savedPause;
            tracker=savedTracker;
            savedTracker=null;
            SetBoard(savedBoard,false);
            savedBoard=null;
            if(infoName!=null) infoName.Dispose();
            if(infoId!=null) infoId.Dispose();
            infoName=savedInfoName; infoId=savedInfoId; infoDigits=savedInfoDigits; infoSig=savedInfoSig;
            savedInfoName=savedInfoId=null; savedInfoDigits=""; savedInfoSig=0;
            PanelSize();
            next=nextBp=until=0;
            status=board==null?"等待进入 BP":"等待对方出战";
        }
        private void HandleFrame(Bitmap frame,Request action)
        {
            bool wasModal=modal; modal=true;
            try
            {
                bool battle=action==Request.SetBattle;
                int teamSize=action==Request.TeamSix?6:action==Request.TeamThree?3:0;
                bool info=action==Request.SetInfo;
                Rectangle grid=Rectangle.Empty;
                if(action==Request.Capture)
                {
                    grid=profile.Locate(frame);
                }
                if (grid.IsEmpty)
                {
                    using(var dlg=new Calibration(frame,battle,profile,demo ? null : board,teamSize,info))
                    {
                        if(dlg.ShowDialog(this)!=DialogResult.OK) return;
                        profile=dlg.Result; Save();
                        if(battle || teamSize>0)
                        {
                            tracker.Forget();
                            Notify(battle?"战斗校准已保存":"已启用 "+teamSize+" 枚标记辅助判断");
                            return;
                        }
                        if(info)
                        {
                            ClearInfo();
                            Notify("对方名字和米米号区域已保存");
                            return;
                        }
                        grid=dlg.Grid;
                    }
                }
                Board value=new Board(frame,grid);
                if(demo) EndDemo();
                session.Pinned(Now);
                SetBoard(value,true);
                bpGridFingerprint=bpInfoFingerprint=0;
                status="已钉住对方阵容";
                Notify("已钉住  ·  "+value.Total+" 格，禁用 "+value.Bans);
            }
            catch(Exception) { Notify("无法取图，请重新校准"); }
            finally { modal=wasModal; }
        }

        private ToolStripMenuItem Item(string label,Action action,string shortcut="")
        {
            var item=new ToolStripMenuItem(label);
            if(shortcut.Length>0) item.ShortcutKeyDisplayString=shortcut;
            item.Click+=delegate { action(); };
            menu.Items.Add(item);
            return item;
        }
        private void CreateMenu()
        {
            menu.Font=Theme.Typeface(14);
            menu.ShowImageMargin=false;
            pauseItem=Item("暂停识别",TogglePause);
            Item("立即截取 BP",delegate { Queue(Request.Capture); },"Ctrl+Alt+B");
            Item("导入 BP 截图…",delegate { Import(false); });
            var demoItem=Item("预览示例阵容",Demo);
            menu.Items.Add(new ToolStripSeparator());
            Item("框选 BP 和标记",delegate { Queue(Request.SetBp); },"Ctrl+Alt+G");
            Item("校准出战头像和血条",delegate { Queue(Request.SetBattle); },"Ctrl+Alt+H");
            Item("校准对方名字和米米号",delegate { Queue(Request.SetInfo); });
            Item("用战斗截图校准…",delegate { Import(true); });
            var teamItem=Item("剩余精灵标记辅助判断",delegate {});
            teamItem.DropDownItems.Add("框选 6 枚亮点…",null,delegate { Queue(Request.TeamSix); });
            teamItem.DropDownItems.Add("框选 3 枚亮点…",null,delegate { Queue(Request.TeamThree); });
            teamItem.DropDownItems.Add("关闭辅助判断",null,delegate {
                revision++; tracker.Forget(); profile.Team=new RegionBox(); profile.TeamBaseline=null;
                Save(); Notify("已关闭剩余标记辅助判断");
            });
            Item("恢复默认识别区域",delegate {
                revision++;
                profile.Grid=profile.Marker=profile.Face=profile.Hp=new RegionBox();
                profile.MarkPixels=null; profile.Team=new RegionBox(); profile.TeamBaseline=null;
                profile.InfoName=profile.InfoId=new RegionBox();
                session.Discard(); tracker.Forget(); ClearInfo();
                Save(); Notify("已恢复默认识别区域");
            });
            Item("导出设置…",ExportProfile);
            Item("导入设置…",ImportProfile);
            Item("恢复全部默认设置…",ResetAllSettings);
            Item("复活/免死资料…",ShowRevivalReference);
            screenItem=Item("强制前台取景",delegate {
                source.ForceScreen=profile.ForceScreen=!profile.ForceScreen;
                revision++; tracker.Forget(); Save();
                Notify(profile.ForceScreen?"仅在游戏前台取景":"已启用自动取景");
            });
            followItem=Item("跟随游戏窗口",delegate {
                profile.FollowGame=!profile.FollowGame;
                if(profile.FollowGame && !gameBounds.IsEmpty) PlaceNear(gameBounds);
                Save(); Notify(profile.FollowGame?"已开启跟随游戏窗口":"已关闭跟随游戏窗口");
            });
            menu.Items.Add(new ToolStripSeparator());
            lockItem=Item("鼠标穿透",TogglePassThrough,"Ctrl+Alt+L");
            var transparency=Item("面板不透明度",delegate {});
            foreach(int level in new[]{100,85,70,55})
            {
                int value=level;
                var choice=new ToolStripMenuItem(value+"%");
                choice.Click+=delegate
                {
                    profile.OpacityPercent=value;
                    Opacity=value/100.0;
                    Save();
                };
                transparency.DropDownItems.Add(choice);
                transparency.DropDownOpening+=delegate { choice.Checked=profile.OpacityPercent==value; };
            }
            Item("放大面板",delegate { ResizeCards(8); },"滚轮 ↑");
            Item("缩小面板",delegate { ResizeCards(-8); },"滚轮 ↓");
            Item("清除阵亡标记",delegate {tracker.ClearDeaths(); Invalidate();});
            Item("查看识别诊断",ShowDiagnostics);
            Item("复制对局摘要",CopySummary);
            Item("复制诊断信息",CopyDiagnostics);
            traceItem=Item("开启阵亡识别诊断日志",delegate {
                bool next=!Trace.Enabled;
                Trace.Set(next);
                Notify(next?"诊断日志已写入 "+Trace.Path:"诊断日志已关闭",4200);
            });
            var clearItem=Item("清空阵容",ClearBoard);
            Item("隐藏或显示面板",delegate { if(Visible) Hide(); else { Show(); TopMost=true; } },"Ctrl+Alt+U").Name="hide";
            Item("退出",Close);
            menu.Opening+=delegate {
                pauseItem.Text=demo?"结束示例，返回原面板":paused?"继续自动识别":"暂停自动识别";
                demoItem.Enabled=clearItem.Enabled=!demo;
                teamItem.Text="剩余精灵数量辅助"+(profile.HasTeam?"  ·  自动+手动兜底":"  ·  自动");
                lockItem.Enabled=registered[4];
                screenItem.Text=profile.ForceScreen?"✓  强制前台取景":"强制前台取景";
                followItem.Text=profile.FollowGame?"✓  跟随游戏窗口":"跟随游戏窗口";
                traceItem.Text=Trace.Enabled?"✓  关闭阵亡识别诊断日志":"开启阵亡识别诊断日志";
            };
        }
    }
}
