using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Training.TrainingApi;

namespace MusicTycoon.Features.Training
{
    [DisallowMultipleComponent]
    public sealed class TrainingScreen : MonoBehaviour
    {
        private RectTransform page, dialog;
        private TrainingView view;
        private Picture room;
        private Board board;
        private long shownQuote;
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
            var background = Ui.Fill(Ui.Node(transform, "Practice room"));
            room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(HubRoomId.Practice)?.GetTexture(HubFacilityLevels.GetLevel(HubRoomId.Practice));
            room.Radius = 0;
            room.FocusY = .45f;
            room.raycastTarget = true;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .75f), Image.Type.Simple).rectTransform);
            page = Ui.Node(background, "Training");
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
            if (busy && dialog != null) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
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
            notice = error?.message ?? "훈련 정보를 확인하지 못했어요.";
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
            refreshAfter = int.MaxValue;
            foreach (var member in data.artists)
            {
                if (member.status != "IDLE" && member.remainingSeconds > 0)
                    refreshAfter = Math.Min(refreshAfter, member.remainingSeconds);
            }
            foreach (var item in data.active)
                refreshAfter = Math.Min(refreshAfter, Math.Max(1, item.remainingSeconds));

            view.Completions(board, data);
            board = data;
            var preferred = requestedArtistId > 0 ? requestedArtistId : artist?.id;
            requestedArtistId = 0;
            var idle = Array.Find(data.artists, a => a.status == "IDLE");
            // Only a successful assignment may move the focus to the next available member.
            bool advance = message != null && data.active.Length < data.seatCapacity && idle != null;
            artist = advance ? idle : Array.Find(data.artists, a => a.id == preferred) ?? idle
                ?? (data.artists.Length == 0 ? null : data.artists[0]);
            skill = artist == null ? null : SelectedSkill(artist, !advance && artist.id == preferred ? skill : null);
            busy = false;
            dirty = true;
            notice = message;
            HubFacilityLevels.SetLevel(HubRoomId.Practice, data.practiceLevel);
            var texture = RoomBackground.Load(HubRoomId.Practice)?.GetTexture(data.practiceLevel);
            if (texture != room.Texture)
            {
                room.Texture = texture;
                room.SetAllDirty();
            }
            if (UIRouter.Current == gameObject) AgencyHub.SetTitle($"연습실 Lv.{data.practiceLevel}", null);
        }

        private Skill SelectedSkill(Artist member, Skill previous = null)
        {
            // Both the practice-room shortcut and an in-page tap should point at the actual session.
            var active = Array.Find(board.active, a => a.artistId == member.id);
            return (active == null ? null : Array.Find(member.skills, s => s.name == active.sessionName))
                ?? Array.Find(member.skills, s => s.id == previous?.id && !s.capped)
                ?? Array.Find(member.skills, s => !s.capped) ?? member.skills[0];
        }

        private bool Interactive => !busy && board != null && dialog == null;

        private void SelectArtist(Artist member)
        {
            if (!Interactive || member == artist) return;
            artist = member;
            skill = SelectedSkill(member);
            notice = null;
            dirty = true;
        }

        private void SelectSkill(Skill session)
        {
            if (!Interactive || artist.status != "IDLE" || session.capped) return;
            skill = session;
            notice = null;
            dirty = true;
        }

        private void CloseDialog()
        {
            if (dialog == null) return;
            dialog.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(dialog.gameObject);
            else DestroyImmediate(dialog.gameObject);
            dialog = null;
        }

        private void History()
        {
            if (Interactive) dialog = view.History(board.recent, CloseDialog);
        }

        private string Blocked()
        {
            if (artist == null) return "먼저 아티스트를 영입해 주세요.";
            if (board.active.Length >= board.seatCapacity) return "자리가 모두 찼어요";
            if (artist.status != "IDLE") return TrainingView.Status(artist.status);
            if (skill.capped) return "지금은 더 오르지 않아요";
            if (board.Quote < board.cost) return $"{board.cost - board.Quote:N0} 모자라요";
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
                StartCoroutine(Assign(started));
            });
        }

        private IEnumerator Assign(string started)
        {
            // A fast response can uncover another member's session under the second tap.
            // Send immediately and keep the modal input shield for the double-tap interval.
            double releaseAt = Time.realtimeSinceStartupAsDouble + .35;
            Board result = null;
            ApiError error = null;
            yield return TrainingApi.Start(artist, skill, board.cost, data => result = data, e => error = e);
            // Even a lost reply can follow a committed debit. Never replay the POST.
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            while (Time.realtimeSinceStartupAsDouble < releaseAt) yield return null;
            if (error != null) Failed(error);
            else Received(result, started);
        }

        private void Update()
        {
            if (busy || board == null) return;
            if (dialog == null && Time.realtimeSinceStartupAsDouble - receivedAt >= refreshAfter) Reload();
        }

        private void LateUpdate()
        {
            if (!busy && dialog == null && board != null && shownQuote != board.Quote)
            {
                shownQuote = board.Quote;
                dirty = true;
            }
            // Let the hub see the overlay for the entire Update phase, so Back closes only the modal.
            if (!busy && dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            var size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                if (Application.isPlaying) ScreenKit.Clear(page);
                else while (page.childCount > 0) DestroyImmediate(page.GetChild(0).gameObject);
                view.Draw(size, board, artist, skill, busy, notice, board == null ? null : Blocked());
                elapsed = -1;
            }
            if (board == null) return;
            view.Animate();
            int seconds = (int)(Time.realtimeSinceStartupAsDouble - receivedAt);
            if (elapsed == seconds) return;
            elapsed = seconds;
            view.Tick(seconds);
        }
    }
}
