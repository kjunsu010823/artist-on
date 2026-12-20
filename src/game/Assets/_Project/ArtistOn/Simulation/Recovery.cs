using System;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        // The economy still settles every 30s. Recovery also consumes the partial
        // interval after the last settlement, which must survive saving and reload.
        public long recoveryClock;
        [NonSerialized] internal bool restCompleted;
        [NonSerialized] internal float recoveryFraction;

        public static int FullRestSeconds(int level) => level >= 3 ? 60 : level == 2 ? 120 : 240;
        int RecoveryUnits => 240 / FullRestSeconds(rooms[4]);
        public int CurrentEnergy(Artist x) => Math.Clamp(x.energy,0,120);
        public float RecoveryEnergy(Artist x)
        {
            if(x.rest<=0) return CurrentEnergy(x);
            return Math.Clamp(x.energy + .5f*(x.halfEnergy + RecoveryUnits * recoveryFraction),0f,120f);
        }
        public int RestSecondsLeft(Artist x)
        {
            return x.rest<=0 ? 0 : RestDuration(x);
        }
        internal int RestDuration(Artist x)
        {
            int rate=RecoveryUnits;
            return Math.Max(0,(2*(120-x.energy)-x.halfEnergy+rate-1)/rate);
        }
        void UpdateRestTicks(Artist x)
        {
            x.rest=1;
            x.rest=Math.Max(1,(RestSecondsLeft(x)+29)/30);
        }
        void RestoreRecovery()
        {
            foreach(var x in artists)
            {
                if(x.rest<=0)continue;
                if(recoveryClock==0)
                {
                    // Legacy saves changed energy only at the end. Credit elapsed
                    // rest based on their old 60 / 40 / 30 tick countdown.
                    int rate=rooms[4]>=3 ? 4 : rooms[4]==2 ? 3 : 2;
                    x.energy=Math.Max(x.energy,120-Math.Min(60,x.rest)*rate);
                }
                x.joinNextRecording=false;
                if(!Automated || x.job==4)x.job=0;
                UpdateRestTicks(x);
            }
            recoveryClock=Math.Max(clock,recoveryClock);
        }

        // A member who finishes exactly on the settlement boundary does not
        // also earn income for the work interval just spent resting.
        bool Recover(Artist x,int seconds)
        {
            int left=RestSecondsLeft(x);
            if(seconds<left)
            {
                int units=x.halfEnergy+seconds*RecoveryUnits;
                x.energy+=units/2;
                x.halfEnergy=units%2;
                UpdateRestTicks(x);
                return true;
            }
            x.energy=120;
            x.rest=x.halfEnergy=x.progress=0;
            if(!Automated || x.job==4)x.job=0;
            restCompleted=true;
            return seconds==left;
        }
    }
}
