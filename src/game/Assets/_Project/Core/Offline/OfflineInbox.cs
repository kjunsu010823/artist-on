#if MUSIC_OFFLINE || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MusicTycoon.Features.Mail;
using MusicTycoon.Features.Notification;
using MusicTycoon.Features.Summary;

namespace MusicTycoon.Core.Net
{
    internal static partial class OfflineGame
    {
        internal sealed partial class Save
        {
            public List<NotificationApi.Entry> notices = new();
            public List<SummaryEvent> pendingNews = new();
            public List<LocalLetter> letters = new();
            public List<MailApi.Holding> inventory = new();
        }

        [Serializable] internal sealed class SummaryEvent
        {
            public long at, recording;
            public SummaryOverlay.Item row;
        }

        // Local rewards only. A fresh save has no letters, inventory or auction refunds.
        [Serializable] internal sealed class LocalLetter
        {
            public long id, currencyAmount, itemId, createdAt, expiresAt, claimedAt;
            public int itemQty;
            public string title, itemName;

            internal long Deadline => expiresAt > 0 ? expiresAt : createdAt + 30 * 86400L;
            internal bool Valid => id > 0 && currencyAmount >= 0 &&
                (itemQty == 0 ? currencyAmount > 0 : itemQty > 0 && itemId > 0 && !string.IsNullOrWhiteSpace(itemName));
            internal bool Claimable => Valid && claimedAt == 0 && Deadline > Now;
        }

        private static long Unread => S.notices.Count(n => !n.read);
        private static long Unclaimed => S.letters.Count(letter => letter.Claimable);

        private static void Notify(string type, string message, string linkTarget)
        {
            S.notices.Insert(0, new NotificationApi.Entry
            {
                notificationId = NextId(), type = type, message = message, linkTarget = linkTarget, createdAt = Iso(Now)
            });
            // Work supplies its own detailed summary. Production contributes one row, even after release.
            if (type == "PRODUCTION_DONE" && HasProduction)
                RecordWork("PRODUCTION", "제작 완료", ProductionActivity().title + " 곡 제작이 끝났어요", "Production", "발매하기");
        }

        private static void RecordWork(string kind, string label, string detail, string linkTarget, string action)
        {
            bool recording = kind == "PRODUCTION";
            S.pendingNews.Add(new SummaryEvent
            {
                at = recording ? S.productionEndsAt : Now, recording = recording ? S.productionId : 0,
                row = new SummaryOverlay.Item
                {
                    kind = kind, label = label, detail = detail, count = 1, linkTarget = linkTarget, action = action
                }
            });
        }

        private static object InboxRequest(string method, string path, string query, string json)
        {
            switch ((method, path))
            {
                case ("GET", "notifications"): return NotificationPage(query);
                case ("POST", "notifications/read-all"): return ReadNotices(0);
                case ("GET", "summary"): return ReturnSummary(InboxParameter(query, "since"));
                case ("GET", "mail"): return Mailbox(0);
                case ("POST", "mail/claim-all"): return ClaimLetters(0);
            }
            var parts = path.Split('/');
            if (method == "POST" && parts.Length == 3 && long.TryParse(parts[1], out long id) && id > 0)
            {
                if (parts[0] == "notifications" && parts[2] == "read") return ReadNotices(id);
                if (parts[0] == "mail" && parts[2] == "claim") return ClaimLetters(id);
            }
            throw Error("INVALID_REQUEST", "요청을 확인해 주세요.");
        }

        private static string InboxParameter(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return null;
            foreach (string pair in query.Split('&'))
                if (pair.StartsWith(key + "=", StringComparison.Ordinal))
                    return Uri.UnescapeDataString(pair[(key.Length + 1)..]);
            return null;
        }

        private static NotificationApi.Page NotificationPage(string query)
        {
            if (!int.TryParse(InboxParameter(query, "limit") ?? "30", out int limit) || limit < 1 || limit > 100)
                throw Error("INVALID_REQUEST", "알림은 한 번에 1~100건까지 조회할 수 있어요.");
            int start = 0;
            string cursor = InboxParameter(query, "beforeId");
            if (cursor != null)
            {
                if (!long.TryParse(cursor, out long before))
                    throw Error("INVALID_REQUEST", "알림 번호를 확인해 주세요.");
                start = S.notices.FindIndex(n => n.notificationId == before) + 1;
                if (start == 0) throw Error("NOTIFICATION_NOT_FOUND", "알림을 찾을 수 없어요.");
            }
            var entries = S.notices.Skip(start).Take(limit).ToArray();
            return new NotificationApi.Page
            {
                notifications = entries, unreadCount = Unread,
                nextBeforeId = start + entries.Length < S.notices.Count ? entries[^1].notificationId : 0
            };
        }

        private static NotificationApi.ReadResult ReadNotices(long id)
        {
            if (id != 0 && !S.notices.Exists(n => n.notificationId == id))
                throw Error("NOTIFICATION_NOT_FOUND", "알림을 찾을 수 없어요.");
            int updated = 0;
            string at = Iso(Now);
            foreach (var notice in S.notices)
            {
                if (notice.read || id != 0 && notice.notificationId != id) continue;
                notice.read = true;
                notice.readAt = at;
                ++updated;
            }
            return new NotificationApi.ReadResult { updatedCount = updated, unreadCount = Unread };
        }

        private static SummaryOverlay.Data ReturnSummary(string since)
        {
            var rows = new List<SummaryOverlay.Item>();
            long minutes = 0;
            if (DateTimeOffset.TryParse(since, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var previous))
            {
                long from = previous.ToUnixTimeSeconds();
                minutes = Math.Max(0, (Now - from) / 60);
                var recent = S.pendingNews.Where(e => e.at > from && e.at <= Now).ToList();
                foreach (var entry in recent.Where(e => e.recording > 0))
                {
                    if (entry.recording != S.productionId) entry.row.action = "녹음실";
                    rows.Add(entry.row);
                }
                var work = recent.Where(e => e.recording == 0).Reverse().ToList();
                rows.AddRange(work.Take(5).Select(e => e.row));
                if (work.Count > 5)
                    rows.Add(new SummaryOverlay.Item
                    {
                        kind = "NEWS", label = "소식", detail = $"그 밖의 소식 {work.Count - 5}건",
                        count = work.Count - 5, linkTarget = "Notification", action = "알림함"
                    });
                // Consuming a summary never marks the corresponding notifications as read.
                S.pendingNews.RemoveAll(e => e.at <= Now);
            }
            long pending = Unclaimed;
            if (pending > 0)
                rows.Add(new SummaryOverlay.Item
                {
                    kind = "MAIL", label = "우편 도착", detail = $"받지 않은 우편 {pending}건",
                    count = pending, linkTarget = "Mail", action = "받기"
                });
            int left = HasProduction ? Left(S.productionEndsAt) : 0;
            return new SummaryOverlay.Data
            {
                show = rows.Count > 0, since = since, awayMinutes = minutes, items = rows.ToArray(),
                inProgress = left > 0 ? $"진행 중: 녹음실 제작 1건 · {left / 60}:{left % 60:00} 남음" : ""
            };
        }

        private static MailApi.Board ClaimLetters(long id)
        {
            IEnumerable<LocalLetter> pending;
            if (id == 0) pending = S.letters.Where(m => m.Claimable);
            else
            {
                var mail = S.letters.Find(m => m.id == id && m.Valid)
                    ?? throw Error("MAIL_NOT_FOUND", "우편을 찾을 수 없어요.");
                if (mail.claimedAt != 0) throw Error("MAIL_CLAIMED", "이미 받은 우편이에요.");
                if (mail.Deadline <= Now) throw Error("MAIL_EXPIRED", "수령 기한이 지난 우편이에요.");
                pending = new[] { mail };
            }
            int count = 0;
            foreach (var letter in pending)
            {
                // OfflineGame.Call rolls the whole batch back on failure before committing to disk.
                if (letter.currencyAmount > long.MaxValue - S.balance) throw Overflow();
                if (letter.itemQty > 0)
                {
                    var holding = S.inventory.Find(i => i.itemId == letter.itemId);
                    if (holding == null)
                    {
                        holding = new MailApi.Holding { itemId = letter.itemId, name = letter.itemName };
                        S.inventory.Add(holding);
                    }
                    if (letter.itemQty > int.MaxValue - holding.quantity) throw Overflow();
                    holding.quantity += letter.itemQty;
                }
                S.balance += letter.currencyAmount;
                letter.claimedAt = Now;
                ++count;
            }
            return Mailbox(count);

            static Exception Overflow() => Error("MAIL_OVERFLOW", "재화 또는 아이템 보유 한도를 초과해 받을 수 없어요.");
        }

        private static MailApi.Board Mailbox(int claimed)
        {
            var visible = S.letters.Where(m => m.Valid && m.Deadline > Now);
            var active = visible.Where(m => m.claimedAt == 0).OrderByDescending(m => m.createdAt).ThenByDescending(m => m.id);
            var history = visible.Where(m => m.claimedAt > 0).OrderByDescending(m => m.claimedAt).ThenByDescending(m => m.id).Take(30);
            return new MailApi.Board
            {
                currency = S.balance, unclaimedCount = Unclaimed, claimedCount = claimed,
                inventory = S.inventory.Where(i => i.quantity > 0).OrderBy(i => i.itemId).ToArray(),
                mails = active.Concat(history).Select(m => new MailApi.Letter
                {
                    mailId = m.id, type = "REWARD", title = string.IsNullOrWhiteSpace(m.title) ? "보상" : m.title,
                    currencyAmount = m.currencyAmount, itemId = m.itemId, itemName = m.itemName, itemQty = m.itemQty,
                    createdAt = MailDate(m.createdAt), expiresAt = MailDate(m.Deadline),
                    remainingSeconds = m.Deadline - Now, claimed = m.claimedAt > 0
                }).ToArray()
            };

            static string MailDate(long timestamp) => DateTimeOffset.FromUnixTimeSeconds(timestamp)
                .ToOffset(TimeSpan.FromHours(9)).ToString("MM.dd HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
#endif
