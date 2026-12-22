using System;
using System.Linq;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal const int BandPercent=30, NewSongPercent=10;
        const int MaxTeamPercent=10;
        internal struct ReleaseQuote
        {
            internal int[] ids;
            internal int duet,parts,score,index,teamPercent,studioTicks;
            internal long at,cost,profit,baseNet,bandBonus,firstBonus;
            internal bool pass;
            internal string block;
        }

        int TeamPercent(int[] slots)
        {
            int sum=0;
            for(int i=0;i<3;i++)
                for(int j=i+1;j<4;j++)sum+=BondPoints(slots[i],slots[j]);
            return sum*MaxTeamPercent/(6*Close);
        }
        static long BandPremium(long net,int teamwork) => Math.Max(0,net)*(BandPercent+teamwork)/100;

        // Use one timestamp for the cooldown and unlock. Founding uses a separate grant.
        internal ReleaseQuote QuoteRelease(int[] ids,long at)
        {
            music??=new MusicState();
            var q=new ReleaseQuote { ids=ids,at=Math.Max(1L,at),cost=RecordCost(ids) };
            int style=music.genre,target=music.Target(style);
            if(q.cost==0)return q;
            var team=artists.FindAll(x=>Array.IndexOf(ids,x.id)>=0);
            foreach(var member in team)
            {
                int slot=Array.IndexOf(ids,member.id);
                q.score+=PartPoints[member.Skill(Parts[style][slot])];
                if(member.job==3)q.studioTicks=studioTicks;
            }
            q.parts=team.Count;
            q.index=MusicState.Index(q.score,rank,staff[3]);
            q.pass=MusicState.Qualifies(target,q.parts,q.score,q.index);
            q.duet=Duet(ids,out _,out _);
            long net=q.baseNet=Margin(team,ids);
            q.profit=net+Premium(net,q.duet);
            if(q.parts==4)
            {
                q.teamPercent=TeamPercent(ids);
                if(q.pass && !music.Available(target))q.firstBonus=Math.Max(0,net)*NewSongPercent/100;
                q.bandBonus=BandPremium(net,q.teamPercent);
                q.profit+=q.bandBonus+q.firstBonus;
            }
            return q;
        }

        // Pay the first-unlock bonus only when Commit adds a new song.
        internal bool ReleaseAt(int[] ids,long at,out long profit,out string reason,out bool fresh)
        {
            fresh=false;
            var q=QuoteRelease(ids,at);
            if(!SettleRelease(ids,false,out profit,out reason))return false;
            fresh=music.Commit(music.genre,q.parts,q.score,q.index,q.at);
            if(fresh)
            {
                RememberAlbum(invitations[invitations.Count-1]);
                Give(q.firstBonus);
                profit+=q.firstBonus;
            }
            return true;
        }

#if UNITY_EDITOR
        internal static Agency TestBand(int affinity)
        {
            var a=new Agency{money=900000,clock=1000,guided=false,rooms=new[]{1,1,1,1,1},staff=new[]{0,0,0,0}};
            Puzzles.Init(a);
            for(int i=0;i<4;i++)
            {
                var member=new Artist{id=i,name=Names[i],potential=1};
                member.xp[member.Main]=120;
                a.artists.Add(member);
            }
            a.Together(15,affinity);
            return a;
        }

        static void VerifyBandReleases()
        {
            VerifyProduction();
            foreach(int affinity in new[]{0,15,30})
            {
                var a=TestBand(affinity);
                int[] ids={0,1,3,2};
                long expected=70000+affinity/3*500;
                long quote=a.EstimateReleaseProfit(ids),cash=a.money;
                if(!a.Release(ids,out long paid,out _) || paid!=expected || quote!=paid || a.money!=cash+paid ||
                   a.music.releases!=1 || a.music.Count!=1 || !a.music.Available(1) || a.spent!=40000 ||
                   a.earned!=paid+40000 || a.artists.Any(x=>x.energy!=100) || a.LastDuetBonus!=0)
                    throw new InvalidOperationException("Band accounting");
                var first=a.NextShow;
                if(first==null || !first.IsBand || first.track!=1 || first.newFans!=68 || first.income!=4080 ||
                   !first.band.SequenceEqual(ids) || first.Role(3)!=2 || first.Role(2)!=3)
                    throw new InvalidOperationException("Full session invitation");
                var replay=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(a));
                Puzzles.Init(replay);
                quote=replay.EstimateReleaseProfit(ids);
                if(!replay.Release(ids,out paid,out _) || paid!=expected-5000 || quote!=paid || replay.music.Count!=1 ||
                   replay.music.releases!=2 || replay.invitations.Count!=2 || replay.NextShow.track!=1 ||
                   replay.NextShow.Role(2)!=3 || replay.invitations[1].track!=2)
                    throw new InvalidOperationException("First release after reload");
                replay.music.genre=1;
                Array.Reverse(ids);
                if(first.Role(0)!=0 || replay.NextShow.Role(3)!=2 || replay.CompleteShow(2) ||
                   !replay.CompleteShow(1) || replay.CompleteShow(1) || replay.fans!=68 || replay.NextShow.number!=2)
                    throw new InvalidOperationException("Full session order");
                if(affinity==Close)
                {
                    var pairs=TestBand(Close);
                    if(!pairs.Release(new[]{0,1,-1,-1},out long left,out _) ||
                       !pairs.Release(new[]{-1,-1,3,2},out long right,out _) ||
                       pairs.artists.Any(x=>x.energy!=100) || pairs.music.Count!=0 || left+right>=paid)
                        throw new InvalidOperationException("Band vs two duos release");
                    long balance=pairs.money;
                    if(!pairs.CompleteShow(1) || !pairs.CompleteShow(2) ||
                       pairs.fans>=first.newFans || pairs.money-balance>=first.income)
                        throw new InvalidOperationException("Band vs two duos encore");
                    Debug.Log($"BAND COMPARISON PASS twoDuos={left+right} fans={pairs.fans} show={pairs.money-balance} sameEnergy=80");
                }
                Debug.Log($"BAND PASS affinity={affinity} fresh={expected} repeat={paid} fans={first.newFans} show={first.income}");
            }
            var blocked=TestBand(30);
            blocked.money=39999;
            if(blocked.Release(new[]{0,1,3,2},out _,out _) || blocked.money!=39999 || blocked.music.Count!=0 ||
               blocked.music.releases!=0 || blocked.NextShow!=null || blocked.published!=0)
                throw new InvalidOperationException("Blocked band release");
            var sparse=TestBand(0);
            sparse.music=null;
            if(sparse.Release(new[]{-1,-1,-1,-1},out _,out _) || !sparse.Release(new[]{0},out _,out _) ||
               sparse.NextShow!=null || sparse.music.Count!=0 || sparse.music.releases!=1)
                throw new InvalidOperationException("Sparse lineup");
        }
#endif
    }
}
