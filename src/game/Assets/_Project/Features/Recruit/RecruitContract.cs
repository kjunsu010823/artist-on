using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Recruit.PaidRecruitApi;

namespace MusicTycoon.Features.Recruit
{
    // A quote is bound to a single board. Only the owner can submit it or replace it after a price change.
    internal sealed class RecruitContract : MonoBehaviour
    {
        private RectTransform safe, panel;
        private Vector2 lastSize;
        private Board board;
        private Candidate artist;
        private UnityAction cancel, sign;
        private string notice;

        internal static RectTransform Show(Board board, Candidate artist, UnityAction cancel, UnityAction sign,
            string notice = null)
        {
            var overlay = ScreenKit.OverlayCanvas("계약 조건", 500);
            var sheet = overlay.gameObject.AddComponent<RecruitContract>();
            sheet.board = board;
            sheet.artist = artist;
            sheet.cancel = cancel;
            sheet.sign = sign;
            sheet.notice = notice;
            overlay.gameObject.AddComponent<BackKey>().Pressed = () => cancel();
            var shade = Ui.Fill(Ui.Node(overlay, "Backdrop"));
            Ui.Touch(shade, cancel).GetComponent<Image>().color = Theme.Alpha(Theme.Bg, .8f);
            sheet.safe = Ui.Fill(Ui.Node(overlay, "Safe area"));
            sheet.safe.gameObject.AddComponent<SafePage>().Fit();
            sheet.panel = Ui.Node(sheet.safe, "Dialog");
            var background = sheet.panel.gameObject.AddComponent<Image>();
            background.color = Theme.Hex(0x1A1D27);
            background.sprite = Shapes.Fill(24);
            background.type = Image.Type.Sliced;
            sheet.LateUpdate();
            return overlay;
        }

        private void LateUpdate()
        {
            Vector2 size = safe.rect.size;
            if (size != lastSize) Arrange(size.x, size.y);
        }

        private static string ObjectParticle(string name)
        {
            if (string.IsNullOrEmpty(name)) return "을";
            int syllable = name[^1] - '가';
            return syllable >= 0 && syllable <= '힣' - '가' && syllable % 28 == 0 ? "를" : "을";
        }

        internal void Arrange(float w, float h)
        {
            if (w <= 0 || h <= 0) return;
            lastSize = new Vector2(w, h);
            if (Application.isPlaying) ScreenKit.Clear(panel);
            else while (panel.childCount > 0) DestroyImmediate(panel.GetChild(0).gameObject);

            bool wide = w >= h;
            float width = wide ? Mathf.Min(w, 560) : w;
            float height = Mathf.Min(h, wide ? 652 : 720);
            float pad = 25, content = width - 2 * pad;
            float top = wide ? (h - height) / 2 : h - height;
            Ui.Place(panel, w - width, top, width, height);

            string blocked = board.Blocked(artist);
            string title = blocked == null ? $"{artist.name}{ObjectParticle(artist.name)} 영입할까요?" : $"{artist.name}의 실력";
            Ui.Shrink(Ui.Line(panel, title, 32, Theme.Ink, pad, 20, content - 84, 60, true), 24);
            var close = Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close", click: cancel, width: 64, height: 64);
            close.image.raycastPadding = new Vector4(-9, -9, -9, -9);
            Ui.Place(close, width - pad - 64, 20, 64, 64);
            var skills = artist.skills.OrderByDescending(s => s.exp).ToArray();
            Ui.Place(Ui.Portrait(panel, Portraits.Find(artist.name)), pad, 96, 84, 86);
            Ui.Place(RecruitWidgets.Grade(panel, artist.potentialGrade), pad + 100, 99, 93, 36);
            Ui.Icon(panel, RecruitWidgets.SessionIcon(skills[0].name), 24, Theme.Teal, pad + 100, 146);
            Ui.Line(panel, "특기 · " + skills[0].name, 24, Theme.Teal, pad + 132, 138, content - 132, 40, true);

            bool changed = !string.IsNullOrEmpty(notice);
            float buttonY = height - (wide ? 88 : 116);
            float boxY = buttonY - 110;
            float start = 194;
            float stride = Mathf.Min(wide ? 38 : 45, (boxY - start - (changed ? 36 : 6)) / 6);
            int scale = Mathf.Max(120, skills.Max(skill => skill.exp));
            for (int i = 0; i < skills.Length; i++)
            {
                var skill = skills[i];
                float y = start + i * stride;
                Color ink = i == 0 ? Theme.Ink : Theme.Muted;
                Color tone = i == 0 ? Theme.Teal : Theme.Hex(0x878FB7);
                Ui.Icon(panel, RecruitWidgets.SessionIcon(skill.name), 24, i == 0 ? Theme.Teal : ink, pad, y + (stride - 24) / 2);
                Ui.Line(panel, skill.name, 22, ink, pad + 32, y, 98, stride, i == 0);
                var track = Ui.Bar(panel, Mathf.Clamp01(skill.exp / (float)scale), tone, 10);
                track.transform.GetChild(0).gameObject.SetActive(skill.exp > 0);
                Ui.Place(track, pad + 134, y + (stride - 10) / 2, content - 242, 10);
                Ui.Line(panel, $"{RecruitWidgets.Rank(skill.rank)} {skill.exp}", 20, ink,
                    width - pad - 106, y, 106, stride, i == 0, TextAnchor.MiddleRight);
            }
            if (changed)
                Ui.Shrink(Ui.Line(panel, notice, 20, Theme.Coral, pad, boxY - 36, content, 34, true), 20);

            var summary = Ui.Place(Ui.Node(panel, "Contract summary"), pad, boxY, content, 94);
            Ui.Fill(Ui.Shape(summary, "Inset", Shapes.Fill(14), Theme.Track).rectTransform);
            string roster = blocked == null ? $"{board.ownedCount} → {board.ownedCount + 1}" : board.ownedCount.ToString();
            Row("users", board.reserved > 0 ? $"명단 · 예약 {board.reserved}" : "명단", $"{roster} / {board.capacity}", 6);
            Row("coin", blocked == null ? "영입 뒤 재화" : "보유 재화", blocked == null
                ? $"{board.balance:N0} → {board.balance - artist.cost:N0}" : $"{board.balance:N0}", 47);
            if (blocked == null)
                Ui.Place(Ui.Button(panel, "계약 확정", ButtonKind.Primary, "영입하기", "coin", $"{artist.cost:N0}", sign),
                    pad, buttonY, content, 72);
            else
                Ui.Line(panel, $"{blocked}   ·   계약금 {artist.cost:N0}", 24, Theme.Coral, pad, buttonY, content, 72, true, TextAnchor.MiddleCenter);

            void Row(string symbol, string label, string value, float y)
            {
                Ui.Icon(summary, symbol, 26, Theme.Muted, 14, y + 7);
                Ui.Line(summary, label, 24, Theme.Muted, 48, y, 168, 40);
                Ui.Shrink(Ui.Line(summary, value, 24, Theme.Ink, 216, y, content - 232, 40, true,
                    TextAnchor.MiddleRight), 20);
            }
        }
    }
}
