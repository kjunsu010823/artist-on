using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal const int ForecastHours=24;
        // 원장을 열거나 갱신할 때만 계산한다. -1은 예측 기간 안에 발생하지 않음을 뜻하며 업무 중단과 잔액 소진은 구분한다.
        internal (int emptySeconds,int blockedSeconds,string blockedCost) Runway(long now)
        {
            if(money<=0)return (0,-1,"");
            if(Touring || artists.Count==0)return (-1,-1,"");

            // 저장 데이터와 동일한 깊은 복사를 사용해 숙련도, 녹음 대기, 체력, 급여 잔여 소수점, 난수 상태를 격리한다.
            // 경매 정산, 수동 발매, 기타 일회성 수입과 지출은 실행하지 않는다.
            var future=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(this));
            const int step=30;
            int recovered=(int)Math.Clamp(recoveryClock-clock,0L,step-1);
            int elapsed=clock==0?0:(int)Math.Clamp(now-clock,(long)recovered,step-1);
            int blocked=-1;
            string cost="";
            for(int t=step-elapsed;t<=ForecastHours*3600;t+=step)
            {
                string miss=future.Tick(null,step-recovered,forecast:true);
                recovered=0;
                if(blocked<0 && miss!=null){blocked=t;cost=miss;}
                // 같은 정산 안에서는 제작비를 먼저 지급하고 수익이 뒤이어 입금되므로 중간 잔액으로 판단하지 않는다.
                if(future.money<=0)return (t,blocked,cost);
            }
            return (-1,blocked,cost);
        }
    }
}
