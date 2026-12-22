#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static int LetterLead(string label) => label switch
        {
            "TakeLetter" or "LetterHaram" => 0, "LetterSage" => 1,
            "LetterPlum" => 2, "LetterNavy" => 3, _ => -1
        };
        static bool ReleaseRatingShot(string label)=>label is "BandRatingUp" or "BandRatingDown" or "BandPending" or "BandReveal";
        static bool BandShot(string label) => ReleaseRatingShot(label) || label is "BandOffer" or "BandResult" or "BandStage" or "BandReceipt" or "BandRnb" or "BandReplay";
        static bool Story(string label) => BandShot(label) || LetterLead(label)>=0 || label is
            "TakeDuet" or "TakeLive" or "LineupPairs" or "PairConfirm" or "PairRecord" or "FanStage" or "FanReceipt";

        public static int CaptureReleaseRating(string path,int width,int height)
        {
            if(!Application.isBatchMode || Application.isPlaying)throw new InvalidOperationException("Use a dedicated review editor");
            System.IO.Directory.CreateDirectory(path);
            int count=0;
            foreach(string label in new[]{"BandRatingUp","BandRatingDown","BandPending","BandReveal","BandResult"})
            {
                var root=new GameObject("Review "+label,typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                var app=root.AddComponent<ArtistOnApp>();
                app.enabled=false;
                try
                {
                    app.ReviewPage(width,height,label,System.IO.Path.Combine(path,$"{label}-{width}x{height}.png"));
                    count++;
                }
                finally
                {
                    root.SetActive(false);
                    var stage=GameObject.Find("ARTIST ON • Diorama");
                    if(stage)stage.SetActive(false);
                }
            }
            Debug.Log($"RELEASE RATING PASS {width}x{height} captures={count}");
            return count;
        }

        void StorySeed(string label)
        {
            if(BandShot(label) || label is "FanStage" or "FanReceipt" or "TakeLive")
            {
                a=Agency.TestBand(30);
                a.clock=Now;
                if(label=="BandRnb")
                {
                    a.music.genre=1;
                    a.Find(1).xp[4]=120;
                    a.Find(3).xp[5]=120;
                }
                if(label=="BandReplay")
                {
                    a.music.unlocked[0]=1;
                    foreach(var x in a.artists)x.xp[x.Main]=51562;
                }
                return;
            }
            int lead=LetterLead(label);
            a.studioTicks=0;
            foreach(var member in a.artists)
            {
                member.job=lead<0 && member.id<=1 ? 3 : 0;
                member.rest=0;member.energy=88;
            }
            if(lead<0)a.Together(3,30);
            else
            {
                a.artists[lead].energy=76;
                if(!a.Release(new[]{lead,-1,-1,-1},out _,out var reason))
                    throw new InvalidOperationException(reason);
            }
        }

        void TapStory(string name)
        {
            Button button=view.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==name && b.IsInteractable());
            if(button==null)throw new InvalidOperationException("Missing story action "+name);
            button.onClick.Invoke();
            Canvas.ForceUpdateCanvases();
        }

        void FinishReviewRecord()
        {
            if(!a.Producing)throw new InvalidOperationException("Expected formal production");
            a.clock=a.recoveryClock=a.productionStart;
            a.Advance(a.clock+30L*a.Cycle);
            Go(Page.Music);
            Canvas.ForceUpdateCanvases();
        }

        void StoryOpen(string label)
        {
            GetComponent<AudioSource>().mute=true;
            if(LetterLead(label)<0) Go(Page.Studio);
            Canvas.ForceUpdateCanvases();
            if(BandShot(label))
            {
                if(label is "BandRatingUp" or "BandRatingDown")
                {
                    int score=a.QuoteRelease(a.music.lineup.Take(4).ToArray(),Now).score;
                    TapStory("배정 초기화");
                    player.ReviewRatingChange(score,0);
                    TapStory("멤버 자동 배정");
                    player.ReviewRatingChange(0,score);
                    if(label=="BandRatingDown")
                    {
                        TapStory("Session 0");
                        TapStory("Artist 1");
                        int swapped=a.QuoteRelease(a.music.lineup.Take(4).ToArray(),Now).score;
                        if(swapped>=score)throw new InvalidOperationException("Expected lower session rating");
                        player.ReviewRatingChange(score,swapped);
                    }
                    return;
                }
                TapStory("발매 진행");
                if(label=="BandOffer")return;
                TapStory("제작 및 발매");
                if(label is "BandPending" or "BandReveal")
                {
                    a.clock=a.recoveryClock=a.productionStart;
                    a.Advance(a.clock+30L*a.Cycle);
                    player.ReviewUnattendedReceipt();
                    if(label=="BandReveal")
                    {
                        TapStory("발매 결과 열기");
                        player.ReviewReleaseReveal(.8f);
                    }
                    return;
                }
                FinishReviewRecord();
                long cash=a.money;
                var invitation=a.NextShow;
                if(a.published!=1 || a.music.Count!=(label=="BandReplay"?2:1) || invitation==null || !invitation.IsBand)
                    throw new InvalidOperationException("Full session release summary");
                if(label is "BandResult" or "BandReplay")
                {
                    TapStory("결과 바로 보기");
                    player.ReviewReleaseReveal(2);
                    return;
                }
                TapStory("공연 시작");
                if(page!=Page.Live || !player.CheckShowChannels(invitation) || invitation.Count!=4)
                    throw new InvalidOperationException("Band concert channels");
                ShowFrame(1.9f);
                if(label=="BandReceipt")
                {
                    ShowFrame(AlbumPlayer.ShowLength);
                    if(page!=Page.Receipt || a.money-cash!=4080 || a.fans!=68 || a.NextShow!=null ||
                       a.CompleteShow(invitation.number))
                        throw new InvalidOperationException("Band concert receipt");
                }
                Debug.Log($"BAND UI PASS {label} net={a.receiptProfit} channels={invitation.Count} fans={a.fans}");
                return;
            }
            int last=label switch
            {
                "LineupPairs"=>5, "PairConfirm"=>24, "PairRecord"=>38,
                "FanStage"=>26, "FanReceipt"=>56, _=>label.StartsWith("Letter",StringComparison.Ordinal)?24:0
            };
            for(int frame=0;frame<=last;frame++)StoryFrame(label,frame);
        }

        // One 10 Hz timeline per path. The stills run identical button actions up to their own cut.
        void StoryFrame(string label,int frame)
        {
            if(LetterLead(label)>=0)
            {
                if(frame==7)Go(Page.Alerts);
                if(frame==18)
                {
                    if(a.MomentLead?.id!=LetterLead(label))throw new InvalidOperationException("Wrong event owner");
                    TapStory("멤버 이야기");
                    if(page!=Page.Moment)throw new InvalidOperationException("Event route");
                }
                if(frame==46)
                {
                    int number=a.momentNumber;
                    int who=a.MomentLead.id,guest=a.MomentGuest.id,prior=a.BondPoints(who,guest);
                    TapStory("함께하기");
                    if(a.HasMoment || a.BondPoints(who,guest)!=prior+5 || a.DecideMoment(number,true,out _))
                        throw new InvalidOperationException("Event result");
                }
            }
            else if(label is "FanStage" or "FanReceipt" or "TakeLive")
            {
                if(frame==0){ TapStory("발매 진행"); TapStory("제작 및 발매"); FinishReviewRecord(); }
                if(frame==8)
                {
                    var ticket=a.NextShow;
                    if(ticket==null)throw new InvalidOperationException("No release ticket");
                    if(label=="TakeLive")
                        System.IO.File.WriteAllText(System.IO.Path.Combine(Environment.GetEnvironmentVariable("ARTIST_ON_PREVIEWS"),"encore.csv"),AlbumPlayer.ShowCsv(ticket));
                    if(label=="FanReceipt")
                    {
                        TapStory("발매 결과 확인");Go(Page.Alerts);TapStory("예약 공연");
                        if(page!=Page.Live || a.fans!=0)throw new InvalidOperationException("Delayed concert");
                        Go(Page.Home);Go(Page.Alerts);
                        if(a.NextShow!=ticket || a.fans!=0)throw new InvalidOperationException("Premature payout");
                        TapStory("예약 공연");
                    }
                    else TapStory("공연 시작");
                    if(page!=Page.Live || !player.CheckShowChannels(ticket))
                        throw new InvalidOperationException("Missing concert channels or lost library pause");
                }
                if(frame>=8 && page==Page.Live)
                {
                    var ticket=a.NextShow;
                    long cash=a.money;
                    ShowFrame((frame-9)/10f);
                    if(frame==49 && (page!=Page.Receipt || a.money-cash!=ticket.income || a.fans!=ticket.newFans
                       || a.CompleteShow(ticket.number) || a.NextShow!=null))
                        throw new InvalidOperationException("Concert settlement");
                    if(frame==49)Debug.Log($"PLAY PASS ticket={ticket.number} fans={a.fans} reward={ticket.income} cash={a.money} duplicate=blocked");
                }
            }
            else
            {
                if(frame==4)TapStory("듀오 녹음");
                if(frame==14)TapStory("Duo 01");
                if(frame==22 && view.GetComponentsInChildren<Button>().Any(b=>b.name=="발매 진행" && b.IsInteractable()))
                    throw new InvalidOperationException("Duet must remain preview only");
                if(frame==38)
                {
                    TapStory("미리듣기");
                    if(a.published!=0 || a.music.Count!=0)throw new InvalidOperationException("Preview changed album");
                }
            }
        }
    }
}
#endif
