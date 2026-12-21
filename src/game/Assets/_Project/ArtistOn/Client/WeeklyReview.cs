#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using MusicTycoon.Features.Mail;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool weeklyFixture,previewLink;
        static readonly string[] WeeklyShots={"WeeklyAlbum","WeeklyMenu","WeeklyProfile","WeeklyMail",
            "WeeklyConnect","WeeklyLink","WeeklyTrend","WeeklyOrder","WeeklyEmpty","WeeklyFans","WeeklyPending","WeeklyUnranked","WeeklyRewards","WeeklyTiers","WeeklyClaimed","WeeklyNoTitle",
            "WeeklyRewardsHelp","WeeklyTrendHelp","WeeklyOrderHelp","WeeklyShortage"};
        static string NextMonday()
        {
            var now=DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(9));
            return new DateTimeOffset(now.Date.AddDays(7-((int)now.DayOfWeek+6)%7),now.Offset).ToString("O");
        }
        void WeeklyPreview(string label)
        {
            bool help=label.EndsWith("Help",StringComparison.Ordinal);
            if(help)label=label.Substring(0,label.Length-4);
            weeklyOrigin=Page.Music;
            weeklyFixture=label!="WeeklyConnect";
            previewLink=label=="WeeklyLink";
            benefits=new Benefits{vinylBalance=125};
            feature=new Feature{expiresAt=NextMonday(),
                pick=new Pick{genreId=2,genreName="R&B",trackId=11,title="비가 그친 새벽"},
                weights=new[]{new Weight{genre=2,shareBps=3810,weightBps=2400}}};
            tracks=new[]{
                new Track{id=11,title=feature.pick.title,freeThisWeek=true,onSale=true,price=250000,vinylPrice=100},
                new Track{id=8,title="밤의 정류장",lastFeatured="2026-12-14",owned=true},
                new Track{id=5,title="햇살이 머문 자리",lastFeatured="2026-12-07",onSale=true,price=200000,vinylPrice=110},
                new Track{id=4,title="파도 소리",lastFeatured="2026-11-30"}};
            if(label is "WeeklyFans" or "WeeklyPending" or "WeeklyUnranked")
            {
                weeklyTab=WeeklyTab.Fans;
                fanStats=new FanStats{totalFans=18412,weekDelta=472,weekStart="2026-12-21",firstRankedWeek="2026-12-07"};
                string[] names={"오후의음악","블루문","모노레코드","느린파도","새벽스튜디오","수요일","물결","하루뮤직"};
                board=new FanBoard{participantCount=1642,weekStart="2026-12-14",
                    mine=new Standing{agencyId=90,rank=87,agencyName="온뮤직",netFans=823},
                    items=Enumerable.Range(0,50).Select(i=>new Standing{agencyName=i<names.Length?names[i]:"기획사 "+(i+1),agencyId=1+i,rank=i==2?2:i+1,
                    netFans=3810-(i==2?1:i)*55,titleName=i==0?"시대의 아이콘":i<3?"차트의 지배자":i<10?"스타 메이커":"트렌드세터"}).ToArray()};
                if(label=="WeeklyPending")board=null;
                if(label=="WeeklyUnranked"){board.mine=null;fanStats.weekDelta=0;}
            }
            if(label is "WeeklyRewards" or "WeeklyTiers" or "WeeklyClaimed" or "WeeklyNoTitle")
            {
                feature=null;
                weeklyTab=WeeklyTab.Rewards;
                weeklyOrigin=Page.Mail;
                showTiers=label=="WeeklyTiers";
                bool done=label=="WeeklyClaimed";
                benefits.vinylBalance=done?125:95;
                var title=new MailApi.RankingTitle{name="트렌드세터",rank=87,expiresAt=NextMonday(),
                    startsAt=TimeOf(NextMonday()).AddDays(-7).ToString("O")};
                benefits.activeTitle=label=="WeeklyNoTitle"?null:title;
                lettersAt=Time.realtimeSinceStartupAsDouble;
                weeklyLetters=label=="WeeklyNoTitle"?Array.Empty<MailApi.Letter>():new[]{
                    new MailApi.Letter{mailId=1,rankingTitle=title,itemQty=30,remainingSeconds=86400,expiresAt="01.20 00:05",claimed=done},
                    new MailApi.Letter{mailId=2,rankingTitle=new MailApi.RankingTitle{name="라이징 스타",rank=214},
                        itemQty=25,claimed=true}};
            }
            if(label=="WeeklyOrder" || label=="WeeklyShortage")buying=tracks[0];
            if(label=="WeeklyShortage")benefits.vinylBalance=0;
            if(label=="WeeklyEmpty"){feature.pick=null;tracks=Array.Empty<Track>();}
            Go(Page.Weekly);
            if(help || label=="WeeklyShortage" || label=="WeeklyTiers")VerifyVinyl(label,help);
        }

        void VerifyVinyl(string label,bool leaveOpen)
        {
            void Check(bool ok,string note)
            {
                if(!ok)throw new InvalidOperationException($"VINYL {label} {w} {note}");
            }
            var button=view.GetComponentsInChildren<Button>().Last(b=>b.name=="바이닐 안내");
            var icon=button.transform.Find("Record") as RectTransform;
            var amount=button.GetComponentsInChildren<Text>().Last().rectTransform;
            var purchase=buying;
            int balance=benefits.vinylBalance,request=requestId;
            bool tiers=showTiers;
            void Press(RectTransform target,Vector2 offset=default)
            {
                Canvas.ForceUpdateCanvases();
                // Batch review runs before the first frame. Render so GraphicRaycaster sees canvas depths.
                canvas.worldCamera.Render();
                var point=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,target.TransformPoint(target.rect.center+offset));
                var pointer=new PointerEventData(null){position=point,button=PointerEventData.InputButton.Left};
                var hits=new List<RaycastResult>();
                canvas.GetComponent<GraphicRaycaster>().Raycast(pointer,hits);
                Check(hits.Count>0,$"no hit on {target.name} point={point} depth={button.GetComponent<Image>().depth} count={GraphicRegistry.GetGraphicsForCanvas(canvas).Count}");
                // Resolve first. Closing an edit-mode dialog immediately destroys the clicked object.
                var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                if(handler!=null)ExecuteEvents.Execute(handler,pointer,ExecuteEvents.pointerClickHandler);
            }
            Check(icon!=null && button.GetComponent<RectTransform>().rect.height>=60,"small target");
            Press(icon);
            Check(vinylHelpOpen && !button.IsInteractable(),"icon or modal isolation");
            Check(vinylHelp.GetComponentsInChildren<Text>().Any(t=>t.text=="획득 방법") &&
                vinylHelp.GetComponentsInChildren<Text>().Any(t=>t.text=="사용 방법"),"content");
            Press(vinylHelp.Find("Vinyl guide") as RectTransform);
            Check(vinylHelpOpen,"inside tap dismissed");
            WeeklyBack();
            Check(!vinylHelpOpen && button.IsInteractable(),"back");
            Press(amount);
            Check(vinylHelpOpen,"balance tap");
            Press(vinylHelp,new Vector2(16-w/2,16-h/2));
            Check(!vinylHelpOpen,"outside tap");
            Press(icon);
            Press(vinylHelp.Find("Vinyl guide/닫기") as RectTransform);
            Check(!vinylHelpOpen && request==requestId && benefits.vinylBalance==balance &&
                purchase==buying && tiers==showTiers && button.IsInteractable(),"close changed state");
            if(label=="WeeklyShortage")
                Check(!view.GetComponentsInChildren<Button>().Single(t=>t.name=="바이닐 100개로 교환").interactable,"exchange guard");
            if(leaveOpen)Press(icon);
            Debug.Log($"WEEKLY VINYL PASS {label} {w}x{h}");
        }

        void WeeklyTap(string name)=>view.GetComponentsInChildren<Button>().First(b=>b.name==name && b.interactable).onClick.Invoke();
        void CheckWeekly(string label)
        {
            void Check(bool ok){if(!ok)throw new InvalidOperationException("WEEKLY failed: "+label);}
            if(label=="WeeklyAlbum"){WeeklyTap("주간 트렌드");Check(page==Page.Weekly && !WeeklyOnline);WeeklyBack();Check(page==Page.Music);}
            if(label is "WeeklyMenu" or "WeeklyProfile")
            {
                WeeklyTap("주간 팬 랭킹");Check(page==Page.Weekly && weeklyTab==WeeklyTab.Fans);
                WeeklyBack();Check(page==(label=="WeeklyMenu"?Page.Home:Page.Profile));
            }
            bool Has(string s)=>view.GetComponentsInChildren<Text>().Any(t=>t.text==s);
            if(label=="WeeklyMail")
            {
                WeeklyTap("주간 보상");Check(page==Page.Weekly && weeklyTab==WeeklyTab.Rewards);
                WeeklyBack();Check(page==Page.Mail);
            }
            if(label=="WeeklyRewards")
            {
                Check(Has("트렌드세터") && Has("95개") && Claimable(weeklyLetters[0]) && !Claimable(weeklyLetters[1]));
                WeeklyTap("보상 기준");Check(showTiers && Has("바이닐 15개") && Has("바이닐 50개"));
                WeeklyBack();Check(!showTiers && Has("받기"));
                benefits.activeTitle.expiresAt=DateTimeOffset.UtcNow.AddSeconds(-1).ToString("O");
                CheckDeadlines();Check(Has("적용 중인 칭호 없음") && Claimable(weeklyLetters[0]));
                weeklyLetters[0].remainingSeconds=0;
                Check(!Claimable(weeklyLetters[0]));
                Debug.Log("WEEKLY REWARDS PASS tiers=8 title-expiry claim-guard "+w+"x"+h);
            }
            if(label=="WeeklyClaimed")
            {
                weeklyFixture=false;
                WeeklyTap("음원 소장하러 가기");
                Check(weeklyTab==WeeklyTab.Trend && fromRewards);
                WeeklyBack();Check(weeklyTab==WeeklyTab.Rewards && !fromRewards);
                WeeklyPreview(label);
            }
            if(label=="WeeklyClaimed")Check(Has("125개") && !Has("받기"));
            if(label=="WeeklyNoTitle")Check(Has("적용 중인 칭호 없음") && !Has("받기"));
            if(label=="WeeklyFans")
            {
                Check(Has("87위") && Has("+472명") && Has("온뮤직  ·  +823명"));
                Check(view.GetComponentsInChildren<Text>().Count(t=>t.text=="2위")==2 && !Has("3위"));
                var scroll=view.GetComponentInChildren<ScrollRect>();
                Check(scroll!=null && Has("50위"));
                scroll.verticalNormalizedPosition=0;
                Canvas.ForceUpdateCanvases();
                Check(scroll.content.anchoredPosition.y>0);
                Debug.Log("WEEKLY FANS PASS ties mine-outside-top50 "+w+"x"+h);
            }
            if(label=="WeeklyLink")Check(Has("기록 연결") && Has("조회만 하기"));
            if(label=="WeeklyPending")Check(Has("정산 대기"));
            if(label=="WeeklyUnranked")Check(Has("순위 없음") && Has("0명"));
            if(label=="WeeklyTrend")
            {
                Check(CanListen(tracks[0]) && CanListen(tracks[1]) && !CanListen(tracks[2]));
                WeeklyTap("영구 소장");Check(buying==tracks[0]);
                WeeklyTap("취소");Check(buying==null && !tracks[0].owned && benefits.vinylBalance==125);
                feature.expiresAt=DateTimeOffset.UtcNow.AddSeconds(-1).ToString("O");
                Check(!CanListen(tracks[0]) && CanListen(tracks[1]));
                Debug.Log("WEEKLY MUSIC PASS free owned expired cancel "+w+"x"+h);
            }
            if(label=="WeeklyEmpty")Check(!view.GetComponentsInChildren<Button>().Any(b=>b.name=="재생"));
        }
    }
}
#endif
