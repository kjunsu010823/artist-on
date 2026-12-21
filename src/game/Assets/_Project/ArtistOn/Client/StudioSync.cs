using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        [Serializable] sealed class PlayRequest
        {
            public string eventKey;
            public int track,rank,producer;
            public int[] levels;
            public bool performed;
        }
        [Serializable] sealed class PlayReceipt
        {
            public string eventKey;
            public bool performed;
        }

        bool syncing,restoreGuest;
        float nextSync;
        int declinedVersion=-1;
        string syncIssue;
        bool Bound => !string.IsNullOrEmpty(a.studioOwner);
        int ownerVersion=-1;
        string ownerTag;
        Uri ownerServer;
        bool CanSync
        {
            get
            {
                if(!Bound || !GameSession.IsLoggedIn || !GameSession.HasAgency)return false;
                if(ownerVersion!=GameSession.Version || ownerServer!=GameSession.Server)
                {
                    ownerVersion=GameSession.Version;
                    ownerServer=GameSession.Server;
                    ownerTag=Owner(ownerServer,GameSession.UserId);
                }
                return a.studioOwner==ownerTag;
            }
        }
        static string Owner(Uri server,long user)
        {
            using var hash=SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(server.AbsoluteUri+"#"+user)));
        }

        // The save holds a one-way scope tag, never a login credential or the online wallet.
        bool LinkPlays()
        {
            if(!loaded || !GameSession.IsLoggedIn || !GameSession.HasAgency || Bound ||
               weeklyVersion!=GameSession.Version)return false;
            a.studioOwner=Owner(GameSession.Server,GameSession.UserId);
            a.studioGuestServer=GameSession.ViaGuestKey?Owner(GameSession.Server,0):null;
            if(TrySave())return true;
            a.studioGuestServer=null;
            a.studioOwner=null;
            return false;
        }

        bool OfferLink
        {
            get
            {
#if UNITY_EDITOR
                if(weeklyFixture)return previewLink;
#endif
                return WeeklyOnline && !Bound && declinedVersion!=GameSession.Version;
            }
        }
        void LinkPage(RectTransform body,float width)
        {
            var card=Plate(body,"Studio link",0,(h-472)/2,width,322,Theme.Surface);
            Txt(card,"이 기기의 플레이 기록 연결",28,Mint,16,18,width-32,52,true,true);
            Txt(card,"감상 시간 50%  ·  정식 발매 30%  ·  공연 20%\n이번 주에 보낸 기록이 다음 주 추천곡에 반영돼요.",21,Theme.Ink,16,76,width-32,80,false,true);
            Txt(card,"이 저장 기록은 지금 로그인한 계정에만 연결돼요.",19,Theme.Muted,16,158,width-32,46,false,true);
            Btn(card,"조회만 하기",width/2-258,224,244,68,()=>{
                declinedVersion=GameSession.Version;
                ReloadWeekly();
            });
            Btn(card,"기록 연결",width/2+14,224,244,68,()=>{
                if(LinkPlays())ReloadWeekly();
            },1);
        }

        string SyncLabel()
        {
#if UNITY_EDITOR
            if(weeklyFixture)return "기록 연결됨";
#endif
            if(!Bound)return "기록 연결";
            if(!CanSync)return "다른 계정에 연결됨";
            if(!PendingActivity || (syncIssue==null && !a.PendingPlays))return "기록 연결됨";
            return syncIssue??"전송 대기";
        }

        void CheckPlays(float t)
        {
#if ARTIST_ON_STAGE
            if(StageProbe.Active)return;
#endif
            if(t<nextSync || syncing || loginOpen || weeklyBusy || !Bound)return;
            nextSync=t+1;
            if(!a.PendingPlays && (a.UnsentSeconds<=0 || t<sendListeningAt))return;
            if(CanSync)StartCoroutine(SendPlays());
            else if(restoreGuest && !GameSession.IsLoggedIn && !GameSession.RemembersGoogle &&
                    !string.IsNullOrEmpty(GameSession.StoredGuestKey) && page!=Page.Weekly &&
                    a.studioGuestServer==Owner(GameSession.Server,0))
                StartCoroutine(ResumeGuest());
        }

        IEnumerator ResumeGuest()
        {
            syncing=true;
            try
            {
                var server=GameSession.Server;
                int version=GameSession.Version;
                AuthApi.SessionResponse session=null;
                ApiError error=null;
                yield return AuthApi.LoginGuest(GameSession.StoredGuestKey,x=>session=x,e=>error=e);
                if(server!=GameSession.Server || version!=GameSession.Version || loginOpen || page==Page.Weekly)yield break;
                if(error!=null && (error.status==0 || error.status>=500)){nextSync=Time.unscaledTime+60;yield break;}
                restoreGuest=false;
                if(session!=null && session.hasAgency && a.studioOwner==Owner(server,session.userId))
                    GameSession.Begin(session,true);
            }
            finally{syncing=false;}
        }

        void SyncFailure(ApiError error)
        {
            if(error.status==401 || error.code=="ACCOUNT_RESTRICTED")
            {
                restoreGuest=error.status==401 && GameSession.ViaGuestKey;
                GameSession.SignOut();
            }
            else syncIssue="전송 대기";
        }

        IEnumerator SendPlays()
        {
            if(!loaded || syncing || !CanSync || !PendingActivity)yield break;
            syncing=true;
            int version=GameSession.Version;
            var source=a;
            syncIssue=null;
            try
            {
                // Persist the generated keys before POST. A lost reply may safely replay the same stage.
                if(source.PendingPlays && !TrySave()){syncIssue="저장 대기";yield break;}
                for(int i=0;i<(source.studioPlays?.Count??0);i++)
                {
                    var p=source.studioPlays[i];
                    if(!p.Pending)continue;
                    int stage=p.Stage;
                    var data=new PlayRequest{eventKey=p.key,track=p.track,levels=p.levels,
                        rank=p.rank,producer=p.producer,performed=p.performed};
                    ApiError error=null;
                    PlayReceipt result=null;
                    yield return ApiClient.Post<PlayReceipt>(Market+"studio/plays",data,
                        x=>result=x,e=>error=e,8);
                    if(version!=GameSession.Version || a!=source || !CanSync)yield break;
                    if(error!=null)
                    {
                        if(error.code=="STUDIO_PLAY_CONFLICT" || error.code=="INVALID_STUDIO_PLAY")
                        {
                            syncIssue=error.status==409?"발매 기록 충돌":"발매 조건 불일치";
                            continue; // A rejected track must not block unrelated songs.
                        }
                        SyncFailure(error);
                        yield break;
                    }
                    if(result==null || result.eventKey!=data.eventKey || (data.performed && !result.performed))
                    {syncIssue="응답 확인 필요";yield break;}
                    int previousStage=p.acknowledged;
                    p.acknowledged=stage;
                    if(!TrySave()){p.acknowledged=previousStage;syncIssue="저장 대기";yield break;}
                }
                if(source.UnsentSeconds>0)yield return SendListening(version);
            }
            finally
            {
                syncing=false;
                nextSync=Time.unscaledTime+(syncIssue==null?0:60);
            }
        }
    }
}
