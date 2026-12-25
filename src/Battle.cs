using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace SeerPin
{
    internal enum Vital { Unknown, Filled, Empty }
    internal struct Reading
    {
        internal Match Face;
        internal Vital Health;
    }
    internal static class Battle
    {
        // Reference coordinates are in the game content area, not the desktop.
        internal static void GetRegions(Size size,Profile p,out Rectangle face,out Rectangle hp)
        {
            if (p.CustomBattle)
            {
                face=p.Face.Fit(size);
                hp=p.Hp.Fit(size);
                return;
            }
            double unit = Math.Min(size.Width/1244.0,size.Height/702.0);
            int edge=size.Width;
            face=new Rectangle(edge-(int)Math.Round(121*unit),(int)Math.Round(13*unit),
                (int)Math.Round(117*unit),(int)Math.Round(117*unit));
            hp=new Rectangle(edge-(int)Math.Round(475*unit),(int)Math.Round(40*unit),
                (int)Math.Round(350*unit),Math.Max(3,(int)Math.Round(11*unit)));
        }

        internal static Reading Read(Bitmap frame,Board board,Profile p)
        {
            Rectangle face,hp;
            GetRegions(frame.Size,p,out face,out hp);
            var reading=new Reading();
            reading.Face=Matcher.Identify(frame,face,board);
            if(reading.Face.Confident) reading.Health=ReadBar(frame,hp);
            return reading;
        }

        internal static unsafe Vital ReadBar(Bitmap frame,Rectangle hp)
        {
            hp.Intersect(new Rectangle(Point.Empty,frame.Size));
            if (hp.Width<30 || hp.Height<2) return Vital.Unknown;
            // Include the last columns at the portrait end. A sliver of colour, even a
            // single pixel at one HP, must veto an empty reading.
            int inset=hp.Height/5, extra=Math.Max(2,hp.Width/90);
            Rectangle roi=Rectangle.FromLTRB(hp.Left,hp.Top+inset,
                Math.Min(hp.Right+extra,frame.Width),hp.Bottom-inset);
            var data=frame.LockBits(roi,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            int dark=0, filled=0, trace=0;
            bool rightEdge=false;
            try
            {
                for(int x=0;x<data.Width;x++)
                {
                    int colour=0, background=0;
                    for(int y=0;y<data.Height;y++)
                    {
                        byte* px=(byte*)data.Scan0+y*data.Stride+x*4;
                        int r=px[2],g=px[1],b=px[0];
                        if ((r>=125 && r-b>48 && r>=g-24) ||
                            (g>=125 && g-r>42 && g-b>12)) colour++;
                        if (r<=88 && g<=104 && b<=145 && b>=32 && b-r>=11 && b>=g-4)
                            background++;
                    }
                    if (colour*3>=data.Height) trace++;
                    if (x>=hp.Width) continue;
                    if (colour*2>=data.Height)
                    {
                        filled++;
                        if(x>=hp.Width-extra) rightEdge=true;
                    }
                    if (background*3>=data.Height*2) dark++;
                }
            }
            finally { frame.UnlockBits(data); }
            // An opponent can stay at 1 HP for multiple turns. Keep tracking the
            // same face while a single coloured column remains at the fill edge.
            if (filled>=Math.Max(2,hp.Width/60) || (rightEdge && dark>=hp.Width*.83)) return Vital.Filled;
            if (dark>=hp.Width*.83 && trace==0) return Vital.Empty;
            return Vital.Unknown;
        }
    }

    // Runs on the UI thread. It only consumes observations from the current board.
    internal sealed class DeathTracker
    {
        internal readonly bool[] Dead=new bool[12], Manual=new bool[12];
        internal int Current=-1;
        private int previous=-1, liveFrames, emptyFrames;
        private long seenAt=-1, emptySince=-1;
        private bool confirmedLive;
        internal int Count { get { int total=0; foreach(bool b in Dead) if(b) ++total; return total; } }
        internal void Reset()
        {
            Array.Clear(Dead,0,12); Array.Clear(Manual,0,12);
            Forget();
        }
        internal void Forget()
        {
            Current=previous=-1;
            emptySince=seenAt=-1;
            confirmedLive=false;
            liveFrames=emptyFrames=0;
        }
        internal void Toggle(int index)
        {
            Dead[index]=!Dead[index];
            Manual[index]=Dead[index];
            if (previous==index) Forget();
        }
        internal void Observe(Reading r,long now)
        {
            if (seenAt>=0 && now-seenAt>750) Forget();
            if (!r.Face.Confident || r.Health==Vital.Unknown)
            {
                // Lost frames and changing animations are never evidence of death.
                emptyFrames=0;
                liveFrames=0;
                return;
            }
            int slot=r.Face.Index;
            if(slot!=previous) Forget();
            previous=slot; seenAt=now;
            if(r.Health==Vital.Filled)
            {
                emptyFrames=0;
                if(++liveFrames>=2) { Current=slot; confirmedLive=true; }
                if(liveFrames>=4 && !Manual[slot]) Dead[slot]=false;
            }
            else
            {
                liveFrames=0;
                if(!confirmedLive) return;
                if(emptyFrames++==0) emptySince=now;
                if(emptyFrames>=2 && now-emptySince>=100)
                {
                    Dead[slot]=true;
                    Current=-1;
                    confirmedLive=false;
                }
            }
        }
    }

    internal sealed class BpSession
    {
        private Board pending;
        private long pendingTime, lastBp=-30000;
        internal bool InBp(long now) { return now-lastBp<2600; }
        internal void Discard()
        {
            if(pending!=null) pending.Dispose();
            pending=null;
        }
        internal void Pinned(long now)
        {
            Discard();
            lastBp=now;
        }
        // Takes ownership of candidate unless returned true.
        internal bool Accept(Board candidate, Board pinned,long now,out bool fresh)
        {
            fresh=false;
            if(candidate.Total<3) { candidate.Dispose(); return false; }
            bool stable=now-pendingTime<1900 && candidate.Similar(pending);
            if (!stable)
            {
                Discard(); pending=candidate; pendingTime=now;
                return false;
            }
            Discard();
            fresh=pinned==null || !InBp(now) || !candidate.Similar(pinned);
            lastBp=now;
            if (fresh || candidate.Bans>pinned.Bans || candidate.Total>pinned.Total)
                return true;
            candidate.Dispose();
            return false;
        }
    }
}
