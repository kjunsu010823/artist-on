#if UNITY_EDITOR
using System;
using System.Linq;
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
                startPrice = start, currentPrice = price == 0 ? start : price, hasBid = price > 0,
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
            if (state == "first" || state == "full")
            {
                data.ownedCount = state == "first" ? 0 : data.capacity;
                data.lots[0].outbid = false;
                data.refunds = Array.Empty<Refund>();
                foreach (var lot in data.lots) lot.blockedReason = "영입 조건 미충족";
            }
            if (state == "start")
            {
                data.lots[0] = Make(1, "윤하람", "보컬", "B", 500, 0);
                data.lots[0].outbid = false;
                data.currency = 600;
            }
            if (state == "poor")
            {
                // A price update can leave an existing quote open even though the new minimum is unaffordable.
                data.currency = 1250;
                data.lots[0].blockedReason = "재화가 부족해요.";
            }
            if (state == "large")
            {
                data.lots[0].currentPrice = 1_200_000;
                data.lots[0].minimumBid = 1_250_000;
                data.lots[0].bidStep = 50_000;
                data.currency = 1_300_000;
            }
            if (!data.Valid) throw new InvalidOperationException("Invalid auction review board");
            var background = Ui.Fill(Ui.Node(parent, "Auction board"));
            var room = background.gameObject.AddComponent<Picture>();
            var office = RoomBackground.Load(HubRoomId.Office);
            if (office != null) room.Texture = office.GetTexture(1);
            room.Radius = 0;
            room.FocusY = .6f;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .8f), Image.Type.Simple).rectTransform);
            Ui.Fill(Ui.Shape(background, "Tint", null, Theme.Alpha(Theme.TealInk, .4f), Image.Type.Simple).rectTransform);
            // A stand-in for the online HUD reserves its normal area above SafePage.
            var hud = Ui.Place(Ui.Shape(background, "HUD", null, Theme.Bg, Image.Type.Simple), 0, 0, width, Theme.Hud);
            Ui.Line(hud, "아티스트 경매", 30, Theme.Ink, 24, 0, 320, Theme.Hud, true);
            Ui.Shrink(Ui.Line(hud, $"보유 재화   {data.currency:N0}", 24, Theme.Amber,
                width - 306, 0, 280, Theme.Hud, true, TextAnchor.MiddleRight), 20);
            var page = Ui.Fill(Ui.Node(background, "Auction page"), 0, Theme.Hud);
            var view = new AuctionView(page, () => {}, () => {}, () => {}, () => {}, _ => {});
            view.Draw(new Vector2(width, height - Theme.Hud), data, null, false, state == "closed");
            view.Tick(data.Open, data.remainingSeconds);
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 3; i++)
            {
                var panel = (RectTransform)page.Find("Auction lot " + i);
                CheckBounds(panel);
                var button = panel.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Auction bid " + i);
                if ((button != null && button.interactable) != (data.Open && data.lots[i].CanBid))
                    throw new InvalidOperationException($"Unexpected bidding access for {state}, lot {i}");
            }
            if (state != "bid" && state != "raise" && state != "revised" && state != "poor" && state != "large" && state != "start") return;

            // ScreenKit creates a second canvas. Move only this dialog to the harness camera.
            var previous = UnityEngine.Object.FindObjectsByType<EventSystem>();
            var dialog = view.Confirm(data.lots[0], data.currency, data.remainingSeconds,
                state == "revised" || state == "poor", () => {}, _ => throw new InvalidOperationException("Unexpected test submission"), 0);
            while (dialog.childCount > 0) dialog.GetChild(0).SetParent(background, false);
            UnityEngine.Object.DestroyImmediate(dialog.gameObject);
            foreach (var system in UnityEngine.Object.FindObjectsByType<EventSystem>())
                if (!previous.Contains(system)) UnityEngine.Object.DestroyImmediate(system.gameObject);

            var sheet = (RectTransform)background.Find("Bid safe area/Bid panel");
            CheckQuote(sheet, view, data, state);
            Canvas.ForceUpdateCanvases();
            CheckBounds(sheet);
        }

        static void CheckBounds(RectTransform panel)
        {
            var corners = new Vector3[4];
            foreach (var label in panel.GetComponentsInChildren<Text>())
            {
                label.rectTransform.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var p = panel.InverseTransformPoint(corner);
                    if (p.x < panel.rect.xMin - 1 || p.x > panel.rect.xMax + 1 ||
                        p.y < panel.rect.yMin - 1 || p.y > panel.rect.yMax + 1)
                        throw new InvalidOperationException($"{panel.name} label outside panel: {label.text}");
                }
            }
        }

        static void CheckQuote(RectTransform sheet, AuctionView view, Board data, string state)
        {
            var buttons = sheet.GetComponentsInChildren<Button>();
            var lower = buttons.Single(b => b.name == "Auction decrease");
            var raise = buttons.Single(b => b.name == "Auction increase");
            var confirm = buttons.Single(b => b.name == "입찰 확정");
            var labels = sheet.GetComponentsInChildren<Text>();
            var amount = labels.Single(t => t.name == "Auction amount");
            var balance = labels.Single(t => t.name == "Auction balance");
            long minimum = data.lots[0].minimumBid;
            long available = data.currency + data.held;
            Check(minimum);
            if (state != "poor")
            {
                raise.onClick.Invoke();
                Check(minimum + (state == "large" ? 50_000 : 50));
                lower.onClick.Invoke();
                Check(minimum);
            }
            Debug.Log($"AUCTION QUOTE PASS {state} offer={view.Amount} balance={balance.text} enabled={confirm.interactable}");

            void Check(long expected)
            {
                long rest = available - expected;
                string remaining = rest < 0 ? $"{-rest:N0} 모자라요" : rest.ToString("N0");
                if (view.Amount != expected || amount.text != expected.ToString("N0") || balance.text != remaining ||
                    lower.interactable != (expected > minimum) || raise.interactable != (rest >= (state == "large" ? 50_000 : 50)) ||
                    confirm.interactable != (rest >= 0))
                    throw new InvalidOperationException($"Unexpected {state} quote: {amount.text}, {balance.text}");
            }
        }
    }
}
#endif
