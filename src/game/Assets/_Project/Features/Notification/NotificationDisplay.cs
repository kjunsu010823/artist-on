using System;
using System.Globalization;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Notification.NotificationApi;

namespace MusicTycoon.Features.Notification
{
    internal static class NotificationDisplay
    {
        // Only routes issued by FR-018 are valid. Never use an arbitrary server string as a route.
        internal static string Target(Entry item) => item.linkTarget switch
        {
            "Production" or "Training" or "Gig" or "Auction" => item.linkTarget,
            _ => null
        };

        internal static string ActionText(Entry item) => Target(item) switch
        {
            "Production" => item.type == "PRODUCTION_DONE" ? "발매하러" : "녹음실",
            "Training" => "연습실",
            "Gig" => "일감 보기",
            "Auction" => item.type == "AUCTION_OUTBID" ? "다시 입찰" : "경매 보기",
            _ => "알림 보기"
        };

        // Keep names, amounts and other details from the server. Generic notices have no song or artist metadata.
        internal static (string title, string detail) Copy(Entry item)
        {
            var message = item.message.Trim();
            if (item.type == "GIG_DONE")
            {
                int reward = message.LastIndexOf(" · 보수 ", StringComparison.Ordinal);
                if (reward > 0) return (message[..reward] + " 완료", message[(reward + 3)..]);
            }
            if (item.type == "RANK_UP")
            {
                int end = message.IndexOf("랭크가 올랐어요", StringComparison.Ordinal);
                if (end >= 0) return (message[..(end + "랭크가 올랐어요".Length)],
                    Target(item) == null ? "세션 승급" : "세션 승급 · 실력 확인하기");
            }
            if (message == "곡 제작이 끝났어요.") return ("녹음이 끝났어요", "녹음실 · 곡 확인하기");
            if (message == "아티스트 훈련이 끝났어요.") return ("훈련이 끝났어요", "연습실 · 훈련 결과 보기");
            int split = message.IndexOf(". ", StringComparison.Ordinal);
            if (split > 0) return (message[..split], message[(split + 2)..]);
            return (message.TrimEnd('.'), Target(item) == null ? (item.read ? "읽음" : "눌러서 읽기") : ActionText(item));
        }

        internal static RectTransform Badge(Transform parent, Entry item)
        {
            var (key, color) = item.type switch
            {
                "PRODUCTION_DONE" => ("mic", 0x684233),
                "TRAINING_DONE" => ("train", 0x49582B),
                "RANK_UP" => ("chart", 0x50592D),
                "GIG_DONE" => ("briefcase", 0x414B73),
                _ when Target(item) == "Auction" => ("gavel", 0x1D5A50),
                _ => ("bell", 0x70445D)
            };
            var badge = Ui.Shape(parent, "Category", Shapes.Fill(14), Theme.Hex(color)).rectTransform;
            Ui.Icon(badge, key, 32, Theme.Ink, 12, 12);
            return badge;
        }

        internal static void Arrow(Transform parent, Color color, float x, float y)
        {
            var icon = Ui.Icon(parent, "back", 22, color);
            icon.name = "Action arrow";
            Ui.Place(icon, x, y, 22, 22);
            icon.rectTransform.pivot = new Vector2(.5f, .5f);
            icon.rectTransform.anchoredPosition += new Vector2(11, -11);
            icon.rectTransform.localScale = new Vector3(-1, 1, 1);
        }

        internal static string TimeLabel(string createdAt)
        {
            if (!DateTimeOffset.TryParse(createdAt, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var instant)) return "";
            var elapsed = DateTimeOffset.UtcNow - instant;
            if (elapsed.TotalMinutes < 1) return "방금";
            if (elapsed.TotalHours < 1) return $"{(int)elapsed.TotalMinutes}분 전";
            if (elapsed.TotalDays < 1) return $"{(int)elapsed.TotalHours}시간 전";
            return instant.ToOffset(TimeSpan.FromHours(9)).ToString("MM.dd", CultureInfo.InvariantCulture);
        }
    }
}
