using System;
using System.Linq;

namespace MusicTycoon.ArtistOn
{
    [Serializable]
    public sealed class ReleaseResult
    {
        public int track,score,index,teamPercent;
        public int[] members,tiers;
        public long cost,profit,baseNet,bandBonus,firstBonus;
    }

    public sealed partial class Agency
    {
        public MusicState music = new MusicState();
        public int[] fixedParts, previousJobs;
        public int producingTrack, receiptTrack;
        public long receiptProfit, productionStart;
        public ReleaseResult lastReleaseResult;
        public bool Producing => producingTrack>0;
        public const int SongPercent=3;
        public int CatalogPercent => (music?.Count??0)*SongPercent;
        internal bool Held(Artist x)=>Producing && x!=null && Array.IndexOf(fixedParts,x.id)>=0;
        internal bool WaitingForRest=>Producing && artists.Any(x=>Held(x) && !CanRecord(x));

        internal string StartProduction(int[] ids,long now)
        {
            if(Producing || receiptTrack>0 || Touring || rooms[3]<1)return "지금은 새 제작을 시작할 수 없어요.";
            var q=QuoteRelease(ids,now);
            int track=music.Target(music.genre);
            if(ids==null || ids.Length!=4 || !q.pass || music.Available(track))return "새 음원 해금 조건을 확인하세요.";
            if(q.cost<=0 || money<q.cost)return "제작비가 부족해요.";
            if(artists.Any(x=>ids.Contains(x.id) && !CanRecord(x) && (!Automated || rooms[4]<1)))
                return "휴식을 마치고 체력 20 이상일 때 시작하세요.";
            ResetRecording();
            producingTrack=track;
            productionStart=now;
            fixedParts=(int[])ids.Clone();
            previousJobs=new int[4];
            for(int i=0;i<4;i++)
            {
                var x=Find(ids[i]);
                previousJobs[i]=x.job;
                x.job=3;
                if(x.energy<20)Rest(x);
            }
            SyncParts();
            return "";
        }

        internal void SyncParts()
        {
            if(!Producing)return;
            music.genre=(producingTrack-1)/3;
            Array.Copy(fixedParts,0,music.lineup,music.genre*4,4);
        }

        internal void EndProduction()
        {
            if(!Producing)return;
            SyncParts();
            for(int i=0;i<4;i++)
            {
                var x=Find(fixedParts[i]);
                x.job=previousJobs[i];
            }
            producingTrack=0;
            studioTicks=0;
            music.arrangedFor[music.genre]=artists.Count;
            music.studioRoster[music.genre]=artists.Where(x=>x.Room==3).Aggregate(0,(mask,x)=>mask|(1<<x.id));
        }

        void ProductionTick(long at,RewardLedger report,TickGains live)
        {
            if(WaitingForRest || at<productionStart+30)return;
            studioTicks=Math.Min(Cycle,studioTicks+1);
            if(studioTicks<Cycle)return;
            SyncParts();
            var q=QuoteRelease(fixedParts,at);
            if(q.cost>money || !q.pass || music.Available(producingTrack))return;
            if(!ReleaseAt(fixedParts,at,out long profit,out _,out bool fresh) || !fresh)return;
            receiptTrack=producingTrack;
            receiptProfit=profit;
            lastReleaseResult=new ReleaseResult{
                track=producingTrack,score=q.score,index=q.index,teamPercent=q.teamPercent,
                members=(int[])fixedParts.Clone(),
                tiers=fixedParts.Select((id,slot)=>Find(id).Skill(Parts[music.genre][slot])).ToArray(),
                cost=q.cost,profit=profit,baseNet=q.baseNet,bandBonus=q.bandBonus,firstBonus=q.firstBonus
            };
            if(live!=null)live.recorded=true;
            if(report!=null)
            {
                long gross=q.cost+profit;
                report.studio+=gross;
                report.production+=q.cost;
                report.recordings++;
                for(int i=0;i<4;i++)report.studioByArtist[fixedParts[i]]+=gross/4+(i<gross%4?1:0);
            }
            EndProduction();
        }

#if UNITY_EDITOR
        static void VerifyProduction()
        {
            var a=TestBand(0);
            var ids=new[]{0,1,3,2};
            var x=a.Find(0);
            x.job=2;
            x.energy=1;
            if(a.StartProduction(new[]{0,1,-1,2},1000)=="" || a.StartProduction(ids,1000)!="" ||
                x.Room!=4 || a.Assign(x,1) || a.BookRecording(x))throw new InvalidOperationException("production guards");
            ids[0]=-1;
            var b=UnityEngine.JsonUtility.FromJson<Agency>(UnityEngine.JsonUtility.ToJson(a));
            a.Advance(1060);
            a.EndProduction();
            if(a.published!=0 || x.job!=2 || a.Producing || a.studioTicks!=0)throw new InvalidOperationException("cancel production");
            b.Advance(2500);
            if(b.receiptTrack!=1 || b.CatalogPercent!=SongPercent || b.published!=1 || b.contracts!=0 ||
                b.Producing || b.music.Count!=1 || b.WorkRate(1000,0)!=1030)
                throw new InvalidOperationException("offline production "+b.receiptTrack+" / "+b.WorkRate(1000,0));
            var result=UnityEngine.JsonUtility.FromJson<Agency>(UnityEngine.JsonUtility.ToJson(b)).lastReleaseResult;
            if(result==null || result.track!=1 || result.members.Length!=4 || result.tiers.Length!=4 ||
                result.score!=result.tiers.Sum(tier=>PartPoints[tier]) || result.profit!=b.receiptProfit ||
                result.profit!=result.baseNet+result.bandBonus+result.firstBonus)
                throw new InvalidOperationException("Missing or inconsistent release result");
            b.Advance(2600);
            if(b.published!=1 || b.music.Count!=1)throw new InvalidOperationException("duplicate production");
        }
#endif
    }
}
