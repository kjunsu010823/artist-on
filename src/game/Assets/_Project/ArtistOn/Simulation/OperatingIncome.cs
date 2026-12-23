using System;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal struct Rate
        {
            internal long work,tuition,recording,fee,salaries,rent,upkeep;
            internal int members;
            internal float recordingQuality;
            internal double Studio,Fixed;
            internal double Net=>work-tuition+Studio-Fixed;
        }

        bool ChargesOperatingCosts=>Automated && rooms[1]>0 && rooms[2]>0 && rooms[3]>0 && rooms[4]>0;
        long DailyPay()
        {
            long pay=0;
            foreach(int grade in staff)if(grade>=0)pay+=Salary[grade];
            return PayrollSupported?pay-3*Salary[0]:pay;
        }
        long DailyUpkeep()
        {
            long cost=0;
            foreach(int lv in rooms)if(lv>0)cost+=Maintenance[rank];
            return cost;
        }
        double StudioScale=>rooms[3]>=3?.6:rooms[3]==2?.825:1;
        long StudioCost(List<Artist> team)
        {
            double cuts=0;
            foreach(var x in team)cuts+=Cut(x);
            return (long)(RecordingFee(cuts,team.Count)*StudioScale);
        }

        // 현재 편성이 계속 운영된다고 가정해 예측한다. 분당 수익과 다음 실제 입금액은 구분하며 제작비는 Margin에 반영되어 있다.
        internal Rate Income(Artist moving=null,int destination=0,Artist outgoing=null)
        {
            Rate r=default;
            if(Touring || artists.Count==0)return r;
            List<Artist> band=null;
            foreach(var x in artists)
            {
                if(x.energy<=0)continue;
                int job=x==moving?destination:x==outgoing && x.Room==destination?0:x.Room;
                switch(job)
                {
                    case 1:r.work+=Work(x);break;
                    case 2:
                        if(x==moving || CanTrain(x))r.tuition+=LessonCost(x)*2;
                        break;
                    case 3:(band??=new List<Artist>(4)).Add(x);break;
                }
            }
            if(band!=null && !Producing)
            {
                r.members=band.Count;
                int points=0;
                foreach(var x in band)points+=PartPoints[x.Skill(RegularRecordingPart(x))];
                r.recordingQuality=100f*points/(band.Count*PartPoints[PartPoints.Length-1]);
                r.fee=StudioCost(band);
                r.recording=Margin(band);
                r.Studio=r.recording*2d/Cycle;
            }
            if(ChargesOperatingCosts)
            {
                r.salaries=DailyPay();
                r.rent=Rent[rank];
                r.upkeep=DailyUpkeep();
                r.Fixed=(r.salaries+r.rent+r.upkeep)/1440d;
            }
            return r;
        }

        // 예약 확인 화면에서만 현재 녹음 주기 종료까지 재현하며 다른 예약, 체력, 제작비도 포함한다.
        internal Rate? AfterBooking(Artist candidate)
        {
            var future=UnityEngine.JsonUtility.FromJson<Agency>(UnityEngine.JsonUtility.ToJson(this));
            var join=future.Find(candidate.id);
            if(join==null || (!join.joinNextRecording && !future.BookRecording(join)))return null;
            future.Advance(future.clock+(future.Cycle-future.studioTicks)*30L);
            return join.Room==3?future.Income():(Rate?)null;
        }

        static bool CanTrain(Artist x)
        {
            if(x.xp[x.session]<x.Cap(x.session))return true;
            if(x.follow)
                for(int i=0;i<Sessions.Length;i++)if(x.xp[i]<x.Cap(i))return true;
            return false;
        }
    }
}
