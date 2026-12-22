using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Auction
{
    public static class AuctionApi
    {
        private const string Path = "api/v1/auctions";

        [Serializable] public sealed class Board
        {
            public long roundId, currency, held, walletBalance, nextRoundId;
            public bool budgetRequired, studioBudgetEnabled, rollingMode, preEntryOpen;
            public Budget budget, upcomingBudget;
            public int remainingSeconds, extendCount, ownedCount, capacity, participantCount;
            public string status, nextOpen;
            public bool firstWinGuest;
            public Lot[] lots, preview;
            public Refund[] refunds;

            public bool Open => status == "OPEN";
            public int ActiveIndex => Array.FindIndex(lots, lot => lot?.status == "OPEN");
            public bool Valid => (Open || status == "CLOSED") && remainingSeconds >= 0 &&
                currency >= 0 && held >= 0 && capacity > 0 && ownedCount >= 0 &&
                !string.IsNullOrEmpty(nextOpen) && lots != null &&
                (!Open || ActiveIndex >= 0) &&
                ((lots.Length == 2 || lots.Length == 3) && roundId > 0 || !Open && lots.Length == 0) &&
                !Array.Exists(lots, l => l == null || l.id <= 0 || string.IsNullOrEmpty(l.name) ||
                    string.IsNullOrEmpty(l.session) || l.startPrice <= 0 || l.currentPrice < 0 ||
                    (l.status != "SOLD" && l.status != "UNSOLD" && (!Open || l.status != "OPEN" && l.status != "WAITING"))) &&
                (preview == null || preview.Length == 0 || (preview.Length == 2 || preview.Length == 3) &&
                    !Array.Exists(preview, l => l == null || string.IsNullOrEmpty(l.name) || l.startPrice <= 0)) &&
                refunds != null && !Array.Exists(refunds, r => r == null || r.mailId <= 0 || r.amount <= 0);

            // Keep live buttons and any unsubmitted offer intact across timer-only refreshes.
            internal bool SameContent(Board other)
            {
                if (other == null || roundId != other.roundId || status != other.status ||
                    extendCount != other.extendCount || rollingMode != other.rollingMode || preEntryOpen != other.preEntryOpen || nextRoundId != other.nextRoundId || (upcomingBudget==null)!=(other.upcomingBudget==null) || nextOpen != other.nextOpen || currency != other.currency ||
                    held != other.held || walletBalance != other.walletBalance || budgetRequired != other.budgetRequired || (budget==null)!=(other.budget==null) || capacity != other.capacity || ownedCount != other.ownedCount ||
                    participantCount != other.participantCount || firstWinGuest != other.firstWinGuest || lots.Length != other.lots.Length ||
                    !SameRefunds(other) || preview?.Length != other.preview?.Length) return false;
                for (int i = 0; i < lots.Length; i++)
                    if (lots[i].id != other.lots[i].id || lots[i].version != other.lots[i].version ||
                        lots[i].status != other.lots[i].status ||
                        lots[i].mine != other.lots[i].mine || lots[i].outbid != other.lots[i].outbid ||
                        lots[i].currentPrice != other.lots[i].currentPrice || lots[i].hasBid != other.lots[i].hasBid ||
                        lots[i].minimumBid != other.lots[i].minimumBid || lots[i].bidStep != other.lots[i].bidStep ||
                        lots[i].blockedReason != other.lots[i].blockedReason) return false;
                return true;
            }

            internal bool SameRefunds(Board other)
            {
                if (refunds.Length != other.refunds.Length) return false;
                for (int i = 0; i < refunds.Length; i++)
                    if (refunds[i].mailId != other.refunds[i].mailId) return false;
                return true;
            }
        }

        [Serializable] public sealed class Lot
        {
            public long id, artistId, startPrice, currentPrice, minimumBid, bidStep;
            public int version, rank;
            public string name, potentialGrade, session, status, blockedReason, winnerName;
            public bool mine, outbid, hasBid;
            public Skill[] skills;
            public Bidder[] bidders;
            public bool CanBid => status == "OPEN" && minimumBid > 0 && string.IsNullOrEmpty(blockedReason);
            internal long Held => mine && status == "OPEN" ? currentPrice : 0;
            internal string Specialty => session + "  ·  " + (rank == 2 ? "숙련" : "실무");
        }

        [Serializable] public sealed class Skill { public string name; public int rank; }
        [Serializable] public sealed class Bidder { public string name; public long amount; public bool mine; }

        [Serializable] public sealed class Refund
        {
            public long mailId, amount;
            public string name;
        }

        [Serializable] public sealed class Budget
        {
            public long roundId,initialAmount,availableAmount,returnedAmount;
            public bool closed;
            public string studioOwner;
        }

        [Serializable] private sealed class JoinRequest
        {
            public long roundId,amount;
        }

        [Serializable] private sealed class StudioJoinRequest
        {
            public long roundId,amount,studioBalance;
            public string studioOwner;
        }

        public static IEnumerator Join(long round,long amount,Action<Board> done,Action<ApiError> fail) =>
            ApiClient.Post(Path+"/budget",new JoinRequest{roundId=round,amount=amount},done,fail);

        public static IEnumerator JoinStudio(long round,long amount,long balance,string owner,Action<Board> done,Action<ApiError> fail) =>
            ApiClient.Post(Path+"/budget",new StudioJoinRequest{roundId=round,amount=amount,studioBalance=balance,studioOwner=owner},done,fail);

        public static IEnumerator GetBudget(long round,Action<Budget> done,Action<ApiError> fail) =>
            ApiClient.Get(Path+"/budget/"+round,done,fail);

        [Serializable] private sealed class Offer
        {
            public long roundId, lotId, amount;
            public int expectedVersion;
        }

        [Serializable] private sealed class ClaimRequest {}

        public static IEnumerator Get(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Get(Path, done, fail);

        public static IEnumerator Presence(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/presence", new ClaimRequest(), done, fail);

        public static IEnumerator Bid(long roundId, Lot lot, long amount, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/bids", new Offer
            {
                roundId = roundId, lotId = lot.id, amount = amount, expectedVersion = lot.version
            }, done, fail);

        public static IEnumerator Claim(long mailId, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post($"{Path}/refunds/{mailId}/claim", new ClaimRequest(), done, fail);
    }
}
