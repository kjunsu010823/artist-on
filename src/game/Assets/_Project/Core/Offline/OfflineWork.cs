#if MUSIC_OFFLINE || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using MusicTycoon.Features.Facilities;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Training;
using UnityEngine;

namespace MusicTycoon.Core.Net
{
    internal static partial class OfflineGame
    {
        internal sealed partial class Save
        {
            public List<Work> work = new();
            public List<TrainingApi.Result> recentTraining = new();
            public List<GigApi.Result> recentGigs = new();
        }

        // Freeze rewards at assignment, even when the player closes the app or upgrades another room.
        [Serializable] internal sealed class Work
        {
            public long id, artistId, gigId, sessionId, until, pay;
            public int duration, gain, agencyExp;
            public string title;
            public bool usesBooth;
            public bool Training => gigId == 0;
        }

        [Serializable] private sealed class WorkOrder
        {
            public long artistId, sessionId, gigId, expectedCost, expectedPay;
            public int expectedMinutes, expectedLevel;
            public string type;
        }

        // V20261213_2010 / V20261213_2110, in the same order as /api/v1/gigs.
        private const int TrainingCost = 50, TrainingSeconds = 300, GigAgencyExp = 10;
        private static int TrainingGain => 80 + 20 * (S.practice - 1);
        private static int TrainingSeats => S.practice + 1;
        private static int BusyBooths => (IsRecording ? 1 : 0) + S.work.Count(w => w.usesBooth);

        private static object WorkRequest(string method, string path, string json)
        {
            if (method == "POST")
            {
                var order = JsonUtility.FromJson<WorkOrder>(json);
                switch (path)
                {
                    case "trainings": StartTraining(order); break;
                    case "gigs": StartGig(order); break;
                    case "facilities/upgrade": ImproveFacility(order); return FacilitiesBoard();
                    default: throw Error("INVALID_REQUEST", "요청을 확인해 주세요.");
                }
            }
            return path switch
            {
                "trainings" => TrainingBoard(),
                "gigs" => GigBoard(),
                "facilities" => FacilitiesBoard(),
                _ => throw Error("INVALID_REQUEST", "요청을 확인해 주세요.")
            };
        }

        private static Member Worker(long id) => S.artists.Find(a => a.id == id)
            ?? throw Error("ARTIST_NOT_OWNED", "우리 기획사 아티스트를 선택해 주세요.");

        private static void Assign(Member artist, Work job)
        {
            job.id = NextId();
            job.artistId = artist.id;
            job.until = artist.until = Now + job.duration;
            artist.status = job.Training ? "TRAINING" : "ON_GIG";
            S.work.Add(job);
            S.work.Sort((a, b) => a.until == b.until ? a.id.CompareTo(b.id) : a.until.CompareTo(b.until));
        }

        private static IEnumerable<HubActivity> WorkActivities() => S.work.Select(job => new HubActivity
        {
            artistName = Worker(job.artistId).name, title = job.title, kind = job.Training ? "TRAINING" : "GIG",
            totalSeconds = job.duration, remainingSeconds = Left(job.until)
        });

        private static int WorkThreshold(int rank) => rank < 3 ? RankExp[rank + 1] : 0;
        private static bool TrainingCapped(Member artist, int i) =>
            artist.exp[i] >= (artist.limits[i] < 3 ? WorkThreshold(artist.limits[i]) - 1 : int.MaxValue);

        private static void StartTraining(WorkOrder order)
        {
            if (order.expectedCost != TrainingCost)
                throw Error("TRAINING_PRICE_CHANGED", "훈련 비용이 바뀌었어요. 다시 확인해 주세요.");
            var member = Worker(order.artistId);
            if (order.sessionId < 1 || order.sessionId > SessionNames.Length)
                throw Error("TRAINING_SESSION_INVALID", "훈련할 세션을 다시 선택해 주세요.");
            int skill = (int)order.sessionId - 1;
            if (TrainingCapped(member, skill))
                throw Error("TRAINING_CAPPED", "이 세션은 더 이상 경험치가 오르지 않아요.");
            if (member.status != "IDLE") throw Error("ARTIST_BUSY", "다른 일을 하고 있는 아티스트예요.");
            if (S.work.Count(w => w.Training) >= TrainingSeats)
                throw Error("TRAINING_FULL", "연습실 좌석이 가득 찼어요.");
            if (S.balance < TrainingCost) throw Error("INSUFFICIENT_CURRENCY", "재화가 부족합니다.");
            S.balance -= TrainingCost;
            Assign(member, new Work
            {
                sessionId = order.sessionId, title = SessionNames[skill], duration = TrainingSeconds, gain = TrainingGain
            });
        }

        private static TrainingApi.Board TrainingBoard() => new()
        {
            balance = S.balance, cost = TrainingCost, durationSeconds = TrainingSeconds, expGain = TrainingGain,
            practiceLevel = S.practice, seatCapacity = TrainingSeats,
            artists = S.artists.Select(a => new TrainingApi.Artist
            {
                id = a.id, name = a.name, status = a.status, potentialGrade = a.potentialGrade,
                remainingSeconds = Left(a.until),
                skills = SessionNames.Select((name, i) => new TrainingApi.Skill
                {
                    id = i + 1, name = name, exp = a.exp[i], rank = Rank(a.exp[i]),
                    nextRankExp = WorkThreshold(Rank(a.exp[i])), capped = TrainingCapped(a, i)
                }).ToArray()
            }).ToArray(),
            active = S.work.Where(w => w.Training).Select(w => new TrainingApi.Active
            {
                id = w.id, artistId = w.artistId, artistName = Worker(w.artistId).name, sessionName = w.title,
                remainingSeconds = Left(w.until), expGain = w.gain
            }).ToArray(),
            recent = S.recentTraining.ToArray()
        };

        private static IEnumerable<GigApi.Gig> GigOffers()
        {
            yield return new GigApi.Gig { id = 1, name = "알바", kind = "PART_TIME", minutes = 10, pay = 80, sessionName = "" };
            for (int i = 0; i < SessionNames.Length; i++)
            {
                GigApi.Gig Offer(string title, int rank, int minutes, long pay, int gain, bool booth) => new()
                {
                    id = 2 + 3 * i + rank, sessionId = i + 1, sessionName = SessionNames[i],
                    name = SessionNames[i] + " " + title, kind = booth ? "DELIVERY" : "EVENT",
                    requiredRank = rank, minutes = minutes, pay = pay, expGain = gain, usesBooth = booth
                };
                yield return Offer("파트 납품", 0, 15, 150, 30, true);
                yield return Offer("행사 대타", 1, 20, 260, 30, false);
                yield return Offer("상위 납품", 2, 25, 480, 60, true);
            }
        }

        private static void StartGig(WorkOrder order)
        {
            var offer = GigOffers().FirstOrDefault(g => g.id == order.gigId)
                ?? throw Error("GIG_INVALID", "일감을 다시 선택해 주세요.");
            if (offer.pay != order.expectedPay || offer.minutes != order.expectedMinutes)
                throw Error("GIG_CHANGED", "일감의 보수나 시간이 바뀌었어요. 다시 확인해 주세요.");
            var member = Worker(order.artistId);
            if (member.status != "IDLE") throw Error("ARTIST_BUSY", "다른 일을 하고 있는 아티스트예요.");
            if (offer.sessionId != 0 && Rank(member.exp[offer.sessionId - 1]) < offer.requiredRank)
                throw Error("GIG_RANK_REQUIRED", offer.sessionName + " 랭크가 부족해요.");
            if (offer.usesBooth && BusyBooths >= StudioCapacity(S.studio))
                throw Error("BOOTH_BUSY", "녹음 부스가 모두 사용 중이에요. 제작이나 납품이 끝나면 다시 시도해 주세요.");
            Assign(member, new Work
            {
                gigId = offer.id, sessionId = offer.sessionId, title = offer.name, pay = offer.pay,
                agencyExp = GigAgencyExp, gain = offer.expGain, duration = offer.minutes * 60, usesBooth = offer.usesBooth
            });
        }

        private static GigApi.Board GigBoard() => new()
        {
            balance = S.balance, boothCapacity = StudioCapacity(S.studio), occupiedBooths = BusyBooths,
            agencyExp = GigAgencyExp, gigs = GigOffers().ToArray(),
            artists = S.artists.Select(a => new GigApi.Artist
            {
                id = a.id, name = a.name, status = a.status, potentialGrade = a.potentialGrade,
                remainingSeconds = Left(a.until),
                skills = SessionNames.Select((name, i) => new GigApi.Skill
                {
                    id = i + 1, name = name, exp = a.exp[i], rank = Rank(a.exp[i]),
                    nextRankExp = WorkThreshold(Rank(a.exp[i]))
                }).ToArray()
            }).ToArray(),
            active = S.work.Where(w => !w.Training).Select(w => new GigApi.Active
            {
                id = w.id, artistId = w.artistId, gigId = w.gigId, artistName = Worker(w.artistId).name,
                gigName = w.title, remainingSeconds = Left(w.until), pay = w.pay, usesBooth = w.usesBooth, agencyExp = w.agencyExp
            }).ToArray(),
            recent = S.recentGigs.ToArray()
        };

        // Process the earliest completion first. Removing it and its payout are saved together.
        private static void SettleWork()
        {
            while (S.work.Count > 0 && S.work[0].until <= Now)
            {
                var job = S.work[0];
                var member = Worker(job.artistId);
                int index = (int)job.sessionId - 1;
                int before = index >= 0 ? member.exp[index] : 0;
                if (index >= 0) Gain(member, job.sessionId, job.gain);
                int after = index >= 0 ? member.exp[index] : 0;
                int from = Rank(before), to = Rank(after);
                bool canGrow = index >= 0 && to > from && to < member.limits[index];
                if (job.Training)
                {
                    S.recentTraining.Insert(0, new TrainingApi.Result
                    {
                        id = job.id, artistName = member.name, sessionName = job.title,
                        beforeExp = before, afterExp = after, beforeRank = from, afterRank = to, nextRankPossible = canGrow
                    });
                    if (S.recentTraining.Count > 4) S.recentTraining.RemoveAt(4);
                    Notify("TRAINING_DONE", "아티스트 훈련이 끝났어요.", "Training");
                    RecordWork("NEWS", "훈련 완료", $"{member.name} · {job.title} 경험치 +{after - before}", "Training", "보기");
                }
                else
                {
                    S.balance += job.pay;
                    S.exp += job.agencyExp;
                    S.recentGigs.Insert(0, new GigApi.Result
                    {
                        id = job.id, artistName = member.name, gigName = job.title, pay = job.pay, expGain = after - before,
                        beforeRank = from, afterRank = to, agencyExp = job.agencyExp
                    });
                    if (S.recentGigs.Count > 6) S.recentGigs.RemoveAt(6);
                    string summary = $"{member.name} · {job.title} · 보수 +{job.pay}";
                    Notify("GIG_DONE", summary, "Gig");
                    RecordWork("NEWS", "일감 완료", summary, "Gig", "보기");
                }
                if (to > from)
                {
                    string outlook = canGrow ? "다음 랭크에도 도전할 수 있어요." : "이 세션의 마지막 랭크에 도달했어요.";
                    string summary = $"{member.name} · {SessionNames[index]} 랭크가 올랐어요. {outlook}";
                    string target = job.Training ? "Training" : "Gig";
                    Notify("RANK_UP", summary, target);
                    RecordWork("NEWS", "랭크 승급", summary, target, "보기");
                }
                member.status = "IDLE";
                member.until = 0;
                S.work.RemoveAt(0);
            }
        }

        private static int StudioCapacity(int level) => level == 3 ? 2 : 1;

        private static FacilitiesApi.Facility FacilityCard(string type, int level)
        {
            FacilitiesApi.Effect Effect(int step) => type switch
            {
                "OFFICE" => new() { capacity = step == 3 ? 6 : step + 2, multiplier = 1f },
                "PRACTICE" => new() { capacity = step + 1, multiplier = 1f + .25f * (step - 1) },
                _ => new() { capacity = StudioCapacity(step), multiplier = 1f - .2f * (step - 1) }
            };
            return new FacilitiesApi.Facility
            {
                type = type, level = level, maxLevel = 3,
                current = Effect(level), next = level == 3 ? null : Effect(level + 1),
                requiredLevel = level == 3 ? 0 : level + (type == "OFFICE" ? 1 : 2),
                cost = level == 3 ? 0 : type switch
                {
                    "OFFICE" => level == 1 ? 600 : 1800,
                    "PRACTICE" => level == 1 ? 900 : 2200,
                    _ => level == 1 ? 1000 : 2500
                },
                trainingBlocked = type == "PRACTICE" && S.work.Any(w => w.Training)
            };
        }

        private static FacilitiesApi.Board FacilitiesBoard() => new()
        {
            balance = S.balance, agencyLevel = Level,
            facilities = new[] { FacilityCard("OFFICE", S.office), FacilityCard("PRACTICE", S.practice), FacilityCard("STUDIO", S.studio) }
        };

        private static void ImproveFacility(WorkOrder order)
        {
            var card = Array.Find(FacilitiesBoard().facilities, f => f.type == order.type)
                ?? throw Error("INVALID_REQUEST", "시설을 다시 선택해 주세요.");
            if (card.level != order.expectedLevel)
                throw Error("FACILITY_LEVEL_CHANGED", "시설 단계가 바뀌었어요. 다시 확인해 주세요.");
            if (card.Maxed) throw Error("FACILITY_MAX_LEVEL", "이미 최고 단계예요.");
            if (card.cost != order.expectedCost)
                throw Error("FACILITY_PRICE_CHANGED", "개선 비용이 바뀌었어요. 다시 확인해 주세요.");
            if (card.trainingBlocked)
                throw Error("TRAINING_IN_PROGRESS", "모든 훈련이 끝나면 연습실을 개선할 수 있어요.");
            if (Level < card.requiredLevel)
                throw Error("FACILITY_LEVEL_REQUIRED", $"기획사 Lv.{card.requiredLevel}부터 개선할 수 있어요.");
            if (S.balance < card.cost) throw Error("INSUFFICIENT_CURRENCY", "재화가 부족합니다.");
            S.balance -= card.cost;
            switch (card.type)
            {
                case "OFFICE": S.office++; break;
                case "PRACTICE": S.practice++; break;
                case "STUDIO": S.studio++; break;
            }
        }
    }
}
#endif
