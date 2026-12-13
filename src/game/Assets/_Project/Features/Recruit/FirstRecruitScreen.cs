using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Recruit
{
    [DisallowMultipleComponent]
    public sealed class FirstRecruitScreen : MonoBehaviour
    {
        [SerializeField] private Texture2D portrait;
        private ScreenKit kit;
        private RectTransform page, dialog;
        private FirstRecruitApi.Result result;
        private int selected;
        private Vector2 lastSize;
        private bool dirty, busy;
        private string message;

        internal bool Recruited => result?.Recruited == true;
        internal bool Confirming => dialog != null;
        internal RectTransform GuideTarget { get; private set; }

        private void Awake()
        {
            kit = new ScreenKit();
            var background = Surface(transform, "Recruit background", CanvasColor);
            Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            page = Node(background, "Recruit page");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += Reload;
            Reload();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= Reload;
            StopAllCoroutines();
            CloseDialog();
        }

        private void Reload()
        {
            StopAllCoroutines();
            CloseDialog();
            result = null;
            if (GameSession.HasAgency)
                Request(FirstRecruitApi.Open(Received, Failed), "영입 기록을 불러오고 있어요.");
        }

        private void Request(IEnumerator call, string notice)
        {
            busy = true;
            message = notice;
            dirty = true;
            StartCoroutine(call);
        }

        private void Failed(ApiError error)
        {
            // A write may have succeeded even when its response was lost. Reopen before another write.
            result = null;
            busy = false;
            message = error.message;
            dirty = true;
        }

        private void Received(FirstRecruitApi.Result data)
        {
            busy = false;
            if (data.status == "INELIGIBLE")
            {
                ShowCatalog();
                return;
            }
            if ((!data.Recruited && data.status != "AVAILABLE") || data.rolls == null ||
                data.rolls.Length == 0 || Array.Exists(data.rolls, r => r?.skills?.Length != 6))
            {
                Failed(new ApiError { message = "영입 기록을 확인할 수 없어요." });
                return;
            }

            result = data;
            selected = data.Recruited ? data.selectedRollNumber : data.rolls[^1].rollNumber;
            message = "";
            dirty = true;
            if (data.Recruited) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private static void ShowCatalog()
        {
            UIRouter.Close();
            UIRouter.Open("PaidRecruit");
        }

        private void Reroll()
        {
            if (busy || result == null || result.Recruited || result.remainingRerolls <= 0) return;
            Request(FirstRecruitApi.Reroll(result.rolls.Length, Received, Failed), "새 결과를 불러오고 있어요.");
        }

        private void Confirm()
        {
            if (busy || dialog == null) return;
            CloseDialog();
            Request(FirstRecruitApi.Confirm(selected, Received, Failed), "영입을 확정하고 있어요.");
        }

        private void CloseDialog()
        {
            if (dialog == null) return;
            Destroy(dialog.gameObject);
            dirty = true;
            dialog = null;
        }

        private void AskToRecruit()
        {
            if (busy || dialog != null || result == null || result.Recruited) return;
            dialog = ScreenKit.OverlayCanvas("Confirm recruitment", 500);
            var shade = Surface(dialog, "Modal backdrop", new Color32(7, 11, 19, 215));
            Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            var card = Surface(shade, "Contract", Panel);
            GuideTarget = card;
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            card.sizeDelta = new Vector2(484, 268);
            var title = kit.Ui.Text(card, "Title", $"{result.name} · 무료 영입", 30, Accent);
            Place(title.rectTransform, 26, 16, 432, 52);
            var body = kit.Ui.Text(card, "Selection",
                $"결과 {selected}번으로 영입할까요?\n확정하면 다른 결과로 바꿀 수 없어요.", 22, Ink);
            Place(body.rectTransform, 26, 74, 432, 82);
            var cancel = kit.Ui.CaptionButton(card, "Cancel", "다시 고르기", Control, Ink, CloseDialog, out _);
            var confirm = kit.Ui.CaptionButton(card, "Confirm", "영입 확정", Accent, CanvasColor, Confirm, out _);
            Place((RectTransform)cancel.transform, 26, 184, 210, 58);
            Place((RectTransform)confirm.transform, 248, 184, 210, 58);
        }

        private void Update()
        {
            if (dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
        }

        private void LateUpdate()
        {
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0 || (!dirty && size == lastSize)) return;
            lastSize = size;
            dirty = false;
            if (dialog == null) GuideTarget = null;
            ScreenKit.Clear(page);
            var view = new FirstRecruitView(page, kit.Ui, size);
            if (result == null)
            {
                GuideTarget = view.Status(message, busy, Reload);
                return;
            }
            view.Draw(result, portrait, selected, busy, message, number =>
            {
                if (busy || result.Recruited) return;
                selected = number;
                dirty = true;
            });
            if (result.Recruited)
                GuideTarget = view.Actions("일반 영입", ShowCatalog, "녹음실로", () => FindAnyObjectByType<AgencyHub>().GoToStudio());
            else
            {
                view.Actions($"다시 굴리기   {result.remainingRerolls}회 남음", Reroll,
                    $"{selected}번으로 무료 영입", AskToRecruit, !busy && result.remainingRerolls > 0, !busy);
                if (dialog == null) GuideTarget = view.Choices;
            }
        }
    }
}
