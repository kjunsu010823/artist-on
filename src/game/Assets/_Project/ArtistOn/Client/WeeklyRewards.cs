using System;
using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Mail;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        MailApi.Letter[] weeklyLetters;
        double lettersAt;
        bool showTiers;
        // Display only. The server fixes the actual title and amount at settlement.
        static readonly (string group,string name,int vinyl)[] TierGuide={
            ("1위","시대의 아이콘",50),("2위","차트의 지배자",45),("3위","흥행의 주역",40),
            ("4~10위","스타 메이커",35),("상위 10%","트렌드세터",30),("상위 30%","라이징 스타",25),
            ("상위 50%","주목받는 기획사",20),("참여","꿈을 키우는 기획사",15)};
        bool Active(MailApi.RankingTitle title)=>title!=null && TimeOf(title.startsAt)<=DateTimeOffset.UtcNow &&
             TimeOf(title.expiresAt)>DateTimeOffset.UtcNow;
        bool Claimable(MailApi.Letter m)=>!m.claimed && m.rankingTitle!=null && m.itemQty>0 &&
            (m.remainingSeconds<0 || m.remainingSeconds>Time.realtimeSinceStartupAsDouble-lettersAt);
        void CheckDeadlines()
        {
            if(benefits==null || weeklyLetters==null)return;
            bool redraw=false;
            if(benefits.activeTitle!=null && TimeOf(benefits.activeTitle.expiresAt)<=DateTimeOffset.UtcNow)
            {benefits.activeTitle=null;redraw=true;}
            foreach(var m in weeklyLetters)
                if(m.remainingSeconds>0 && !m.claimed && !Claimable(m)){m.remainingSeconds=0;redraw=true;}
            if(redraw)Go(Page.Weekly);
        }

        IEnumerator FetchRewards(MailApi.Letter claim=null)
        {
            int id=requestId;
            MailApi.Board mail=null;
            Benefits latest=null;
            ApiError error=null;
            if(claim==null)yield return MailApi.Get(x=>mail=x,e=>error=e);
            else
            {
                if(!Claimable(claim) || !weeklyLetters.Contains(claim)){weeklyError="우편을 다시 확인하세요.";yield break;}
                yield return MailApi.Claim(claim.mailId,x=>mail=x,e=>error=e);
            }
            if(!Current(id))yield break;
            if(error!=null){FailedWeekly(error);yield break;}
            if(mail==null || !mail.Valid){weeklyError="우편함을 다시 확인하세요.";yield break;}
            lettersAt=Time.realtimeSinceStartupAsDouble;
            weeklyLetters=mail.mails.Where(m=>m.rankingTitle!=null && m.rankingTitle.rank>0 && m.itemQty>0).ToArray();
            yield return ApiClient.Get<Benefits>(Market+"fans/rewards",x=>latest=x,e=>error=e);
            if(!Current(id))yield break;
            if(error!=null){FailedWeekly(error);yield break;}
            benefits=latest;
            if(claim!=null)weeklyNotice=$"수령 완료  ·  보유 바이닐 {benefits.vinylBalance:N0}개";
        }

        void RewardsPage(RectTransform body,float width,float height)
        {
            var title=benefits.activeTitle;
            bool active=Active(title);
            float part=width*.58f;
            var head=Plate(body,"Title",0,0,part-6,172,Theme.Hex(0x302947),20);
            Txt(head,"이번 주 칭호  ·  7일 자동 적용",20,Lilac,22,14,part-50,36,true);
            Txt(head,active?title.name:"적용 중인 칭호 없음",29,Theme.Ink,22,54,part-50,54,true);
            Txt(head,active?$"{title.rank:N0}위  ·  {Korea(title.expiresAt)}까지 (한국 시간)":"지난주 팬 순증으로 결정돼요.",20,Theme.Ink,22,114,part-50,40);
            var balance=Plate(body,"Vinyl",part+6,0,width-part-6,172,Theme.Hex(0x213449),20);
            Ui.Place(Ui.Record(balance,64,Theme.Amber),16,18,64,64);
            Txt(balance,"보유 바이닐",19,Theme.Ink,92,12,width-part-116,34,true);
            Txt(balance,$"{benefits.vinylBalance:N0}개",27,Theme.Amber,92,44,width-part-116,42,true);
            Btn(balance,"음원 소장하러 가기",14,96,width-part-34,62,()=>OpenWeekly(WeeklyTab.Trend,weeklyOrigin),2);
            Txt(body,showTiers?"순위별 보상":"바이닐 우편",25,Theme.Ink,4,190,width-212,62,true);
            Btn(body,showTiers?"우편 보기":"보상 기준",width-184,190,184,62,()=>{showTiers=!showTiers;Go(Page.Weekly);});
            if(showTiers)
            {
                Txt(body,"팬이 1명 이상 늘면 해당하는 구간 중 가장 높은 보상을 받아요.",20,Theme.Muted,4,258,width-8,42);
                var tiers=MemberScroll(null,body,310,width,height-310,TierGuide.Length*68);
                for(int i=0;i<TierGuide.Length;i++)
                {
                    var tier=TierGuide[i];
                    var row=Plate(tiers,"Tier "+i,0,i*68,width-12,60,Theme.Surface);
                    Txt(row,tier.group,21,i<3?Theme.Amber:Mint,20,0,148,60,true);
                    Txt(row,tier.name,21,Theme.Ink,176,0,width-390,60,true);
                    Txt(row,$"바이닐 {tier.vinyl}개",21,Theme.Amber,width-206,0,168,60,true).alignment=TextAnchor.MiddleRight;
                }
                return;
            }
            if(weeklyLetters.Length==0)
            {
                Txt(body,"도착한 주간 보상 우편이 없어요.",23,Theme.Ink,0,304,width,60,true,true);
                Txt(body,"칭호는 7일간 적용되고 받은 바이닐은 계속 보관돼요.",20,Theme.Muted,0,368,width,50,false,true);
                return;
            }
            var list=MemberScroll(null,body,270,width,height-270,weeklyLetters.Length*120);
            for(int i=0;i<weeklyLetters.Length;i++)
            {
                var letter=weeklyLetters[i];
                var reward=letter.rankingTitle;
                var row=Plate(list,"Mail "+letter.mailId,0,i*120,width-12,110,Theme.Surface);
                bool available=Claimable(letter);
                Txt(row,$"{reward.rank:N0}위  ·  {reward.name}",22,Theme.Ink,20,8,width-250,44,true);
                string date=letter.claimed?"수령 완료":available?letter.expiresAt+"까지 (한국 시간)":"기한 만료";
                Txt(row,$"바이닐 {letter.itemQty}개   ·   "+date,20,available?Theme.Amber:Theme.Muted,20,56,width-250,40);
                Btn(row,letter.claimed?"수령 완료":available?"받기":"만료",width-214,22,180,66,
                    available?()=>RunWeekly(FetchRewards(letter)):null,1);
            }
        }
    }
}
