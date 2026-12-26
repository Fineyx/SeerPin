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
        // Bar reading independent of portrait matching. A fainted portrait can
        // dim or vanish while the gauge itself is still on screen.
        internal Vital Bar;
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
            HudLayout.Estimate(new Rectangle(Point.Empty,size),size.Width>=2*size.Height,out face,out hp);
        }

        internal static bool GetRegions(Bitmap frame,Profile p,out Rectangle face,out Rectangle hp)
        {
            if(!p.CustomBattle) return HudLayout.Find(frame,out face,out hp);
            GetRegions(frame.Size,p,out face,out hp);
            return true;
        }

        internal static Reading Read(Bitmap frame,Board board,Profile p)
        {
            Rectangle face,hp;
            bool track=GetRegions(frame,p,out face,out hp);
            var reading=new Reading();
            reading.Face=Matcher.Identify(frame,face,board);
            if(track)
            {
                reading.Bar=ReadBar(frame,hp);
                if(reading.Face.Confident) reading.Health=reading.Bar;
            }
            return reading;
        }

        internal static bool IsFill(int r,int g,int b)
        {
            return (r>=125 && r-b>48 && r>=g-24) || (g>=125 && g-r>42 && g-b>12);
        }

        internal static bool IsTrack(int r,int g,int b)
        {
            return r<=88 && g<=104 && b<=145 && b>=32 && b-r>=11 && b>=g-4;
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
                        if(IsFill(r,g,b)) colour++;
                        if(IsTrack(r,g,b)) background++;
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
        internal readonly int[] Appearances=new int[12], ReviveCount=new int[12];
        internal int Current=-1;
        private int previous=-1, lastEntry=-1, liveFrames, emptyFrames;
        private long seenAt=-1, emptySince=-1;
        private bool confirmedLive;
        private int lostFrames;
        private long lostSince=-1;
        private int stableCount=-1, meterSample=-1, meterFrames, reviveVersion;
        private int pendingSlot=-1, lastLive=-1;
        private long meterSeen=-1, pendingAt=-1, decreaseAt=-1, reviveAt=-1, lastLiveAt=-1;
        private readonly long[] deadAt=new long[12];
        internal DeathTracker() { for(int i=0;i<deadAt.Length;i++) deadAt[i]=-1; }
        internal int Count { get { int total=0; foreach(bool b in Dead) if(b) ++total; return total; } }
        internal int SeenCount { get { int total=0; foreach(int n in Appearances) if(n>0) ++total; return total; } }
        internal int Remaining { get { return stableCount; } }
        internal int ReviveVersion { get { return reviveVersion; } }
        internal string DebugState
        {
            get
            {
                return "cur="+Current+" dead="+Count+" pend="+pendingSlot+" last="+lastLive+
                    " stable="+stableCount+" empty="+emptyFrames+" live="+(confirmedLive?1:0)+
                    " dec="+(decreaseAt>=0?1:0)+" rev="+(reviveAt>=0?1:0);
            }
        }
        internal void ClearDeaths()
        {
            Array.Clear(Dead,0,12); Array.Clear(Manual,0,12);
            for(int i=0;i<deadAt.Length;i++) deadAt[i]=-1;
            lastLive=-1; lastLiveAt=-1;
            Forget();
        }
        internal void Reset()
        {
            ClearDeaths();
            Array.Clear(Appearances,0,12);
            Array.Clear(ReviveCount,0,12);
            lastEntry=-1;
        }
        internal void Forget()
        {
            ForgetFace();
            pendingSlot=stableCount=meterSample=lastLive=-1;
            meterFrames=0;
            meterSeen=pendingAt=decreaseAt=reviveAt=lastLiveAt=-1;
        }
        private void ForgetFace()
        {
            Current=previous=-1;
            emptySince=seenAt=-1;
            confirmedLive=false;
            liveFrames=emptyFrames=0;
            lostFrames=0; lostSince=-1;
        }
        internal void Toggle(int index)
        {
            Dead[index]=!Dead[index];
            Manual[index]=Dead[index];
            if (previous==index || pendingSlot==index) Forget();
        }
        internal void HintCurrent(int index,long now)
        {
            if(index<0 || index>=Dead.Length) return;
            Dead[index]=false; Manual[index]=false; deadAt[index]=-1;
            previous=index; Current=index; confirmedLive=true;
            lastLive=index; lastLiveAt=now; seenAt=now;
            liveFrames=emptyFrames=lostFrames=0;
            emptySince=lostSince=-1;
            pendingSlot=-1; pendingAt=-1; decreaseAt=-1;
        }
        // The optional team meter can corroborate a short empty-bar frame, even
        // when the game switches portraits immediately. It cannot select a victim.
        private void ObserveMeter(int count,long now)
        {
            if (meterSeen>=0 && now-meterSeen>750)
            {
                meterFrames=0; stableCount=-1; decreaseAt=-1;
            }
            if (count<1 || count>6) { meterFrames=0; return; }
            meterSeen=now;
            if (meterSample!=count) { meterSample=count; meterFrames=0; }
            if (++meterFrames!=2) return;
            if (stableCount!=count)
            {
                decreaseAt=stableCount>count ? now : -1;
                // A lit turn icon going out then lighting again (or total count rising)
                // means a pet came back from being dead. Never clear the current death
                // from this alone: the revived pet may be another backline slot.
                if (stableCount>=1 && count==stableCount+1) { reviveAt=now; reviveVersion++; }
                stableCount=count;
            }
        }
        private void MarkDead(int slot,long now)
        {
            Trace.Write("MARK_DEAD t="+now+" slot="+slot+" "+DebugState);
            Dead[slot]=true; deadAt[slot]=now; pendingSlot=-1; decreaseAt=-1;
            if(Current==slot) Current=-1;
            if(previous==slot) confirmedLive=false;
        }
        // A drop in the surviving-pet icons is strong evidence that the pet which
        // was on the field just died, even when the KO animation is shorter than
        // one capture interval and no empty gauge frame was sampled. Only skip
        // attribution when that same card is still visibly alive with HP (a
        // backline pet was lost instead). A later self-revive clears the mark on
        // the card's own filled frames; the count rising never clears it alone.
        private void AttributeDrop(Reading r,long now)
        {
            if(decreaseAt<0) return;
            int victim=pendingSlot>=0 ? pendingSlot : (lastLive>=0 && now-lastLiveAt<=4000 ? lastLive : -1);
            if(victim<0 || victim>=Dead.Length || Dead[victim] || Manual[victim]) return;
            if(r.Face.Confident && r.Face.Index==victim && r.Health==Vital.Filled) return;
            MarkDead(victim,now);
        }
        internal void Observe(Reading r,long now,int remaining=-1)
        {
            if (seenAt>=0 && now-seenAt>750) ForgetFace();
            if (now-pendingAt>1200) pendingSlot=-1;
            if (now-decreaseAt>450) decreaseAt=-1;
            if (now-reviveAt>30000) reviveAt=-1;
            Vital bar=r.Bar==Vital.Unknown ? r.Health : r.Bar;
            bool valid=r.Face.Confident && r.Face.Index<Dead.Length && r.Health!=Vital.Unknown;
            if (valid && r.Health==Vital.Filled && r.Face.Index==pendingSlot)
            {
                pendingSlot=-1; decreaseAt=-1;
            }
            ObserveMeter(remaining,now);
            AttributeDrop(r,now);

            // A fainted portrait may dim, grey out or be replaced before the empty
            // gauge is shown. An empty gauge that was confirmed live for the current
            // slot still counts, even when no card portrait can be matched.
            if (!valid && bar==Vital.Empty && !r.Face.Confident)
            {
                if (!confirmedLive || Current<0 || Current>=Dead.Length)
                {
                    lostFrames=0; lostSince=-1;
                    return;
                }
                liveFrames=0;
                if(emptyFrames++==0) emptySince=now;
                pendingSlot=Current; pendingAt=now;
                long duration=now-emptySince;
                if(decreaseAt>=0 || (emptyFrames>=3 && duration>=220)) MarkDead(Current,now);
                return;
            }

            if (!valid)
            {
                // The last pet died and the battle screen closed before three empty
                // frames were seen. Losing the gauge right after an empty reading
                // still confirms the death once the loss itself is sustained.
                if (pendingSlot>=0 && confirmedLive && pendingSlot<Dead.Length && bar==Vital.Unknown)
                {
                    if(lostFrames++==0) lostSince=now;
                    if(lostFrames>=3 && now-lostSince>=220) MarkDead(pendingSlot,now);
                }
                else { lostFrames=0; lostSince=-1; }
                // Lost frames and changing animations are never evidence of death.
                // Keep lastLive so a turn-icon drop can still attribute the KO.
                emptyFrames=0;
                liveFrames=0;
                return;
            }
            lostFrames=0; lostSince=-1;
            int slot=r.Face.Index;
            if(slot!=previous) ForgetFace();
            previous=slot; seenAt=now;
            if(r.Health==Vital.Filled)
            {
                emptyFrames=0;
                ++liveFrames;
                if(Manual[slot]) return;
                if(Dead[slot])
                {
                    int need=4;
                    // In-place self-revive (refill within 5s of dying) or a revived pet
                    // returning after a team-count increase both confirm faster.
                    if((deadAt[slot]>=0 && now-deadAt[slot]<=5000) || (reviveAt>=0 && now-reviveAt<=30000))
                        need=2;
                    if(liveFrames<need) return;
                }
                if(liveFrames>=2)
                {
                    if(Dead[slot]) ++ReviveCount[slot];
                    Dead[slot]=false;
                    if(lastEntry!=slot) { ++Appearances[slot]; lastEntry=slot; }
                    Current=slot; confirmedLive=true;
                    lastLive=slot; lastLiveAt=now;
                }
            }
            else
            {
                liveFrames=0;
                if(!confirmedLive) return;
                if(emptyFrames++==0) emptySince=now;
                pendingSlot=slot; pendingAt=now;
                long duration=now-emptySince;
                bool sustained=emptyFrames>=3 && duration>=220;
                if(decreaseAt>=0 || sustained) MarkDead(slot,now);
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
            bool stable=now-pendingTime<1900 && candidate.Similar(pending) &&
                candidate.BanMask==pending.BanMask;
            if (!stable)
            {
                Discard(); pending=candidate; pendingTime=now;
                return false;
            }
            Discard();
            fresh=pinned==null || !InBp(now) || !candidate.Similar(pinned);
            lastBp=now;
            if (fresh || candidate.BanMask!=pinned.BanMask || candidate.Total>pinned.Total)
                return true;
            candidate.Dispose();
            return false;
        }
    }
}
