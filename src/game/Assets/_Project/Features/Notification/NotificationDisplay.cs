using System;
using System.Globalization;
using static MusicTycoon.Features.Notification.NotificationApi;

namespace MusicTycoon.Features.Notification
{
    internal static class NotificationDisplay
    {
        // Keep navigation restricted to the registered destinations for FR-018.
        internal static string Target(Entry item) => item.linkTarget switch
        {
            "Production" or "Training" or "Gig" or "Auction" => item.linkTarget,
            _ => null
        };

        internal static string Title(Entry item) => item.type switch
        {
            "PRODUCTION_DONE" => "녹음실",
            "TRAINING_DONE" => "연습실",
            "GIG_DONE" => "일감",
            "RANK_UP" => "승급",
            _ => Target(item) == "Auction" ? "경매" : "알림"
        };

        internal static string ActionText(Entry item) =>
            Target(item) == null ? item.read ? "읽음" : "확인" :
            item.type == "AUCTION_OUTBID" ? "다시 입찰" : "이동";

        internal static string TimeLabel(string createdAt)
        {
            if (!DateTimeOffset.TryParse(createdAt, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var instant)) return "";
            DateTime local = instant.LocalDateTime;
            DateTime now = DateTime.Now;
            if (local > now.AddMinutes(-1) && local <= now) return "방금";
            if (local.Date == now.Date) return local.ToString("HH:mm");
            if (local.Date == now.Date.AddDays(-1)) return "어제";
            return local.ToString("MM.dd");
        }
    }
}
