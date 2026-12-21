#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool weeklyFixture;
        static readonly string[] WeeklyShots={"WeeklyAlbum","WeeklyMenu","WeeklyProfile","WeeklyMail",
            "WeeklyConnect","WeeklyTrend","WeeklyOrder","WeeklyEmpty"};
        static string NextMonday()
        {
            var now=DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(9));
            return new DateTimeOffset(now.Date.AddDays(7-((int)now.DayOfWeek+6)%7),now.Offset).ToString("O");
        }
        void WeeklyPreview(string label)
        {
            weeklyOrigin=Page.Music;
            weeklyFixture=label!="WeeklyConnect";
            benefits=new Benefits{vinylBalance=125};
            feature=new Feature{expiresAt=NextMonday(),
                pick=new Pick{genreId=2,genreName="R&B",trackId=11,title="비가 그친 새벽"},
                weights=new[]{new Weight{genre=2,shareBps=3810,weightBps=2400}}};
            tracks=new[]{
                new Track{id=11,title=feature.pick.title,freeThisWeek=true,onSale=true,price=250000,vinylPrice=100},
                new Track{id=8,title="밤의 정류장",lastFeatured="2026-12-14",owned=true},
                new Track{id=5,title="햇살이 머문 자리",lastFeatured="2026-12-07",onSale=true,price=200000,vinylPrice=110},
                new Track{id=4,title="파도 소리",lastFeatured="2026-11-30"}};
            if(label=="WeeklyOrder")buying=tracks[0];
            if(label=="WeeklyEmpty"){feature.pick=null;tracks=Array.Empty<Track>();}
            Go(Page.Weekly);
        }
        void WeeklyTap(string name)=>view.GetComponentsInChildren<Button>().First(b=>b.name==name && b.interactable).onClick.Invoke();
        void CheckWeekly(string label)
        {
            void Check(bool ok){if(!ok)throw new InvalidOperationException("WEEKLY failed: "+label);}
            if(label=="WeeklyAlbum"){WeeklyTap("주간 트렌드");Check(page==Page.Weekly && !WeeklyOnline);WeeklyBack();Check(page==Page.Music);}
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
