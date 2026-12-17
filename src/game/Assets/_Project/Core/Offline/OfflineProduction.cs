#if MUSIC_OFFLINE || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Unlock;
using UnityEngine;
using P = MusicTycoon.Features.Production.ProductionApi;

namespace MusicTycoon.Core.Net
{
    internal static partial class OfflineGame
    {
        internal sealed partial class Save
        {
            // Snapshot the price, deadline, target and ranks at start, just like a production row and its slots.
            public long productionId, productionStartedAt, productionEndsAt, productionCost, targetSongId;
            public P.CurrentSlot[] recordedSlots = Array.Empty<P.CurrentSlot>();
            public bool productionDone;
            public long lastReleasedId, lastCancelledId;
            public int releaseCount;
            public long bgmSongId, endingAt;
            public long[] songUnlockedAt = new long[6];
            // Three releases per genre are enough for the 30% cap. These are Unix seconds, newest first.
            public long[] recentBallad = new long[3], recentRnb = new long[3];
        }

        // Offline mirror of the two released genres and the six songs in the music master migrations.
        private static readonly string[] SongTitles = { "임시 1", "임시 2", "그대 눈에 눈이 와요", "임시 3", "임시 4", "불 꺼진 방" };
        private static readonly int[] SongScores = { 66, 78, 90 };
        private static readonly int[] SongRevenues = { 650, 900, 1050 };
        private static readonly int[] ProductionPrices = { 100, 180, 250, 320 };
        private static readonly int[] ProductionMinutes = { 3, 4, 5, 6 };
        private static readonly int[] BalladSessions = { 1, 2, 3, 4 }, RnbSessions = { 1, 5, 6, 4 };

        [Serializable] private sealed class RecordingRequest
        {
            public long genreId;
            public P.SlotRequest[] slots;
        }

        [Serializable] private sealed class BgmRequest { public long songId; }

        private static bool HasProduction => S.productionId > 0;
        private static bool ProductionReady => HasProduction && (S.productionDone || Now >= S.productionEndsAt);
        private static bool IsRecording => HasProduction && !ProductionReady;

        private static object ProductionRequest(string method, string path, string json)
        {
            if (method == "GET")
            {
                if (path == "productions/board") return ProductionBoard();
                if (path == "productions/current") return CurrentRecording()
                    ?? throw Error("NO_PRODUCTION", "진행 중인 제작이 없습니다.");
                if (path == "songs") return Showcase();
            }
            if (method == "PUT" && path == "songs/bgm")
            {
                long id = JsonUtility.FromJson<BgmRequest>(json).songId;
                if (id < 0 || id > SongTitles.Length || (id > 0 && S.songUnlockedAt[id - 1] == 0))
                    throw Error("SONG_LOCKED", "해금한 곡만 BGM으로 쓸 수 있습니다.");
                S.bgmSongId = id;
                return Showcase();
            }
            if (method == "POST" && path == "productions")
                return StartRecording(JsonUtility.FromJson<RecordingRequest>(json));

            var parts = path.Split('/');
            if (method == "POST" && parts.Length == 3 && parts[0] == "productions"
                && long.TryParse(parts[1], out long productionId) && productionId > 0)
            {
                if (parts[2] == "cancel") return CancelRecording(productionId);
                if (parts[2] == "release") return ReleaseRecording(productionId);
            }
            throw Error("PRODUCTION_NOT_FOUND", "제작 기록을 찾을 수 없습니다.");
        }

        private static string MusicGenreName(long genre) => genre == 1 ? "발라드" : "R&B";
        private static string MusicGenreCode(long genre) => genre == 1 ? "BALLAD" : "RNB";
        private static int[] GenreSessions(long genre) => genre == 1 ? BalladSessions : RnbSessions;
        private static long GenreOf(long song) => song <= 3 ? 1 : 2;
        private static int SongOrder(long song) => (int)((song - 1) % 3 + 1);
        private static string MusicKey(long song) => MusicGenreCode(GenreOf(song)).ToLowerInvariant() + "/" + SongOrder(song);
        private static string RewardKey(long song) => song == 6 ? "video/rnb/3" : null;
        private static long[] ReleaseTimes(long genre) => genre == 1 ? S.recentBallad : S.recentRnb;

        private static int ReleasePenalty(long genre, long now) =>
            10 * ReleaseTimes(genre).Count(at => at > 0 && at > now - 20 * 60);

        private static P.Scoring ProductionScoring() => new()
        {
            @base = 15, rankBonus = new[] { 0, 3, 6, 10 }, revenuePerPoint = 10,
            agencyMultiplier = (100 + (Level - 1) * 5) / 100.0
        };

        private static P.Plan RecordingPlan(int count)
        {
            bool free = !S.released && !HasProduction;
            int speedPercent = S.studio == 3 ? 60 : S.studio == 2 ? 80 : 100;
            return new P.Plan
            {
                parts = count, cost = free ? 0 : ProductionPrices[count - 1],
                seconds = free ? 10 : ProductionMinutes[count - 1] * 60 * speedPercent / 100
            };
        }

        private static P.Target SongTarget(long genre)
        {
            long id = (genre - 1) * 3 + 1;
            while (id < genre * 3 && S.songUnlockedAt[id - 1] != 0) ++id;
            int order = SongOrder(id);
            return new P.Target
            {
                songId = id, title = SongTitles[id - 1], unlockOrder = order, flagship = order == 3,
                requiredScore = SongScores[order - 1], requiredRevenue = SongRevenues[order - 1],
                allUnlocked = S.songUnlockedAt[id - 1] != 0
            };
        }

        private static P.Stem RecordingStem(long song, long session, int level) => new()
        {
            sessionId = session, soundLevel = level,
            audioKey = $"stems/{MusicKey(song)}/{SessionCodes[session - 1].ToLowerInvariant()}_{level}"
        };

        private static P.Genre RecordingGenre(long id)
        {
            var target = SongTarget(id);
            var sessions = GenreSessions(id);
            return new P.Genre
            {
                id = id, code = MusicGenreCode(id), name = MusicGenreName(id), target = target,
                sessions = sessions.Select((session, index) => new P.Session
                {
                    id = session, code = SessionCodes[session - 1], name = SessionNames[session - 1], slotOrder = index + 1
                }).ToArray(),
                stems = sessions.OrderBy(s => s).SelectMany(s => new[]
                {
                    RecordingStem(target.songId, s, 1), RecordingStem(target.songId, s, 2)
                }).ToArray(),
                streakPenaltyPercent = ReleasePenalty(id, Now)
            };
        }

        private static P.Board ProductionBoard() => new()
        {
            tutorial = !S.released && !HasProduction, hasCurrent = HasProduction, current = CurrentRecording(),
            genres = new[] { RecordingGenre(1), RecordingGenre(2) },
            artists = S.artists.Select(a => new P.Artist
            {
                id = a.id, name = a.name, potentialGrade = a.potentialGrade, status = a.status,
                skills = a.exp.Select((exp, i) => new P.Skill { sessionId = i + 1, rank = Rank(exp) }).ToArray()
            }).ToArray(),
            plans = Enumerable.Range(1, 4).Select(RecordingPlan).ToArray(), scoring = ProductionScoring()
        };

        private static P.Current CurrentRecording()
        {
            if (!HasProduction) return null;
            long song = S.targetSongId, genre = GenreOf(song);
            bool done = ProductionReady;
            return new P.Current
            {
                id = S.productionId, genreId = genre, genreName = MusicGenreName(genre), songTitle = SongTitles[song - 1],
                status = done ? "DONE" : "IN_PROGRESS", startedAt = Iso(S.productionStartedAt), endsAt = Iso(S.productionEndsAt),
                secondsLeft = done ? 0 : Left(S.productionEndsAt), cost = S.productionCost, slots = S.recordedSlots,
                stems = S.recordedSlots.Select(slot => RecordingStem(song, slot.sessionId, slot.rank >= 2 ? 2 : 1)).ToArray()
            };
        }

        private static P.Started StartRecording(RecordingRequest request)
        {
            var slots = request?.slots;
            if (slots == null || slots.Length < 1 || slots.Length > 4 || slots.Any(slot => slot == null))
                throw Error("SLOTS_INVALID", "슬롯에 아티스트를 1명 이상, 4명 이하로 넣어 주세요.");
            if (slots.Select(slot => slot.sessionId).Distinct().Count() != slots.Length)
                throw Error("SLOTS_INVALID", "같은 세션에 두 명을 넣을 수 없습니다.");
            if (slots.Select(slot => slot.artistId).Distinct().Count() != slots.Length)
                throw Error("SLOTS_INVALID", "한 아티스트는 한 세션만 맡을 수 있습니다.");
            if (request.genreId != 1 && request.genreId != 2)
                throw Error("GENRE_UNAVAILABLE", "지금 제작할 수 없는 장르입니다.");
            if (HasProduction)
                throw Error("PRODUCTION_ACTIVE", "진행 중이거나 발매를 기다리는 곡이 있습니다.");
            if (BusyBooths >= StudioCapacity(S.studio))
                throw Error("BOOTH_BUSY", "녹음 부스가 모두 사용 중입니다.");

            var sessions = GenreSessions(request.genreId);
            var recorded = new List<P.CurrentSlot>(slots.Length);
            foreach (var slot in slots)
            {
                if (!sessions.Any(id => id == slot.sessionId))
                    throw Error("SLOTS_INVALID", "이 장르에 없는 세션입니다.");
                var member = S.artists.Find(a => a.id == slot.artistId);
                if (member == null) throw Error("ARTIST_NOT_OWNED", "우리 기획사 아티스트만 넣을 수 있습니다.");
                if (member.status != "IDLE") throw Error("ARTIST_BUSY", "다른 일을 하고 있는 아티스트가 있습니다.");
                recorded.Add(new P.CurrentSlot
                {
                    sessionId = slot.sessionId, sessionName = SessionNames[slot.sessionId - 1],
                    artistId = member.id, artistName = member.name, rank = Rank(member.exp[slot.sessionId - 1])
                });
            }
            var plan = RecordingPlan(slots.Length);
            if (S.balance < plan.cost) throw Error("INSUFFICIENT_CURRENCY", "재화가 부족합니다.");

            S.productionId = NextId();
            S.targetSongId = SongTarget(request.genreId).songId;
            S.productionStartedAt = Now;
            S.productionEndsAt = S.productionStartedAt + plan.seconds;
            S.productionDone = false;
            S.productionCost = plan.cost;
            S.balance -= plan.cost;
            S.recordedSlots = recorded.OrderBy(slot => Array.IndexOf(sessions, (int)slot.sessionId)).ToArray();
            foreach (var slot in recorded)
            {
                var member = S.artists.Find(a => a.id == slot.artistId);
                member.status = "PRODUCING";
                member.until = S.productionEndsAt;
            }
            return new P.Started { productionId = S.productionId, current = CurrentRecording() };
        }

        // Due recordings release the booth, but keep artists occupied until release. Notify only once.
        private static void SettleProduction()
        {
            if (S.productionDone || !ProductionReady) return;
            S.productionDone = true;
            Notify("PRODUCTION_DONE", "곡 제작이 끝났어요.", "Production");
        }

        private static void ClearRecording(bool released)
        {
            foreach (var slot in S.recordedSlots)
            {
                var member = S.artists.Find(a => a.id == slot.artistId);
                if (released) Gain(member, slot.sessionId, 20);
                member.status = "IDLE";
                member.until = 0;
            }
            if (released) S.lastReleasedId = S.productionId;
            else S.lastCancelledId = S.productionId;
            S.productionId = S.productionStartedAt = S.productionEndsAt = S.productionCost = S.targetSongId = 0;
            S.recordedSlots = Array.Empty<P.CurrentSlot>();
            S.productionDone = false;
        }

        private static P.Cancelled CancelRecording(long id)
        {
            if (id != S.productionId && id != S.lastCancelledId && id != S.lastReleasedId)
                throw Error("PRODUCTION_NOT_FOUND", "제작 기록을 찾을 수 없습니다.");
            if (id != S.productionId || !IsRecording)
                throw Error("CANNOT_CANCEL", "끝난 제작은 취소할 수 없어요. 발매해 주세요.");
            long refund = S.productionCost / 2;
            S.balance += refund;
            ClearRecording(false);
            return new P.Cancelled { productionId = id, refund = refund, balance = S.balance };
        }

        private static P.ReleaseResult ReleaseRecording(long id)
        {
            if (id == S.lastReleasedId) throw Error("ALREADY_RELEASED", "이미 발매한 곡입니다.");
            if (id == S.lastCancelledId) throw Error("PRODUCTION_CANCELLED", "취소한 제작은 발매할 수 없어요.");
            if (id != S.productionId) throw Error("PRODUCTION_NOT_FOUND", "제작 기록을 찾을 수 없습니다.");
            if (!ProductionReady) throw Error("PRODUCTION_NOT_DONE", "아직 제작 중입니다.");
            SettleProduction();

            long now = Math.Max(Now, S.productionEndsAt);
            long song = S.targetSongId, genre = GenreOf(song);
            int order = SongOrder(song), count = S.recordedSlots.Length;
            var scoring = ProductionScoring();
            int score = scoring.Score(S.recordedSlots.Select(slot => slot.rank));
            int penalty = ReleasePenalty(genre, now);
            // Integer percentages keep the server's floor rule exact at revenue thresholds.
            long revenue = score * scoring.revenuePerPoint * (100 + (Level - 1) * 5) * (100 - penalty) / 10000;
            bool passed = count == 4 && score >= SongScores[order - 1] && revenue >= SongRevenues[order - 1];
            bool unlocked = S.songUnlockedAt[song - 1] > 0;
            var result = new P.ReleaseResult
            {
                releaseId = NextId(), productionId = id, genreName = MusicGenreName(genre),
                songTitle = SongTitles[song - 1], filledSessions = count, score = score, revenue = revenue,
                streakPenaltyPercent = penalty, balance = S.balance + revenue, requiredScore = SongScores[order - 1],
                requiredRevenue = SongRevenues[order - 1], agencyExp = score, unlockPassed = passed,
                alreadyUnlocked = passed && unlocked,
                coverKey = $"cover/{MusicGenreCode(genre).ToLowerInvariant()}/{S.releaseCount % 3 + 1}"
            };
            if (passed && !unlocked)
            {
                S.songUnlockedAt[song - 1] = now;
                result.unlockedSong = new P.UnlockedSong
                {
                    id = song, title = result.songTitle, unlockOrder = order, flagship = order == 3,
                    fullMixKey = "mix/" + MusicKey(song), rewardVideoKey = RewardKey(song)
                };
                if (S.endingAt == 0 && S.songUnlockedAt.All(at => at > 0))
                {
                    S.endingAt = now;
                    result.trueEnding = true;
                }
            }
            var times = ReleaseTimes(genre);
            times[2] = times[1];
            times[1] = times[0];
            times[0] = now;
            S.balance = result.balance;
            S.exp += score;
            ++S.releaseCount;
            S.released = true;
            if (S.tutorial != "SKIPPED") S.tutorial = "COMPLETED";
            ClearRecording(true);
            return result;
        }

        private static SongsApi.Showcase Showcase()
        {
            var songs = new SongsApi.Song[SongTitles.Length];
            for (int i = 0; i < songs.Length; ++i)
            {
                int id = i + 1, order = SongOrder(id);
                long genre = GenreOf(id), at = S.songUnlockedAt[i];
                bool unlocked = at > 0;
                songs[i] = new SongsApi.Song
                {
                    id = id, genreId = genre, genreName = MusicGenreName(genre), title = SongTitles[i],
                    unlockOrder = order, flagship = order == 3, unlocked = unlocked,
                    next = !unlocked && (order == 1 || S.songUnlockedAt[i - 1] > 0),
                    unlockedAt = unlocked ? Iso(at) : null, requiredScore = SongScores[order - 1],
                    requiredRevenue = SongRevenues[order - 1], fullMixKey = unlocked ? "mix/" + MusicKey(id) : null,
                    rewardVideoKey = unlocked ? RewardKey(id) : null
                };
            }
            return new SongsApi.Showcase
            {
                currentBgmSongId = S.bgmSongId, trueEnding = S.endingAt > 0, trueEndingAt = S.endingAt > 0 ? Iso(S.endingAt) : null,
                unlockedCount = songs.Count(s => s.unlocked), totalCount = songs.Length, songs = songs
            };
        }

        private static HubActivity ProductionActivity() => !HasProduction ? null : new HubActivity
        {
            kind = "PRODUCTION", title = MusicGenreName(GenreOf(S.targetSongId)),
            totalSeconds = S.productionEndsAt - S.productionStartedAt,
            remainingSeconds = ProductionReady ? 0 : Left(S.productionEndsAt), done = ProductionReady
        };

        // Each candidate plays at most one part. Compare both genres using an exact four-slot assignment.
        private static int BestRecordingScore(long genre)
        {
            var sessions = GenreSessions(genre);
            var scoring = ProductionScoring();
            var scores = new int[1 << sessions.Length];
            foreach (var member in S.artists)
            {
                // Descending masks prevent this artist from being counted twice.
                for (int mask = scores.Length - 1; mask >= 0; --mask)
                for (int part = 0; part < sessions.Length; ++part)
                {
                    int bit = 1 << part;
                    if ((mask & bit) != 0) continue;
                    int rank = Rank(member.exp[sessions[part] - 1]);
                    int score = scores[mask] + scoring.@base + scoring.rankBonus[rank];
                    scores[mask | bit] = Math.Max(scores[mask | bit], score);
                }
            }
            return scores.Max();
        }

        private static HubGoal ProductionGoal()
        {
            if (S.endingAt > 0) return null;
            if (HasProduction)
            {
                long id = S.targetSongId;
                return new HubGoal
                {
                    code = ProductionReady ? "RELEASE" : "RECORDING", have = S.recordedSlots.Length, need = 4,
                    genreName = MusicGenreName(GenreOf(id)), unlockOrder = S.songUnlockedAt[id - 1] > 0 ? 0 : SongOrder(id)
                };
            }
            var target = new[] { SongTarget(1), SongTarget(2) }.Where(t => !t.allUnlocked)
                .OrderBy(t => t.unlockOrder).ThenByDescending(t => BestRecordingScore(GenreOf(t.songId))).FirstOrDefault();
            if (target == null) return null;
            long genre = GenreOf(target.songId);
            int best = BestRecordingScore(genre);
            int need = Math.Max(target.requiredScore, (int)Math.Ceiling(target.requiredRevenue * 10m / (100 + (Level - 1) * 5)));
            var goal = new HubGoal { genreName = MusicGenreName(genre), unlockOrder = target.unlockOrder, have = best, need = need };
            if (need > 100 && Level < 5)
            {
                goal.code = "AGENCY_LEVEL";
                goal.have = S.exp;
                goal.need = new[] { 0, 100, 300, 600, 1000 }[Level];
            }
            else if (best < need) goal.code = "TRAIN";
            else
            {
                goal.cost = ProductionPrices[3];
                goal.code = "CHALLENGE";
                if (S.balance < goal.cost)
                {
                    goal.code = "EARN";
                    goal.have = S.balance;
                    goal.need = goal.cost;
                }
            }
            return goal;
        }
    }
}
#endif
