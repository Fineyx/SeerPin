// Run from SeerPin with /unsafe /main:SeerPin.Checks. No live windows or profile files.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace SeerPin
{
    internal static class Checks
    {
        private static int checks, failed, layouts, portraits;
        private static readonly Rectangle Expected = new Rectangle(736, 208, 594, 519);

        private static bool Check(bool ok, string name)
        {
            checks++;
            if (!ok) { failed++; Console.Error.WriteLine("FAIL: " + name); }
            return ok;
        }

        private static bool Near(Rectangle a, Rectangle b, int tolerance)
        {
            return Math.Abs(a.Left-b.Left)<=tolerance && Math.Abs(a.Top-b.Top)<=tolerance &&
                   Math.Abs(a.Right-b.Right)<=tolerance && Math.Abs(a.Bottom-b.Bottom)<=tolerance;
        }

        private static void Layout(Bitmap src, int width, int height, int left, int top, bool jpeg)
        {
            using (var frame=new Bitmap(width+left+19,height+top+45))
            using (var stream=new MemoryStream())
            {
                using (var g=Graphics.FromImage(frame))
                {
                    g.Clear(Color.FromArgb(24,28,36));
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src,new Rectangle(left,top,width,height));
                }
                if (jpeg) { frame.Save(stream,ImageFormat.Jpeg); stream.Position=0; }
                using (var compressed=jpeg ? new Bitmap(stream) : null)
                {
                    var sample=compressed ?? frame;
                    var want=new RegionBox(Expected,src.Size).Fit(new Size(width,height));
                    want.Offset(left,top);
                    var found=BpFinder.Find(sample);
                    string label=width+"x"+height+" expected "+want+" got "+found;
                    if (Check(Near(found,want,4),label))
                    {
                        layouts++;
                        using (var board=new Board(sample,found))
                            Check(board.Total==12 && BanMask(board)==0x406,"scaled cards "+label);
                    }
                }
            }
        }

        private static int BanMask(Board board)
        {
            int mask=0;
            for (int i=0;i<12;i++) if (board.Cards[i].Banned) mask|=1<<i;
            return mask;
        }

        private static void Locations(Bitmap src)
        {
            Layout(src,640,360,17,12,false);
            Layout(src,960,512,61,74,false);
            Layout(src,1280,720,0,0,false);
            Layout(src,1349,720,140,98,true);
            Layout(src,1600,854,114,25,false);
            Layout(src,1920,1080,73,20,true);
            Layout(src,2560,1440,12,32,false);
            using (var blank=new Bitmap(src.Width,src.Height))
            {
                foreach (var color in new[]{Color.Black,Color.White,Color.DarkBlue})
                {
                    using (var g=Graphics.FromImage(blank)) g.Clear(color);
                    Check(BpFinder.Find(blank).IsEmpty,"solid "+color.Name);
                }
                foreach (var area in new[]{Expected,new Rectangle(200,60,940,140)})
                {
                    using (var g=Graphics.FromImage(blank))
                    {
                        g.DrawImageUnscaled(src,0,0);
                        g.FillRectangle(Brushes.DarkBlue,area);
                    }
                    Check(BpFinder.Find(blank).IsEmpty,"missing required region "+area);
                }
                var marker=new Rectangle(1090,97,30,60);
                var profile=new Profile { Grid=new RegionBox(Expected,src.Size),
                    Marker=new RegionBox(marker,src.Size), MarkPixels=Profile.Signature(src,marker) };
                Check(profile.HasMarker && profile.Locate(src)==Expected,"calibrated BP");
                Check(profile.Locate(blank).IsEmpty,"missing calibrated BP marker");
            }
        }

        private static void Portraits(Bitmap src, Rectangle grid, Board board)
        {
            Check(board.Total==12 && board.Bans==3 && BanMask(board)==0x406,
                "12 portraits, banned slots 2, 3 and 11 (one-based)");
            var bounds=Rectangle.Union(Images.Card(grid,0),Images.Card(grid,11));
            Check(Near(Images.ExpandGrid(bounds),grid,1),"manual grid from outer cards");
            for (int i=0;i<12;i++)
            {
                var gray=board.Cards[i].Gray.GetPixel(57,58);
                Check(gray.R==gray.G && gray.G==gray.B,"gray slot "+(i+1));
                var area=Images.Face(grid,i);
                var m=Matcher.Identify(src,area,board);
                if (board.Cards[i].Banned)
                {
                    Check(!m.Confident,"banned portrait "+(i+1));
                    continue;
                }
                Check(m.Confident && m.Index==i,"portrait "+(i+1));
                using (var flipped=Images.Slice(src,area,88,88))
                {
                    flipped.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    var hit=Matcher.Identify(flipped,new Rectangle(2,1,85,85),board);
                    Check(hit.Confident && hit.Index==i,"mirrored portrait "+(i+1));
                }
                portraits++;
            }
            using (var copy=new Bitmap(src))
            {
                var area=Images.Face(grid,0);
                using (var g=Graphics.FromImage(copy))
                    g.DrawImage(src,Images.Face(grid,4),area,GraphicsUnit.Pixel);
                using (var ambiguous=new Board(copy,grid))
                {
                    var m=Matcher.Identify(src,area,ambiguous);
                    Check(m.Best>.69 && m.Margin<.095 && !m.Confident,"duplicate art rejected");
                }
            }
        }

        private static Reading Hud(Bitmap src, Rectangle grid, Board board, int slot, int fill, Color color)
        {
            using (var frame=new Bitmap(800,450))
            {
                var face=new Rectangle(625,48,92,92);
                var hp=new Rectangle(359,79,246,11);
                var profile=new Profile {Face=new RegionBox(face,frame.Size),Hp=new RegionBox(hp,frame.Size)};
                using (var g=Graphics.FromImage(frame))
                using (var brush=new SolidBrush(color))
                {
                    g.Clear(Color.FromArgb(24,36,70));
                    if (slot>=0) g.DrawImage(src,face,Images.Face(grid,slot),GraphicsUnit.Pixel);
                    if (fill>0) g.FillRectangle(brush,hp.Right-fill,hp.Top,fill,hp.Height);
                }
                return Battle.Read(frame,board,profile);
            }
        }

        private static Reading Pet(int index,Vital vital)
        {
            return new Reading { Face=new Match { Index=index,Best=.95,Margin=.2 }, Health=vital, Bar=vital };
        }

        private static void BattleSequence(Bitmap src, Rectangle grid, Board board)
        {
            var live=Hud(src,grid,board,0,246,Color.LimeGreen);
            var low=Hud(src,grid,board,0,12,Color.Red);
            var trace=Hud(src,grid,board,0,1,Color.Orange);
            var zero=Hud(src,grid,board,0,0,Color.Black);
            var other=Hud(src,grid,board,3,160,Color.Gold);
            var lost=Hud(src,grid,board,-1,0,Color.Black);
            var gone=new Reading { Face=new Match { Index=-1 }, Bar=Vital.Unknown, Health=Vital.Unknown };
            Check(live.Face.Confident && live.Face.Index==0 && live.Health==Vital.Filled,"calibrated full HP");
            Check(low.Health==Vital.Filled && trace.Health==Vital.Filled,"low HP and 1px sliver");
            Check(zero.Health==Vital.Empty && zero.Face.Index==0,"empty bar with known portrait");
            Check(other.Face.Index==3 && other.Health==Vital.Filled,"switched portrait");
            Check(!lost.Face.Confident && lost.Health==Vital.Unknown,"no portrait, no HP reading");

            var t=new DeathTracker();
            for (int ms=0;ms<1800;ms+=150) t.Observe(trace,ms);
            Check(t.Current==0 && t.Count==0,"persistent 1 HP");
            t.Observe(zero,1800); t.Observe(zero,1950);
            Check(t.Count==0,"two empty frames are not enough");
            t.Observe(zero,2100);
            Check(t.Dead[0] && t.Count==1,"death after prolonged 1 HP");
            t.Reset();
            t.Observe(zero,0); t.Observe(zero,150);
            Check(t.Count==0,"empty without prior live frames");
            t.Observe(live,300); t.Observe(low,450);
            Check(t.Current==0,"confirmed live");
            t.Observe(trace,600); t.Observe(trace,750);
            Check(t.Count==0,"sliver does not count as death");
            t.Observe(zero,900); t.Observe(gone,1050); t.Observe(zero,1200);
            Check(t.Count==0,"interrupted empty frames");
            t.Observe(other,1350); t.Observe(other,1500);
            Check(t.Current==3 && t.Count==0,"switch does not kill previous slot");
            t.Observe(live,1650); t.Observe(live,1800);
            t.Observe(zero,2700); t.Observe(zero,2850);
            Check(t.Count==0,"stale live frames after capture gap");
            t.Observe(live,3000); t.Observe(live,3150);
            t.Observe(zero,3300); t.Observe(zero,3350);
            Check(t.Count==0,"short zero animation");
            t.Observe(zero,3450);
            Check(t.Count==0,"empty bar shorter than the settle window");
            t.Observe(zero,3600);
            Check(t.Count==1 && t.Dead[0] && t.Current==-1,"sustained death for slot 1 only");
            for (int i=0;i<4;i++) t.Observe(live,3750+i*150);
            Check(t.Count==0 && t.Current==0,"recovery");
            Check(t.ReviveCount[0]==1,"revival counted after death");
            t.Toggle(0);
            for (int i=0;i<5;i++) t.Observe(live,4400+i*150);
            Check(t.Dead[0] && t.Manual[0],"manual mark protected");
            t.Toggle(0);
            Check(t.Count==0 && !t.Manual[0],"manual undo");

            // The optional team meter can only corroborate a pending empty bar.
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(zero,300,6); t.Observe(zero,350,6);
            Check(t.Count==0,"stable meter keeps short empty bar pending");
            t.Observe(zero,400,5);
            Check(t.Count==0,"one dropped meter frame is not enough");
            t.Observe(zero,450,5);
            Check(t.Dead[0] && t.Count==1,"meter drop confirms death");
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(zero,300,6); t.Observe(zero,450,6);
            Check(t.Count==0,"meter present still needs the settle window");
            t.Observe(zero,600,6);
            Check(t.Dead[0] && t.Count==1,"sustained empty bar dies with meter present");
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(live,300,5); t.Observe(live,450,5);
            Check(t.Count==0 && t.Current==0,"meter drop alone does not kill while card is still full HP");
            // Fast KO: the empty gauge is never sampled, but the icon row drops
            // once the on-field card disappears. Attribute the death and let a
            // genuine in-place revive clear it on that card's own filled frames.
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(other,300,6); t.Observe(other,450,6);
            t.Observe(gone,600,6); t.Observe(gone,750,5); t.Observe(gone,900,5);
            Check(t.Dead[3] && t.Count==1,"icon drop attributes KO when portrait vanishes");
            t.Observe(Pet(3,Vital.Filled),1050);
            Check(t.Dead[3],"one live frame after attributed KO still grey");
            t.Observe(Pet(3,Vital.Filled),1200);
            Check(!t.Dead[3] && t.Count==0,"attributed KO clears on in-place revive");
            Check(t.ReviveCount[3]==1,"attributed KO revival counted");
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(zero,300,6); t.Observe(other,450,5); t.Observe(other,600,5);
            Check(t.Dead[0] && t.Count==1,"icon drop confirms short KO across immediate switch");
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(zero,300,6);
            t.Observe(live,450,6);
            Check(t.Count==0 && t.Current==0,"refilled bar cancels pending death");
            t.Reset();
            t.Observe(live,0,5); t.Observe(live,150,5);
            Check(t.Remaining==5,"confirmed remaining count exposed");
            int reviveVersion=t.ReviveVersion;
            t.Observe(live,300,6); t.Observe(live,450,6);
            Check(t.Remaining==6 && t.ReviveVersion==reviveVersion+1,"count rise exposes revival event");
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Toggle(2);
            t.HintCurrent(2,200);
            Check(t.Current==2 && !t.Dead[2] && !t.Manual[2],"manual current hint clears death");
            t.Observe(gone,300,6); t.Observe(gone,450,5); t.Observe(gone,600,5);
            Check(t.Dead[2] && t.Count==1,"manual current hint attributes icon drop");

            // A fainted portrait that stops matching while the gauge stays empty.
            Reading blind=new Reading { Face=new Match { Index=-1 }, Bar=Vital.Empty, Health=Vital.Unknown };
            t.Reset();
            t.Observe(live,0); t.Observe(live,150);
            t.Observe(blind,300); t.Observe(blind,450);
            Check(t.Count==0,"blind empty bar needs sustained frames");
            t.Observe(blind,600);
            Check(t.Dead[0] && t.Count==1 && t.Current==-1,"dimmed portrait with empty gauge dies");

            // The last pet faints and the battle screen closes before three frames.
            t.Reset();
            t.Observe(live,0); t.Observe(live,150);
            t.Observe(zero,300);
            t.Observe(gone,450); t.Observe(gone,600);
            Check(t.Count==0,"brief HUD loss after one empty frame is not enough");
            t.Observe(gone,750);
            Check(t.Dead[0] && t.Count==1,"last pet death across battle end");

            t.Reset();
            t.Observe(blind,0); t.Observe(blind,150); t.Observe(blind,300); t.Observe(blind,450);
            Check(t.Count==0,"blind empty without prior live frames does not kill");
        }

        // Accept owns rejected or pending boards. The caller owns accepted ones.
        private static void Submit(BpSession s, Bitmap src, Rectangle grid, Board pinned,
                                   int now, bool expected, bool newMatch)
        {
            var candidate=new Board(src,grid);
            bool fresh;
            bool accepted=s.Accept(candidate,pinned,now,out fresh);
            if (accepted) candidate.Dispose();
            Check(accepted==expected && fresh==newMatch,"BP transition at "+now);
        }

        private static void Sessions(Bitmap src, Rectangle grid, Board board)
        {
            var s=new BpSession();
            try
            {
                using (var before=new Bitmap(src))
                {
                    using (var g=Graphics.FromImage(before))
                        foreach (int slot in new[]{1,2,10})
                            g.DrawImage(src,Images.Card(grid,slot),Images.Card(grid,0),GraphicsUnit.Pixel);
                    using (var early=new Board(before,grid))
                    {
                        Check(early.Bans==0 && early.Similar(board),"same roster before bans");
                        Submit(s,before,grid,null,0,false,false);
                        Submit(s,before,grid,null,300,true,true);
                        Submit(s,src,grid,early,600,false,false);
                        Submit(s,src,grid,early,900,true,false);
                    }
                }
                Submit(s,src,grid,board,1200,false,false);
                Submit(s,src,grid,board,1500,false,false);
                Check(s.InBp(1600) && !s.InBp(5000),"BP exit");
                var t=new DeathTracker();
                t.Toggle(4);
                Submit(s,src,grid,board,5000,false,false);
                var next=new Board(src,grid);
                bool fresh;
                bool accepted=s.Accept(next,board,5300,out fresh);
                if (accepted) next.Dispose();
                if (accepted && fresh) t.Reset();
                Check(accepted && fresh && t.Count==0 && !t.Manual[4] && t.Current==-1,
                    "new match resets even for identical roster");
            }
            finally { s.Discard(); }
        }

        private static int Main(string[] args)
        {
            try
            {
                using (var src=args.Length==0 ? Sample.Create() : new Bitmap(args[0]))
                {
                    var grid=BpFinder.Find(src);
                    Locations(src);
                    if (Check(Near(grid,Expected,2),"reference grid "+grid))
                    using (var board=new Board(src,grid))
                    {
                        Portraits(src,grid,board);
                        BattleSequence(src,grid,board);
                        Action<bool,string> check=delegate(bool ok,string name) { Check(ok,name); };
                        HudChecks.Run(src,grid,board,check);
                        TeamMeterChecks.Run(check);
                        InfoChecks.Run(check);
                        TurnChecks.Run(check);
                        Sessions(src,grid,board);
                    }
                }
                if (args.Length>1)
                {
                    // Optional real screenshot with a loaded opponent banner.
                    using (var shot=new Bitmap(args[1]))
                    {
                        var grid=BpFinder.Find(shot);
                        Bitmap name,idImage; string digits; int sig;
                        OpponentInfo.Capture(shot,new Profile(),grid,out name,out idImage,out digits,out sig);
                        Console.WriteLine("opponent banner: grid "+grid+" 米米号 "+(digits??"(unread)"));
                        Check(name!=null && digits!=null && digits.Length>=5,"opponent banner on "+args[1]);
                        if(name!=null) name.Dispose();
                        if(idImage!=null) idImage.Dispose();
                    }
                }
            }
            catch (Exception ex) { failed++; Console.Error.WriteLine(ex); }
            Console.WriteLine("{0} checks, {1} scaled layouts, {2} portrait pairs, {3} failed",
                checks,layouts,portraits,failed);
            return failed==0 ? 0 : 1;
        }
    }
}
