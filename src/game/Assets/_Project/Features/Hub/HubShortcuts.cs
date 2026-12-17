using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Auction;
using MusicTycoon.Features.Playback;
using MusicTycoon.Features.Unlock;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    internal sealed class HubShortcuts
    {
        private readonly RectTransform auction, collection, bgm, vinyl;
        private readonly Text auctionState, clock, count, track;
        private readonly Image toggle;
        private readonly Sprite play, pause;
        private double deadline;
        private int lastSeconds = -1;
        private bool pending;
        internal SongsApi.Showcase Songs { get; private set; }

        internal HubShortcuts(RectTransform parent, UnityAction openAuction, UnityAction openCollection)
        {
            auction = Link("Auction entry", "gavel", "FA 경매", Theme.Teal, openAuction);
            auctionState = Ui.Line(auction, "", 20, Theme.Muted, 18, 51, 200, 32);
            clock = Ui.Line(auction, "", 34, Theme.Ink, 18, 84, 200, 46, true, font: Theme.Display);
            collection = Link("Showcase", "disc", "음반 진열장", Theme.Ballad, openCollection);
            Ui.Line(collection, "해금한 곡", 20, Theme.Muted, 18, 51, 180, 32);
            count = Ui.Line(collection, "", 34, Theme.Ink, 18, 84, 160, 46, true, font: Theme.Display);
            vinyl = Ui.Record(collection, 80, Theme.Ballad);
            bgm = Ui.Card(parent, "BGM");
            Ui.Touch(bgm, Toggle).GetComponent<Image>().raycastPadding = new Vector4(0, -7, 0, -7);
            Ui.Place(Ui.Record(bgm, 42, Theme.Rnb), 12, 13, 42, 42);
            track = Ui.Shrink(Ui.Label(bgm, "", 22, Theme.Ink, true), 20);
            toggle = Ui.Icon(bgm, "pause", 28, Theme.Teal);
            pause = toggle.sprite;
            play = Resources.Load<Sprite>("Icons/ic_play");
            Reset();

            RectTransform Link(string name, string icon, string title, Color color, UnityAction click)
            {
                var card = Ui.Card(parent, name);
                Ui.Touch(card, click);
                Ui.Fill(Ui.Shape(card, "Tint", Shapes.Fill(18), Theme.Alpha(color, .1f)).rectTransform);
                Ui.Icon(card, icon, 27, Theme.Ink, 18, 18);
                Ui.Line(card, title, 24, Theme.Ink, 54, 12, 175, 38, true);
                return card;
            }
        }

        internal void Arrange(float w, float h, bool wide, float side, float top)
        {
            float x = wide ? w - side - 20 : 20;
            float y = wide ? top : h - 169;
            Ui.Place(auction, x, y, side, 141);
            float collectionWidth = GameSession.Offline && !wide ? w - 40 : side;
            if (GameSession.Offline) Ui.Place(collection, x, y, collectionWidth, 141);
            else Ui.Place(collection, wide ? x : x + side + 12, wide ? y + 153 : y, side, 141);
            Ui.Place(vinyl, collectionWidth - 87, 55, 80, 80);
            float width = wide ? side : 236;
            Ui.Place(bgm, w - 20 - width, wide ? top + (GameSession.Offline ? 165 : 318) : top, width, 68);
            Ui.Place(toggle, width - 44, 20, 28, 28);
            Ui.Place(track, 62, 3, width - 110, 62);
        }

        internal void Reset()
        {
            deadline = 0;
            pending = false;
            lastSeconds = -1;
            auctionState.text = "경매장 보기";
            auctionState.color = Theme.Muted;
            clock.text = "";
            count.text = "—";
            Songs = null;
            bgm.gameObject.SetActive(false);
        }

        internal void Show(bool visible)
        {
            auction.gameObject.SetActive(visible && !GameSession.Offline);
            collection.gameObject.SetActive(visible);
            bgm.gameObject.SetActive(visible && Songs?.currentBgmSongId > 0 && track.text.Length > 0);
        }

        internal void SetSongs(SongsApi.Showcase data)
        {
            Songs = data;
            count.text = $"{data.unlockedCount} / {data.totalCount}";
            var song = data.currentBgmSongId > 0 ? data.Find(data.currentBgmSongId) : null;
            bool found = song is { unlocked: true } && !string.IsNullOrWhiteSpace(song.fullMixKey);
            track.text = found ? song.title : "";
            BgmPlayer.PlayMix(found ? song.fullMixKey : null);
            toggle.sprite = BgmPlayer.Paused ? play : pause;
        }

        private void Toggle()
        {
            BgmPlayer.TogglePause();
            toggle.sprite = BgmPlayer.Paused ? play : pause;
        }

        internal void SetAuction(AuctionApi.Board board)
        {
            auctionState.text = board.Open ? "진행 중  ·  마감까지" : "다음 개장까지";
            auctionState.color = board.Open ? Theme.Teal : Theme.Muted;
            deadline = Time.realtimeSinceStartupAsDouble + board.remainingSeconds;
            pending = board.remainingSeconds > 0;
            lastSeconds = -1;
            Tick();
        }

        // Refresh the board once at the boundary, including any bid extensions.
        internal bool Tick()
        {
            if (deadline <= 0) return false;
            int left = Mathf.Max(0, Mathf.CeilToInt((float)(deadline - Time.realtimeSinceStartupAsDouble)));
            if (left == lastSeconds) return false;
            lastSeconds = left;
            clock.text = $"{left / 3600:00}:{left / 60 % 60:00}:{left % 60:00}";
            if (left > 0 || !pending) return false;
            pending = false;
            return true;
        }
    }
}
