using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using static MusicTycoon.Features.Facilities.FacilitiesApi;

namespace MusicTycoon.Features.Facilities
{
    [DisallowMultipleComponent]
    public sealed class FacilitiesScreen : MonoBehaviour
    {
        private RectTransform page;
        private FacilitiesView view;
        private Board board;
        private long shownQuote;
        private Facility pending;
        private Vector2 size;
        private string focus = "OFFICE", notice;
        private bool dirty, busy;
        private float refreshAt, acceptAfter;

        public static void OpenFor(string room)
        {
            if (!GameSession.HasAgency || !UIRouter.Open("Facilities")) return;
            var screen = UIRouter.Current.GetComponent<FacilitiesScreen>();
            screen.focus = room;
            screen.dirty = true;
        }

        private void Awake()
        {
            var background = Ui.Fill(Ui.Node(transform, "Facilities backdrop"));
            var room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(HubRoomId.Office)?.GetTexture(HubFacilityLevels.GetLevel(HubRoomId.Office));
            room.Radius = 0;
            room.FocusY = .45f;
            room.raycastTarget = true;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .8f)).rectTransform);
            page = Ui.Node(background, "Facility comparison");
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
            view.Close();
            if (busy && pending != null) FindAnyObjectByType<HubHudSync>()?.RefreshFacilities();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && !busy) Reload();
        }

        private void Reload()
        {
            StopAllCoroutines();
            view.Close();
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
            if (pending != null)
            {
                FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
                var improved = Array.Find(data.facilities, f => f.type == pending.type);
                if (improved.level > pending.level) view.Improved(pending);
            }
            view.Close();
            pending = null;
            board = data;
            data.ApplyLevels();
            refreshAt = Array.Exists(data.facilities, item => item.WaitingForTraining && !item.Maxed)
                ? Time.unscaledTime + 5 : float.PositiveInfinity;
            notice = message;
            busy = false;
            dirty = true;
        }

        private void Failed(ApiError error)
        {
            // A response can be lost after the debit. Read authoritative levels before allowing another upgrade.
            if (pending != null) FindAnyObjectByType<HubHudSync>()?.RefreshFacilities();
            view.Close();
            pending = null;
            board = null;
            busy = false;
            dirty = true;
            notice = error?.message ?? "시설 정보를 확인하지 못했어요.";
        }

        private void Select(Facility item)
        {
            if (busy || pending != null || Time.unscaledTime < acceptAfter || board == null ||
                !Array.Exists(board.facilities, f => f == item) || board.Blocked(item) != null) return;
            focus = item.type;
            pending = item;
            // An upgrade button and the confirmation can lie under the same finger.
            if (Application.isPlaying) acceptAfter = Time.unscaledTime + .25f;
            dirty = true;
        }

        private void Back()
        {
            if (pending == null) UIRouter.Close();
            else if (!busy)
            {
                view.Close();
                pending = null;
                if (Application.isPlaying) acceptAfter = Time.unscaledTime + .25f;
                dirty = true;
            }
        }

        private void Confirm()
        {
            if (busy || pending == null || board == null || Time.unscaledTime < acceptAfter || board.Blocked(pending) != null) return;
            busy = dirty = true;
            view.Lock();
            StartCoroutine(Submit(pending));
        }

        private IEnumerator Submit(Facility item)
        {
            // Send once. Keep the input shield even if the response beats a second tap.
            double until = Time.realtimeSinceStartupAsDouble + .35;
            Board result = null;
            ApiError error = null;
            yield return Upgrade(item, data => result = data, e => error = e);
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
            if (error != null) Failed(error);
            else Receive(result, $"{item.Name} Lv.{item.level + 1} 개선 완료");
        }

        private void LateUpdate()
        {
            if (!busy && pending == null && board != null && shownQuote != board.Quote)
            {
                shownQuote = board.Quote;
                dirty = true;
            }
            // Let the hub see the overlay for the entire Update pass, including Android Back.
            if (pending != null && !busy && Input.GetKeyDown(KeyCode.Escape)) Back();
            if (!busy && board != null && pending == null && Time.unscaledTime >= refreshAt)
            {
                busy = true;
                StartCoroutine(Get(data => Receive(data, notice), Failed));
            }
            if (page.rect.width < 1 || page.rect.height < 1) return;
            if (dirty || size != page.rect.size)
            {
                size = page.rect.size;
                dirty = false;
                view.Render(board, focus, notice, pending, busy);
            }
            view.Animate();
        }
    }
}
