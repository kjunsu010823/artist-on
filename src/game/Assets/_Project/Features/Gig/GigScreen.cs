using System;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Gig.GigApi;
using static MusicTycoon.Features.Hub.HubWidgets;
using Offer = MusicTycoon.Features.Gig.GigApi.Gig;

namespace MusicTycoon.Features.Gig
{
    [DisallowMultipleComponent]
    public sealed class GigScreen : MonoBehaviour
    {
        [SerializeField] private Texture2D haram, sage, plum, navy;
        private RectTransform page, dialog;
        private GigView view;
        private Board board;
        private Artist artist;
        private Skill skill;
        private Vector2 lastSize;
        private string notice;
        private bool busy, dirty, roster;
        private double receivedAt;
        private int elapsed, refreshAfter;

        public static bool OpenRoster()
        {
            if (!GameSession.HasAgency || !UIRouter.Open("Gig")) return false;
            var screen = UIRouter.Current.GetComponent<GigScreen>();
            screen.roster = screen.dirty = true;
            return true;
        }

        private void ShowOffers()
        {
            if (!Interactive || artist?.status != "IDLE") return;
            roster = false;
            dirty = true;
            notice = null;
        }

        private void Awake()
        {
            var background = Surface(transform, "Gig board", CanvasColor);
            Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            page = Node(background, "Gigs");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new GigView(page, Portrait, SelectArtist, SelectSkill, Reload, History, Confirm);
        }

        private Texture2D Portrait(string name) => name switch
        {
            "하람" => haram,
            "세이지" => sage,
            "플럼" => plum,
            "네이비" => navy,
            _ => null
        };

        private void OnEnable()
        {
            HubReadClient.SessionChanged += SessionChanged;
            SessionChanged();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= SessionChanged;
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
            notice = "기획사 정보를 확인하고 있어요.";
            StartCoroutine(GigApi.Get(data => Received(data, null), Failed));
        }

        private void Failed(ApiError error)
        {
            // A lost reply can follow a successful assignment. Read the board before accepting another one.
            CloseDialog();
            board = null;
            busy = false;
            dirty = true;
            notice = error.message;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void Received(Board data, string message)
        {
            if (data == null || !data.Valid)
            {
                Failed(new ApiError { message = "일감 정보를 확인하지 못했어요." });
                return;
            }

            CloseDialog();
            receivedAt = Time.realtimeSinceStartupAsDouble;
            // Also recheck outside work that could release a member or a recording booth.
            refreshAfter = Array.Exists(data.artists, a => a.status == "TRAINING" || a.status == "PRODUCING")
                ? 15 : int.MaxValue;
            foreach (var item in data.active)
                refreshAfter = Math.Min(refreshAfter, Math.Max(1, item.remainingSeconds));

            if (message == null && board != null && data.recent.Length > 0)
            {
                var paid = Array.FindAll(data.recent, r => !Array.Exists(board.recent, old => old.id == r.id));
                if (paid.Length == 1)
                    message = $"{paid[0].artistName}  ·  {paid[0].gigName} 완료    보수 +{paid[0].pay:N0}";
                else if (paid.Length > 1)
                {
                    long total = 0;
                    foreach (var item in paid) total += item.pay;
                    message = $"일감 {paid.Length}건 완료    보수 합계 +{total:N0}";
                }
            }

            board = data;
            var previous = Array.Find(data.artists, a => a.id == artist?.id);
            artist = previous ?? Array.Find(data.artists, a => a.status == "IDLE")
                ?? (data.artists.Length == 0 ? null : data.artists[0]);
            skill = artist == null ? null : Array.Find(artist.skills, s => s.id == skill?.id) ?? BestSkill(artist);
            busy = false;
            dirty = true;
            notice = message;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private static Skill BestSkill(Artist member)
        {
            Skill best = member.skills[0];
            foreach (var item in member.skills)
                if (item.rank > best.rank || item.rank == best.rank && item.exp > best.exp) best = item;
            return best;
        }

        private bool Interactive => !busy && board != null && dialog == null;

        private void SelectArtist(Artist member)
        {
            if (!Interactive || member == artist) return;
            artist = member;
            SelectSkill(BestSkill(member));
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

        private void Confirm(Offer offer)
        {
            if (!Interactive || board.Blocked(artist, offer) != null) return;
            dialog = view.Confirm(artist, offer, board.agencyExp, CloseDialog, () =>
            {
                if (busy || dialog == null || board.Blocked(artist, offer) != null) return;
                CloseDialog();
                busy = dirty = true;
                dialog = view.Sending();
                string started = $"{artist.name}  ·  {offer.name} 시작    {offer.minutes}분 후 자동 정산";
                StartCoroutine(GigApi.Start(artist, offer, data => Received(data, started), Failed));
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
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                ScreenKit.Clear(page);
                view.Draw(size, board, artist, skill, busy, notice, roster ? ShowOffers : null);
                elapsed = -1;
            }
            if (board == null || board.active.Length == 0) return;
            int seconds = (int)(Time.realtimeSinceStartupAsDouble - receivedAt);
            if (seconds == elapsed) return;
            elapsed = seconds;
            view.Tick(seconds);
        }
    }
}
