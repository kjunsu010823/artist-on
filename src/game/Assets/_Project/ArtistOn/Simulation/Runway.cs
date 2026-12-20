using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal const int ForecastHours=24;
        // 只在打开或刷新账本时计算。-1 表示窗口内未发生；停止任务不等于现金耗尽。
        internal (int emptySeconds,int blockedSeconds,string blockedCost) Runway(long now)
        {
            if(money<=0)return (0,-1,"");
            if(Touring || artists.Count==0)return (-1,-1,"");

            // 使用与存档相同的深拷贝隔离技能、候场、体力、工资余数及随机状态。
            // 不执行竞拍结算、手动发片或其他一次性收支。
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
                // 同一结算内制作费先付、收益随后入账，不能用中途余额判断。
                if(future.money<=0)return (t,blocked,cost);
            }
            return (-1,blocked,cost);
        }
    }
}
