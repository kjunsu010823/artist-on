#if ARTIST_ON_AI || UNITY_EDITOR // editor: ArtistOnAiChecks builds snapshots; players without ARTIST_ON_AI get none of this
using System;
using System.Linq;

namespace MusicTycoon.ArtistOn.Ai
{
    /// <summary>
    /// The state summary sent with a question (docs/07-tech/ai-manager.md 15.4, schema in src/ai/aimanager/tools/snapshot.py).
    /// Read only: it never calls anything that spends money or changes the agency (Promote, Hire, ImproveRoom, Release).
    /// Their conditions are read here in the same order the game checks them.
    /// </summary>
    internal static class AiSnapshot
    {
        public const int Version = 1;
        static readonly string[] Jobs = { "대기", "작업실", "연습실", "녹음실", "휴게실" };
        static readonly string[] Songs = { "첫눈에", "안녕 그대 안녕", "그대 눈에 눈이 와요", "얼어 죽어도 아이스", "Just Right", "불 꺼진 방" };
        static readonly string[] Genres = { "발라드", "R&B" };
        static readonly int[] SkillXp = { 120, 13162, 51562 };

        static string G(int i) => Agency.Grades[Math.Max(0, Math.Min(3, i))].ToString();

        public static string Build(Agency a, long now)
        {
            var j = new AiJson().Open().Put("v", Version);
            Agency_(j, a, now);
            Members(j, a);
            Music(j, a, now);
            Puzzle(j, a);
            Scout(j, a, now);
            return j.Close().ToString();
        }

        static void Agency_(AiJson j, Agency a, long now)
        {
            j.Open("agency").Put("grade", G(a.rank)).Put("money", a.money).Put("debt", a.debt)
                .Put("loanLimit", a.LoanLimit).Put("dailyBill", a.DailyBill).Put("published", a.published);
            // Same numbers as the ledger: per-minute net at the current assignment and the 24-hour runway (-1 = not within 24 h).
            var runway = a.Runway(now);
            j.Put("netPerMinute", (long)Math.Round(a.Income().Net)).Put("founding", a.Touring)
                .Put("cashRunsOutSeconds", runway.emptySeconds).Put("shortfallInSeconds", runway.blockedSeconds)
                .Put("shortfallCost", runway.blockedCost ?? "");
            string promote = a.rank == 3 ? "최고 등급"
                : a.rooms.Any(v => v < 1) || !a.Automated ? "시설 다섯 곳과 매니저 필요"
                : !a.artists.Any(x => x.Rank > a.rank) ? "다음 등급 멤버 필요"
                : a.rank > 0 && a.artists.Count < 4 ? "네 명 모두 영입 필요"
                : a.money < a.Permit ? "승급 비용 부족" : "";
            j.Open("promote").Put("next", a.rank < 3 ? G(a.rank + 1) : "").Put("cost", a.Permit).Put("block", promote).Close();
            j.List("rooms");
            for (int i = 0; i < 5; i++)
            {
                int level = a.rooms[i];
                long cost = a.RoomCost(i);
                string block = level >= 3 ? "최고 단계"
                    : level > 0 && a.rank < (level == 1 ? 1 : 3) ? (level == 1 ? "기획사 B부터" : "기획사 S부터")
                    : a.money < cost ? "개선비 부족" : "";
                j.Open().Put("name", Agency.Rooms[i]).Put("level", level).Put("upgradeCost", cost).Put("block", block).Close();
            }
            j.End().List("staff");
            for (int i = 0; i < 4; i++)
            {
                int grade = a.staff[i];
                long cost = i == 0 && grade < 0 ? 0 : Agency.StaffCost(grade);
                string block = grade >= 3 ? "최고 등급"
                    : a.artists.Count == 0 ? "첫 멤버 먼저"
                    : grade >= a.rank ? "기획사 승급 먼저"
                    : grade < 0 && i != 0 && a.rank < 1 ? "기획사 B부터"
                    : a.money < cost ? "비용 부족" : "";
                j.Open().Put("role", Agency.Staff[i]).Put("grade", grade < 0 ? "없음" : G(grade)).Put("nextCost", cost)
                    .Put("block", block).Close();
            }
            j.End().Close();
        }

        static void Members(AiJson j, Agency a)
        {
            j.List("members");
            foreach (var x in a.artists)
            {
                if (x == null || x.id < 0 || x.id > 3) continue;
                j.Open().Put("name", Agency.Names[x.id]).Put("potential", G(x.potential)).Put("grade", G(x.Rank))
                    .Put("energy", a.CurrentEnergy(x)).Put("restMinutes", (a.RestSecondsLeft(x) + 59) / 60).Put("restSeconds", a.RestSecondsLeft(x)).Put("job", Jobs[Math.Max(0, Math.Min(4, x.Room))])
                    .Put("practice", Agency.Sessions[x.session]).Put("main", Agency.Sessions[x.Main])
                    .Put("workPay30s", a.Work(x) / 2).Put("workPayPerMinute", a.Work(x)).Put("lessonCost30s", a.LessonCost(x)).Put("lessonXp30s", a.LessonXp(x))
                    .Put("intensive", x.intensive).List("sessions");
                for (int s = 0; s < 6; s++)
                {
                    int rank = x.Skill(s), cap = x.Cap(s);
                    long xp = (long)x.xp[s];
                    long toNext = rank < 3 && cap >= SkillXp[rank] ? Math.Max(0, (long)Math.Ceiling(SkillXp[rank] - x.xp[s])) : 0;
                    j.Open().Put("session", Agency.Sessions[s]).Put("rank", Agency.Skills[rank]).Put("xp", xp)
                        .Put("cap", cap).Put("toNext", toNext).Close();
                }
                j.End().Close();
            }
            j.End();
        }

        static void Music(AiJson j, Agency a, long now)
        {
            var m = a.music;
            j.Open("music").List("unlocked");
            for (int t = 1; t <= 6; t++) if (m.Available(t)) j.Item(Songs[t - 1]);
            j.End().List("genres");
            for (int style = 0; style < 2; style++)
            {
                int target = m.Target(style);
                int n = (target - 1) % 3;
                int penalty = m.Penalty(style, now, out int wait);
                j.Open().Put("genre", Genres[style]).Put("target", Songs[target - 1])
                    .Put("allUnlocked", m.Available(style * 3 + 3))
                    .Put("requiredScore", MusicState.RequiredScore[n]).Put("requiredIndex", MusicState.RequiredIndex[n])
                    .Put("penaltyPercent", penalty).Put("penaltyWaitSeconds", wait);
                Best(j, a, style, target, penalty, now);
                j.Close();
            }
            j.End().List("bonds");
            for (int x = 0; x < 4; x++)
                for (int y = x + 1; y < 4; y++)
                {
                    if (a.Find(x) == null || a.Find(y) == null) continue;
                    j.Open().Put("a", Agency.Names[x]).Put("b", Agency.Names[y]).Put("points", a.BondPoints(x, y))
                        .Put("duetBonusPercent", 10 * a.Friendship(x, y)).Close();
                }
            j.End().Put("fans", a.fans).Put("encores", a.encoreCount);
            var show = a.NextShow;
            if (show != null)
            {
                j.Open("nextShow").List("members");
                for (int i = 0; i < show.Count; i++)
                {
                    int id = show.MemberAt(i);
                    if (id >= 0 && id < 4) j.Item(Agency.Names[id]);
                }
                j.End().Put("income", show.income).Put("newFans", show.newFans).Close();
            }
            j.Close();
        }

        // Same search as the studio's recommendation (AlbumStudio.Arrange with force): ready members only,
        // highest part points, main session as the tie-break.
        static void Best(AiJson j, Agency a, int style, int target, int penalty, long now)
        {
            var best = new[] { -1, -1, -1, -1 };
            var row = new[] { -1, -1, -1, -1 };
            int bestValue = -1;
            void Search(int slot, int value)
            {
                if (slot == 4) { if (value > bestValue) { bestValue = value; Array.Copy(row, best, 4); } return; }
                foreach (var x in a.artists)
                {
                    if (x == null || x.Room == 4 || x.energy < 20 || Array.IndexOf(row, x.id, 0, slot) >= 0) continue;
                    row[slot] = x.id;
                    int part = Agency.Parts[style][slot];
                    Search(slot + 1, value + 1000 + 10 * Agency.PartPoints[Math.Min(3, x.Skill(part))] + (x.Main == part ? 1 : 0));
                }
                row[slot] = -1;
                Search(slot + 1, value);
            }
            Search(0, 0);
            int score = 0, parts = 0;
            j.Open("best").List("slots");
            for (int slot = 0; slot < 4; slot++)
            {
                int part = Agency.Parts[style][slot];
                var x = best[slot] < 0 ? null : a.artists.FirstOrDefault(y => y != null && y.id == best[slot]);
                int tier = x == null ? -1 : Math.Min(3, x.Skill(part));
                if (x != null) { score += Agency.PartPoints[tier]; parts++; }
                j.Open().Put("part", Agency.Sessions[part]).Put("member", x == null ? "" : Agency.Names[x.id])
                    .Put("rank", x == null ? "" : Agency.Skills[tier]).Close();
            }
            int producer = a.staff != null && a.staff.Length > 3 ? a.staff[3] : -1;
            int index = MusicState.Index(score, a.rank, producer, penalty);
            long cost = a.RecordCost(best);
            string block = a.rooms[3] <= 0 ? "녹음실 없음" : parts == 0 ? "멤버 없음" : a.money < cost ? "제작비 부족" : "";
            j.End().Put("parts", parts).Put("score", score).Put("index", index).Put("cost", cost)
                .Put("passes", MusicState.Qualifies(target, parts, score, index)).Put("block", block);
            // Profit and bonuses come from the studio's own quote, which only prices the selected genre.
            if (style == a.music.genre && parts > 0)
            {
                var q = a.QuoteRelease(best, now);
                j.Put("profit", q.profit).Put("duetBonusPercent", 10 * q.duet)
                    .Put("bandPercent", q.parts == 4 ? Agency.BandPercent : 0).Put("teamPercent", q.teamPercent)
                    .Put("firstBonus", q.firstBonus);
            }
            j.Close();
        }

        static void Puzzle(AiJson j, Agency a)
        {
            j.Open("puzzle");
            if (a.puzzle?.blocks != null)
                j.Put("stored", a.puzzle.blocks.Count(b => b.owner < 0))
                    .Put("capacity", Puzzles.StorageCapacity(a, Math.Max(1, a.rooms[0])));
            j.List("members");
            foreach (var x in a.artists)
            {
                if (x == null || x.id < 0 || x.id > 3) continue;
                var (filled, cells) = Puzzles.Progress(a, x);
                j.Open().Put("name", Agency.Names[x.id]).Put("filled", filled).Put("cells", cells)
                    .Put("payPerMinute", (long)Math.Round(Puzzles.Base(a, x))).Open("effects");
                string[] effects = { "보수", "경험치", "훈련비", "발매량", "운" };
                for (int i = 0; i < effects.Length; i++) j.Put(effects[i], Puzzles.Bonus(a, x, i));
                j.Close().Close();
            }
            j.End().Close();
        }

        static void Scout(AiJson j, Agency a, long now)
        {
            bool open = a.rank == 3 && a.auctionId < 0 && now >= a.nextBid;
            long closes = a.due > 0 ? a.due - now : (now / 21600 + 1) * 21600 - now;
            j.Open("scout").Put("searchFee", a.SearchFee).Put("signing", a.Signing).Put("regularTop", G(a.RegularLimit))
                .Put("premiumOpen", a.Advanced).Put("contracted", a.artists.Count)
                .Open("auction").Put("open", open)
                .Put("member", a.auctionId >= 0 && a.auctionId < 4 ? Agency.Names[a.auctionId] : "")
                .Put("minBid", Agency.StartingBid).Put("myBid", a.bid).Put("deposit", a.bid)
                .Put("closesInSeconds", Math.Max(0, closes)).Put("nextBidInSeconds", Math.Max(0, a.nextBid - now))
                .Close().Close();
        }
    }
}
#endif
