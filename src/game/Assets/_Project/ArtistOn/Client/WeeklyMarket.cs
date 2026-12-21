using System;
using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Mail;
using UnityEngine;
using UnityEngine.Networking;

namespace MusicTycoon.ArtistOn
{
    // Server data only. Never serialize these rights or balances into the Studio save.
    public sealed partial class ArtistOnApp
    {
        const string Market="api/v1/market/", Spotlight=Market+"spotlight", Tracks=Spotlight+"/tracks";
        enum WeeklyTab { Trend, Fans, Rewards }
        [Serializable] sealed class Pick { public long trackId,genreId; public string title,genreName; }
        [Serializable] sealed class Weight { public long genre; public int shareBps,weightBps; }
        [Serializable] sealed class Feature { public string expiresAt; public Pick pick; public Weight[] weights; }
        [Serializable] sealed class Track
        {
            public long id,price;
            public int vinylPrice;
            public string title,lastFeatured;
            public bool freeThisWeek,owned,onSale;
        }
        [Serializable] sealed class Library : ApiClient.IArrayResponse { public Track[] items; }
        [Serializable] sealed class Order { public long expectedPrice; }
        [Serializable] sealed class ReceiptData { public long trackId,balance,vinylBalance; public bool alreadyOwned; }
        [Serializable] sealed class Benefits
        {
            public int vinylBalance;
            public MailApi.RankingTitle activeTitle;
        }
        WeeklyTab weeklyTab;
        Page weeklyOrigin;
        Feature feature;
        Track[] tracks;
        Benefits benefits;
        Track buying,playing;
        AudioSource stream;
        string weeklyError,weeklyNotice;
        bool weeklyBusy,loginOpen,fromRewards;
        long nextDeadlineCheck;
        int weeklyVersion,requestId;
        bool WeeklyOnline =>
#if UNITY_EDITOR
            weeklyFixture ||
#endif
            (GameSession.IsLoggedIn && GameSession.HasAgency);
        static DateTimeOffset TimeOf(string s)=>DateTimeOffset.TryParse(s,out var t)?t:DateTimeOffset.MinValue;
        static string Korea(string s)=>TimeOf(s).ToOffset(TimeSpan.FromHours(9)).ToString("M/d HH:mm");
        bool Free(Track t)=>t.freeThisWeek && feature?.pick?.trackId==t.id && TimeOf(feature.expiresAt)>DateTimeOffset.UtcNow;
        bool CanListen(Track t)=>t.owned || Free(t);

        void OpenWeekly(WeeklyTab tab,Page from)
        {
            fromRewards=page==Page.Weekly && weeklyTab==WeeklyTab.Rewards && tab==WeeklyTab.Trend;
            weeklyOrigin=from;
            weeklyTab=tab;
            ReloadWeekly();
        }
        void ReloadWeekly()
        {
            LeaveWeekly();
            weeklyVersion=GameSession.Version;
            weeklyError=null;
            if(WeeklyOnline && !OfferLink)RunWeekly(FetchWeekly());
            else Go(Page.Weekly);
        }
        void LeaveWeekly()
        {
            requestId++;
            StopSong();
            buying=null;
            feature=null;
            tracks=null;
            fanStats=null;
            board=null;
            weeklyLetters=null;
            showTiers=false;
            vinylHelpOpen=false;
            benefits=null;
            weeklyBusy=false;
            weeklyNotice=null;
        }
        void RunWeekly(IEnumerator operation)
        {
            if(weeklyBusy || weeklyVersion!=GameSession.Version)return;
            weeklyBusy=true;
            weeklyError=null;
            Go(Page.Weekly);
            StartCoroutine(FinishWeekly(operation,++requestId));
        }
        IEnumerator FinishWeekly(IEnumerator operation,int id)
        {
            if(!Current(id))yield break;
            yield return operation;
            if(id!=requestId || weeklyVersion!=GameSession.Version || page!=Page.Weekly)yield break;
            weeklyBusy=false;
            Go(Page.Weekly);
            if(weeklyNotice!=null){Notify(weeklyNotice);weeklyNotice=null;}
        }
        bool Current(int id)=>page==Page.Weekly && id==requestId && weeklyVersion==GameSession.Version;
        void FailedWeekly(ApiError error)
        {
            if(error.status==401 || error.code=="ACCOUNT_RESTRICTED")GameSession.SignOut();
            weeklyError=string.IsNullOrEmpty(error.message)?"서버 응답을 확인할 수 없어요.":error.message;
        }
        IEnumerator FetchWeekly()
        {
            int id=requestId;
            if(weeklyTab==WeeklyTab.Rewards){yield return FetchRewards();yield break;}
            if(syncing){while(syncing && Current(id))yield return null;}
            else if(CanSync && a.PendingPlays)yield return SendPlays(false);
            if(!Current(id))yield break;
            if(weeklyTab==WeeklyTab.Fans){yield return FetchFans(id);yield break;}
            Feature week=null;
            Library library=null;
            Benefits walletData=null;
            ApiError error=null;
            yield return ApiClient.Get<Feature>(Spotlight,x=>week=x,e=>error=e);
            if(!Current(id))yield break;
            if(error==null)yield return ApiClient.Get<Library>(Tracks,x=>library=x,e=>error=e);
            if(!Current(id))yield break;
            if(error==null)yield return ApiClient.Get<Benefits>(Market+"fans/rewards",x=>walletData=x,e=>error=e);
            if(!Current(id))yield break;
            if(error!=null){FailedWeekly(error);yield break;}
            if(library?.items==null || week==null || walletData==null)
            {weeklyError="목록을 다시 불러와 주세요.";yield break;}
            feature=week;
            tracks=library.items;
            benefits=walletData;
        }
        bool WeeklyTick()
        {
            if(loginOpen)return true;
            if(weeklyVersion!=GameSession.Version){ReloadWeekly();return true;}
            if(playing!=null && stream!=null && !stream.isPlaying && !AudioListener.pause)
            {StopSong();Go(Page.Weekly);}
            if(nextDeadlineCheck==Now)return false;
            nextDeadlineCheck=Now;
            if(weeklyTab==WeeklyTab.Rewards && !weeklyBusy && weeklyError==null && WeeklyOnline)CheckDeadlines();
            if(playing!=null && !CanListen(playing))
            {StopSong();Go(Page.Weekly);}
            if(!weeklyBusy && feature!=null && TimeOf(feature.expiresAt)<=DateTimeOffset.UtcNow)
            {LeaveWeekly();weeklyError="주간 공개 기간이 끝났어요. 이번 주 음원을 확인하세요.";Go(Page.Weekly);}
            return false;
        }
        void WeeklyBack()
        {
            if(vinylHelpOpen){CloseVinylHelp();return;}
            if(showTiers){showTiers=false;Go(Page.Weekly);}
            else if(buying!=null){buying=null;Go(Page.Weekly);}
            else if(fromRewards)OpenWeekly(WeeklyTab.Rewards,weeklyOrigin);
            else if(weeklyTab==WeeklyTab.Rewards && weeklyOrigin!=Page.Mail)OpenWeekly(WeeklyTab.Fans,weeklyOrigin);
            else Go(weeklyOrigin);
        }
        void WeeklyPage()
        {
            float width=Math.Min(w-44,1080),left=(w-width)/2;
            Btn(view,"‹  이전",left,16,110,62,WeeklyBack);
            string title=weeklyTab switch { WeeklyTab.Fans=>"주간 팬 랭킹",WeeklyTab.Rewards=>"주간 보상",_=>"주간 트렌드" };
            Txt(view,title,30,Theme.Ink,left+132,12,width-460,70,true);
            if(weeklyTab==WeeklyTab.Fans)
                Btn(view,"주간 보상",left+width-294,16,138,62,weeklyBusy?null:()=>OpenWeekly(WeeklyTab.Rewards,weeklyOrigin),2);
            if(WeeklyOnline)Btn(view,"새로고침",left+width-144,16,144,62,weeklyBusy?null:ReloadWeekly);
            var body=Ui.Place(Ui.Node(view,"Weekly content"),left,100,width,h-120);
            if(!WeeklyOnline)
            {
                bool configured=!GameSession.Server.Host.EndsWith(".invalid",StringComparison.OrdinalIgnoreCase);
                var card=Plate(body,"Connect",0,(h-390)/2,width,238,Theme.Surface);
                Txt(card,"온라인 기획사",29,Mint,20,18,width-40,56,true,true);
                Txt(card,configured?"로그인하면 이 기기의 발매와 공연 기록을 연결할 수 있어요.":"서버 주소가 설정된 Studio에서 이용할 수 있어요.",21,Theme.Ink,20,76,width-40,46,false,true);
                Btn(card,configured?"로그인":"돌아가기",width/2-134,144,268,68,()=>{
                    if(!configured){WeeklyBack();return;}
                    loginOpen=true;
                    LoginOverlay.OpenForStudio(()=>{loginOpen=false;if(this!=null && page==Page.Weekly)ReloadWeekly();});
                },1);
                return;
            }
            if(OfferLink){LinkPage(body,width);return;}
            if(weeklyBusy || weeklyError!=null)
            {
                Txt(body,weeklyError??"서버에 연결 중…",23,Theme.Ink,20,(h-260)/2,width-40,90,true,true);
                if(!weeklyBusy)Btn(body,"다시 시도",width/2-120,h/2,240,64,ReloadWeekly,2);
                return;
            }
            if(weeklyTab==WeeklyTab.Rewards)RewardsPage(body,width,h-120);
            else if(weeklyTab==WeeklyTab.Fans)FansPage(body,width,h-120);
            else TrendPage(body,width,h-120);
            // A resize or playback change can rebuild the view while the guide is open.
            vinylHelp=null;
            if(vinylHelpOpen)ShowVinylHelp();
        }

        void StopSong()
        {
            playing=null;
            if(stream==null || stream.clip==null)return;
            stream.Stop();
            Destroy(stream.clip);
            stream.clip=null;
            player.WeeklyPlayback(false);
        }
        IEnumerator Listen(Track track)
        {
            int id=requestId;
            StopSong();
            if(!CanListen(track))yield break;
            using var audio=UnityWebRequestMultimedia.GetAudioClip(new Uri(GameSession.Server,Tracks+"/"+track.id+"/audio").AbsoluteUri,AudioType.MPEG);
            audio.timeout=30;
            audio.redirectLimit=0;
            audio.SetRequestHeader("Authorization","Bearer "+GameSession.AccessToken);
            yield return audio.SendWebRequest();
            if(!Current(id))yield break;
            if(audio.responseCode==401){GameSession.SignOut();yield break;}
            if(audio.result!=UnityWebRequest.Result.Success || !CanListen(track))
            {
                weeklyError=audio.responseCode==403?"무료 감상 기간이 끝났어요.":"음원을 재생할 수 없어요. 잠시 후 다시 시도하세요.";
                yield break;
            }
            var clip=DownloadHandlerAudioClip.GetContent(audio);
            if(clip==null){weeklyError="음원을 읽지 못했어요.";yield break;}
            if(stream==null)stream=gameObject.AddComponent<AudioSource>();
            stream.playOnAwake=false;
            player.WeeklyPlayback(true);
            stream.volume=a.music.volume;
            stream.clip=clip;
            playing=track;
            stream.Play();
        }

        IEnumerator Own(Track track,bool vinyl)
        {
            int id=requestId;
            ReceiptData receipt=null;
            ApiError error=null;
            buying=null;
            var price=new Order{expectedPrice=vinyl?track.vinylPrice:track.price};
            yield return ApiClient.Post<ReceiptData>(Tracks+"/"+track.id+(vinyl?"/exchange":"/purchase"),price,x=>receipt=x,e=>error=e);
            if(!Current(id))yield break;
            if(error!=null){FailedWeekly(error);yield break;}
            if(receipt==null || receipt.trackId!=track.id){weeklyError="보관함에서 소장 여부를 다시 확인하세요.";yield break;}
            track.owned=true;
            if(vinyl)benefits.vinylBalance=(int)receipt.vinylBalance;
            weeklyNotice=receipt.alreadyOwned?"이미 소장한 음원이에요.":"영구 소장 완료  ·  "+track.title;
        }
    }
}
