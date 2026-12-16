using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Production.StudioText;

namespace MusicTycoon.Features.Production
{
    /// <summary>Who plays this session: best rank first, busy people last with the reason.</summary>
    internal static class ArtistPicker
    {
        private const float RowHeight = 106, Gap = 12;

        internal static KitSheet Open(ProductionScreen screen, Component page, ProductionApi.Session session, bool animate)
        {
            var artists = new List<ProductionApi.Artist>(screen.Board.artists ?? Array.Empty<ProductionApi.Artist>());
            screen.Picks.TryGetValue(session.id, out var current);
            string Blocked(ProductionApi.Artist a) => a.status switch
            {
                "PRODUCING" => "녹음 중", "TRAINING" => "훈련 중", "ON_GIG" => "일감 중",
                _ => screen.PickedElsewhere(a.id, session.id) is { } other ? other + " 담당" : null
            };
            artists.Sort((a, b) =>
            {
                int free = (Blocked(a) == null ? 0 : 1).CompareTo(Blocked(b) == null ? 0 : 1);
                int rank = b.RankIn(session.id).CompareTo(a.RankIn(session.id));
                return free != 0 ? free : rank != 0 ? rank : a.id.CompareTo(b.id);
            });

            int rows = Mathf.Max(2, artists.Count);
            var sheet = new KitSheet("Artist picker", page, 540, 84 + rows * (RowHeight + Gap) + 40, false, screen.ClosePicker, animate);
            var panel = sheet.Panel;
            float w = sheet.Width - 40;
            Ui.Icon(panel, Icon(session.name), 32, Theme.Teal, 20, 37);
            Ui.Line(panel, With(session.name, "을", "를") + " 맡길 사람", Theme.Title, Theme.Ink, 64, 21, w - 120, 64, true);
            Ui.Place(Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close", null, screen.ClosePicker, 64, 64), sheet.Width - 84, 21, 64, 64);

            var viewport = Ui.Place(Ui.Node(panel, "Viewport"), 12, 92, sheet.Width - 24, sheet.Height - 92);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var list = Ui.Node(viewport, "Content");
            list.anchorMin = new Vector2(0, 1);
            list.anchorMax = list.pivot = new Vector2(1, 1);
            list.sizeDelta = new Vector2(0, artists.Count * (RowHeight + Gap) + 40);
            list.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            if (artists.Count == 0)
            {
                Ui.Line(panel, "아직 멤버가 없어요", Theme.Title, Theme.Ink, 20, 110, w, 40, true, TextAnchor.MiddleCenter);
                Ui.Place(Ui.Button(panel, "영입하러 가기", ButtonKind.Primary, "영입하러 가기", "userplus", null, () => UIRouter.Open("Recruit")),
                    sheet.Width / 2 - 140, 170, 280, 72);
            }
            for (int i = 0; i < artists.Count; i++)
            {
                var artist = artists[i];
                int rank = artist.RankIn(session.id);
                string blocked = Blocked(artist);
                bool best = i == 0 && blocked == null, mine = current != null && current.id == artist.id;
                var row = Ui.Place(Ui.Card(list, $"{artist.name}  ·  {session.name}", best), 8, 8 + i * (RowHeight + Gap), w, RowHeight);
                Ui.Place(Ui.Portrait(row, Portraits.Find(artist.name)), 11, 11, 84, 84);
                Ui.Line(row, artist.name, Theme.Body, Theme.Ink, 111, 16, w - 260, 36, true);
                Ui.Place(Ui.Ranks(row, rank), 111, 68, 92, 8);
                Ui.Line(row, Rank(rank), Theme.Caption, Theme.Muted, 213, 57, 80, 30);
                var button = Ui.Touch(row, () => screen.Pick(session.id, artist));
                if (blocked == null)
                {
                    Ui.Line(row, "평점 +" + screen.PartScore(rank), Theme.Body, Theme.Teal, w - 176, best || mine ? 16 : 34, 160, 36, true, TextAnchor.MiddleRight);
                    if (best || mine)
                        Ui.Line(row, mine ? "지금 담당" : "추천", Theme.Caption, mine ? Theme.Muted : Theme.Amber, w - 176, 56, 160, 30, true, TextAnchor.MiddleRight);
                    if (best) screen.GuideArtist = row;
                    continue;
                }
                button.interactable = false;
                row.gameObject.AddComponent<CanvasGroup>().alpha = .55f;
                var chip = Ui.Chip(row, blocked, Theme.Muted, "clock");
                Ui.Place(chip, w - 16 - chip.sizeDelta.x, 33, chip.sizeDelta.x, 40);
            }
            return sheet;
        }
    }
}
