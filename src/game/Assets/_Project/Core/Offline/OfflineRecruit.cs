#if MUSIC_OFFLINE || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using MusicTycoon.Features.Hub;
using First = MusicTycoon.Features.Recruit.FirstRecruitApi;
using Paid = MusicTycoon.Features.Recruit.PaidRecruitApi;

namespace MusicTycoon.Core.Net
{
    internal static partial class OfflineGame
    {
        internal sealed partial class Save
        {
            public long firstArtistId, recruitExpires;
            public int selectedRoll;
            public First.Roll[] firstRolls = Array.Empty<First.Roll>();
            public RecruitCard[] recruitCards = Array.Empty<RecruitCard>();
        }

        [Serializable] internal sealed class RecruitCard
        {
            public Member member;
            public int signedCost;
        }

        [Serializable] private sealed class RecruitInput
        {
            public int expectedRollCount, rollNumber, expectedCost;
            public long boardId, candidateId;
        }

        private const int RefreshPrice = 50, RecruitLifetime = 30 * 60;
        private static readonly Random RecruitRandom = new();
        private static readonly int[] CPrices = { 250, 300, 350, 400, 400 };
        private static readonly int[] BPrices = { 450, 500, 550, 600, 600 };

        private static object RecruitRequest(string method, string path, string json)
        {
            if (method != "POST") throw Error("INVALID_REQUEST", "영입 요청을 확인해 주세요.");
            var input = string.IsNullOrEmpty(json) ? new RecruitInput() : UnityEngine.JsonUtility.FromJson<RecruitInput>(json);
            switch (path)
            {
                case "artists/first-recruit/open":
                case "artists/first-recruit/reroll":
                case "artists/first-recruit/confirm":
                    return FirstOffer(path, input);
                case "artists/recruit/open":
                case "artists/recruit/refresh":
                case "artists/recruit/confirm":
                    return PaidOffer(path, input);
                default:
                    throw Error("INVALID_REQUEST", "영입 요청을 확인해 주세요.");
            }
        }

        private static First.Skill[] RecruitSkills(int[] exp) =>
            exp.Select((value, i) => new First.Skill
            {
                code = SessionCodes[i], name = SessionNames[i], exp = value, rank = Rank(value)
            }).ToArray();

        private static First.Roll RollHaram(int number)
        {
            // D-33. Four distinct separators give every split of the non-vocal budget equal odds.
            int vocal = RankExp[1], last = 210 - vocal + 5;
            var cuts = new SortedSet<int>();
            while (cuts.Count < 4) cuts.Add(RecruitRandom.Next(1, last));
            cuts.Add(last);
            int[] exp = new int[6];
            exp[0] = vocal;
            int previous = 0, index = 1;
            foreach (int cut in cuts)
            {
                exp[index++] = cut - previous - 1;
                previous = cut;
            }
            return new First.Roll { rollNumber = number, skills = RecruitSkills(exp) };
        }

        private static First.Result FirstOffer(string path, RecruitInput input)
        {
            bool open = path == "artists/first-recruit/open";
            if (S.selectedRoll == 0 && (S.artists.Count > 0 || S.released))
            {
                if (!open) throw Error("FIRST_RECRUIT_INELIGIBLE", "이미 아티스트를 보유한 기획사예요.");
                return new First.Result { status = "INELIGIBLE", rolls = Array.Empty<First.Roll>() };
            }
            if (S.firstArtistId == 0)
            {
                if (!open) throw Error("FIRST_RECRUIT_NOT_OPEN", "첫 영입 화면을 먼저 열어 주세요.");
                S.firstArtistId = NextId();
                S.firstRolls = new[] { RollHaram(1) };
            }
            if (!open && S.selectedRoll != 0)
            {
                if (path != "artists/first-recruit/confirm" || input.rollNumber != S.selectedRoll)
                    throw Error("ALREADY_RECRUITED", "첫 아티스트 영입을 이미 완료했어요.");
            }
            else if (path == "artists/first-recruit/reroll")
            {
                int count = S.firstRolls.Length;
                if (input.expectedRollCount != count)
                    throw Error("STALE_ROLL_COUNT", "결과가 바뀌었어요. 지금까지 나온 결과를 다시 확인해 주세요.");
                if (count >= 4) throw Error("REROLL_LIMIT", "다시 굴릴 기회를 모두 사용했어요.");
                S.firstRolls = S.firstRolls.Append(RollHaram(count + 1)).ToArray();
            }
            else if (path == "artists/first-recruit/confirm")
            {
                var chosen = Array.Find(S.firstRolls, r => r.rollNumber == input.rollNumber);
                if (chosen == null) throw Error("INVALID_ROLL", "이미 나온 결과 중 하나를 골라 주세요.");
                // Training changes the artist, never the original roll snapshots.
                S.artists.Add(new Member
                {
                    id = S.firstArtistId, name = "하람", potentialGrade = "A", status = "IDLE",
                    exp = chosen.skills.Select(s => s.exp).ToArray(), limits = new[] { 3, 2, 1, 2, 3, 1 }
                });
                S.selectedRoll = chosen.rollNumber;
            }
            return new First.Result
            {
                artistId = S.firstArtistId, name = "하람", potentialGrade = "A", rolls = S.firstRolls,
                selectedRollNumber = S.selectedRoll, status = S.selectedRoll == 0 ? "AVAILABLE" : "RECRUITED",
                remainingRerolls = S.selectedRoll == 0 ? 4 - S.firstRolls.Length : 0
            };
        }

        private static void ShuffleOffers<T>(T[] items)
        {
            for (int i = items.Length - 1; i > 0; --i)
            {
                int j = RecruitRandom.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private static void ReplaceOffers()
        {
            var excluded = new HashSet<string>(S.artists.Select(a => a.name));
            foreach (var card in S.recruitCards) excluded.Add(card.member.name);
            // Index order follows the session master: vocal, piano, strings, drum, synth pad, bass.
            var featured = new[] { ("세이지", 1), ("플럼", 3), ("네이비", 2) };
            var reserves = new[]
            {
                ("루미", 4), ("모리", 5), ("라온", 0), ("소율", 1), ("하진", 3),
                ("유리", 2), ("다온", 4), ("주원", 5), ("겨울", 0), ("이솔", 1),
                ("여름", 3), ("은재", 2), ("지안", 4), ("수현", 5), ("연우", 0)
            };
            ShuffleOffers(reserves);
            int highSlot = Level >= 2 ? RecruitRandom.Next(3) : -1;
            S.recruitCards = featured.Concat(reserves).Where(p => !excluded.Contains(p.Item1)).Take(3)
                .Select((profile, slot) =>
                {
                    var (name, main) = profile;
                    bool higher = slot == highSlot;
                    var member = new Member
                    {
                        id = NextId(), name = name, potentialGrade = higher ? "B" : "C", status = "IDLE",
                        exp = new int[6], limits = new[] { 1, 1, 1, 1, 1, 1 }
                    };
                    member.exp[main] = higher ? 120 : 60;
                    member.limits[main] = higher ? 3 : 2;
                    if (higher)
                    {
                        int[] secondary = Enumerable.Range(0, 6).Where(i => i != main).ToArray();
                        ShuffleOffers(secondary);
                        member.limits[secondary[0]] = member.limits[secondary[1]] = 2;
                    }
                    return new RecruitCard { member = member };
                }).ToArray();
            S.recruitExpires = Now + RecruitLifetime;
        }

        private static int ContractPrice(RecruitCard card)
        {
            if (card.signedCost > 0) return card.signedCost;
            var prices = card.member.potentialGrade == "B" ? BPrices : CPrices;
            return prices[Math.Max(0, Math.Min(S.artists.Count - 1, prices.Length - 1))];
        }

        private static int RecruitLevel(RecruitCard card) => card.member.potentialGrade == "B" ? 2 : 1;

        private static HubRecruitCandidate[] RecruitPreview()
        {
            if (S.recruitExpires <= Now) return Array.Empty<HubRecruitCandidate>();
            return S.recruitCards.Where(c => c.signedCost == 0).Select(c => new HubRecruitCandidate
            {
                id = c.member.id, name = c.member.name, requiredLevel = RecruitLevel(c), cost = ContractPrice(c)
            }).ToArray();
        }

        private static Paid.Board PaidOffer(string path, RecruitInput input)
        {
            if (S.artists.Count == 0) throw Error("FIRST_RECRUIT_REQUIRED", "하람을 먼저 무료로 영입해 주세요.");
            if (S.recruitCards.Length == 0 || S.recruitExpires <= Now)
            {
                if (path != "artists/recruit/open") throw OffersChanged();
                ReplaceOffers();
            }
            if (path == "artists/recruit/refresh")
            {
                if (input.boardId != S.recruitCards[0].member.id) throw OffersChanged();
                RequireSeat();
                VerifyPayment(RefreshPrice, input.expectedCost);
                ReplaceOffers();
                S.balance -= RefreshPrice;
            }
            else if (path == "artists/recruit/confirm")
            {
                var card = Array.Find(S.recruitCards, c => c.member.id == input.candidateId);
                if (card == null) throw OffersChanged();
                int price = ContractPrice(card);
                // Retrying an already signed contract must not require another seat or another debit.
                if (card.signedCost > 0)
                {
                    if (price != input.expectedCost) throw PriceChanged();
                }
                else
                {
                    RequireSeat();
                    if (Level < RecruitLevel(card)) throw Error("RECRUIT_LEVEL_REQUIRED", "기획사 레벨이 부족해요.");
                    if (S.artists.Any(a => a.name == card.member.name)) throw OffersChanged();
                    VerifyPayment(price, input.expectedCost);
                    S.balance -= price;
                    card.signedCost = price;
                    S.artists.Add(card.member);
                }
            }

            return new Paid.Board
            {
                boardId = S.recruitCards[0].member.id, remainingSeconds = Left(S.recruitExpires),
                refreshCost = RefreshPrice, balance = S.balance, agencyLevel = Level,
                ownedCount = S.artists.Count, capacity = Capacity, maxCapacity = 6, reserved = 0,
                roster = S.artists.OrderBy(a => a.id).Select(a => new Paid.Artist
                    { artistId = a.id, name = a.name, potentialGrade = a.potentialGrade }).ToArray(),
                items = S.recruitCards.Select(c =>
                {
                    // After a reload the signed card and the trained roster entry deserialize separately.
                    var artist = S.artists.Find(a => a.id == c.member.id) ?? c.member;
                    return new Paid.Candidate
                    {
                        id = artist.id, artistId = artist.id, name = artist.name, potentialGrade = artist.potentialGrade,
                        requiredLevel = RecruitLevel(c), cost = ContractPrice(c), recruited = c.signedCost > 0,
                        skills = RecruitSkills(artist.exp)
                    };
                }).ToArray()
            };

            static Exception OffersChanged() => Error("RECRUIT_BOARD_CHANGED", "후보 목록이 바뀌었어요. 다시 확인해 주세요.");
            static Exception PriceChanged() => Error("RECRUIT_PRICE_CHANGED", "금액이 바뀌었어요. 새 금액을 확인해 주세요.");
            static void RequireSeat()
            {
                if (S.artists.Count >= Capacity) throw Error("RECRUIT_CAPACITY_FULL", "기획실 정원이 가득 찼어요.");
            }
            static void VerifyPayment(int price, int expectedCost)
            {
                if (price != expectedCost) throw PriceChanged();
                if (S.balance < price) throw Error("INSUFFICIENT_CURRENCY", "재화가 부족합니다.");
            }
        }
    }
}
#endif
