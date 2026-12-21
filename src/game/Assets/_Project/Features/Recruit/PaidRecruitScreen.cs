using System;
using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Recruit.PaidRecruitApi;

namespace MusicTycoon.Features.Recruit
{
    [DisallowMultipleComponent]
    public sealed class PaidRecruitScreen : MonoBehaviour
    {
        private RectTransform page, dialog;
        private PaidRecruitView view;
        private Board board;
        private long shownQuote;
        private Vector2 lastSize;
        private double expires, showProgressAt;
        private string notice, progress;
        private int sort, lastSeconds;
        private long selectedId;
        private bool dirty, busy, flip;

        private void Awake()
        {
            var background = HubWidgets.Surface(transform, "Recruitment", Theme.Alpha(Theme.Bg, .84f));
            Ui.Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            page = Ui.Node(background, "Paid recruitment");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new PaidRecruitView(page, SetSort, Select, ShowCandidate, ShowRefresh, ShowRoster);
        }

        private void OnEnable()
        {
            AgencyHub.SetTitle("영입", null);
            HubReadClient.SessionChanged += Reload;
            Reload();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= Reload;
            if (busy && dialog != null) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            StopAllCoroutines();
            CloseDialog();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && !busy) Reload();
        }

        private void Reload()
        {
            StopAllCoroutines();
            busy = false;
            if (GameSession.HasAgency) LoadBoard("");
            else Failed(new ApiError { message = "기획사에 다시 접속해 주세요." });
        }

        private void LoadBoard(string result, Candidate requote = null, bool refreshOffer = false)
        {
            CloseDialog();
            board = null;
            notice = "";
            dirty = true;
            Request(Open(data =>
            {
                Received(data, result);
                if (board == null) return;
                if (requote != null)
                {
                    // Never carry a prior confirmation across a board rotation.
                    var fresh = Array.Find(board.items, c => c.id == requote.id && c.artistId == requote.artistId);
                    if (fresh != null && !fresh.recruited) ContractOffer(fresh, result);
                    else notice = Changed;
                }
                else if (refreshOffer && CanRefresh) RefreshOffer(result);
            }, Failed), "후보를 불러오고 있어요.");
        }

        private const string Changed = "후보 목록이 바뀌었어요";
        private const string PriceChanged = "금액이 바뀌었어요. 새 금액을 확인해 주세요.";

        private void Request(IEnumerator call, string message)
        {
            // Keep the modal above the HUD and lock it before starting the network operation.
            busy = true;
            progress = message;
            showProgressAt = Time.realtimeSinceStartupAsDouble + .3;
            if (dialog != null)
            {
                // Keep newly laid-out controls locked if the device rotates before the response.
                dialog.gameObject.AddComponent<CanvasGroup>().interactable = false;
                foreach (var button in dialog.GetComponentsInChildren<Button>()) button.interactable = false;
            }
            StartCoroutine(call);
        }

        private void PurchaseFailed(ApiError error, Candidate quoted)
        {
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            // Only read the current board. Never replay a debit, even if its response was lost.
            if (error?.code == "RECRUIT_BOARD_CHANGED")
            {
                flip = true;
                LoadBoard(Changed);
            }
            else if (error?.code == "RECRUIT_PRICE_CHANGED")
                LoadBoard(PriceChanged, quoted, quoted == null);
            else Failed(error);
        }

        private void Failed(ApiError error)
        {
            CloseDialog();
            board = null;
            busy = flip = false;
            dirty = true;
            notice = error?.message ?? "후보 정보를 확인하지 못했어요.";
        }

        private void Purchased(Board data)
        {
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            Received(data, "");
        }

        private void Received(Board data, string result)
        {
            if (data == null || data.boardId <= 0 || data.remainingSeconds < 0 || data.capacity <= 0 ||
                data.roster == null || data.roster.Length != data.ownedCount || data.items == null ||
                Array.Exists(data.items, item => item?.skills?.Length != 6 ||
                    Array.Exists(item.skills, s => s == null || s.rank < 0 || s.rank > 3)))
            {
                Failed(null);
                return;
            }
            CloseDialog();
            board = data;
            expires = Time.realtimeSinceStartupAsDouble + Math.Max(1, data.remainingSeconds);
            busy = false;
            dirty = true;
            notice = result;
        }

        private void SetSort(int index)
        {
            if (!CanOpen || sort == index) return;
            sort = index;
            selectedId = 0;
            dirty = true;
        }

        private void Select(Candidate item)
        {
            if (!CanOpen || selectedId == item.id) return;
            selectedId = item.id;
            dirty = true;
        }

        private void Dismiss()
        {
            if (!busy) CloseDialog();
        }

        private void CloseDialog()
        {
            if (dialog == null) return;
            dialog.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(dialog.gameObject);
            else DestroyImmediate(dialog.gameObject);
            dialog = null;
        }

        private bool CanOpen => board != null && dialog == null && !busy;
        private bool CanRefresh => CanOpen && !board.Full && board.Quote >= board.refreshCost;

        private void ShowRoster()
        {
            if (CanOpen) dialog = view.Roster(board, Dismiss);
        }

        private void ShowCandidate(Candidate candidate)
        {
            if (!CanOpen || !Array.Exists(board.items, c => c == candidate)) return;
            ContractOffer(candidate, null);
        }

        private void ContractOffer(Candidate candidate, string message)
        {
            Select(candidate);
            var quoted = board;
            dialog = view.Contract(quoted, candidate, Dismiss, () =>
            {
                if (busy || dialog == null || board != quoted || board.Blocked(candidate) != null || Expired()) return;
                Request(Confirm(candidate, Purchased, error => PurchaseFailed(error, candidate)), "영입하는 중…");
            }, message);
        }

        private void ShowRefresh()
        {
            if (CanRefresh) RefreshOffer(null);
        }

        private void RefreshOffer(string message)
        {
            var quoted = board;
            dialog = view.RefreshOffer(quoted, Dismiss, () =>
            {
                if (busy || dialog == null || board != quoted || Expired()) return;
                Request(Refresh(quoted, data =>
                {
                    flip = true;
                    Purchased(data);
                }, error => PurchaseFailed(error, null)), "교체하는 중…");
            }, message);
        }

        private bool Expired()
        {
            if (Time.realtimeSinceStartupAsDouble < expires) return false;
            flip = true;
            LoadBoard("새 후보가 도착했어요.");
            return true;
        }

        private void Update()
        {
            if (!busy)
            {
                if (board != null) Expired();
                return;
            }
            if (progress == null || Time.realtimeSinceStartupAsDouble < showProgressAt) return;
            if (dialog != null)
            {
                var button = dialog.GetComponentsInChildren<Button>().FirstOrDefault(b =>
                    b.name == "계약 확정" || b.name == "교체 확정");
                if (button != null) button.GetComponentInChildren<Text>().text = progress;
            }
            else
            {
                notice = progress;
                dirty = true;
            }
            progress = null;
        }

        private void LateUpdate()
        {
            if (!busy && dialog == null && board != null && shownQuote != board.Quote)
            {
                shownQuote = board.Quote;
                dirty = true;
            }
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            int seconds = Math.Max(0, (int)Math.Ceiling(expires - Time.realtimeSinceStartupAsDouble));
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                if (Application.isPlaying) ScreenKit.Clear(page);
                else while (page.childCount > 0) DestroyImmediate(page.GetChild(0).gameObject);
                selectedId = view.Draw(size, board, sort, selectedId, notice, busy, Reload, flip);
                if (board != null) flip = false;
                lastSeconds = -1;
            }
            if (board == null || lastSeconds == seconds) return;
            lastSeconds = seconds;
            view.Countdown(seconds);
        }
    }
}
