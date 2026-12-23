using System;
using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Account;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    // Server data only. Never serialize these rights or balances into the Studio save.
    public sealed partial class ArtistOnApp
    {
        const string Market="api/v1/market/", Spotlight=Market+"spotlight", Tracks=Spotlight+"/tracks";
        [Serializable] sealed class Pick { public long trackId,genreId; public string title,genreName; }
        [Serializable] sealed class Weight { public long genre; public int shareBps,weightBps; }
        [Serializable] sealed class Feature { public string expiresAt; public Pick pick; public Weight[] weights; }
        [Serializable] sealed class Track
        {
            public long id,price,genreId;
            public int vinylPrice;
            public string title,lastFeatured,genreCode;
            public bool freeThisWeek,owned,onSale;
        }
        [Serializable] sealed class Library : ApiClient.IArrayResponse { public Track[] items; }
        [Serializable] sealed class Order { public long expectedPrice; }
        [Serializable] sealed class ReceiptData { public long trackId,balance,vinylBalance; public bool alreadyOwned; }
        [Serializable] sealed class Benefits
        {
            public int vinylBalance;
            public long serverBalance=-1;
        }
        Page weeklyOrigin;
        Feature feature;
        Track[] tracks;
        Benefits benefits;
        Track buying,playing;
        AudioSource stream;
        bool weeklyPaused;
        float weeklyScroll;
        Slider weeklySeek;
        Text weeklyElapsed;
        Feature homeFeature;
        Text homeTrendBadge;
        int homeFeatureVersion=-1;
        float nextHomeFeature;
        bool homeFeatureBusy;
        string SeenWeeklyKey => "artiston.weekly.seen."+GameSession.UserId;

        void RefreshTrendBadge()
        {
            if(!homeTrendBadge)return;
            bool fresh=GameSession.IsLoggedIn && homeFeatureVersion==GameSession.Version &&
                homeFeature?.pick!=null && TimeOf(homeFeature.expiresAt)>DateTimeOffset.UtcNow &&
                PlayerPrefs.GetString(SeenWeeklyKey,"")!=homeFeature.expiresAt;
#if UNITY_EDITOR
            if(previewWeeklyBadge)fresh=true;
#endif
            homeTrendBadge.text=fresh?"NEW 무료곡":"주간 트렌드";
            homeTrendBadge.color=fresh?Theme.AmberTop:Theme.Muted;
        }

        void CheckHomeTrend(float now)
        {
            if(!GameSession.IsLoggedIn || !GameSession.HasAgency){RefreshTrendBadge();return;}
            if(homeFeatureVersion!=GameSession.Version)
            {homeFeatureVersion=GameSession.Version;homeFeature=null;nextHomeFeature=0;}
            RefreshTrendBadge();
            if(homeFeatureBusy || now<nextHomeFeature)return;
            nextHomeFeature=now+300;
            StartCoroutine(ReadHomeTrend(homeFeatureVersion));
        }

        IEnumerator ReadHomeTrend(int version)
        {
            homeFeatureBusy=true;
            Feature result=null;
            yield return ApiClient.Get<Feature>(Spotlight,x=>result=x,_=>{});
            homeFeatureBusy=false;
            if(version!=GameSession.Version || homeFeatureVersion!=version)yield break;
            if(result!=null)homeFeature=result;
            RefreshTrendBadge();
        }

        void MarkWeeklySeen()
        {
            if(!GameSession.IsLoggedIn || feature?.pick==null)return;
            homeFeature=feature;
            homeFeatureVersion=GameSession.Version;
            PlayerPrefs.SetString(SeenWeeklyKey,feature.expiresAt??"");
            PlayerPrefs.Save();
        }

        string weeklyError,weeklyNotice;
        bool weeklyBusy,loginOpen;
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

        void OpenWeekly(Page from)
        {
            weeklyOrigin=from;
            weeklyScroll=0;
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
            vinylHelpOpen=false;
            benefits=null;
            weeklyBusy=false;
            weeklyNotice=null;
            weeklySeek=null;weeklyElapsed=null;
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
            if(syncing){while(syncing && Current(id))yield return null;}
            else if(CanSync && PendingActivity)yield return SendPlays();
            if(!Current(id))yield break;
            Feature week=null;
            Library library=null;
            Benefits walletData=null;
            ApiError error=null;
            yield return ApiClient.Get<Feature>(Spotlight,x=>week=x,e=>error=e);
            if(!Current(id))yield break;
            if(error==null)yield return ApiClient.Get<Library>(Tracks,x=>library=x,e=>error=e);
            if(!Current(id))yield break;
            if(error==null)yield return ApiClient.Get<Benefits>(Spotlight+"/wallet",x=>walletData=x,e=>error=e);
            if(!Current(id))yield break;
            if(error!=null){FailedWeekly(error);yield break;}
            if(library?.items==null || week==null || walletData==null)
            {weeklyError="목록을 다시 불러와 주세요.";yield break;}
            // An unavailable HUD does not hide the music library. Never substitute local money.
            yield return ApiClient.Get<ServerMoney>("api/v1/hub/hud",x=>walletData.serverBalance=x.balance,_=>{});
            if(!Current(id))yield break;
            feature=week;
            tracks=library.items;
            benefits=walletData;
            MarkWeeklySeen();
        }
        [Serializable] sealed class ServerMoney { public long balance=-1; }
        bool WeeklyTick()
        {
            if(loginOpen)return true;
            if(weeklyVersion!=GameSession.Version){ReloadWeekly();return true;}
            UpdateWeeklyPlayer();
            if(playing!=null && stream!=null && !weeklyPaused && !stream.isPlaying && !AudioListener.pause)
            {StopSong();Go(Page.Weekly);}
            if(nextDeadlineCheck==Now)return false;
            nextDeadlineCheck=Now;
            if(playing!=null && !CanListen(playing))
            {StopSong();Go(Page.Weekly);}
            if(!weeklyBusy && feature!=null && TimeOf(feature.expiresAt)<=DateTimeOffset.UtcNow)
            {LeaveWeekly();weeklyError="주간 공개 기간이 끝났어요. 이번 주 음원을 확인하세요.";Go(Page.Weekly);}
            return false;
        }
        void WeeklyBack()
        {
            if(vinylHelpOpen){CloseVinylHelp();return;}
            if(buying!=null){buying=null;Go(Page.Weekly);}
            else Go(weeklyOrigin);
        }
        void WeeklyPage()
        {
            weeklySeek=null;weeklyElapsed=null;
            float width=Math.Min(w-44,1160),left=(w-width)/2;
            Btn(view,"‹  이전",left,8,110,82,WeeklyBack);
            Txt(view,"주간 트렌드",30,Theme.Ink,left+122,8,width-424,82,true);
            if(WeeklyOnline && !OfferLink)
            {
                string label=SyncLabel();
                if(label=="기록 연결")Btn(view,label,left+width-286,8,130,82,weeklyBusy?null:()=>{declinedVersion=-1;ReloadWeekly();},2);
                else Txt(view,label,18,Theme.Muted,left+width-310,8,154,82).alignment=TextAnchor.MiddleRight;
            }
            if(WeeklyOnline)Btn(view,"새로고침",left+width-144,8,144,82,weeklyBusy?null:ReloadWeekly);
            var body=Ui.Place(Ui.Node(view,"Weekly content"),left,100,width,h-120);
            if(!WeeklyOnline)
            {
                bool configured=!GameSession.Server.Host.EndsWith(".invalid",StringComparison.OrdinalIgnoreCase);
                var card=Plate(body,"Connect",0,(h-390)/2,width,238,Theme.Surface);
                Txt(card,"온라인 기획사",29,Mint,20,18,width-40,56,true,true);
                Txt(card,configured?"로그인하면 이 기기의 감상·발매·공연 기록을 연결할 수 있어요.":"서버 주소가 설정된 Studio에서 이용할 수 있어요.",21,Theme.Ink,20,76,width-40,46,false,true);
                Btn(card,configured?"로그인":"돌아가기",width/2-134,136,268,82,()=>{
                    if(!configured){WeeklyBack();return;}
                    loginOpen=true;
                    LoginOverlay.OpenForStudio(()=>{loginOpen=false;if(this!=null && page==Page.Weekly)ReloadWeekly();},AdoptInitialLoginName);
                },1);
                return;
            }
            if(OfferLink){LinkPage(body,width);return;}
            if(weeklyBusy || weeklyError!=null)
            {
                Txt(body,weeklyError??"서버에 연결 중…",23,Theme.Ink,20,(h-260)/2,width-40,90,true,true);
                if(!weeklyBusy)Btn(body,"다시 시도",width/2-120,h/2,240,82,ReloadWeekly,2);
                return;
            }
            TrendPage(body,width,h-120);
            // A resize or playback change can rebuild the view while the guide is open.
            vinylHelp=null;
            if(vinylHelpOpen)ShowVinylHelp();
        }

        void StopSong()
        {
            playing=null;
            weeklyPaused=false;
            if(stream==null || stream.clip==null)return;
            stream.Stop();
            var old=stream.clip;
            stream.clip=null;
            if(Application.isPlaying)Destroy(old);else DestroyImmediate(old);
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
            if(!vinyl)benefits.serverBalance=receipt.balance;
            if(vinyl)benefits.vinylBalance=(int)receipt.vinylBalance;
            weeklyNotice=receipt.alreadyOwned?"이미 소장한 음원이에요.":"영구 소장 완료  ·  "+track.title;
        }
    }
}
