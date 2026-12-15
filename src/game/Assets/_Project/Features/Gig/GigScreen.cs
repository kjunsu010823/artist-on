using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Gig.GigApi;
using Offer = MusicTycoon.Features.Gig.GigApi.Gig;

namespace MusicTycoon.Features.Gig
{
    [DisallowMultipleComponent]
    public sealed class GigScreen : MonoBehaviour
    {
        private RectTransform page, dialog;
        private GigView view;
        private Board board;
        private Artist artist;
        private Skill skill;
        private Offer selectedOffer;
        private long preferredArtistId;
        private Vector2 lastSize;
        private string notice;
        private bool busy, dirty, roster;
        private double receivedAt;
        private int elapsed, refreshAfter;

        public static bool OpenRoster()
        {
            if (!GameSession.HasAgency || !UIRouter.Open("Gig")) return false;
            UIRouter.Current.GetComponent<GigScreen>().ShowRoster();
            return true;
        }

        public static void OpenOffersFor(long artistId)
        {
            if (artistId <= 0 || !GameSession.HasAgency || !UIRouter.Open("Gig")) return;
            var screen = UIRouter.Current.GetComponent<GigScreen>();
            screen.preferredArtistId = artistId;
            // Training may be stacked above this very roster. The router restores it instead of duplicating it.
            if (screen.roster) screen.EnterOffers();
        }

        private void ShowRoster()
        {
            roster = dirty = true;
            selectedOffer = null;
            notice = null;
            AgencyHub.SetTitle("아티스트 명단", null);
        }

        private void ShowOffers()
        {
            if (Interactive && artist?.status == "IDLE") EnterOffers();
        }

        private void EnterOffers()
        {
            roster = false;
            AgencyHub.SetTitle("일감 배정", ShowRoster);
            dirty = true;
            selectedOffer = null;
            notice = null;
        }

        private void Awake()
        {
            var background = Ui.Fill(Ui.Node(transform, "Gig board"));
            var room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(HubRoomId.Lounge)?.GetTexture(1);
            room.Radius = 0;
            room.FocusY = .45f;
            room.raycastTarget = true;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .75f), Image.Type.Simple).rectTransform);
            page = Ui.Node(background, "Gigs");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new GigView(page, SelectArtist, SelectSkill, Reload, History, SelectOffer, Send);
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += SessionChanged;
            SessionChanged();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= SessionChanged;
            preferredArtistId = artist?.id ?? 0;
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
            selectedOffer = null;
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
            selectedOffer = null;
            notice = error?.message ?? "일감 정보를 확인하지 못했어요.";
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

            foreach (var member in data.artists)
                if (member.remainingSeconds > 0 && member.status != "IDLE")
                    refreshAfter = Math.Min(refreshAfter, member.remainingSeconds);

            bool assigned = message != null;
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
            long previousId = preferredArtistId > 0 ? preferredArtistId : artist?.id ?? 0;
            preferredArtistId = 0;
            var previous = Array.Find(data.artists, a => a.id == previousId);
            var idle = Array.Find(data.artists, a => a.status == "IDLE");
            artist = (assigned ? idle ?? previous : previous ?? idle)
                ?? (data.artists.Length == 0 ? null : data.artists[0]);
            skill = artist == null ? null : (artist.id == previousId ? Array.Find(artist.skills, s => s.id == skill?.id) : null)
                ?? BestSkill(artist);
            // A background read may retain only an unchanged quote for the same member and tab.
            selectedOffer = assigned || selectedOffer == null || artist == null || artist.id != previousId ? null :
                Array.Find(data.gigs, g => g.id == selectedOffer.id && g.minutes == selectedOffer.minutes &&
                    g.pay == selectedOffer.pay && (g.sessionId == 0 || g.sessionId == skill.id) &&
                    data.Blocked(artist, g) == null);
            busy = false;
            dirty = true;
            notice = message;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        internal static Skill BestSkill(Artist member)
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
            if (roster) view.ChangePortrait(artist.name);
            artist = member;
            skill = BestSkill(member);
            ClearOffer();
        }

        private void SelectSkill(Skill session)
        {
            if (!Interactive || skill == session || !Array.Exists(artist.skills, s => s == session)) return;
            skill = session;
            ClearOffer();
        }

        private void ClearOffer()
        {
            selectedOffer = null;
            notice = null;
            dirty = true;
        }

        private void SelectOffer(Offer offer)
        {
            if (!Interactive || roster || board.Blocked(artist, offer) != null ||
                offer.sessionId != 0 && offer.sessionId != skill.id) return;
            selectedOffer = offer;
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

        private void Send(Offer quote)
        {
            // Only submit the offer whose terms are visible. Ignore simultaneous taps on other cards.
            if (!Interactive || roster || dirty || quote == null || selectedOffer != quote ||
                board.Blocked(artist, quote) != null) return;
            busy = dirty = true;
            selectedOffer = null;
            dialog = view.Sending();
            StartCoroutine(Assign(quote));
        }

        private IEnumerator Assign(Offer quote)
        {
            // Shield the next member even when a local server answers before a double tap has ended.
            double releaseAt = Time.realtimeSinceStartupAsDouble + .35;
            string message = $"{artist.name} · {quote.name} 시작";
            Board result = null;
            ApiError error = null;
            yield return GigApi.Start(artist, quote, data => result = data, e => error = e);
            while (Time.realtimeSinceStartupAsDouble < releaseAt) yield return null;
            if (error != null) Failed(error);
            else Received(result, message);
        }

        private void Update()
        {
            if (busy || board == null) return;
            if (dialog == null && Time.realtimeSinceStartupAsDouble - receivedAt >= refreshAfter) Reload();
        }

        private void LateUpdate()
        {
            if (!busy && dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                if (Application.isPlaying) ScreenKit.Clear(page);
                else while (page.childCount > 0) DestroyImmediate(page.GetChild(0).gameObject);
                view.Draw(size, board, artist, skill, selectedOffer, busy, notice, roster ? ShowOffers : null);
                elapsed = -1;
            }
            if (board == null) return;
            view.Animate();
            int seconds = (int)(Time.realtimeSinceStartupAsDouble - receivedAt);
            if (seconds == elapsed) return;
            elapsed = seconds;
            view.Tick(seconds);
        }
    }
}
