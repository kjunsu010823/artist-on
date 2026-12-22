using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MusicTycoon.ArtistOn.Editor
{
    // Unity -batchmode -quit -executeMethod MusicTycoon.ArtistOn.Editor.ArtistOnChecks.Run
    public static class ArtistOnChecks
    {
        const long Epoch = 1800000000L;
        static int checks;
        static void Require(bool condition, string test)
        {
            if (!condition) throw new InvalidOperationException("LOCAL_TEST failed: " + test);
            checks++;
        }

        static void Step(Agency a, int ticks)
        {
            int actual = a.Advance(a.clock + ticks * 30L);
            Require(actual == ticks, "30 second tick count");
        }

        public static void Run()
        {
            checks = 0;
            checks += RewardChecks.Run();
            checks += MusicTycoon.ArtistOn.FoundingChecks.Run();
            Puzzles.ShapeChecks();
            Puzzles.MixChecks();
            checks+=2;
            AgencyWorld.Smoke();
            checks++;
            Puzzles.Smoke();
            checks++;
            AlbumPlayer.Smoke();
            checks++;
            string path = Path.Combine(Path.GetTempPath(), "ArtistOnChecks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            try
            {
                var store = new AgencyStore(path);
                var a = store.Load();
                a.seed = 20261219;
                LoungeRecovery();
                Onboarding(a);
                Roster(a);
                Recording(a);
                SmallRecording();
                Offline(a);
                AuctionAndPersistence(a, store);
                Premium(a, store);
                ScoutRefunds();
                LoanAndLimits();
                GrowthCurveSaves(path);
            }
            finally
            {
                // This test creates just two alternating save slots. Leave unexpected files alone.
                foreach (string file in new[]{"studio-0.json","studio-1.json","studio-0.json.tmp","studio-1.json.tmp"})
                    File.Delete(Path.Combine(path, file));
                if (!Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
            }
            Agency.VerifyPracticeForecast();
            checks++;
            Debug.Log("LOCAL_TEST PASS checks=" + checks +
                " | puzzle, music, onboarding, rooms, staff, scouting, training, rest, recording, offline, save, auction, loans");
        }

        static void GrowthCurveSaves(string parent)
        {
            string directory=Path.Combine(parent,"growth-curve");
            Directory.CreateDirectory(directory);
            try
            {
                var store=new AgencyStore(directory);
                var old=new Agency{revision=1,guided=false,clock=Epoch};
                var scores=new[]{1200,1269,1199,1270};
                for(int id=0;id<scores.Length;id++)
                {
                    var member=new Artist{id=id,potential=1};
                    member.xp[member.Main]=scores[id]-120;
                    old.artists.Add(member);
                }
                File.WriteAllText(Path.Combine(directory,"studio-1.json"),JsonUtility.ToJson(old));
                var migrated=store.Load();
                Require(migrated.artists.Select(a=>a.Score).SequenceEqual(scores) &&
                    migrated.artists.Select(a=>a.Rank).SequenceEqual(new[]{2,2,2,2}),"old experience and A grade retained");
                store.Write(migrated);
                var restored=store.Load();
                Require(restored.growthCurveVersion==Agency.CurrentGrowthCurveVersion &&
                    restored.artists.Select(a=>a.Score).SequenceEqual(migrated.artists.Select(a=>a.Score)),"growth migration idempotent");

                var fresh=new Agency{revision=restored.revision,guided=false,clock=Epoch};
                var pupil=new Artist{id=0,potential=1};
                pupil.xp[pupil.Main]=1039;
                fresh.artists.Add(pupil);
                store.Write(fresh);
                restored=store.Load();
                Require(restored.Find(0).Score==1159 && restored.Find(0).Rank==1,"new B grade is not migrated");
            }
            finally
            {
                foreach(string file in new[]{"studio-0.json","studio-1.json","studio-0.json.tmp","studio-1.json.tmp"})
                    File.Delete(Path.Combine(directory,file));
                if(!Directory.EnumerateFileSystemEntries(directory).Any())Directory.Delete(directory);
            }
        }

        static void Onboarding(Agency a)
        {
            Require(a.artists.Count == 0 && a.Hire(0) != "", "empty agency");
            Require(!a.StartAgency(-1) && !a.StartAgency(4), "invalid starter");
            Require(a.StartAgency(0) && !a.StartAgency(1) && a.artists.Count == 1, "one starter");
            var x = a.Find(0);
            Require(x != null && x.xp[x.Main]>0 && a.Bonus(x,5)>0, "starter earns");
            Require(!a.Assign(x,1) && a.Promote()!="", "locked room and agency grade");
            long starting = a.money;
            for (int i=1;i<5;i++) Require(a.ImproveRoom(i)=="", "open " + Agency.Rooms[i]);
            Require(a.rooms.All(v=>v==1) && a.money==starting, "five rooms");
            a.FinishTour(Epoch);
            Require(a.Advance(Epoch)==0 && a.Advance(Epoch+29)==0 && a.Advance(Epoch-1)==0, "time boundary");
            Require(a.Assign(x,1), "manual contract assignment");
            Step(a,10);
            Require(x.job==0 && a.money>starting && x.energy<120, "manual work payout and stop");
            // Legacy one-member saves lack the debut payout. Earn the higher B tuition before the full stamina test.
            for(int i=0;i<4;i++)
            {
                Require(a.Assign(x,1), "renew manual contract");
                Step(a,10);
            }
            Require(a.Assign(x,4) && x.rest>0, "manual rest");
            Step(a,x.rest);
            Require(x.energy==120 && x.rest==0, "rest restores energy");
            Require(a.Hire(1)!="" && a.Hire(0)=="" && a.Automated, "manager before other staff");
            Require(a.Assign(x,2), "training assignment");
            double previous = x.xp[x.Main];
            long before = a.money;
            Step(a,100);
            Require(x.xp[x.Main]>previous && x.Rank>=1 && a.money<before, "paid training and promotion");
            Require(x.energy==0 && x.rest>0 && x.job==2, "automatic rest");
            double paused = x.xp[x.Main];
            Step(a,x.rest);
            Require(x.energy==120 && x.xp[x.Main]==paused, "no training during rest");
            Step(a,1);
            Require(x.xp[x.Main]>paused && a.Assign(x,0), "training resumes");
            Require(a.puzzle.blocks.Count>4, "manager supply");
        }

        static void LoungeRecovery()
        {
            Agency Setup(int level, int energy, bool auto=true)
            {
                var a=new Agency { guided=false,clock=Epoch,money=10000000,rooms=new[]{1,1,1,1,level} };
                Puzzles.Init(a);
                if(auto)a.staff[0]=0;
                a.artists.Add(new Artist { id=0,name="윤하람",job=2,energy=energy });
                Require(a.Assign(a.Find(0),4),"begin rest");
                return a;
            }
            for(int level=1;level<=3;level++)
            {
                int duration=level==1 ? 240 : level==2 ? 120 : 60;
                var a=Setup(level,0);
                var x=a.Find(0);
                Require(a.RestSecondsLeft(x)==duration && x.Room==4,"correct full duration");
                Require(!a.Assign(x,2) && x.Room==4,"no job on empty tank");
                for(int t=1;t<duration;t++)
                {
                    a.Advance(Epoch+t);
                    if(x.Room!=4 || a.RestSecondsLeft(x)!=duration-t ||
                       Math.Abs(a.RecoveryEnergy(x)-120f*t/duration)>.001f || x.xp[0]!=0)
                        throw new InvalidOperationException("recovery mismatch LV"+level+" at "+t);
                }
                a.Advance(Epoch+duration);
                Require(x.Room==2 && x.energy==120 && x.xp[0]==0,"auto return at full");
                a.Advance(Epoch+duration+30);
                Require(x.xp[0]>0,"work restarts once");

                var b=Setup(level,60,false);
                b.Advance(Epoch+duration/2);
                Require(b.Find(0).Room==0 && b.Find(0).energy==120,"manual rest half duration to idle");
                var c=Setup(level,0);
                c.Advance(Epoch+duration/4);
                var member=c.Find(0);
                Require(c.Assign(member,3) && member.Room==3 && member.energy==30,"interrupt at quarter");
                c.Advance(Epoch+duration);
                Require(member.Room==3 && member.energy==30 && !member.joinNextRecording,"no delayed job after interrupt");

                var online=Setup(level,3);
                var offline=Setup(level,3);
                for(int elapsed=1;elapsed<=3600;elapsed++)online.Advance(Epoch+elapsed);
                offline.Advance(Epoch+3600);
                Require(online.money==offline.money && online.Find(0).xp.SequenceEqual(offline.Find(0).xp) &&
                    online.Find(0).energy==offline.Find(0).energy && online.Find(0).rest==offline.Find(0).rest,"online vs offline rest");
            }
            var half=Setup(1,0);
            half.Advance(Epoch+17);
            var copy=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(half));
            copy.Advance(Epoch+17);
            Require(copy.RecoveryEnergy(copy.Find(0))==8.5f,"save fractional point");
            copy.Advance(Epoch+18);
            Require(copy.Find(0).energy==9,"no lost or duplicated second");
            var late=Setup(1,0);
            late.Advance(Epoch+29);
            Require(late.Assign(late.Find(0),0) && late.Assign(late.Find(0),4),"start off boundary");
            late.Advance(Epoch+30);
            Require(late.RecoveryEnergy(late.Find(0))==15f,"interrupted rest keeps half points without counting previous seconds twice");
            var old=Setup(1,0);
            var prior=old.Find(0);
            old.recoveryClock=0;
            prior.rest=30;
            prior.joinNextRecording=true;
            old.RestoreProgress();
            Require(prior.energy==60 && !prior.joinNextRecording && old.RestSecondsLeft(prior)==120,"legacy halfway rest");
            old.Advance(Epoch+60);
            old.rooms[4]=3;
            Require(old.RestSecondsLeft(prior)==15,"upgrade uses new rate for remaining points");
            old.Advance(Epoch+75);
            Require(prior.energy==120 && prior.Room==2,"return after mid-rest upgrade");
        }

        static void Roster(Agency a)
        {
            // Isolate progression and transaction rules from the duration of saving for facilities.
            a.money = 500000000000L;
            Require(a.Promote()=="" && a.rank==1, "agency B");
            Require(a.Search(true,true)!="", "premium lock");
            for(int i=1;i<4;i++)
                Require(a.Hire(i)=="", "hire " + Agency.Staff[i]);
            for (int i=1;i<4;i++)
            {
                long prev=a.money;
                Require(a.Search(false,false)=="" && a.offers.Count==5, "regular scouting");
                var candidate=a.offers.FirstOrDefault(r=>a.Find(r.id)==null);
                Require(a.CanSign(candidate) && a.Sign(candidate) && !a.Sign(candidate), "sign once");
                Require(a.money==prev-a.SearchFee-a.Signing, "search and signing debit");
            }
            Require(a.artists.Select(x=>x.id).Distinct().Count()==4, "unique roster");
            var first=a.Find(0);
            for(int i=0;i<6;i++) first.xp[i]=first.Cap(i);
            Require(first.Rank==3 && a.Promote()=="" && a.Promote()=="" && a.rank==3, "agency A and S");
            for(int i=0;i<4;i++)
                for(int step=a.staff[i];step<3;step++) Require(a.Hire(i)=="", "upgrade " + Agency.Staff[i]);
            for(int i=0;i<5;i++)
                for(int step=a.rooms[i];step<3;step++) Require(a.ImproveRoom(i)=="", "upgrade " + Agency.Rooms[i]);
            Require(a.staff.All(g=>g==3) && a.Max && a.Advanced && a.Intensive, "senior staff and rooms");
            Require(a.Promote()!="" && a.ImproveRoom(0)!="" && a.Hire(0)!="", "upper bounds");
        }

        static void Recording(Agency a)
        {
            int[] ids = a.artists.Select(x=>x.id).ToArray();
            var demo=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(a));
            demo.music.genre=0;
            foreach(var member in demo.artists)
            {
                member.xp=new double[6];
                member.xp[member.Main]=120;
                member.energy=120;
            }
            Require(demo.Release(new[]{0,1,3,2},out long matched,out _),"main roles");
            Require(demo.Release(new[]{1,3,2,0},out long swapped,out _) && swapped<matched,"pay uses assigned sessions");
            long old=a.money, spent=a.spent, earned=a.earned, cost=a.RecordCost(ids);
            Require(cost>0 && !a.Release(new[]{0,0,1,2},out _,out _) && a.money==old, "invalid lineup");
            a.money=cost-1;
            Require(!a.Release(ids,out _,out _) && a.money==cost-1 && a.published==0, "unaffordable album");
            a.money=old;
            int[] energy=a.artists.Select(x=>x.energy).ToArray();
            Require(a.Release(ids,out long profit,out _) && profit>0 && a.published==1, "formal album");
            Require(a.money==old+profit && a.spent==spent+cost && a.earned==earned+cost+profit, "album accounting");
            Require(a.artists.Select((x,i)=>x.energy==energy[i]-20).All(v=>v), "album fatigue");
            foreach(var x in a.artists) Require(a.Assign(x,3), "assign studio");
            old=a.money; earned=a.earned; spent=a.spent;
            long count=a.contracts;
            Step(a,a.Cycle-1);
            Require(a.contracts==count, "no early payout");
            Step(a,1);
            Require(a.contracts==count+1 && a.earned>earned && a.money>old, "studio payout after one cycle");
            Require(a.money-old==a.earned-earned-(a.spent-spent), "studio ledger with payroll");
        }

        static void SmallRecording()
        {
            var a=new Agency{guided=false,clock=Epoch};
            a.rooms[3]=1;
            for(int i=0;i<4;i++)a.artists.Add(new Artist{id=i,name=Agency.Names[i]});
            int[] fees={12500,22500,31250,40000};
            for(int count=1;count<=4;count++)
            {
                int[] slots={-1,-1,-1,-1};
                for(int i=0;i<count;i++)slots[3-i]=i;
                long funds=a.money, paid=a.spent;
                var stamina=a.artists.Select(x=>x.energy).ToArray();
                Require(a.RecordCost(slots)==fees[count-1],"production quote for "+count);
                Require(a.Release(slots,out long profit,out _) && a.published==count &&
                    profit==(count==4 ? 45500 : 18750*count-fees[count-1]) && a.money==funds+profit && a.spent-paid==fees[count-1],
                    "production settlement for "+count);
                Require(a.artists.All(x=>x.energy==stamina[x.id]-(x.id<count?20:0)),"participants only "+count);
            }
            long before=a.money;
            foreach(int[] invalid in new[]{new int[0],new[]{-1,-1,-1,-1},new[]{1,1},new[]{-2,2},new[]{4},new[]{0,1,2,3,-1}})
                Require(!a.Release(invalid,out _,out _) && a.money==before && a.published==4,"invalid recording group");
            a.Find(0).rest=8;
            a.Find(1).energy=19;
            Require(!a.Release(new[]{0},out _,out _) && !a.Release(new[]{1},out _,out _) && a.money==before,
                "unavailable members cannot record");
            a.Find(2).xp[3]=120;
            a.Find(3).job=3;
            a.studioTicks=8;
            Require(a.Release(new[]{-1,-1,-1,2},out long solo,out _) && solo==10000 && a.studioTicks==8,
                "sparse solo keeps drum skill and unrelated studio progress");
            Require(a.Release(new[]{3},out _,out _) && a.studioTicks==0,"studio participant resets recording cycle");
            var music=new MusicState();
            Require(!music.Commit(0,3,75,900,Epoch) && music.Count==0 && music.releases==1,"trio earns but cannot unlock");
            Require(music.Commit(0,4,75,MusicState.Index(75,0,0),Epoch+1) && music.Count==1,"same genre immediately unlocks without a cooldown");

            int previousReleases=a.music.releases;
            var host=new GameObject("Recording controls",typeof(RectTransform));
            try
            {
                var frame=(RectTransform)host.transform;
                frame.sizeDelta=new Vector2(1460,720);
                var player=host.AddComponent<AlbumPlayer>();
                a.music.paused=true;
                a.music.volume=MusicTycoon.Features.Playback.AudioPrefs.Bgm;
                player.Init(a,null);
                player.Show(frame,true,null);
                UnityEngine.UI.Button Find(string name)=>host.GetComponentsInChildren<UnityEngine.UI.Button>().First(b=>b.name==name);
                void Press(string name)
                {
                    var b=Find(name);
                    Require(b.interactable,"studio control "+name);
                    b.onClick.Invoke();
                }
                Require(a.music.lineup.Take(4).Count(id=>id>=0)==1 && a.music.lineup[2]==3 &&
                    !Find("발매 진행").interactable,"assigned artist first on studio entry");
                Press("배정 초기화");
                Require(!Find("발매 진행").interactable && !Find("미리듣기").interactable,"empty studio prevents publishing");
                Press("Session 3");Press("Artist 2");
                frame.sizeDelta=new Vector2(720,1460);
                player.Show(frame,true,null);
                Require(a.music.lineup[3]==2 && Find("미리듣기").interactable,"manual solo preserved");
                before=a.money;
                Require(!Find("발매 진행").interactable && a.money==before && a.music.releases==previousReleases,
                    "solo permits preview only");
                Require(!a.Producing && a.studioTicks==0,"preview retains room state");
                Require(a.music.Count==0 && a.CatalogPercent==0,"preview cannot grant catalog bonus");
                var restored=JsonUtility.FromJson<MusicState>(JsonUtility.ToJson(a.music));
                restored.Validate();
                Require(restored.lineup.SequenceEqual(a.music.lineup) && restored.studioRoster.SequenceEqual(a.music.studioRoster)
                    && restored.releases==previousReleases && restored.recent[0]>0,"solo release save and reload");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        static void Offline(Agency a)
        {
            var b=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(a));
            long from=a.clock, old=a.money, earned=a.earned, spent=a.spent;
            Step(a,2880);
            for(int i=1;i<=2880;i++) b.Advance(from+i*30L);
            Require(a.money-old==a.earned-earned-(a.spent-spent), "day ledger");
            Require(a.money==b.money && a.contracts==b.contracts && a.seed==b.seed &&
                a.puzzle.nextId==b.puzzle.nextId && a.artists.Select(x=>x.energy).SequenceEqual(b.artists.Select(x=>x.energy)),
                "one offline day matches individual ticks");
            Require(a.money>=0 && a.artists.All(x=>x.energy>=0 && x.energy<=120 && x.rest>=0), "bounded resources");
            long balanced=a.money;
            Require(a.Advance(a.clock)==0 && a.money==balanced, "no duplicate offline payout");
        }

        static void AuctionAndPersistence(Agency a, AgencyStore store)
        {
            long now=a.clock, before=a.money, spent=a.spent;
            int id=Agency.Lot(now,0);
            a.seed=20261219; // First 13-way rival roll exceeds the starting price.
            Require(a.Bid(id,Agency.StartingBid+1,now)!="" && a.money==before, "bid increment");
            Require(a.Bid(id,Agency.StartingBid,now)=="" && a.money==before-Agency.StartingBid, "bid reservation");
            Require(a.Bid(id,Agency.StartingBid,now)!="" && !a.Settle(a.due-1), "one outstanding bid");
            store.Write(a);
            var saved=store.Load();
            Require(saved.auctionId==id && saved.bid==a.bid && saved.due==a.due && saved.seed==a.seed, "saved auction");
            Require(saved.Settle(saved.due) && saved.money==before && saved.spent==spent &&
                !saved.Settle(now+86400), "single refund");
            long next=saved.clock+21600;
            int other=Agency.Lot(next,1);
            long amount=Agency.StartingBid+12*Agency.Increment;
            Require(saved.Bid(other,amount,next)=="" && saved.Settle(saved.due), "winning bid");
            Require(saved.Find(other).potential==3 && saved.money==before-amount && saved.artists.Count==4, "auction upgrade");
            Require(saved.Bid(Agency.Lot(next+21600,0),amount,next+21600)!="", "auction cooldown");
            store.Write(saved);
            var loaded=store.Load();
            Require(loaded.revision==saved.revision && loaded.money==saved.money && loaded.nextBid==saved.nextBid &&
                loaded.Find(other).potential==3 && loaded.published==a.published && loaded.contracts==a.contracts &&
                loaded.puzzle.blocks.Count==a.puzzle.blocks.Count && loaded.Work(loaded.Find(0))==a.Work(a.Find(0)),
                "latest snapshot, earnings and puzzle survive reload");
            // The premium test continues from the original branch with all four targets eligible.
            a.revision=loaded.revision;
        }

        static void Premium(Agency a, AgencyStore store)
        {
            a.misses=99;
            long old=a.money;
            Require(a.SChance==1 && a.Search(true,true)=="" && a.lastSearch==1, "pity at bundle 100");
            Require(a.money==old-10*a.SearchFee && a.misses==0 && a.offers.Count(r=>r.grade==3)==1, "one premium charge");
            Require(a.Search(true,true)!="", "unclaimed premium protected");
            store.Write(a);
            a=store.Load();
            Require(a.premium && a.offers.Count==5 && a.offers.Count(r=>r.grade==3)==1, "saved draw result");
            var r=a.offers.First(o=>o.grade==3);
            var x=a.Find(r.id);
            var xp=(double[])x.xp.Clone();
            string puzzle=JsonUtility.ToJson(a.puzzle);
            int stamina=x.energy;
            old=a.money;
            Require(a.Sign(r) && a.money==old && x.potential==3 && a.artists.Count==4, "premium contract");
            Require(x==a.Find(r.id) && x.xp.SequenceEqual(xp) && x.energy==stamina &&
                puzzle==JsonUtility.ToJson(a.puzzle), "preserved progression");
            for(int i=0;i<3;i++) {
                Require(a.Search(true,true)=="" && a.lastSearch<=100, "bounded bulk search");
                Require(a.Sign(a.offers.FirstOrDefault(o=>o.grade==3)), "new eligible S contract");
            }
            old=a.money;
            Require(a.Remaining(3)==0 && a.Search(true,true)!="" && a.money==old, "no premium charge after completion");
        }

        static void ScoutRefunds()
        {
            var test=new Agency{rank=3,guided=false,seed=1,money=1000000000,
                rooms=new[]{3,3,3,3,3},staff=new[]{3,-1,3,3}};
            for(int i=0;i<4;i++)test.artists.Add(new Artist{id=i,potential=i==0?1:2});
            long before=test.money, fee=test.SearchFee;
            Require(test.Search(false,false)=="" && test.offers.All(r=>!test.Eligible(r.id,r.grade)),
                "regular scout yields no eligible candidate");
            Require(test.lastScoutRefund==fee/2 && test.money==before-fee/2 && test.spent==fee/2 && test.earned==0,
                "regular empty scout refunds half the fee once");
            test=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(test));
            Require(test.lastScoutRefund==fee/2 && test.money==before-fee/2 && !test.Sign(test.offers[0]),
                "refund persists with non-contractable offers");
            test.seed=2;
            before=test.money;
            Require(test.Search(false,false)=="" && test.offers.Any(test.CanSign) &&
                test.lastScoutRefund==0 && test.money==before-fee,"eligible candidate pays full search fee");
            test=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(test));
            Require(test.ScoutAbandonRefund==fee/2 && test.AbandonScout() &&
                test.money==before-fee/2 && !test.AbandonScout(),"voluntary abandonment refunds half once across reload");
            foreach(var member in test.artists)member.potential=2;
            before=test.money;
            Require(test.Search(false,false)!="" && test.money==before && test.lastScoutRefund==fee/2,
                "fully unlocked regular roster cannot be charged");

            test.staff[1]=3;
            test.seed=2;
            test.misses=98;
            fee=test.SearchFee*10;
            test.money=2*fee;
            long spent=test.spent;
            Require(test.Search(true,true)=="" && test.lastSearch==2 && test.offers.Any(r=>r.grade==3),
                "premium batch miss then guaranteed S");
            Require(test.lastScoutRefund==fee/2 && test.money==fee/2 && test.spent==spent+fee+fee/2,
                "premium batch refunds only empty bundle");
            Require(test.ScoutAbandonRefund==fee/2 && test.AbandonScout() && test.money==fee &&
                test.lastScoutRefund==fee && !test.AbandonScout(),"abandon only the final S bundle");
            test.seed=2;
            test.misses=98;
            test.money=fee+fee/2;
            Require(test.Search(true,true)=="" && test.lastSearch==1 && test.lastScoutRefund==fee/2 &&
                test.money==fee,"refund cannot extend quoted batch size");
            Require(test.ScoutAbandonRefund==0 && test.AbandonScout() && test.money==fee,
                "failed bundle cannot be refunded again on abandonment");

            test.seed=2;
            test.misses=99;
            test.money=fee;
            Require(test.Search(true,false)=="" && test.offers.Any(r=>r.grade==3),"premium S candidate");
            Require(test.Search(true,false,true)!="" && test.offers.Any(r=>r.grade==3) &&
                test.ScoutAbandonRefund==fee/2 && test.money==0,"unaffordable retry keeps existing offers");
            test.money=fee/2;
            test.misses=99;
            Require(test.Search(true,false,true)=="" && test.money==0 && test.lastScoutFee==fee &&
                test.offers.Any(r=>r.grade==3),"explicit retry refunds old bundle before new charge");
        }

        static void LoanAndLimits()
        {
            var a=new Agency {clock=Epoch,money=0};
            Require(a.Loan() && !a.Loan() && a.money==a.LoanLimit, "one loan");
            Require(a.StartAgency(0), "borrower starter");
            a.FinishTour(Epoch);
            Step(a,2880);
            Require(a.debt>a.principal && a.Repay()==a.LoanLimit && a.money==0, "interest and partial repayment");
            a.money=a.debt;
            Require(a.Repay()>0 && a.principal==0 && a.debt==0, "final repayment");
            Require(a.Advance(a.clock+31*86400L)==30*2880 && a.Advance(a.clock)==0, "offline cap");
        }
    }
}
