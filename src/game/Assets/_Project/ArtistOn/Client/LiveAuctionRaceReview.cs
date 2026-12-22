#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        [Serializable] sealed class RaceTrace
        {
            public int seed;
            public long ceiling,firstWinningPrice,secondWinningPrice;
            public string firstWinner,secondWinner;
            public string[] participants;
            public Board initial,intermission,result;
            public RaceBid[] bids;
        }

        [Serializable] sealed class RaceBid
        {
            public int candidate,delaySeconds;
            public long amount;
            public string bidder;
            public Board before,after;
        }

        RaceTrace ReadRaceTrace()
        {
            string path=Environment.GetEnvironmentVariable("ARTIST_AUCTION_RACE_TRACE");
            var trace=JsonUtility.FromJson<RaceTrace>(File.ReadAllText(path));
            if(trace.participants.Length!=5 || trace.bids.Count(b=>b.candidate==0)!=46 ||
                trace.bids.Where(b=>b.candidate==0).Select(b=>b.bidder).Distinct().Count()!=5 ||
                trace.firstWinningPrice!=9_630_000 || trace.firstWinner==trace.secondWinner ||
                trace.result.Open || trace.bids.Any(b=>b.after.remainingSeconds!=20 ||
                    b.after.participantCount!=5 || b.before.remainingSeconds!=20-b.delaySeconds ||
                    b.after.lots[b.candidate].currentPrice!=b.amount))
                throw new InvalidOperationException("Invalid five-agency replay");
            return trace;
        }

        public static int CaptureAuctionRace()
        {
            string output=Environment.GetEnvironmentVariable("ARTIST_ON_PREVIEWS");
            if(!Application.isBatchMode || Application.isPlaying || string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Use an isolated review editor");
            Directory.CreateDirectory(output);
            var root=new GameObject("Auction race review",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var app=root.AddComponent<ArtistOnApp>();
            app.enabled=false;
            try
            {
                app.ReviewPage(1280,720,"HallRace",Path.Combine(output,"HallRace1280.png"));
                return 1;
            }
            finally
            {
                root.SetActive(false);
                GameObject.Find("ARTIST ON • Diorama")?.SetActive(false);
            }
        }

        void PrepareAuctionRace()
        {
            var trace=ReadRaceTrace();
            Go(Page.Exchange);
            rehearsal=true;
            hall=Hall.Lobby;
            ReceiveMarket(trace.initial);
            SetHall(Hall.Live);
        }

        void CaptureRace(string file,Camera camera,RenderTexture target,Texture2D texture)
        {
            var trace=ReadRaceTrace();
            const int fps=16;
            string folder=Path.Combine(Path.GetDirectoryName(file),"race");
            Directory.CreateDirectory(folder);
            using var manifest=new StreamWriter(Path.Combine(folder,"timeline.csv"));
            manifest.WriteLine("image,ticks");
            reviewMix=new float[HallRate*120];
            int tick=0,index=0;
            struck=false;
            void Frame(int ticks,Action motion=null)
            {
                reviewFrame=tick;
                motion?.Invoke();
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                string name=$"{index++:0000}.png";
                File.WriteAllBytes(Path.Combine(folder,name),texture.EncodeToPNG());
                manifest.WriteLine($"{name},{ticks}");
                tick+=ticks;
            }
            void Receive(Board board)
            {
                // Use the actual authenticated viewer responses. Waiting between bids is compressed only in the movie.
                reviewFrame=tick;
                ReceiveMarket(board);
            }
            void ResetLabel()
            {
                extensionUntil=0;
                if(extensionLabel!=null)extensionLabel.gameObject.SetActive(false);
            }
            void Countdown(int seconds)
            {
                ResetLabel();
                for(int remaining=seconds;remaining>0;remaining--)
                {
                    int second=remaining;
                    if(second>10)Frame(fps,()=>UpdateClock(second,0));
                    else for(int sub=0;sub<fps;sub+=2)
                    {
                        float phase=sub/(float)fps;
                        Frame(2,()=>UpdateClock(second,phase));
                    }
                }
            }
            void Bids(int candidate)
            {
                foreach(var bid in trace.bids.Where(b=>b.candidate==candidate))
                {
                    ResetLabel();
                    Receive(bid.before);
                    Frame(4,()=>UpdateClock(bid.before.remainingSeconds,0));
                    Receive(bid.after);
                    Frame(10,()=>UpdateClock(20,0));
                }
            }
            void Outcome(Board board,int ticks)
            {
                Receive(board);
                if(hall!=Hall.Result || hammer==null)throw new InvalidOperationException("Missing authoritative sale");
                for(int elapsed=0;elapsed<ticks;elapsed+=2)
                {
                    float age=elapsed/(float)fps;
                    Frame(2,()=>Strike(age));
                }
            }

            Frame(24,()=>UpdateClock(20,0));
            Bids(0);
            Countdown(20);
            Outcome(trace.intermission,42);
            strikeAt-=3;
            TickExchange();
            if(hall!=Hall.Live || selectedLot!=1)throw new InvalidOperationException("Second candidate did not open");
            Frame(fps,()=>UpdateClock(17,0));
            Bids(1);
            Countdown(5);
            Outcome(trace.result,48);
            float peak=reviewMix.Take(tick*HallRate/fps).Max(s=>Math.Abs(s));
            if(peak<.4f || peak>=1)throw new InvalidOperationException("Invalid race audio peak "+peak);
            using(var audio=new BinaryWriter(File.Create(Path.Combine(folder,"auction.pcm"))))
            {
                for(int i=0;i<tick*HallRate/fps;i++)audio.Write((short)(reviewMix[i]*32767));
            }
            reviewMix=null;
            Debug.Log($"AUCTION RACE PASS bids={trace.bids.Length} participants={trace.participants.Length} first={trace.firstWinningPrice} winner={trace.firstWinner} second={trace.secondWinningPrice} frames={index} ticks={tick}");
        }
    }
}
#endif
