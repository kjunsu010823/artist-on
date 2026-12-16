using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Facilities.FacilitiesApi;
using Object = UnityEngine.Object;

namespace MusicTycoon.Features.Facilities
{
    internal sealed class FacilitiesView
    {
        private const float Gap = 16, Pad = 19, CardMargin = 8;
        // The sheet and the comparison share a safe bottom edge. A repeated tap must land on the footer.
        private const float ActionBand = Theme.ButtonHeight + 20;
        private const string Hint = "개선한 효과는 새로 시작하는 작업부터 적용돼요";
        private readonly RectTransform page;
        private readonly Action<Facility> choose;
        private readonly UnityAction confirm, back, reload;
        private Text footer;
        private RawImage fading;
        private Facility previous, quote;
        private float fadeStart;
        private RectTransform dialog, safe, panel;
        private Vector2 dialogSize;
        private long balance;
        private bool sending;

        internal FacilitiesView(RectTransform page, Action<Facility> choose, UnityAction confirm,
            UnityAction back, UnityAction reload)
        {
            this.page = page;
            this.choose = choose;
            this.confirm = confirm;
            this.back = back;
            this.reload = reload;
        }

        private static void Remove(GameObject go)
        {
            go.SetActive(false);
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        private static void Clear(RectTransform root)
        {
            if (Application.isPlaying) ScreenKit.Clear(root);
            else while (root.childCount > 0) Remove(root.GetChild(0).gameObject);
        }

        internal void Improved(Facility before) => previous = before;

        internal void Animate()
        {
            if (safe != null && safe.rect.size != dialogSize) Arrange(safe.rect.width, safe.rect.height);
            if (fading == null) return;
            float t = (Time.unscaledTime - fadeStart) / .4f;
            fading.color = Theme.Alpha(Color.white, 1 - Mathf.SmoothStep(0, 1, t));
            if (t < 1) return;
            Remove(fading.gameObject);
            fading = null;
        }

        internal void Render(Board board, string focus, string notice, Facility pending, bool busy)
        {
            Clear(page);
            fading = null;
            float w = page.rect.width, h = page.rect.height;
            if (board == null)
            {
                Ui.Line(page, notice, 24, Theme.Ink, 20, h / 2 - 96, w - 40, 80, true, TextAnchor.MiddleCenter);
                if (!busy)
                    Ui.Place(Ui.Button(page, "다시 확인", ButtonKind.Primary, "다시 확인", "replay", click: reload),
                        w / 2 - 120, h / 2, 240, 72);
                return;
            }

            bool wide = w > h;
            if (wide) Agency(board, w, pending == null);
            float cardW = wide ? (w - 40 - Gap * 2) / 3 : w - 40;
            float cardsHeight = h - ActionBand - 2 * CardMargin;
            float cardH = wide ? cardsHeight : (cardsHeight - 2 * Gap) / 3;
            // Even when multiple rooms are affordable there is only one primary action.
            var primary = Array.Find(board.facilities, f => f.type == focus && board.Blocked(f) == null)
                ?? Array.Find(board.facilities, f => board.Blocked(f) == null);
            for (int i = 0; i < board.facilities.Length; ++i)
            {
                var item = board.facilities[i];
                bool selected = item.type == focus;
                var card = Ui.Card(page, "Facility " + item.type, selected);
                Ui.Place(card, 20 + (wide ? i * (cardW + Gap) : 0), CardMargin + (wide ? 0 : i * (cardH + Gap)), cardW, cardH);
                if (selected) card.Find("Line").name = "Selected";
                DrawCard(card, cardW, cardH, wide, item, board.Blocked(item), item == primary && pending == null,
                    pending == null && !busy, board.agencyLevel < item.requiredLevel);
            }
            previous = null;
            bool success = !string.IsNullOrEmpty(notice);
            const float footerHeight = 34;
            footer = Ui.Line(page, success ? notice : Hint, 20, success ? Theme.Teal : Theme.Muted,
                20, h - (ActionBand + footerHeight) / 2, w - 40, footerHeight, false, TextAnchor.MiddleCenter);
            if (pending != null) ShowConfirm(pending, board.balance, busy);
        }

        private void Agency(Board board, float width, bool enabled)
        {
            var chip = Ui.Chip(page, $"기획사 Lv.{board.agencyLevel}", Theme.Amber, "upgrade");
            chip.name = "Facility agency";
            float wallet = Mathf.Max(127, 62 + board.balance.ToString("N0").Length * 14);
            Ui.Place(chip, width - 260 - wallet - chip.sizeDelta.x, -62, chip.sizeDelta.x, 40);
            var button = Ui.Touch(chip, () =>
            {
                if (footer.text.Contains("기획사 경험치"))
                {
                    footer.text = Hint;
                    footer.color = Theme.Muted;
                    return;
                }
                var hud = HubHudState.Current;
                string text = "곡을 발매하면 기획사 경험치를 얻어요";
                if (hud is { HasAgency: true } data && data.AgencyLevel == board.agencyLevel)
                    text = data.IsMaxLevel ? $"기획사 경험치 {data.AgencyExp:N0} · 최고 레벨이에요" :
                        $"{text} · {data.AgencyExp:N0} / {data.NextLevelExp:N0}";
                footer.text = text;
                footer.color = Theme.Amber;
            });
            button.interactable = enabled;
            button.GetComponent<Image>().raycastPadding = new Vector4(0, -21, 0, -21);
            // The hub draws the persistent header above the route.
            var layer = Ui.Isolate(chip).GetComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = layer.rootCanvas.sortingOrder + 1;
            chip.gameObject.AddComponent<GraphicRaycaster>();
        }

        private void DrawCard(RectTransform card, float w, float h, bool wide, Facility item, string reason,
            bool primary, bool enabled, bool levelLocked)
        {
            float artW = wide ? w : Mathf.Min(w * .376f, w - 370);
            float artH = wide ? Mathf.Min(h * .355f, h - 254) : h;
            var room = RoomBackground.Load(item.Room);
            var current = room?.GetTexture(item.level);
            if (current != null)
            {
                var clip = Ui.Shape(card, "Art mask", Shapes.Fill(18), Color.white);
                Ui.Fill(clip.rectTransform).SetSiblingIndex(2);
                clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                Photo(clip.transform, "Room photo", item.Room, current, artW, artH);
                if (previous?.type == item.type)
                {
                    var old = room.GetTexture(previous.level);
                    if (old != null && old != current)
                    {
                        fading = Photo(clip.transform, "Previous room photo", item.Room, old, artW, artH);
                        fadeStart = Time.unscaledTime;
                    }
                }
            }
            var level = Ui.Chip(card, $"Lv.{item.level}", Theme.Amber);
            Ui.Place(level, 14, 13, level.sizeDelta.x, 40);

            float x = (wide ? 0 : artW) + Pad, y = (wide ? artH : 0) + 13;
            float width = w - x - Pad;
            Ui.Line(card, item.Name, 26, Theme.Ink, x, y, width, 38, true);
            if (item.Maxed)
            {
                Ui.Line(card, "가장 좋은 방이에요", 22, Theme.Teal, x, y + 48, width, 38, true);
                return;
            }

            Compare(card, item, x, y + 48, width);
            string name = item.Name + " 개선";
            Button button;
            if (reason == null)
            {
                button = Ui.Button(card, name, primary ? ButtonKind.Primary : ButtonKind.Secondary,
                    "개선하기", "coin", $"{item.cost:N0}", () => choose(item));
                button.interactable = enabled;
            }
            else
            {
                bool levelRequired = !item.WaitingForTraining && levelLocked;
                string value = levelRequired ? $"{item.cost:N0}" : null;
                button = Ui.Button(card, name, ButtonKind.Blocked, reason, "lock", value);
                var text = button.GetComponentInChildren<Text>();
                text.fontSize = 20;
                if (levelRequired)
                {
                    var row = text.transform.parent;
                    var coin = Ui.Icon(row, "coin", 20, Theme.Amber);
                    coin.transform.SetSiblingIndex(2);
                    coin.gameObject.AddComponent<LayoutElement>().preferredWidth = 20;
                }
                else if (!item.WaitingForTraining)
                {
                    Ui.Line(card, $"개선 비용 {item.cost:N0}", 20, Theme.Muted, x, h - 132, width, 32,
                        false, TextAnchor.MiddleRight);
                }
            }
            Ui.Place(button, x, h - 17 - Theme.ButtonHeight, width, Theme.ButtonHeight);
        }

        private static RawImage Photo(Transform parent, string name, HubRoomId room, Texture texture, float w, float h)
        {
            var image = Ui.Place(Ui.Node(parent, name), 0, 0, w, h).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = texture;
            image.uvRect = RoomBackground.Cover(room, texture, w, h);
            return image;
        }

        private static void Compare(Transform parent, Facility item, float x, float y, float width)
        {
            bool office = item.Room == HubRoomId.Office;
            bool practice = item.Room == HubRoomId.Practice;
            string unit = office ? "명" : "개";
            Row(office ? "users" : practice ? "user" : "mic", office ? "멤버 정원" : practice ? "훈련 좌석" : "녹음 부스",
                item.current.capacity + unit, item.next.capacity + unit, y);
            if (!office)
                Row(practice ? "chart" : "clock", practice ? "훈련 경험치" : "제작 시간",
                    $"{item.current.multiplier * 100:0}%", $"{item.next.multiplier * 100:0}%", y + 46);

            void Row(string icon, string title, string current, string next, float top)
            {
                bool same = current == next;
                Ui.Icon(parent, icon, 22, Theme.Muted, x, top + 7);
                Ui.Line(parent, title, 20, Theme.Muted, x + 30, top, 104, 36);
                var after = Ui.Line(parent, same ? "그대로" : "› " + next, 24, same ? Theme.Muted : Theme.Teal,
                    0, top, 0, 36, !same, TextAnchor.MiddleRight);
                float end = Mathf.Ceil(after.preferredWidth) + 2;
                Ui.Place(after, x + width - end, top, end, 36);
                Ui.Line(parent, current, 24, Theme.Muted, x + 134, top, width - end - 142, 36, false, TextAnchor.MiddleRight);
            }
        }

        private void ShowConfirm(Facility item, long funds, bool busy)
        {
            if (dialog == null)
            {
                dialog = ScreenKit.OverlayCanvas("Upgrade confirmation", 500);
                var shade = Ui.Shape(dialog, "Backdrop", null, Theme.Alpha(Theme.Bg, .8f), Image.Type.Simple);
                Ui.Fill(shade.rectTransform);
                shade.raycastTarget = true;
                safe = Ui.Fill(Ui.Node(dialog, "Safe area"));
                safe.gameObject.AddComponent<SafePage>().Fit();
                panel = Ui.Node(safe, "Upgrade");
                var surface = panel.gameObject.AddComponent<Image>();
                surface.sprite = Shapes.Fill(24);
                surface.type = Image.Type.Sliced;
                surface.color = Theme.Hex(0x1A1D27);
            }
            quote = item;
            balance = funds;
            sending = busy;
            Arrange(safe.rect.width, safe.rect.height);
        }

        internal void Lock()
        {
            if (dialog == null) return;
            foreach (var button in dialog.GetComponentsInChildren<Button>()) button.interactable = false;
        }

        internal void Close()
        {
            if (dialog != null) Remove(dialog.gameObject);
            dialog = safe = panel = null;
            quote = null;
        }

        // Same right-hand sheet in landscape and bottom sheet in portrait as the recruiting contract.
        internal void Arrange(float w, float h)
        {
            if (panel == null || w < 1 || h < 1) return;
            dialogSize = new Vector2(w, h);
            Clear(panel);
            bool wide = w >= h;
            float width = wide ? Mathf.Min(w, 560) : w;
            float height = wide ? h : Mathf.Min(h, 720);
            const float pad = 25;
            float inner = width - 2 * pad;
            Ui.Place(panel, w - width, h - height, width, height);
            Ui.Shrink(Ui.Line(panel, $"{quote.Name}을 Lv.{quote.level + 1}로 개선할까요?", 32, Theme.Ink,
                pad, 20, inner - 84, 60, true), 24);
            var close = Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close", click: back, width: 64, height: 64);
            close.GetComponent<Image>().raycastPadding = new Vector4(-9, -9, -9, -9);
            Ui.Place(close, width - pad - 64, 20, 64, 64);

            float actionY = height - ActionBand;
            float summaryY = actionY - 114;
            float photoH = summaryY - 264;
            var picture = Ui.Place(Ui.Node(panel, "Current room"), pad, 100, inner, photoH).gameObject.AddComponent<Picture>();
            picture.Texture = RoomBackground.Load(quote.Room)?.GetTexture(quote.level);
            picture.FocusY = .55f;
            picture.Radius = 16;
            picture.raycastTarget = false;
            var level = Ui.Chip(picture.transform, $"Lv.{quote.level} → Lv.{quote.level + 1}", Theme.Amber);
            Ui.Place(level, 14, 13, level.sizeDelta.x, 40);
            Compare(panel, quote, pad, summaryY - 150, inner);
            Ui.Line(panel, Hint, 20, Theme.Muted, pad, summaryY - 52, inner, 36, false, TextAnchor.MiddleCenter);

            var summary = Ui.Place(Ui.Node(panel, "Upgrade summary"), pad, summaryY, inner, 96);
            Ui.Fill(Ui.Shape(summary, "Inset", Shapes.Fill(14), Theme.Track).rectTransform);
            Row("coin", "개선 비용", $"{quote.cost:N0}", 7);
            Row("coin", "개선 뒤 재화", $"{balance:N0} → {balance - quote.cost:N0}", 49);
            Ui.Place(Ui.Button(panel, "취소", ButtonKind.Secondary, "취소", click: back), pad, actionY, 144, Theme.ButtonHeight);
            Ui.Place(Ui.Button(panel, "개선 확정", sending ? ButtonKind.Blocked : ButtonKind.Primary,
                sending ? "개선 중" : "개선하기", "coin", $"{quote.cost:N0}", confirm),
                pad + 160, actionY, inner - 160, Theme.ButtonHeight);
            if (sending) Lock();

            void Row(string icon, string title, string value, float y)
            {
                Ui.Icon(summary, icon, 24, Theme.Muted, 14, y + 8);
                Ui.Line(summary, title, 22, Theme.Muted, 48, y, 142, 40);
                Ui.Shrink(Ui.Line(summary, value, 24, Theme.Ink, 190, y, inner - 206, 40, true,
                    TextAnchor.MiddleRight), 20);
            }
        }
    }
}
