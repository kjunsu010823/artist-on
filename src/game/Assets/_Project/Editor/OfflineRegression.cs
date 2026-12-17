// Editor QA only. -offlineSmoke selects an isolated save. Never ship with the player.
using System;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Facilities;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Mail;
using MusicTycoon.Features.Notification;
using MusicTycoon.Features.Recruit;
using MusicTycoon.Features.Settings;
using MusicTycoon.Features.Training;
using MusicTycoon.Features.Unlock;
using P = MusicTycoon.Features.Production.ProductionApi;
using UnityEngine;

public static class OfflineRegression
{
    [Serializable] private sealed class Request
    {
        public long artistId, gigId, sessionId, candidateId, expectedPay, songId, genreId;
        public int expectedCost, expectedMinutes, expectedLevel, rollNumber, expectedRollCount, sfxVolume, bgmVolume;
        public string guestKey, name, type;
        public P.SlotRequest[] slots;
    }
    [Serializable] private sealed class Progress { public string state; }
    [Serializable] private sealed class Hud { public long balance, notifications; public int artistCount, artistCapacity; }
    private static int checks;
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("[OfflineQA] FAIL "+what);
        ++checks;
        Debug.Log("[OfflineQA] PASS "+what);
    }
    private static T Get<T>(string path) where T:class,new() => OfflineGame.Call<T>("GET","api/v1/"+path,null);
    private static T Post<T>(string path,Request body=null) where T:class,new() => OfflineGame.Call<T>("POST","api/v1/"+path,body);
    private static T Put<T>(string path,Request body) where T:class,new() => OfflineGame.Call<T>("PUT","api/v1/"+path,body);
    private static void Reject(Action action,string what,string expectedCode)
    {
        long money=OfflineGame.S.balance;
        try { action(); } catch (OfflineGame.GameError error)
        {
            Check(Get<Hud>("hub/hud").balance==money && error.Code==expectedCode, what+" rejected without charging ("+error.Code+")");
            return;
        }
        throw new Exception("[OfflineQA] Unexpected success "+what);
    }

    private static Request Track(int genre,int count)
    {
        var sessions = Get<P.Board>("productions/board").genres.Single(g=>g.id==genre).sessions;
        return new Request { genreId=genre,slots=sessions.Take(count).Select((s,i)=>new P.SlotRequest{
            sessionId=s.id,artistId=OfflineGame.S.artists[i].id
        }).ToArray() };
    }
    private static P.ReleaseResult Finish(long id)
    {
        OfflineGame.S.productionStartedAt-=3600;
        OfflineGame.S.productionEndsAt-=3600;
        var current=Get<P.Current>("productions/current");
        Check(current.status=="DONE" && current.id==id && current.secondsLeft==0,"ready "+id);
        return Post<P.ReleaseResult>($"productions/{id}/release");
    }
    private static Request Upgrade(string type,int level,int cost) => new Request{type=type,expectedLevel=level,expectedCost=cost};
    private static Request Assign(long artist,GigApi.Gig g) => new Request{
        artistId=artist, gigId=g.id, expectedPay=g.pay, expectedMinutes=g.minutes
    };

    public static void Run()
    {
        if (!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-offlineSmoke"))
            throw new InvalidOperationException("Require isolated batch editor save");
        var account=Post<AuthApi.SessionResponse>("auth/guest");
        Check(!account.hasAgency && !string.IsNullOrEmpty(account.guestKey),"fresh guest");
        Check(Get<AgencyApi.NameCheck>("agency/name-check?name=OfflineQA").available,"agency name available");
        var agency=Post<AgencyApi.Created>("agency",new Request{name="OfflineQA"});
        Check(agency.currency==600 && Get<Hud>("hub/hud").balance==600,"agency 600");
        Check(Get<MailApi.Board>("mail").Valid,"mail / inventory");
        Check(Post<Progress>("tutorial/open").state=="RECRUIT","guide begins");
        const string firstPath="artists/first-recruit/";
        var first=Post<FirstRecruitApi.Result>(firstPath+"open");
        Check(first.rolls.Length==1 && first.rolls[0].skills.Length==6,"first draw");
        first=Post<FirstRecruitApi.Result>(firstPath+"reroll",new Request{expectedRollCount=1});
        Check(first.rolls.Length==2,"reroll");
        first=Post<FirstRecruitApi.Result>(firstPath+"confirm",new Request{rollNumber=1});
        Check(first.Recruited && OfflineGame.S.balance==600 && OfflineGame.S.artists.Count==1,"free Haram");
        var one=Track(1,1);
        var song=Post<P.Started>("productions",one);
        Check(song.current.cost==0 && song.current.secondsLeft>0 && song.current.secondsLeft<=10,"free 10 s recording");
        Reject(()=>Post<P.ReleaseResult>($"productions/{song.productionId}/release"),"premature release","PRODUCTION_NOT_DONE");
        OfflineGame.Reload();
        Check(Get<P.Current>("productions/current").id==song.productionId,"recording survives reload");
        var result=Finish(song.productionId);
        Check(result.balance==780 && result.revenue==180 && !result.HasUnlock,"solo release 600 + 180");
        Check(Post<Progress>("tutorial/open").state=="COMPLETED","guide completed");
        Reject(()=>Post<P.ReleaseResult>($"productions/{song.productionId}/release"),"duplicate release","ALREADY_RELEASED");
        const string paidPath="artists/recruit/";
        var paid=Post<PaidRecruitApi.Board>(paidPath+"open");
        Check(paid.items.Length==3 && paid.capacity==3 && paid.maxCapacity==6,"three candidates and capacity");
        var offer=paid.items[0];
        var contract=new Request{candidateId=offer.id,expectedCost=offer.cost};
        paid=Post<PaidRecruitApi.Board>(paidPath+"confirm",contract);
        Check(paid.ownedCount==2 && paid.balance==530,"paid recruitment");
        paid=Post<PaidRecruitApi.Board>(paidPath+"confirm",contract);
        Check(paid.ownedCount==2 && paid.balance==530,"duplicate contract idempotent");

        // Simulation fixture only. The app never receives these funds or skills.
        OfflineGame.S.exp=1000;
        OfflineGame.S.balance=50000;
        var fac=Get<FacilitiesApi.Board>("facilities");
        Check(fac.Valid && fac.agencyLevel==5 && fac.balance==50000,"facility board");
        var practice=Upgrade("PRACTICE",1,900);
        var training=Post<TrainingApi.Board>("trainings",new Request{artistId=first.artistId,sessionId=1,expectedCost=50});
        Check(training.active.Length==1 && training.active[0].expGain==80 && training.balance==49950,"training cost and duration");
        Reject(()=>Post<FacilitiesApi.Board>("facilities/upgrade",practice),"occupied practice","TRAINING_IN_PROGRESS");
        var office=Upgrade("OFFICE",1,600);
        fac=Post<FacilitiesApi.Board>("facilities/upgrade",office);
        Check(fac.balance==49350 && fac.facilities.Single(f=>f.type=="OFFICE").current.capacity==4,"office upgrade while training");
        Reject(()=>Post<FacilitiesApi.Board>("facilities/upgrade",office),"stale facility quote","FACILITY_LEVEL_CHANGED");
        var gigs=Get<GigApi.Board>("gigs");
        Check(gigs.Valid && gigs.gigs.Length==19,"gig catalog");
        var delivery=gigs.gigs.First(g=>g.usesBooth && g.requiredRank==0);
        Reject(()=>Post<GigApi.Board>("gigs",Assign(first.artistId,delivery)),"busy performer","ARTIST_BUSY");
        gigs=Post<GigApi.Board>("gigs",Assign(offer.id,delivery));
        Check(gigs.Valid && gigs.active.Length==1 && gigs.Full && gigs.balance==49350,"delivery blocks booth with no up-front pay");
        OfflineGame.Reload();
        Check(Get<TrainingApi.Board>("trainings").active.Length==1 && Get<GigApi.Board>("gigs").active.Length==1,"active work persisted");
        foreach(var job in OfflineGame.S.work)job.until-=3600;
        training=Get<TrainingApi.Board>("trainings");
        gigs=Get<GigApi.Board>("gigs");
        Check(training.active.Length==0 && training.recent.Length==1 && training.recent[0].afterExp-training.recent[0].beforeExp==80,"training settles once");
        Check(gigs.active.Length==0 && gigs.recent.Length==1 && gigs.balance==49500 && !gigs.Full,"gig credit and booth release");
        OfflineGame.Reload();
        Check(Get<GigApi.Board>("gigs").balance==49500 && Get<TrainingApi.Board>("trainings").recent.Length==1,"no replay after reload");
        Post<FacilitiesApi.Board>("facilities/upgrade",practice);
        Post<FacilitiesApi.Board>("facilities/upgrade",Upgrade("STUDIO",1,1000));
        Check(Get<TrainingApi.Board>("trainings").expGain==100 && Get<P.Board>("productions/board").plans[0].seconds==144,"practice and studio bonuses");
        paid=Post<PaidRecruitApi.Board>(paidPath+"open");
        while(paid.ownedCount<4)
        {
            var card=paid.items.First(c=>!c.recruited);
            paid=Post<PaidRecruitApi.Board>(paidPath+"confirm",new Request{candidateId=card.id,expectedCost=card.cost});
        }
        Check(paid.Full && Get<Hud>("hub/hud").artistCount==4,"roster capacity");
        var cancelled=Post<P.Started>("productions",one);
        Check(Post<P.Cancelled>($"productions/{cancelled.productionId}/cancel").refund==50,"cancel refunds half");
        Reject(()=>Put<SongsApi.Showcase>("songs/bgm",new Request{songId=1}),"locked BGM","SONG_LOCKED");
        foreach(var artist in OfflineGame.S.artists)
            for(int i=0;i<6;++i){artist.limits[i]=3;artist.exp[i]=1200;}
        for(int genre=1;genre<=2;++genre)for(int i=1;i<=3;++i)
        {
            Array.Clear(OfflineGame.S.recentBallad,0,3);
            Array.Clear(OfflineGame.S.recentRnb,0,3);
            song=Post<P.Started>("productions",Track(genre,4));
            result=Finish(song.productionId);
            Check(result.HasUnlock && result.score==100 && result.unlockedSong.id==(genre-1)*3+i &&
                result.trueEnding==(genre==2&&i==3),"unlock genre "+genre+" order "+i);
        }
        var showcase=Put<SongsApi.Showcase>("songs/bgm",new Request{songId=6});
        Check(showcase.trueEnding && showcase.unlockedCount==6 && showcase.currentBgmSongId==6,"ending and BGM");
        Put<SettingsApi.Values>("settings",new Request{sfxVolume=35,bgmVolume=45});
        var notes=Get<NotificationApi.Page>("notifications?limit=30");
        Check(notes.Valid && notes.unreadCount>0 && notes.notifications.Any(e=>e.type=="GIG_DONE") && notes.notifications.Any(e=>e.type=="TRAINING_DONE"),"notifications");
        Check(Post<NotificationApi.ReadResult>("notifications/read-all").unreadCount==0,"mark all read");
        long saved=OfflineGame.S.balance;
        OfflineGame.Reload();
        var back=Post<AuthApi.SessionResponse>("auth/guest/session",new Request{guestKey=account.guestKey});
        var settings=Get<SettingsApi.Values>("settings");
        showcase=Get<SongsApi.Showcase>("songs");
        Check(back.hasAgency && Get<Hud>("hub/hud").balance==saved && Get<GigApi.Board>("gigs").artists.Length==4,"saved agency, funds and roster");
        Check(settings.sfxVolume==35 && settings.bgmVolume==45 && showcase.currentBgmSongId==6 && showcase.trueEnding && showcase.unlockedCount==6,"saved volumes, ending and music");
        Check(Get<NotificationApi.Page>("notifications?limit=30").unreadCount==0,"read state persisted");
        Debug.Log("[OfflineQA] RESULT PASSED checks="+checks);
    }
}
