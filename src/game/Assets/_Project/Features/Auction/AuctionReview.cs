#if UNITY_EDITOR
using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.Features.Auction
{
    // Render the production board and quote without enabling AuctionScreen or contacting the server.
    public static class AuctionReview
    {
        public static void Draw(RectTransform parent, float width, float height, string state)
        {
            bool leading = state == "leading" || state == "raise";
            bool closed = state == "closed" || state == "preview";
            Lot Make(int id, string name, string session, string grade, long start, long price) => new()
            {
                id = id, name = name, session = session, potentialGrade = grade, rank = id == 1 ? 2 : 1,
                status = closed ? price == 0 ? "UNSOLD" : "SOLD" : "OPEN",
                startPrice = start, currentPrice = price, hasBid = price > 0,
                minimumBid = price > 0 ? price + 50 : start,
                mine = (leading || closed) && id == 1, outbid = !leading && !closed && id == 1,
                blockedReason = leading && id != 1 ? "다른 입찰 진행 중" : null
            };
            var data = new Board
            {
                roundId = 7, currency = leading ? 1550 : 2800, ownedCount = 4, capacity = 8,
                held = leading ? 1250 : 0, status = closed ? "CLOSED" : "OPEN",
                remainingSeconds = closed ? 19476 : 248, nextOpen = "18:00",
                lots = new[] { Make(1, "윤하람", "보컬", "S", 1000, 1250), Make(2, "세이지", "피아노", "A", 800, 950), Make(3, "플럼", "드럼", "B", 500, 0) },
                refunds = leading || closed ? Array.Empty<Refund>() : new[] { new Refund { name = "윤하람", mailId = 1, amount = 1200 } }
            };
            if (closed) data.preview = new[] { Make(4, "네이비", "기타", "A", 800, 0), Make(5, "세이지", "피아노", "S", 1000, 0), Make(6, "플럼", "드럼", "B", 500, 0) };
            if (!data.Valid) throw new InvalidOperationException("Invalid auction review board");
            var background = Ui.Fill(Ui.Node(parent, "Auction board"));
            var room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(HubRoomId.Office)?.GetTexture(1);
            room.Radius = 0;
            room.FocusY = .6f;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .8f), Image.Type.Simple).rectTransform);
            Ui.Fill(Ui.Shape(background, "Tint", null, Theme.Alpha(Theme.TealInk, .4f), Image.Type.Simple).rectTransform);
            // A stand-in for the online HUD reserves its normal area above SafePage.
            var hud = Ui.Place(Ui.Shape(background, "HUD", null, Theme.Bg, Image.Type.Simple), 0, 0, width, Theme.Hud);
            Ui.Line(hud, "아티스트 경매", 30, Theme.Ink, 24, 0, 320, Theme.Hud, true);
            Ui.Line(hud, $"보유 재화   {data.currency:N0}", 24, Theme.Amber, width - 306, 0, 280, Theme.Hud, true, TextAnchor.MiddleRight);
            var page = Ui.Fill(Ui.Node(background, "Auction page"), 0, Theme.Hud);
            var view = new AuctionView(page, () => {}, () => {}, () => {}, () => {}, _ => {});
            view.Draw(new Vector2(width, height - Theme.Hud), data, null, false, state == "closed");
            view.Tick(data.Open, data.remainingSeconds);
            if (state != "bid" && state != "raise" && state != "revised") return;

            // ScreenKit creates a second canvas. Move only this dialog to the harness camera.
            var previous = EventSystem.current;
            var dialog = view.Confirm(data.lots[0], data.currency, data.remainingSeconds, state == "revised", () => {}, _ => {}, 0);
            while (dialog.childCount > 0) dialog.GetChild(0).SetParent(background, false);
            UnityEngine.Object.DestroyImmediate(dialog.gameObject);
            if (previous == null && EventSystem.current != null) UnityEngine.Object.DestroyImmediate(EventSystem.current.gameObject);
        }
    }
}
#endif
