#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool weeklyFixture,previewLink,previewWeeklyBadge;
        static readonly string[] WeeklyShots={"WeeklyAlbum","WeeklyMenu","WeeklyProfile","WeeklyMail",
            "WeeklyConnect","WeeklyLink","WeeklyTrend","WeeklyOrder","WeeklyEmpty",
            "WeeklyTrendHelp","WeeklyOrderHelp","WeeklyShortage","WeeklyPlaying","WeeklyPaused","WeeklyPast","WeeklyHome"};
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
            benefits=new Benefits{vinylBalance=125,serverBalance=750000};
            feature=new Feature{expiresAt=NextMonday(),
                pick=new Pick{genreId=2,genreName="R&B",trackId=11,title="비가 그친 새벽"},
                weights=new[]{new Weight{genre=1,shareBps=6190,weightBps=7600},new Weight{genre=2,shareBps=3810,weightBps=2400}}};
            tracks=new[]{
                new Track{id=11,genreId=2,genreCode="RNB",title=feature.pick.title,freeThisWeek=true,onSale=true,price=250000,vinylPrice=100},
                new Track{id=8,genreId=1,genreCode="BALLAD",title="밤의 정류장",lastFeatured="2026-12-14",owned=true},
                new Track{id=5,genreId=2,genreCode="RNB",title="햇살이 머문 자리",lastFeatured="2026-12-07",onSale=true,price=200000,vinylPrice=110},
                new Track{id=4,genreId=1,genreCode="BALLAD",title="파도 소리",lastFeatured="2026-11-30"}};
            if(label=="WeeklyOrder" || label=="WeeklyShortage")buying=tracks[0];
            if(label=="WeeklyShortage"){benefits.vinylBalance=0;benefits.serverBalance=50000;}
            if(label=="WeeklyPast")weeklyScroll=1;
            if(label=="WeeklyEmpty"){feature.pick=null;tracks=Array.Empty<Track>();}
            if(label=="WeeklyPlaying" || label=="WeeklyPaused")
            {
                stream=gameObject.AddComponent<AudioSource>();stream.playOnAwake=false;
                stream.clip=AudioClip.Create("Review duration",180*8000,1,8000,false);
                stream.timeSamples=64*8000;playing=tracks[0];weeklyPaused=label=="WeeklyPaused";
            }
            Go(Page.Weekly);
            if(help || label=="WeeklyShortage")VerifyVinyl(label,help);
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
                purchase==buying && button.IsInteractable(),"close changed state");
            if(label=="WeeklyShortage")
                {
                Check(!view.GetComponentsInChildren<Button>().Single(t=>t.name=="바이닐 100개로 교환").interactable,"exchange guard");
                Check(!view.GetComponentsInChildren<Button>().Single(t=>t.name=="서버 자금 250,000원으로 구매").interactable,"gold guard");
            }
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
                WeeklyTap("주간 트렌드");Check(page==Page.Weekly);
                WeeklyBack();Check(page==(label=="WeeklyMenu"?Page.Music:Page.Profile));
            }
            bool Has(string s)=>view.GetComponentsInChildren<Text>().Any(t=>t.text==s);
            Check(!Has("주간 보상") && !Has("주간 팬 랭킹"));
            if(label=="WeeklyLink")Check(Has("기록 연결") && Has("조회만 하기"));
            if(label=="WeeklyTrend")
            {
                Check(Has("기록 연결됨") && Has("38.1%") && Has("61.9%"));
                Check(CanListen(tracks[0]) && CanListen(tracks[1]) && !CanListen(tracks[2]));
                WeeklyTap("영구 소장");Check(buying==tracks[0]);
                WeeklyTap("취소");Check(buying==null && !tracks[0].owned && benefits.vinylBalance==125);
                feature.expiresAt=DateTimeOffset.UtcNow.AddSeconds(-1).ToString("O");
                Check(!CanListen(tracks[0]) && CanListen(tracks[1]));
                Debug.Log("WEEKLY MUSIC PASS free owned expired cancel "+w+"x"+h);
            }
            if(label=="WeeklyPlaying" || label=="WeeklyPaused")
            {
                Check(weeklySeek!=null && weeklyElapsed!=null && Has(weeklyPaused?"계속 재생":"일시정지"));
                SeekWeekly(.5f);
                Check(Math.Abs(stream.timeSamples-stream.clip.samples*.5)<2);
                StopSong();Check(playing==null && !weeklyPaused);
                Debug.Log("WEEKLY PLAYBACK PASS "+label+" "+w+"x"+h);
            }
            if(label=="WeeklyHome")Check(homeTrendBadge && homeTrendBadge.text=="NEW 무료곡");
            if(label=="WeeklyPast")
            {
                var scroll=view.GetComponentInChildren<ScrollRect>();
                if(scroll)Check(scroll.verticalNormalizedPosition<.05f);
            }
            if(label=="WeeklyEmpty")Check(!view.GetComponentsInChildren<Button>().Any(b=>b.name=="재생"));
        }
    }
}
#endif
