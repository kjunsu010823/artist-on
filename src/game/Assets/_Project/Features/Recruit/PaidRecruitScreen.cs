using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;
using static MusicTycoon.Features.Recruit.PaidRecruitApi;

namespace MusicTycoon.Features.Recruit
{
    [DisallowMultipleComponent]
    public sealed class PaidRecruitScreen : MonoBehaviour
    {
        [SerializeField] private Texture2D sage, plum, navy;
        private RectTransform page, dialog;
        private PaidRecruitView view;
        private Board board;
        private Vector2 lastSize;
        private double expires;
        private string notice;
        private int sort, lastSeconds;
        private bool dirty, busy;

        private void Awake()
        {
            var background = Surface(transform, "Recruitment", CanvasColor);
            Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            page = Node(background, "Paid recruitment");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new PaidRecruitView(page, Portrait, SetSort, ShowCandidate, ShowRefresh, ShowRoster);
        }

        private Texture2D Portrait(string artist) => artist switch
        {
            "세이지" => sage,
            "플럼" => plum,
            "네이비" => navy,
            _ => null
        };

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

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && !busy) Reload();
        }

        private void Reload()
        {
            StopAllCoroutines();
            CloseDialog();
            board = null;
            dirty = true;
            busy = false;
            notice = "기획사에 다시 접속해 주세요.";
            if (GameSession.HasAgency)
                Request(Open(data => Received(data, ""), Failed), "후보를 불러오고 있어요.");
        }

        private void Request(IEnumerator call, string progress)
        {
            CloseDialog();
            // Keep the route and HUD alive while the server commits a purchase.
            if (board != null) dialog = view.Spending(progress);
            busy = dirty = true;
            notice = progress;
            StartCoroutine(call);
        }

        private void Failed(ApiError error)
        {
            // A lost response can follow a committed debit. Reopen the board before offering another write.
            CloseDialog();
            board = null;
            busy = false;
            dirty = true;
            notice = error.message;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void Received(Board data, string result)
        {
            if (data.boardId <= 0 || data.remainingSeconds < 0 || data.capacity <= 0 ||
                data.roster == null || data.roster.Length != data.ownedCount || data.items == null ||
                Array.Exists(data.items, item => item?.skills?.Length != 6 ||
                    Array.Exists(item.skills, s => s == null || s.rank < 0 || s.rank > 3)))
            {
                Failed(new ApiError { message = "후보 정보를 확인하지 못했어요." });
                return;
            }
            CloseDialog();
            board = data;
            expires = Time.realtimeSinceStartupAsDouble + Math.Max(1, data.remainingSeconds);
            busy = false;
            dirty = true;
            notice = result;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void SetSort(int index)
        {
            if (busy) return;
            sort = index;
            dirty = true;
        }

        private void CloseDialog()
        {
            if (dialog != null) Destroy(dialog.gameObject);
            dialog = null;
        }

        private bool CanOpen => board != null && dialog == null && !busy;

        private void ShowRoster()
        {
            if (CanOpen) dialog = view.Roster(board, CloseDialog);
        }

        private void ShowCandidate(Candidate candidate)
        {
            if (!CanOpen) return;
            dialog = view.Contract(board, candidate, CloseDialog, () =>
            {
                if (busy || dialog == null || board.Blocked(candidate) != null) return;
                Request(Confirm(candidate, data => Received(data, $"{candidate.name} 영입 완료  ·  잔액 {data.balance}"),
                    Failed), "계약을 확인하고 있어요.");
            });
        }

        private void ShowRefresh()
        {
            if (!CanOpen || board.Full || board.balance < board.refreshCost) return;
            dialog = view.RefreshOffer(board, CloseDialog, () =>
            {
                if (busy || dialog == null) return;
                Request(Refresh(board, data => Received(data, $"후보 교체 완료  ·  잔액 {data.balance}"),
                    Failed), "새 후보를 찾고 있어요.");
            });
        }

        private void Update()
        {
            if (busy || board == null) return;
            if (dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            // Never let a confirmation dialog silently change to a different roster or quote.
            if (Time.realtimeSinceStartupAsDouble >= expires)
            {
                CloseDialog();
                board = null;
                Request(Open(data => Received(data, "새 후보가 도착했어요."), Failed), "후보를 무료로 교체하고 있어요.");
            }
        }

        private void LateUpdate()
        {
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            int seconds = Math.Max(0, (int)Math.Ceiling(expires - Time.realtimeSinceStartupAsDouble));
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                ScreenKit.Clear(page);
                view.Draw(size, board, sort, notice, busy, Reload);
                lastSeconds = -1;
            }
            if (board == null || lastSeconds == seconds) return;
            lastSeconds = seconds;
            view.Countdown(seconds);
        }
    }
}
