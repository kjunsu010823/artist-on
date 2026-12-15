using System;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using static MusicTycoon.Features.Facilities.FacilitiesApi;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Facilities
{
    [DisallowMultipleComponent]
    public sealed class FacilitiesScreen : MonoBehaviour
    {
        private RectTransform page;
        private FacilitiesView view;
        private Board board;
        private Facility pending;
        private Vector2 size;
        private string focus, notice;
        private bool dirty, busy;
        private float refreshAt;

        public static void OpenFor(string room)
        {
            if (!GameSession.HasAgency || !UIRouter.Open("Facilities")) return;
            var screen = UIRouter.Current.GetComponent<FacilitiesScreen>();
            screen.focus = room;
            screen.dirty = true;
        }

        private void Awake()
        {
            var background = Surface(transform, "Facilities backdrop", CanvasColor);
            Fill(background);
            background.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            page = Node(background, "Facility comparison");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new FacilitiesView(page, Select, Confirm, Back, Reload);
        }

        private void OnEnable()
        {
            AgencyHub.SetTitle("시설 개선", Back);
            HubReadClient.SessionChanged += Reload;
            Reload();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= Reload;
            StopAllCoroutines();
            if (busy && pending != null) FindAnyObjectByType<HubHudSync>()?.RefreshFacilities();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && !busy) Reload();
        }

        private void Reload()
        {
            StopAllCoroutines();
            pending = null;
            board = null;
            busy = GameSession.HasAgency;
            notice = busy ? "시설 정보를 불러오고 있어요." : "기획사에 다시 접속해 주세요.";
            dirty = true;
            if (busy) StartCoroutine(Get(data => Receive(data, ""), Failed));
        }

        private void Receive(Board data, string message)
        {
            if (data == null || !data.Valid)
            {
                Failed(new ApiError { message = "시설 정보를 확인하지 못했어요." });
                return;
            }
            pending = null;
            board = data;
            data.ApplyLevels();
            refreshAt = Array.Exists(data.facilities, item => item.trainingBlocked)
                ? Time.unscaledTime + 5 : float.PositiveInfinity;
            notice = message;
            busy = false;
            dirty = true;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void Failed(ApiError error)
        {
            // A response can be lost after the debit. Read authoritative levels before allowing another upgrade.
            pending = null;
            board = null;
            busy = false;
            dirty = true;
            notice = error.message;
            FindAnyObjectByType<HubHudSync>()?.RefreshFacilities();
        }

        private void Select(Facility item)
        {
            if (busy || pending != null || board == null || board.Blocked(item) != null) return;
            focus = item.type;
            pending = item;
            dirty = true;
        }

        private void Back()
        {
            if (pending == null) UIRouter.Close();
            else if (!busy)
            {
                pending = null;
                dirty = true;
            }
        }

        private void Confirm()
        {
            if (busy || pending == null) return;
            var item = pending;
            busy = dirty = true;
            StartCoroutine(Upgrade(item,
                data => Receive(data, $"{item.Name} Lv.{item.level + 1} 개선 완료"), Failed));
        }

        private void LateUpdate()
        {
            if (!busy && board != null && pending == null && Time.unscaledTime >= refreshAt)
            {
                busy = true;
                StartCoroutine(Get(data => Receive(data, notice), Failed));
            }
            if (page.rect.width < 1 || page.rect.height < 1 || (!dirty && size == page.rect.size)) return;
            size = page.rect.size;
            dirty = false;
            view.Render(board, focus, notice, pending, busy);
        }
    }
}
