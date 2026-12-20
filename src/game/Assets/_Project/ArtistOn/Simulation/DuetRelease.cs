using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal long LastDuetBonus {get;private set;}
        internal int BondPoints(int x,int y)
        {
            int k=Pair(x,y);
            return bonds==null || k<0 || k>=bonds.Length ? 0 : Math.Clamp(bonds[k],0,Close);
        }

        // Keep the original four-part unlock and session calculation. Only the margin earns a premium.
        internal int Duet(int[] slots,out int lead,out int partner)
        {
            lead=partner=-1;
            if(slots==null)return 0;
            foreach(int id in slots)
            {
                if(id==-1)continue;
                if(id<0 || id>3 || id==lead || partner>=0)return 0;
                if(lead<0)lead=id;else partner=id;
            }
            return Friendship(lead,partner);
        }

        static long Premium(long net,int tier) => Math.Max(0,net)*tier/10;
        long ReleaseNet(System.Collections.Generic.List<Artist> team,int[] slots,out long extra,bool sponsored)
        {
            long net=Margin(team,slots);
            extra=Premium(net,Duet(slots,out _,out _));
            return net+extra+(team.Count==4 && !sponsored ? BandPremium(net,TeamPercent(slots)) : 0);
        }

#if UNITY_EDITOR
        internal static void VerifyDuet()
        {
            var a=new Agency{clock=1000};
            Puzzles.Init(a);a.StartAgency(0);a.AdvanceTour(1000,true);
            a.artists.Add(new Artist{id=1,name=Names[1]});
            a.artists.Add(new Artist{id=2,name=Names[2]});
            int[] ids={0,-1,1,-1};
            var normal=a.EstimateReleaseProfit(ids);
            a.Together(3,9);
            if(normal<=0 || a.EstimateReleaseProfit(ids)!=normal)throw new InvalidOperationException("Early duet");
            a.Together(3,1);
            if(a.EstimateReleaseProfit(ids)!=normal+normal/10 || a.Duet(new[]{1,0,2,-1},out _,out _)!=0 ||
               a.Duet(new[]{1,1,-1,-1},out _,out _)!=0)throw new InvalidOperationException("Duet identity");
            a.money=0;
            if(a.Release(ids,out _,out _) || a.BondPoints(0,1)!=10)throw new InvalidOperationException("Blocked duet");
            a.money=900000;
            long balance=a.money;
            if(!a.Release(ids,out long paid,out _) || paid!=normal+normal/10 || a.money!=balance+paid ||
                a.BondPoints(1,0)!=16 || a.BondPoints(1,2)!=0 || a.music.Count!=0 || a.published!=1)
                throw new InvalidOperationException("Duet payout");
            a.Together(3,14);
            if(a.EstimateReleaseProfit(ids)!=normal+normal/5 || Premium(-1,2)!=0)
                throw new InvalidOperationException("Duet cap");
            Debug.Log("DUET PASS tiers=0,10,20 blocked=ok order=ok margin=ok fullTrackLocked=ok");
        }
#endif
    }
}
