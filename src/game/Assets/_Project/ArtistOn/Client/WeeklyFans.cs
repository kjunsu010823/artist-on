using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        [Serializable] sealed class FanStats
        {
            public long totalFans,weekDelta;
            public string weekStart,firstRankedWeek;
        }
        [Serializable] sealed class Standing
        {
            public int rank;
            public long agencyId,netFans;
            public string agencyName,titleName;
        }
        [Serializable] sealed class FanBoard
        {
            public string weekStart;
            public int participantCount;
            public Standing mine;
            public Standing[] items;
        }
        FanStats fanStats;
        FanBoard board;
        IEnumerator FetchFans(int id)
        {
            ApiError error=null;
            FanStats profile=null;
            FanBoard ranking=null;
            yield return ApiClient.Get<FanStats>(Market+"fans",x=>profile=x,e=>error=e);
            if(!Current(id))yield break;
            if(error!=null){FailedWeekly(error);yield break;}
            yield return ApiClient.Get<FanBoard>(Market+"fans/weekly",x=>ranking=x,e=>error=e);
            if(!Current(id))yield break;
            if(error!=null && error.code!="FAN_RANK_NOT_READY"){FailedWeekly(error);yield break;}
            fanStats=profile;
            board=ranking;
        }

        static string Delta(long delta)=>delta.ToString("+#,0;-#,0;0")+"명";
        static string WeekLabel(string monday)=>DateTime.TryParse(monday,out var d)?
            $"{d:M월 d일} – {d.AddDays(6):M월 d일}":"";
        void FansPage(RectTransform body,float width,float height)
        {
            float half=(width-12)/2;
            var now=Plate(body,"This week",0,0,half,166,Theme.Hex(0x173B3D),20);
            Txt(now,"이번 주 팬 순증",21,Mint,22,11,half-44,40,true);
            string label=SyncLabel();
            if(label=="기록 연결")Btn(now,label,half-136,84,120,64,()=>{declinedVersion=-1;ReloadWeekly();},2);
            else Txt(now,label,18,Theme.Ink,half-176,12,158,40).alignment=TextAnchor.MiddleRight;
            Txt(now,Delta(fanStats.weekDelta),34,Theme.Ink,22,53,half-44,54,true);
            Txt(now,$"온라인 팬  {fanStats.totalFans:N0}명",20,Theme.Ink,22,111,half-44,38);
            var mine=board?.mine;
            var last=Plate(body,"My rank",half+12,0,half,166,Theme.Hex(0x2A2847),20);
            Txt(last,"지난주 내 순위",21,Lilac,22,11,half-44,40,true);
            Txt(last,mine!=null?$"{mine.rank:N0}위":board==null?"정산 대기":"순위 없음",32,Theme.Ink,22,53,half-44,54,true);
            Txt(last,mine!=null?mine.agencyName+"  ·  "+Delta(mine.netFans):"팬 순증이 1명 이상이면 참여해요",20,Theme.Ink,22,111,half-44,38);
            Txt(body,"지난주 TOP 50",24,Theme.Ink,4,182,224,48,true);
            if(board!=null)
                Txt(body,$"{WeekLabel(board.weekStart)}   ·   {board.participantCount:N0}곳 참여",20,Theme.Muted,228,182,width-232,48).alignment=TextAnchor.MiddleRight;
            if(board?.items==null || board.items.Length==0)
            {
                bool initial=String.CompareOrdinal(fanStats.weekStart,fanStats.firstRankedWeek)<=0;
                string message=board!=null?"지난주에는 참여한 기획사가 없어요.":initial?
                    "첫 집계 주간  ·  "+WeekLabel(fanStats.firstRankedWeek):"지난주 순위를 정산하고 있어요.";
                Txt(body,message,24,Theme.Ink,10,250,width-20,90,true,true);
                Txt(body,"정식 발매 후 앙코르 공연을 마치면 팬이 늘어요.",20,Theme.Muted,10,342,width-20,70,false,true);
                return;
            }
            var list=MemberScroll(null,body,236,width,height-236,board.items.Length*73);
            for(int i=0;i<board.items.Length;i++)
            {
                var item=board.items[i];
                bool own=mine?.agencyId==item.agencyId;
                var row=Plate(list,"Standing "+item.agencyId,0,i*73,width-12,68,own?Theme.Hex(0x21403E):Theme.Surface);
                Txt(row,item.rank+"위",23,item.rank<=3?Theme.Amber:Theme.Muted,6,0,92,68,true,true);
                bool title=!string.IsNullOrEmpty(item.titleName);
                Txt(row,item.agencyName+(own?"  ·  나":""),22,own?Mint:Theme.Ink,104,0,width-336,title?38:68,true);
                if(title)Txt(row,item.titleName,18,Lilac,104,35,width-336,30);
                Txt(row,Delta(item.netFans),23,Mint,width-228,0,192,68,true).alignment=TextAnchor.MiddleRight;
            }
        }
    }
}
