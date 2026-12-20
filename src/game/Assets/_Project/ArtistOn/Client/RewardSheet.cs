using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        RectTransform rewardShield;
        bool RewardsOpen => a != null && a.rewards.pending;

        int RewardProgress(long now, bool returning, out bool settled)
        {
            // A process killed while focused reopens at Home. Keep the saved
            // portion and append only the ticks since the last save.
            if (returning && page != Page.Idle) a.EndFocus();
            return a.Accrue(now, returning, out settled);
        }

        void RewardTransition(Page destination)
        {
            if (page == destination) return; // e.g. changing orientation
            if (destination == Page.Idle)
            {
                a.BeginFocus();
                Save();
            }
            else if (page == Page.Idle)
            {
                Progress(false);
                a.EndFocus();
                Save();
            }
        }

        bool DismissRewards()
        {
            if (!a.AcknowledgeRewards()) return false;
            if (rewardShield)
            {
                rewardShield.gameObject.SetActive(false);
                Destroy(rewardShield.gameObject);
            }
            touched = Time.unscaledTime;
            world.Interactive = CanExplore;
            RefreshAfterSettlement();
            Save();
            return true;
        }

        static string ReportTime(long ticks)
        {
            if (ticks == 0) return "첫 정산 전";
            long minutes = ticks / 2;
            string days = minutes >= 1440 ? (minutes / 1440) + "일 " : "";
            string hours = minutes % 1440 >= 60 ? (minutes / 60 % 24) + "시간 " : "";
            string mins = minutes % 60 > 0 ? (minutes % 60) + "분 " : "";
            return (days + hours + mins + (ticks % 2 == 1 ? "30초" : "")).TrimEnd() + " 정산";
        }

        void DrawRewards()
        {
            if (!RewardsOpen || !view) return;
            var r = a.rewards;
            var rows = new List<(string label, string amount, Color color)>();
            string MoneyDelta(long amount) => amount.ToString("+#,0;-#,0;0") + "원";
            void CashLine(string label, long value)
            {
                if (value != 0)
                    rows.Add((label, MoneyDelta(value), value > 0 ? Mint : Theme.Coral));
            }
            CashLine("외주 수익", r.work);
            CashLine($"정기 녹음   {r.recordings:N0}회", r.studio);
            CashLine("녹음 제작비", -r.production);
            CashLine("연습비", -r.tuition);
            CashLine("급여 · 임대료 · 유지비", -r.fixedCosts);
            CashLine("경매 예치금 반환", r.refund);
            if (!string.IsNullOrEmpty(r.auction)) rows.Add(("경매 결과", r.auction, Theme.Amber));
            if (r.interest > 0) rows.Add(("대출 잔액에 추가된 이자", MoneyDelta(r.interest), Theme.Coral));
            for (int i = 0; i < r.xp.Length; i++)
                if (r.xp[i] > 0)
                    rows.Add((Agency.Names[i] + "   연습", "+" + r.xp[i].ToString("#,0.##") + " EXP", Lilac));

            var stock = new List<string>();
            for (int i = 0; i < r.blocks.Length; i++)
                if (r.blocks[i] != 0)
                    stock.Add((i + 1) + "성 " + r.blocks[i].ToString("+#,0;-#,0") + "개");
            if (stock.Count > 0) rows.Add(("외주 블록", string.Join("   ", stock), Theme.Amber));

            world.Interactive = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            if (rewardShield) Destroy(rewardShield.gameObject);
            rewardShield = Plate(safe, "Reward shield", 0, 0, w, h, Theme.Hex(0x040B17,.8f), 0);
            rewardShield.GetComponent<Image>().raycastTarget = true;
            float width = Mathf.Min(w - 44, 700);
            float line = Mathf.Min(54, (h - 314) / Mathf.Max(1, rows.Count));
            float height = 274 + (rows.Count == 0 ? 80 : line * rows.Count);
            var card = Plate(rewardShield, "Reward sheet", (w-width)/2, (h-height)/2, width, height, Night, 26);
            Txt(card, r.focus ? "집중하는 동안" : "자리를 비운 동안", 29, Theme.Ink, 28, 17, width - 288, 49, true);
            Txt(card, ReportTime(r.ticks), 19, Theme.Muted, width - 260, 17, 232, 49).alignment = TextAnchor.MiddleRight;
            var net = Plate(card, "Net", 20, 80, width - 40, 70, Theme.Hex(0x212F3B), 14);
            Txt(net, "잔액 변화", 21, Theme.Ink, 18, 0, 146, 70, true);
            Txt(net, MoneyDelta(r.Net), 29, r.Net < 0 ? Theme.Coral : Mint, 164, 0, width - 222, 70, true)
                .alignment = TextAnchor.MiddleRight;
            if (rows.Count == 0)
                Txt(card, r.ticks == 0 ? "30초마다 업무 결과를 정산해요." : "정산된 수익이나 비용이 없어요.",
                    21, Theme.Muted, 20, 163, width - 40, 80, false, true);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                float y = 163 + i * line;
                float split = width * .4f;
                Txt(card, row.label, 20, Theme.Muted, 30, y, split-36, line);
                Txt(card, row.amount, 21, row.color, split, y, width - split - 30, line, true)
                    .alignment = TextAnchor.MiddleRight;
            }
            Btn(card, rows.Count > 0 ? "확인   ·   자동 정산 완료" : "확인", 20, height - 88,
                width - 40, 66, () => DismissRewards(), 1);
        }
    }
}
