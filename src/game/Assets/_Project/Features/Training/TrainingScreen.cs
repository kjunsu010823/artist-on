using System;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;
using static MusicTycoon.Features.Training.TrainingApi;

namespace MusicTycoon.Features.Training
{
    [DisallowMultipleComponent]
    public sealed class TrainingScreen : MonoBehaviour
    {
        private RectTransform page, dialog;
        private TrainingView view;
        private Board board;
        private Artist artist;
        private long requestedArtistId;
        private Skill skill;
        private Vector2 lastSize;
        private bool busy, dirty;
        private string notice;
        private double receivedAt;
        private int elapsed, refreshAfter;

        public static void OpenFor(long artistId)
        {
            if (artistId <= 0 || !GameSession.HasAgency || !UIRouter.Open("Training")) return;
            UIRouter.Current.GetComponent<TrainingScreen>().requestedArtistId = artistId;
        }

        private void Awake()
        {
            var background = Surface(transform, "Practice room", CanvasColor);
            Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            page = Node(background, "Training");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new TrainingView(page, SelectArtist, SelectSkill, Reload, History, Confirm);
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += SessionChanged;
            SessionChanged();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= SessionChanged;
            requestedArtistId = 0;
            StopAllCoroutines();
            CloseDialog();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && !busy) Reload();
        }

        private void SessionChanged()
        {
            StopAllCoroutines();
            busy = false;
            board = null;
            artist = null;
            skill = null;
            Reload();
        }

        private void Reload()
        {
            if (busy) return;
            CloseDialog();
            if (!GameSession.HasAgency)
            {
                Failed(new ApiError { message = "기획사에 로그인해 주세요." });
                return;
            }
            busy = dirty = true;
            notice = "연습실을 확인하고 있어요.";
            StartCoroutine(TrainingApi.Get(data => Received(data, null), Failed));
        }

        private void Failed(ApiError error)
        {
            // A lost response may already have charged the player. Require a fresh board before a second write.
            CloseDialog();
            board = null;
            busy = false;
            dirty = true;
            notice = error.message;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void Received(Board data, string message)
        {
            if (data?.artists == null || data.active == null || data.recent == null ||
                data.practiceLevel < 1 || data.seatCapacity < 1 || data.durationSeconds <= 0 || data.cost < 0 ||
                Array.Exists(data.artists, a => a == null || a.id <= 0 || string.IsNullOrEmpty(a.name) ||
                    a.skills?.Length != 6 || Array.Exists(a.skills, s => s == null || s.id <= 0 || s.rank < 0 || s.rank > 3)) ||
                Array.Exists(data.active, a => a == null || a.remainingSeconds < 0) ||
                Array.Exists(data.recent, r => r == null || r.beforeRank < 0 || r.beforeRank > 3 ||
                    r.afterRank < 0 || r.afterRank > 3))
            {
                Failed(new ApiError { message = "훈련 정보를 확인하지 못했어요." });
                return;
            }

            CloseDialog();
            // Timers are for display only. A slot is freed only after the server confirms completion.
            receivedAt = Time.realtimeSinceStartupAsDouble;
            // Jobs can finish while the practice room stays open.
            refreshAfter = Array.Exists(data.artists, a => a.status == "ON_GIG") ? 15 : int.MaxValue;
            foreach (var item in data.active)
                refreshAfter = Math.Min(refreshAfter, Math.Max(1, item.remainingSeconds));

            board = data;
            var requested = requestedArtistId > 0
                ? Array.Find(data.active, a => a.artistId == requestedArtistId) : null;
            var preferred = requestedArtistId > 0 ? requestedArtistId : artist?.id;
            requestedArtistId = 0;
            var previous = Array.Find(data.artists, a => a.id == preferred);
            artist = previous ?? Array.Find(data.artists, a => a.status == "IDLE")
                ?? (data.artists.Length == 0 ? null : data.artists[0]);
            // A room shortcut should focus the actual session, even when it isn't the first skill.
            skill = artist == null ? null :
                (requested != null && artist.id == requested.artistId
                    ? Array.Find(artist.skills, s => s.name == requested.sessionName)
                    : Array.Find(artist.skills, s => s.id == skill?.id)) ?? DefaultSkill(artist);
            busy = false;
            dirty = true;
            notice = message;
            HubFacilityLevels.SetLevel(HubRoomId.Practice, data.practiceLevel);
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private static Skill DefaultSkill(Artist member) =>
            Array.Find(member.skills, s => !s.capped) ?? member.skills[0];

        private bool Interactive => !busy && board != null && dialog == null;

        private void SelectArtist(Artist member)
        {
            if (!Interactive || member == artist) return;
            artist = member;
            skill = DefaultSkill(member);
            notice = null;
            dirty = true;
        }

        private void SelectSkill(Skill session)
        {
            if (!Interactive) return;
            skill = session;
            notice = null;
            dirty = true;
        }

        private void CloseDialog()
        {
            if (dialog != null) Destroy(dialog.gameObject);
            dialog = null;
        }

        private void History()
        {
            if (Interactive && board.recent.Length > 0) dialog = view.History(board.recent, CloseDialog);
        }

        private string Blocked()
        {
            if (artist == null) return "먼저 아티스트를 영입해 주세요.";
            if (board.active.Length >= board.seatCapacity) return "연습실 좌석이 가득 찼어요.";
            if (artist.status != "IDLE") return $"{artist.name} · {TrainingView.Status(artist.status)}";
            if (skill.capped) return "이 세션은 더 성장할 수 없어요.";
            if (board.balance < board.cost) return $"재화가 {board.cost - board.balance} 부족해요.";
            return null;
        }

        private void Confirm()
        {
            if (!Interactive || Blocked() != null) return;
            dialog = view.Confirm(board, artist, skill, CloseDialog, () =>
            {
                if (busy || dialog == null || Blocked() != null) return;
                CloseDialog();
                busy = dirty = true;
                dialog = view.Spending();
                string started = $"{artist.name} · {skill.name} 훈련 시작";
                StartCoroutine(TrainingApi.Start(artist, skill, board.cost, data => Received(data, started), Failed));
            });
        }

        private void Update()
        {
            if (busy || board == null) return;
            if (dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            if (dialog == null && Time.realtimeSinceStartupAsDouble - receivedAt >= refreshAfter) Reload();
        }

        private void LateUpdate()
        {
            var size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                ScreenKit.Clear(page);
                view.Draw(size, board, artist, skill, busy, notice, board == null ? null : Blocked());
                elapsed = -1;
            }
            if (board == null || board.active.Length == 0) return;
            int seconds = (int)(Time.realtimeSinceStartupAsDouble - receivedAt);
            if (elapsed == seconds) return;
            elapsed = seconds;
            view.Tick(seconds);
        }
    }
}
