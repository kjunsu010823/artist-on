using System;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    [Serializable]
    public sealed class Resume
    {
        public int id,grade,original;
    }

    public sealed partial class Agency
    {
        public List<Resume> offers=new();
        public int misses, lastSearch;
        public long lastScoutRefund, lastScoutFee;
        public bool premium;
        public int auctionId=-1;
        public long bid, due, nextBid;
        public string settlement="";
        public bool Advanced => rank==3 && rooms[0]>=3 && staff[1]==3;
        static readonly double[] ScoutWeights={.2,.5,.8,1};
        internal static double ScoutBasePercent(int grade)=>ScoutWeights[grade];
        internal double ScoutPromotionChance=>staff[1]<0 ? 0 : .01*(rooms[0]==1?.5:rooms[0]==2?.8:1)*
            ScoutBasePercent(Math.Min(rank,staff[1]))*LuckMultiplier;
        public double LuckMultiplier => 1+Luck/64d;
        public int Luck
        {
            get
            {
                double n=0;
                foreach(var a in artists)n+=Bonus(a,4);
                return (int)Math.Round(n*100);
            }
        }
        public long SearchFee => 20000L << (rank*3);
        public long Signing => 30000L << (rank*3);
        public int RegularLimit => Math.Min(2,Math.Min(rank+1,rooms[0]));
        public double SChance
        {
            get
            {
                if(Max && misses>=99)return 1;
                double p=!Max||misses<70?.001:misses<90?.01:.10;
                return p*LuckMultiplier;
            }
        }
        bool Chance(double p) => Roll(1000000)<p*1000000;
        public bool Eligible(int id,int top)
        {
            var x=Find(id);
            return x==null||x.potential<top;
        }
        public int Remaining(int top)
        {
            int n=0;
            for(int i=0;i<4;i++)if(Eligible(i,top))n++;
            return n;
        }
        public bool CanSign(Resume r) => !Touring && r!=null && offers.Contains(r) && Eligible(r.id,r.grade) &&
            (premium || money>=Signing);
        public long ScoutAbandonRefund=>offers.Count>0 ? lastScoutFee/2 : 0;
        public bool AbandonScout()
        {
            if(Touring || offers.Count==0)return false;
            RefundScoutBundle();
            offers.Clear();
            return true;
        }
        void RefundScoutBundle()
        {
            long refund=lastScoutFee/2;
            money+=refund;
            spent-=refund;
            lastScoutRefund+=refund;
            lastScoutFee=0;
        }
        public string Search(bool high,bool untilS,bool abandon=false)
        {
            if(Touring)return "시설 안내를 먼저 마쳐 주세요.";
            if(artists.Count==0)return "첫 멤버를 먼저 골라 주세요.";
            if(high&&!Advanced)return "기획사와 스카우터 S, 기획실 Lv.3에서 열려요.";
            if(Remaining(high?3:RegularLimit)==0)return "현재 영입 가능한 잠재 등급을 모두 달성했어요.";
            if(!abandon && offers.Exists(r=>r.grade==3 && Eligible(r.id,3)))return "S 후보의 계약을 먼저 완료해 주세요.";
            long fee=SearchFee*(high?10:1);
            if(money+ScoutAbandonRefund<fee+(high?0:Signing))return "탐색 및 계약에 필요한 자금이 부족해요.";
            AbandonScout();
            lastSearch=0;premium=high;
            lastScoutRefund=0;
            // Limit the batch to the number of bundles affordable before any refunds.
            int max=high&&untilS?(int)Math.Min(100,money/fee):1;
            double promote=ScoutPromotionChance;
            do
            {
                if(!Spend(fee))break;
                lastSearch++;
                lastScoutFee=fee;
                offers.Clear();
                var ids=new List<int>{0,1,2,3};
                for(int i=3;i>0;i--)
                {
                    int j=Roll(i+1);int tmp=ids[i];ids[i]=ids[j];ids[j]=tmp;
                }
                int slot=high ? ids.FindIndex(i=>Eligible(i,3)) : -1;
                bool hit=high && Chance(SChance);
                if(high)misses=hit?0:Math.Min(99,misses+1);
                for(int i=0;i<5;i++)
                {
                    int id=i<4?ids[i]:Roll(4);
                    int g=high ? i==slot?2:Roll(100)<65?1:2 :
                        RegularLimit==1?(Roll(100)<30?1:0):(Roll(100)<20?2:Roll(100)<55?1:0);
                    int end=hit&&i==slot?3:g<RegularLimit&&Chance(promote)?g+1:g;
                    offers.Add(new Resume{id=id,grade=end,original=g});
                }
                if(!offers.Exists(r=>Eligible(r.id,r.grade)))
                {
                    // A failed bundle returns half its own search fee, immediately and once.
                    RefundScoutBundle();
                }
                if(hit)break;
            }while(lastSearch<max);
            return "";
        }
        public bool Sign(Resume r)
        {
            if(!CanSign(r)||(!premium&&!Spend(Signing)))return false;
            Contract(r.id,r.grade);
            offers.Clear();
            lastScoutFee=0;
            return true;
        }
        void Contract(int id,int grade)
        {
            var x=Find(id);
            if(x==null)AddArtist(id,grade);
            else if(grade>x.potential)
            {
                x.potential=grade;
                x.pendingPotential=grade;
            }
        }

        // Local agent, not another player. Reserve the bid up front, settle once on the next visit.
        public const long StartingBid=1_000_000, Increment=50_000;
        public static int Lot(long now,int index) => (int)((now/21600+index)%4);
        public string Bid(int id,long value,long now)
        {
            if(Touring)return "시설 안내를 먼저 마쳐 주세요.";
            if(rank!=3||!Eligible(id,3)||auctionId>=0||now<nextBid)return "현재 이 입찰에 참여할 수 없어요.";
            if(id!=Lot(now,0)&&id!=Lot(now,1)&&id!=Lot(now,2))return "새 경매 회차가 열렸어요.";
            if(value<StartingBid||(value-StartingBid)%Increment!=0||!Spend(value))return "입찰 금액과 잔액을 확인해 주세요.";
            bid=value;auctionId=id;due=(now/21600+1)*21600;settlement="";
            return "";
        }
        public bool Settle(long now)
        {
            if(auctionId<0||now<due)return false;
            // Finish outstanding pre-update mock bids on their original scale.
            int roll=Roll(13);
            long rival=bid>=12_000_000_000L?12_000_000_000L+roll*500_000_000L:StartingBid+roll*Increment;
            if(Eligible(auctionId,3)&&bid>=rival)
            {
                Contract(auctionId,3); nextBid=due+72*3600;
                settlement=Names[auctionId]+" 잠재 S 계약 완료";
            }
            else
            {
                money+=bid; spent-=bid;
                settlement=Names[auctionId]+" 유찰 · 예치금 전액 반환";
            }
            auctionId=-1;bid=0;due=0;
            return true;
        }
    }
}
