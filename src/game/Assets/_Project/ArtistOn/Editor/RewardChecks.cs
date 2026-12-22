using System;
using System.IO;
using System.Linq;

namespace MusicTycoon.ArtistOn.Editor
{
    public static class RewardChecks
    {
        const long Epoch = 1800000000L;

        public static int Run()
        {
            int count = 0;
            void Require(bool pass, string test)
            {
                if (!pass) throw new InvalidOperationException("REWARD_TEST failed: " + test);
                count++;
            }

            int[] order = {0,2,1,4,3};
            var tour = new Agency { clock = Epoch };
            tour.StartAgency(2);
            long original = tour.money;
            for (int i=0; i<5; i++)
            {
                Require(tour.Touring && tour.lesson == i+1 && !tour.Automated &&
                    tour.rooms.Count(n => n>0) == i+1 &&
                    order.Take(i+1).All(room => tour.rooms[room] == 1), "guided room " + (i+1));
                long end = Epoch + (i+1)*3600L;
                tour.Accrue(end, true, out _);
                tour.AdvanceTour(end);
                Require(tour.spent == 0 && tour.money == original && !tour.rewards.pending,
                    "free guided step " + (i+1));
            }
            Require(!tour.Touring && tour.lesson == 6 && tour.staff[0] == 0 &&
                tour.artists[0].job == 1, "guided handoff");
            for (int i=0; i<5; i++)
            {
                var skip = new Agency { clock = Epoch, money = 0 };
                skip.StartAgency(i%4);
                for (int j=0; j<i; j++) skip.AdvanceTour(Epoch+j);
                skip.AdvanceTour(Epoch+900,true);
                skip.AdvanceTour(Epoch+950,true);
                Require(!skip.Touring && skip.lesson == 6 && skip.clock == Epoch+900 &&
                    skip.rooms.SequenceEqual(tour.rooms) && skip.staff.SequenceEqual(tour.staff) &&
                    skip.spent == 0 && skip.money == 0 && skip.artists[0].job == 1,
                    "skip grants same facilities and manager once at step " + (i+1));
            }

            var a = new Agency { clock = Epoch };
            a.Accrue(Epoch + 30, true, out _);
            Require(!a.rewards.pending, "empty account");
            a.StartAgency(0);
            var leader = a.Find(0);
            long start = a.money;
            Require(a.Touring && a.rooms.SequenceEqual(new[] {1,0,0,0,0}), "planning only");
            Require(!a.Spend(1) && !a.Loan() && a.money == start, "paid actions blocked");
            a.ImproveRoom(2);
            a.Assign(leader, 2);
            Require(a.LessonCost(leader) == 0 && a.DailyBill == 0, "no introductory fees");
            double xp = leader.xp[leader.Main];
            a.principal = a.debt = 150000;
            a.Accrue(Epoch+86400, true, out _);
            Require(leader.xp[leader.Main] == xp && leader.energy == 120 && !a.rewards.pending,
                "training preview has no farming");
            Require(a.debt == a.principal && a.Repay() == 0 && a.money == start && a.spent == 0,
                "no tutorial interest or outflow");
            foreach (int i in new[] {1,4,3}) a.ImproveRoom(i);
            Require(a.Touring && a.Hire(0) == "" && a.money == start, "final free manager");
            long now = Epoch + 86418;
            a.FinishTour(now);
            Require(!a.Touring && a.Advance(now+29) == 0 && a.money == start,
                "first paid tick starts after tour");

            a.artists.Add(new Artist { id=1, name=Agency.Names[1] });
            a.artists.Add(new Artist { id=2, name=Agency.Names[2] });
            a.Assign(leader,1);
            a.Assign(a.Find(1),2);
            a.Assign(a.Find(2),3);
            a.BeginFocus();
            a.Accrue(now+30, false, out _);
            a.BeginFocus();
            a.Accrue(now+600, true, out _);
            var report = a.rewards;
            Require(report.focus && !report.pending && report.ticks == 20, "focus survives pause and redraw");
            Require(report.work > 0 && report.recordings == 1 && report.production > 0 && report.studio > 0,
                "income by source");
            Require(report.Net == a.money-start && report.fixedCosts > 0 && report.tuition > 0 &&
                report.interest == a.debt-a.principal, "net cash and unpaid interest");
            Require(report.xp[1] == a.Find(1).xp.Sum() && report.xp[1] > 0, "actual experience delta");
            Require(report.workByArtist[0]==report.work && report.studioByArtist[2]==report.studio &&
                report.workByArtist.Sum()+report.studioByArtist.Sum()==report.Gross, "record only the members who earned cash");
            Require(report.blocks.Sum() == 10, "manager supply");
            a.EndFocus();
            long balance = a.money;
            Require(report.pending && a.AcknowledgeRewards() && !a.AcknowledgeRewards() && a.money == balance,
                "dismiss never grants twice");
            a.BeginFocus();
            a.EndFocus();
            Require(a.rewards.pending && a.rewards.Net == 0 && a.rewards.ticks == 0, "short focus");
            a.AcknowledgeRewards();
            a.Accrue(now+660, true, out _);
            Require(a.rewards.pending && !a.rewards.focus && a.rewards.Net == a.money - balance &&
                a.rewards.ticks == 2, "offline receipt");

            string path = Path.Combine(Path.GetTempPath(), "ArtistRewards-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new AgencyStore(path);
                store.Write(a);
                var copy = store.Load();
                copy.Accrue(now+660, true, out _);
                Require(copy.rewards.pending && copy.rewards.ticks == 2 && copy.money == a.money &&
                    copy.rewards.Net == a.rewards.Net, "persist receipt without replay");
                Require(copy.rewards.workByArtist.SequenceEqual(a.rewards.workByArtist) &&
                    copy.rewards.studioByArtist.SequenceEqual(a.rewards.studioByArtist) &&
                    copy.rewards.firstBlockId==a.rewards.firstBlockId &&
                    copy.rewards.pieces.Select(b=>b.uid).SequenceEqual(a.rewards.pieces.Select(b=>b.uid)),
                    "preserve member receipt and new puzzle range");
                int received=copy.rewards.pieces.Count;
                copy.Accrue(now+780,false,out _);
                Require(received>0 && copy.rewards.pieces.Count==received && copy.rewards.ticks==2,"pending receipt excludes live supplies");
                var legacy = new Agency();
                legacy.StartAgency(0);
                legacy.ImproveRoom(2);
                legacy.ImproveRoom(1);
                legacy.rewards = null;
                legacy.revision = copy.revision;
                store.Write(legacy);
                copy = store.Load();
                Require(copy.Touring && copy.lesson == 3 && !copy.rewards.pending,
                    "restore partial tour from existing rooms");
            }
            finally
            {
                foreach (string file in new[] {"studio-0.json","studio-1.json","studio-0.json.tmp","studio-1.json.tmp"})
                    File.Delete(Path.Combine(path,file));
                if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
            }

            var auction = new Agency { clock=Epoch, guided=false, rank=3, money=Agency.StartingBid };
            auction.StartAgency(0);
            auction.Bid(Agency.Lot(Epoch,0),Agency.StartingBid,Epoch);
            auction.seed = 20261219;
            auction.clock = auction.due-1;
            auction.Accrue(auction.due, true, out bool settled);
            Require(settled && auction.rewards.pending && auction.rewards.refund == Agency.StartingBid &&
                auction.rewards.Net == auction.money, "exact auction refund even without a full tick");

            var mailAgency=new Agency{clock=Epoch,recoveryClock=Epoch,guided=false};
            mailAgency.StartAgency(0);
            mailAgency.staff[0]=0;
            mailAgency.rooms[0]=mailAgency.rooms[1]=1;
            Puzzles.Advance(mailAgency,3600);
            var bag=mailAgency.puzzle.blocks;
            Require(Puzzles.IsFull(mailAgency),"mail fixture storage full");
            int next=mailAgency.puzzle.nextId;
            mailAgency.Accrue(Epoch+60,false,out _);
            Require(mailAgency.PendingPuzzleMail==0 && mailAgency.puzzle.nextId==next,"live full supply remains paused");
            bag.Remove(bag.First(b=>b.owner<0));
            bag.Remove(bag.First(b=>b.owner<0));
            mailAgency.Accrue(Epoch+360,true,out _);
            Require(Puzzles.IsFull(mailAgency) && mailAgency.rewards.pieces.Count==2 &&
                mailAgency.rewards.mailedBlocks==0 && mailAgency.PendingPuzzleMail==0 &&
                mailAgency.puzzle.nextId==next+2,"offline supply stops at capacity without issuing excess");
            next=mailAgency.puzzle.nextId;
            mailAgency.Accrue(Epoch+720,true,out _);
            Require(mailAgency.puzzle.nextId==next && mailAgency.PendingPuzzleMail==0 &&
                mailAgency.puzzle.supplyProgress==0,"no supply debt or new mail while offline and full");
            // Previously issued rewards still belong to the player after changing the supply rule.
            for(int i=0;i<3;i++)
                mailAgency.puzzleMail.Add(new PuzzleMail{block=new PuzzleBlock{uid=mailAgency.puzzle.nextId++,
                    grade=i,shape=i,session=i,trait=i},receivedAt=Epoch+360});
            mailAgency.rewards.mailedBlocks=3;
            Require(mailAgency.ClaimPuzzleMail()==0 && mailAgency.DeleteReadMail(15)==0 &&
                mailAgency.PendingPuzzleMail==3,"full capacity and unclaimed attachments protected");
            var firstMail=mailAgency.puzzleMail[0].block;
            bag.Remove(bag.First(b=>b.owner<0));
            Require(mailAgency.ClaimPuzzleMail(firstMail.uid)==1 && mailAgency.ClaimPuzzleMail(firstMail.uid)==0 &&
                bag.Any(b=>b.uid==firstMail.uid && b.shape==firstMail.shape && b.trait==firstMail.trait),
                "individual claim preserves identity and cannot repeat");
            bag.Remove(bag.First(b=>b.owner<0));
            Require(mailAgency.ClaimPuzzleMail()==1 && mailAgency.PendingPuzzleMail==1 && Puzzles.IsFull(mailAgency),
                "bulk claim fills available slots only");
            mailAgency.openedLetters=1;
            Require(mailAgency.DeleteReadMail(3)==3 && mailAgency.deletedLetters==1 && mailAgency.puzzleMail.Count==1,
                "delete read ordinary and claimed attachment mail only");
            path=Path.Combine(Path.GetTempPath(),"ArtistMail-"+Guid.NewGuid().ToString("N"));
            try
            {
                var mailStore=new AgencyStore(path);
                mailStore.Write(mailAgency);
                var copy=mailStore.Load();
                copy.Accrue(Epoch+720,true,out _);
                Require(copy.PendingPuzzleMail==1 && copy.rewards.mailedBlocks==3 && copy.deletedLetters==1 &&
                    copy.puzzle.nextId==mailAgency.puzzle.nextId,"mail and receipt survive save reload without duplicate supply");
                copy.AcknowledgeRewards();
                var final=copy.puzzleMail[0].block;
                copy.puzzle.blocks.Remove(copy.puzzle.blocks.First(b=>b.owner<0));
                Require(copy.ClaimPuzzleMail()==1 && copy.PendingPuzzleMail==0 &&
                    copy.puzzle.blocks.Count(b=>b.uid==final.uid)==1,"claim remaining offline mail after freeing a slot");
                Require(copy.DeleteReadMail(3)==1 && copy.puzzleMail.Count==0,"claimed attachment can be deleted");
            }
            finally
            {
                foreach(string file in new[]{"studio-0.json","studio-1.json","studio-0.json.tmp","studio-1.json.tmp"})
                    File.Delete(Path.Combine(path,file));
                if(Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path);
            }
            return count;
        }
    }
}
