using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace SeerPin
{
    internal static class TurnChecks
    {
        private const double BasePitch=20.84, BaseInner=62.2, BaseY=131.0;

        // Synthetic battle top strip modelled on real 1600x939 measurements:
        // ice-blue lit icons (181,193,218), brighter/bigger active icon, grey dim dead icons.
        private static Bitmap Frame(int w,int h,double scale,bool[] lit,int active,int offsetX,int offsetY)
        {
            var bmp=new Bitmap(w,h);
            using(var g=Graphics.FromImage(bmp))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(18,28,48));
                // Faint horizontal divider above the icons.
                using(var line=new SolidBrush(Color.FromArgb(34,53,95)))
                    g.FillRectangle(line,offsetX+w*0.2f,offsetY+(float)(112*scale),w*0.6f,2);
                // Turn-counter label (near-white, not ice-blue) between the two groups.
                using(var brush=new SolidBrush(Color.FromArgb(212,220,232)))
                    g.FillRectangle(brush,offsetX+(float)(w*0.5-40*scale),offsetY+(float)(118*scale),(float)(80*scale),(float)(24*scale));
                double cx=w*0.5, pitch=BasePitch*scale, inner=BaseInner*scale, cy=offsetY+BaseY*scale;
                for(int side=0;side<2;side++)
                {
                    for(int k=0;k<6;k++)
                    {
                        double x=side==0 ? cx-inner-(5-k)*pitch : cx+inner+k*pitch;
                        // Dead icons are dark slate-grey outlines (measured ~76,89,110).
                        if(!lit[k]) { DrawIcon(g,x,cy,scale,Color.FromArgb(76,89,110),0.8); continue; }
                        bool isActive=k==active && side==1;
                        DrawIcon(g,x,cy,scale,isActive?Color.FromArgb(215,231,246):Color.FromArgb(181,193,218),isActive?1.25:1.0);
                    }
                }
            }
            return bmp;
        }

        private static void DrawIcon(Graphics g,double cx,double cy,double scale,Color color,double boost)
        {
            using(var b=new SolidBrush(color))
            {
                float w=(float)(12*scale*boost), h=(float)(14*scale*boost);
                g.FillEllipse(b,(float)cx-w/2,(float)(cy-h/2),w,h);
                // Flame crest on top.
                g.FillPolygon(b,new[]
                {
                    new PointF((float)cx-w*0.35f,(float)(cy-h*0.45f)),
                    new PointF((float)(cx-1.2*scale*boost),(float)(cy-h*0.95f)),
                    new PointF((float)cx,(float)(cy-h*0.6f)),
                    new PointF((float)(cx+1.2*scale*boost),(float)(cy-h*1.05f)),
                    new PointF((float)(cx+w*0.35f),(float)(cy-h*0.45f))
                });
            }
        }

        internal static void Run(Action<bool,string> check)
        {
            var all=new bool[]{true,true,true,true,true,true};
            using(var full=Frame(1600,939,1.0,all,1,0,0))
            {
                Rectangle[] icons;
                check(TurnIcons.Locate(full,out icons),"turn icons located on synthetic full team");
                check(TurnIcons.ReadCount(full)==6,"turn icons full team count=6 got "+TurnIcons.ReadCount(full));
                for(int k=0;k<6;k++)
                {
                    int expected=(int)Math.Round(800+BaseInner+k*BasePitch);
                    check(Math.Abs(icons[k].X+icons[k].Width/2-expected)<=4,"icon "+k+" x position near "+expected);
                }
            }
            bool[][] cases=new bool[][]
            {
                new bool[]{false,true,true,true,true,true},   // 5 alive (slot 0 dead)
                new bool[]{false,true,false,true,true,true},  // 4 alive (slots 0,2 dead)
                new bool[]{false,false,false,false,false,true},// 1 alive (only slot 5)
                new bool[]{true,false,false,false,false,false} // 1 alive (only slot 0)
            };
            int[] expectedCounts=new int[]{5,4,1,1};
            for(int i=0;i<cases.Length;i++)
            {
                using(var bmp=Frame(1600,939,1.0,cases[i],5,0,0))
                {
                    int got=TurnIcons.ReadCount(bmp);
                    check(got==expectedCounts[i],"turn icons case "+i+" expected "+expectedCounts[i]+" got "+got);
                }
            }
            // Scaled resolution and window-border offset.
            using(var scaled=Frame(1700,1080,1080.0/939.0,all,1,0,22))
            {
                int got=TurnIcons.ReadCount(scaled);
                check(got==6,"turn icons scaled/offset frame expected 6 got "+got);
            }
            // Same-size vertical movement must invalidate the cached lattice.
            using(var shifted=Frame(1600,939,1.0,all,1,0,40))
            {
                int got=TurnIcons.ReadCount(shifted);
                check(got==6,"same-size turn-icon shift invalidates cache");
            }
            // Blank HUD / menu screen must never report a count.
            using(var blank=new Bitmap(1600,939))
            using(var g=Graphics.FromImage(blank))
            {
                g.Clear(Color.FromArgb(18,28,48));
                Rectangle[] dummy;
                check(!TurnIcons.Locate(blank,out dummy) && TurnIcons.ReadCount(blank)==-1,"blank navy screen returns unknown count");
            }
            using(var textOnly=new Bitmap(1600,939))
            using(var g=Graphics.FromImage(textOnly))
            {
                g.Clear(Color.FromArgb(18,28,48));
                using(var b=new SolidBrush(Color.FromArgb(220,222,224)))
                    g.FillRectangle(b,750,118,100,25);
                check(TurnIcons.ReadCount(textOnly)==-1,"turn label text alone is not a pet count");
            }

            // Optional real screenshot verification (local only via env var).
            string real=Environment.GetEnvironmentVariable("SEERPIN_TEST_TURN_IMAGE");
            if(!string.IsNullOrEmpty(real) && File.Exists(real))
            {
                using(var shot=new Bitmap(real))
                {
                    int got=TurnIcons.ReadCount(shot);
                    string exp=Environment.GetEnvironmentVariable("SEERPIN_TEST_TURN_EXPECT");
                    int want=string.IsNullOrEmpty(exp)?6:int.Parse(exp);
                    check(got==want,"real screenshot turn count expected "+want+" got "+got);
                    Rectangle faceBar,hpBar;
                    string barExpect=Environment.GetEnvironmentVariable("SEERPIN_TEST_TURN_BAR");
                    Vital wantBar=barExpect=="Empty" ? Vital.Empty : Vital.Filled;
                    check(Battle.GetRegions(shot,new Profile(),out faceBar,out hpBar) && Battle.ReadBar(shot,hpBar)==wantBar,
                        "real screenshot opponent gauge reads "+wantBar);
                    Console.WriteLine("Real turn screenshot count: "+got+" (expected "+want+")");
                }
            }

            RevivalAndMatrixChecks.Run(check);
        }
    }

    internal static class RevivalAndMatrixChecks
    {
        private static Reading Face(int index,Vital vital)
        {
            return new Reading { Face=new Match { Index=index,Best=.95,Margin=.2 }, Health=vital, Bar=vital };
        }

        internal static void Run(Action<bool,string> check)
        {
            var s=RevivalData.Find(3311);
            check(s!=null && s.Flags.HasFlag(RevivalFlags.SelfRevive) && s.Name=="圣光灵神","revival data 圣光灵神 self revive");
            check(RevivalData.Find(2987).Flags.HasFlag(RevivalFlags.AllyRevive),"revival data 重生之翼 ally revive");
            check(RevivalData.Find(4925).Flags.HasFlag(RevivalFlags.AllyRevive),"revival data 米罗博士 skill ally revive");
            check(RevivalData.Find(3788).Flags.HasFlag(RevivalFlags.MultiLife),"revival data 混元天尊 multi life");
            check(RevivalData.Find(4258).Flags.HasFlag(RevivalFlags.MultiLife),"revival data 环·源 multi life");
            var su=RevivalData.FindByName("圣灵谱尼");
            check(su!=null && su.Flags.HasFlag(RevivalFlags.Undying) && !su.Flags.HasFlag(RevivalFlags.SelfRevive),"圣灵谱尼 undying not self-revive");
            var ml=RevivalData.FindByName("沐怜");
            check(ml==null || !ml.Flags.HasFlag(RevivalFlags.SelfRevive),"沐怜 not tagged as self-revive");
            check(RevivalData.FindByName("沙拉曼德").Flags.HasFlag(RevivalFlags.SelfRevive),"沙拉曼德 skill self-revive");
            check(RevivalData.FindByName("索比斯").Flags.HasFlag(RevivalFlags.Undying),"索比斯 skill retain HP tagged undying");
            check(RevivalData.Count>=90,"offline revival table size");

            var live=Face(0,Vital.Filled);
            var zero=Face(0,Vital.Empty);

            // 1. In-place self-revive shortly after death: clears within 2 live frames.
            var t=new DeathTracker();
            t.Observe(live,0); t.Observe(live,150);
            t.Observe(zero,300); t.Observe(zero,450); t.Observe(zero,600); t.Observe(zero,700);
            check(t.Count==1,"matrix: pet marked dead before self revive");
            t.Observe(live,800);
            check(t.Count==1,"matrix: one live frame after self revive still pending");
            t.Observe(live,950);
            check(t.Count==0 && t.Current==0,"matrix: self revive within 5s unmarks on 2nd live frame");

            // 2. Backline revive (turn count increases 5 -> 6) then revived pet returns later:
            //    unmarks faster even after the 5s self-revive window, and reviving icon
            //    count alone never clears the currently dead card.
            t.Reset();
            t.Observe(live,0,6); t.Observe(live,150,6);
            t.Observe(zero,300,6); t.Observe(zero,450,6); t.Observe(zero,600,6); t.Observe(zero,750,6); t.Observe(zero,900,6);
            check(t.Count==1,"matrix: slot 0 dead with 6 remaining baseline");
            t.Observe(zero,900,5); t.Observe(zero,1050,5); // drop to 5
            t.Observe(zero,1200,5);
            t.Observe(zero,1500,6); t.Observe(zero,1700,6); // count rises back to 6 = revive event
            check(t.Count==1 && t.Dead[0],"matrix: count increase alone never clears dead card");
            // Switch to another slot briefly so lastEntry changes and returning is an entry.
            var other=Face(2,Vital.Filled);
            t.Observe(other,10000); t.Observe(other,10150);
            t.Observe(live,20000);
            check(t.Dead[0],"matrix: first frame of revived return still grey");
            t.Observe(live,20150);
            check(!t.Dead[0] && t.Count==0,"matrix: backline-revived pet unmarks on 2nd frame after revive event");
            check(t.Appearances[0]==2,"matrix: revived pet returning from bench counts appearance");

            // 3. Without any revive signal, re-entry long after death still uses 4 frames.
            t.Reset();
            t.Observe(live,0); t.Observe(live,150);
            t.Observe(zero,300); t.Observe(zero,450); t.Observe(zero,600); t.Observe(zero,700);
            t.Observe(Face(1,Vital.Filled),20000); t.Observe(Face(1,Vital.Filled),20150);
            t.Observe(live,30000); t.Observe(live,30150);
            check(t.Dead[0],"matrix: ordinary re-entry without revive evidence stays grey after 2 frames");
            t.Observe(live,30300); t.Observe(live,30450);
            check(!t.Dead[0],"matrix: ordinary re-entry unmarks after 4 live frames");

            // 3-pet mode with small icons: two fast KOs with no empty-bar frame
            // sampled, only the icon row dropping 3 -> 2 -> 1.
            var gone=new Reading { Face=new Match { Index=-1 }, Bar=Vital.Unknown, Health=Vital.Unknown };
            var m=new DeathTracker();
            m.Observe(Face(0,Vital.Filled),0,3); m.Observe(Face(0,Vital.Filled),150,3);
            m.Observe(gone,300,3); m.Observe(gone,450,2); m.Observe(gone,600,2);
            check(m.Dead[0] && m.Count==1,"3-pet mode: icon drop marks first death");
            m.Observe(Face(1,Vital.Filled),750,2); m.Observe(Face(1,Vital.Filled),900,2);
            m.Observe(gone,1050,2); m.Observe(gone,1200,1); m.Observe(gone,1350,1);
            check(m.Dead[0] && m.Dead[1] && m.Count==2,"3-pet mode: icon drop marks second death");
        }
    }
}
