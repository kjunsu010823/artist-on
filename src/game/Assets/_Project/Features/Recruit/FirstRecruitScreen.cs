using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Recruit
{
    [DisallowMultipleComponent]
    public sealed class FirstRecruitScreen : MonoBehaviour
    {
        private RectTransform page;
        private FirstRecruitApi.Result result;
        private int selected, reveal;
        private Vector2 lastSize;
        private bool dirty, busy, slow, confirming;
        private float showProgressAt, studioAt;
        private string message;

        internal bool Recruited => result?.Recruited == true && studioAt == 0;
        internal RectTransform GuideTarget { get; private set; }

        private void Awake()
        {
            var background = Ui.Fill(Ui.Node(transform, "Recruit background"));
            var room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(HubRoomId.Office)?.GetTexture(HubFacilityLevels.GetLevel(HubRoomId.Office));
            room.Radius = 0;
            room.FocusY = .65f;
            room.raycastTarget = true;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .78f), Image.Type.Simple).rectTransform);
            page = Ui.Node(background, "Recruit page");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
        }

        private void OnEnable()
        {
            AgencyHub.SetTitle("첫 영입", null);
            HubReadClient.SessionChanged += Reload;
            Reload();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= Reload;
            if (busy && confirming) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            StopAllCoroutines();
        }

        private void Reload()
        {
            StopAllCoroutines();
            result = null;
            studioAt = 0;
            reveal = selected = 0;
            if (GameSession.HasAgency)
                Request(FirstRecruitApi.Open(Received, Failed));
        }

        private void Request(IEnumerator call, bool confirm = false)
        {
            busy = dirty = true;
            confirming = confirm;
            slow = false;
            showProgressAt = Time.unscaledTime + .3f;
            foreach (var button in page.GetComponentsInChildren<Button>()) button.interactable = false;
            StartCoroutine(call);
        }

        private void Failed(ApiError error)
        {
            if (confirming) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            busy = slow = false;
            dirty = true;
            if (error?.code == "REROLL_LIMIT" && result != null)
            {
                result.remainingRerolls = 0;
                return;
            }
            // A write may already have succeeded. Only reopen the record on an explicit retry.
            result = null;
            message = error?.message ?? "영입 기록을 확인할 수 없어요.";
        }

        private void Received(FirstRecruitApi.Result data)
        {
            busy = slow = false;
            if (data?.status == "INELIGIBLE")
            {
                ShowCatalog();
                return;
            }
            if (data == null || (!data.Recruited && data.status != "AVAILABLE") ||
                data.rolls == null || data.rolls.Length is < 1 or > 4 ||
                Array.Exists(data.rolls, r => r?.skills?.Length != 6 || Array.Exists(r.skills, s => s == null)) ||
                (data.Recruited && !Array.Exists(data.rolls, r => r.rollNumber == data.selectedRollNumber)))
            {
                Failed(null);
                return;
            }

            // Reroll appends a card. The existing selection changes only on a tap.
            reveal = !data.Recruited && data.rolls.Length == (result?.rolls.Length ?? 0) + 1
                ? data.rolls[^1].rollNumber : 0;
            result = data;
            if (data.Recruited)
            {
                selected = data.selectedRollNumber;
                if (confirming && Application.isPlaying) studioAt = Time.unscaledTime + .5f;
                FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            }
            else if (!Array.Exists(data.rolls, r => r.rollNumber == selected))
                selected = data.rolls[0].rollNumber;
            dirty = true;
        }

        private static void ShowCatalog()
        {
            UIRouter.Close();
            UIRouter.Open("PaidRecruit");
        }

        private void Choose(int number)
        {
            if (busy || result == null || result.Recruited || selected == number) return;
            selected = number;
            dirty = true;
        }

        private void Reroll()
        {
            if (busy || result == null || result.Recruited || result.remainingRerolls <= 0) return;
            Request(FirstRecruitApi.Reroll(result.rolls.Length, Received, Failed));
        }

        private void Confirm()
        {
            if (busy || result == null || result.Recruited) return;
            Request(FirstRecruitApi.Confirm(selected, Received, Failed), confirm: true);
        }

        private void LateUpdate()
        {
            if (busy && !slow && Time.unscaledTime >= showProgressAt) slow = dirty = true;
            if (studioAt > 0 && Time.unscaledTime >= studioAt)
            {
                studioAt = 0;
                dirty = true;
            }
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0 || (!dirty && size == lastSize)) return;
            lastSize = size;
            dirty = false;
            ScreenKit.Clear(page);
            var view = new FirstRecruitView(page, size);
            if (result == null)
            {
                GuideTarget = view.Status(message, busy, slow, Reload);
                return;
            }
            view.Draw(result, selected, busy, reveal, Choose);
            reveal = 0;
            if (result.Recruited)
            {
                var studio = view.Completed(ShowCatalog, () => FindAnyObjectByType<AgencyHub>().GoToStudio(), Recruited);
                GuideTarget = Recruited ? studio : view.Choices;
            }
            else
            {
                view.Actions(result.remainingRerolls, selected, busy, slow, confirming, Reroll, Confirm);
                GuideTarget = view.Choices;
            }
        }
    }
}
