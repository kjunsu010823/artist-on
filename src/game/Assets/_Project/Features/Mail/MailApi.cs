using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Mail
{
    public static class MailApi
    {
        private const string Path = "api/v1/mail";

        [Serializable] public sealed class Board
        {
            public long currency, unclaimedCount;
            public int claimedCount;
            public Letter[] mails;
            public Holding[] inventory;

            public bool Valid => currency >= 0 && unclaimedCount >= 0 && claimedCount >= 0 &&
                mails != null && inventory != null &&
                !Array.Exists(mails, m => m == null || m.mailId <= 0 || string.IsNullOrEmpty(m.title) ||
                    m.currencyAmount < 0 || m.itemQty < 0 || m.itemQty > 0 && (m.itemId <= 0 || string.IsNullOrEmpty(m.itemName)) ||
                    m.remainingSeconds < -1 || string.IsNullOrEmpty(m.createdAt)) &&
                !Array.Exists(inventory, i => i == null || i.itemId <= 0 || string.IsNullOrEmpty(i.name) || i.quantity < 0);
        }

        [Serializable] public sealed class Letter
        {
            public long mailId, currencyAmount, itemId, remainingSeconds;
            public int itemQty;
            public string type, title, itemName, createdAt, expiresAt;
            public bool claimed;
            public RankingTitle rankingTitle;
        }

        [Serializable] public sealed class RankingTitle
        {
            public string code,name,startsAt,expiresAt,rankingWeek;
            public int rank;
        }

        [Serializable] public sealed class Holding
        {
            public long itemId;
            public string name;
            public int quantity;
        }

        [Serializable] private sealed class ClaimRequest {}

        public static IEnumerator Get(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Get(Path, done, fail);

        public static IEnumerator Claim(long mailId, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post($"{Path}/{mailId}/claim", new ClaimRequest(), done, fail);

        public static IEnumerator ClaimAll(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/claim-all", new ClaimRequest(), done, fail);

        public static IEnumerator ArchiveClaimed(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/archive-claimed", new ClaimRequest(), done, fail);
    }
}
