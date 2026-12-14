using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Facilities.FacilitiesApi;
using static MusicTycoon.Features.Hub.HubWidgets;
using MusicTycoon.Features.Hub;

namespace MusicTycoon.Features.Facilities
{
    internal sealed class FacilitiesView
    {
        private const float Gap = 16;
        private static readonly Color Mint = new Color32(131, 222, 198, 255);
        private readonly HubWidgets ui = new(Resources.Load<Font>("HubTypography/Korean"));
        private readonly RectTransform page;
        private readonly Action<Facility> choose;
        private readonly UnityAction confirm, back, reload;

        internal FacilitiesView(RectTransform page, Action<Facility> choose, UnityAction confirm,
            UnityAction back, UnityAction reload)
        {
            this.page = page;
            this.choose = choose;
            this.confirm = confirm;
            this.back = back;
            this.reload = reload;
        }

        private void Label(Transform parent, string text, int size, Color color,
            float x, float y, float w, float h, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = ui.Text(parent, text, text, size, color, align);
            label.supportRichText = false;
            Place(label.rectTransform, x, y, w, h);
        }

        private void ActionButton(Transform parent, string caption, Color surface, Color ink, UnityAction onClick,
            float x, float y, float w, float h, bool enabled = true)
        {
            var button = ui.CaptionButton(parent, caption, caption, surface, ink, onClick, out _);
            button.interactable = enabled;
            Place((RectTransform)button.transform, x, y, w, h);
        }

        internal void Render(Board board, string focus, string notice, Facility pending, bool busy)
        {
            foreach (Transform child in page)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            float w = page.rect.width, h = page.rect.height;
            Label(page, "시설 개선", 32, Ink, Gap, 10, w - 322, 48);
            ActionButton(page, "뒤로", Control, Ink, back, w - Gap - 102, 10, 102, 48);
            if (board == null)
            {
                Label(page, notice, 23, Ink, Gap, h / 2 - 70, w - 2 * Gap, 54, TextAnchor.MiddleCenter);
                if (!busy) ActionButton(page, "다시 확인", Selected, Accent, reload, w / 2 - 104, h / 2, 208, 52);
                return;
            }
            Label(page, $"기획사 Lv.{board.agencyLevel}", 22, Muted, w - 300, 10, 160, 48, TextAnchor.MiddleRight);
            bool wide = w > h;
            float area = h - 130;
            float cardW = wide ? (w - Gap * 4) / 3 : w - 2 * Gap;
            float cardH = wide ? area : (area - Gap * 2) / 3;
            for (int i = 0; i < board.facilities.Length; i++)
            {
                var item = board.facilities[i];
                var card = Surface(page, "Facility " + item.type, Panel);
                Place(card, Gap + (wide ? i * (cardW + Gap) : 0), 74 + (wide ? 0 : i * (cardH + Gap)), cardW, cardH);
                DrawCard(card, cardW, cardH, wide, item, board.Blocked(item), item.type == focus);
            }
            Label(page, string.IsNullOrEmpty(notice) ? "개선한 시설의 효과는 새로 시작하는 작업부터 적용돼요." : notice,
                20, string.IsNullOrEmpty(notice) ? Muted : Mint, Gap, h - 52, w - 2 * Gap, 48, TextAnchor.MiddleCenter);
            if (pending != null) DrawConfirm(w, h, pending, board.balance, busy);
        }

        private void DrawCard(RectTransform card, float w, float h, bool wide, Facility item, string reason, bool focus)
        {
            bool stacked = wide && h >= 325;
            float imageW = stacked ? w : Mathf.Min(w * .30f, h * .85f);
            float imageH = stacked ? Mathf.Min(h * .45f, h - 224) : h;
            var art = RoomBackground.Load(item.Room)?.GetTexture(item.level);
            if (art != null && imageH > 0)
            {
                var image = Node(card, "Room photo").gameObject.AddComponent<RawImage>();
                Place(image.rectTransform, 0, 0, imageW, imageH);
                image.raycastTarget = false;
                image.texture = art;
                float crop = imageW * art.height / (imageH * art.width);
                // Keep the instruments and console in frame when cropping tall room art.
                float verticalFocus = art.height > art.width ? .78f : .5f;
                image.uvRect = crop > 1 ? new Rect(0, (1 - 1 / crop) * verticalFocus, 1, 1 / crop)
                    : new Rect((1 - crop) / 2, 0, crop, 1);
            }
            Place(Surface(card, "Room accent", focus ? Accent : Control), 0, 0, w, 5);
            float x = (stacked ? 0 : imageW) + Gap, y = (stacked ? imageH : 0) + 10;
            float width = w - x - Gap, button = Mathf.Clamp(h * .18f, 44, 56);
            float row = (h - y - button - 24) / 4;
            Label(card, item.Name, 28, Ink, x, y, width - 80, row);
            Label(card, $"Lv.{item.level}", 23, Accent, x + width - 80, y, 80, row, TextAnchor.MiddleRight);
            Label(card, "현재   " + item.Benefit(item.current), 21, Ink, x, y + row, width, row);
            Label(card, item.Maxed ? "모든 개선을 마쳤어요." : "다음   " + item.Benefit(item.next),
                21, Mint, x, y + row * 2, width, row);
            if (!item.Maxed)
                Label(card, $"기획사 Lv.{item.requiredLevel}   ·   재화 {item.cost:N0}", 19, Muted, x, y + row * 3, width, row);
            ActionButton(card, reason ?? item.Name + " 개선", reason == null ? Accent : Control,
                reason == null ? CanvasColor : Muted, () => choose(item), x, h - button - 14, width, button, reason == null);
        }

        private void DrawConfirm(float w, float h, Facility item, long balance, bool busy)
        {
            var shade = Surface(page, "Upgrade confirmation", new Color(0, 0, 0, .73f));
            Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            float width = Mathf.Min(534, w - 2 * Gap), height = Mathf.Min(334, h - 2 * Gap);
            var dialog = Surface(shade, "Upgrade", Panel);
            Place(dialog, (w - width) / 2, (h - height) / 2, width, height);
            float line = (height - 102) / 5;
            float inner = width - 48, half = (inner - Gap) / 2;
            Label(dialog, $"{item.Name}   Lv.{item.level} → Lv.{item.level + 1}", 28, Accent, 24, 14, inner, line);
            Label(dialog, "현재   " + item.Benefit(item.current), 21, Muted, 24, 14 + line, inner, line);
            Label(dialog, "개선   " + item.Benefit(item.next), 22, Mint, 24, 14 + line * 2, inner, line);
            Label(dialog, $"개선 비용   {item.cost:N0}", 21, Ink, 24, 14 + line * 3, inner, line);
            Label(dialog, $"보유 재화   {balance:N0} → {balance - item.cost:N0}", 21, Ink, 24, 14 + line * 4, inner, line);
            ActionButton(dialog, "취소", Control, Ink, back, 24, height - 70, half, 50, !busy);
            ActionButton(dialog, busy ? "개선 중" : "개선 확정", Accent, CanvasColor, confirm,
                24 + half + Gap, height - 70, half, 50, !busy);
        }
    }
}
