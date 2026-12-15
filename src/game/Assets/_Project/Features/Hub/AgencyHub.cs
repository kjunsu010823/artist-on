using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Auction;
using MusicTycoon.Features.Playback;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Training;
using MusicTycoon.Features.Unlock;
using MusicTycoon.Features.Facilities;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Notification;
using MusicTycoon.Features.Tutorial;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Hub
{
    [DisallowMultipleComponent, RequireComponent(typeof(Canvas))]
    public sealed class AgencyHub : MonoBehaviour
    {
        private readonly struct Room
        {
            public readonly HubRoomId Id;
            public readonly string Name, Action, Route;
            public readonly Rect Bounds;

            public Room(HubRoomId id, string name, Rect bounds, string action, string route)
            {
                Id = id;
                Name = name;
                Bounds = bounds;
                Action = action;
                Route = route;
            }
        }

        // The field prototype's room bounds are normalized from the top-left of the building image.
        private static readonly Room[] Rooms =
        {
            new(HubRoomId.Studio, "녹음실", new Rect(.027f, .218f, .467f, .256f), "곡 제작", "Production"),
            new(HubRoomId.Office, "기획실", new Rect(.520f, .218f, .453f, .256f), "아티스트 영입", "Recruit"),
            new(HubRoomId.Lounge, "대기실", new Rect(.028f, .503f, .421f, .267f), "아티스트 명단", "Artist"),
            new(HubRoomId.Practice, "연습실", new Rect(.562f, .503f, .411f, .267f), "훈련 배정", "Training")
        };

        private Canvas canvas;
        private RectTransform body, hudSafe, view, overview, notice, exitDialog;
        private HubHeader header;
        private RectTransform pageBack;
        private UIRouter.Entry displayed;
        private string displayedTitle;
        private readonly UIRouter.Entry roomTitle = new(null);
        private static AgencyHub active;
        private Text noticeText, actionLabel, upgradeLabel;
        private RawImage art, scenery;
        private RenderTexture softened;
        private RectTransform upgrade, gigs, action;
        private HubGoals goals;
        private HubActivities activities;
        private HubShortcuts links;
        private HubWalkers walkers;
        private FirstReleaseTutorial tutorial;
        private HubHudSync sync;
        private bool guiding, home;
        private bool reloadArtists;
        private int loadedVersion = -1;
        private float retryLinks;
        private Coroutine loading;
        private readonly Button[] hotspots = new Button[Rooms.Length];
        private readonly RawImage[] facades = new RawImage[Rooms.Length];
        private readonly RoomBackground[] interiors = new RoomBackground[Rooms.Length];
        private Texture2D building;
        private int selected = -1;
        private Rect previousSafe, previousCanvas;
        private bool layoutDirty = true;
        private float hideNoticeAt;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            sync = GetComponent<HubHudSync>();
            var ui = new HubWidgets(Theme.Regular);
            building = Resources.Load<Texture2D>("Hub/AgencyBuilding");
            for (int i = 0; i < Rooms.Length; i++)
                interiors[i] = RoomBackground.Load(Rooms[i].Id);

            var backdrop = Surface(transform, "Agency backdrop", CanvasColor);
            backdrop.SetAsFirstSibling();
            Fill(backdrop);
            body = Node(backdrop, "Safe play area");
            scenery = Ui.Fill(Node(body, "Building backdrop")).gameObject.AddComponent<RawImage>();
            scenery.raycastTarget = false;
            scenery.color = Theme.Alpha(Color.white, .3f);
            view = Node(body, "Room view");
            art = Node(view, "Room artwork").gameObject.AddComponent<RawImage>();
            art.raycastTarget = false;
            upgrade = (RectTransform)ui.CaptionButton(view, "Room upgrade", "시설 개선", Panel, Accent,
                () => FacilitiesScreen.OpenFor(Rooms[selected].Id.ToString().ToUpperInvariant()), out upgradeLabel).transform;
            gigs = (RectTransform)ui.CaptionButton(view, "Gig board entry", "일감 배정", Panel, Accent,
                () => OpenRoute("Gig", "일감 배정"), out _).transform;
            overview = Ui.Fill(Node(body, "Hub cards"));
            activities = new HubActivities(overview, id => ShowRoom(Array.FindIndex(Rooms, r => r.Id == id)));
            links = new HubShortcuts(overview, () => OpenRoute("Auction", "FA 경매"),
                () => OpenRoute("Showcase", "음반 진열장"));
            for (int i = 0; i < Rooms.Length; i++)
            {
                int index = i;
                Room room = Rooms[i];
                facades[i] = Node(art.transform, room.Id + " facade").gameObject.AddComponent<RawImage>();
                facades[i].raycastTarget = false;
                hotspots[i] = ui.Button(art.transform, room.Route + " room", Color.clear, () => ShowRoom(index));
                activities.AddRoom((RectTransform)hotspots[i].transform, room.Id, room.Name);
            }
            RectTransform RoomArea(HubRoomId id) =>
                (RectTransform)hotspots[Array.FindIndex(Rooms, room => room.Id == id)].transform;
            walkers = new HubWalkers(RoomArea(HubRoomId.Studio), RoomArea(HubRoomId.Office),
                RoomArea(HubRoomId.Lounge), RoomArea(HubRoomId.Practice));
            action = (RectTransform)ui.CaptionButton(view, "Room action", "", Accent, CanvasColor,
                () => OpenRoute(Rooms[selected].Route, Rooms[selected].Action), out actionLabel).transform;

            // Keep the HUD reachable above registered feature screens. Only its buttons intercept touches.
            hudSafe = Node(transform, "Safe HUD area");
            header = new HubHeader(hudSafe, () => FacilitiesScreen.OpenFor("OFFICE"), Back,
                () => OpenRoute("Mail", "우편함"), () => OpenRoute("Notification", "알림함"), OpenSettings);
            notice = Surface(hudSafe, "Route status", new Color32(69, 57, 46, 252));
            noticeText = ui.Text(notice, "Message", "", 21, Ink, TextAnchor.MiddleCenter);
            Fill(noticeText.rectTransform);
            notice.gameObject.SetActive(false);
            goals = new HubGoals(overview, hudSafe, GoToGoal);
            tutorial = gameObject.AddComponent<FirstReleaseTutorial>();
            ShowRoom(-1);
            gameObject.AddComponent<NotificationFeed>().Initialize(hudSafe, ui, OverlayVisible);
        }

        private void OnEnable()
        {
            active = this;
            HubHudState.Changed += RefreshHud;
            HubFacilityLevels.Changed += RefreshRoomArt;
            GameSession.SignedOut += ResetHub;
            RefreshHud();
            RefreshRoomArt();
            layoutDirty = true;
        }

        private void OnDisable()
        {
            if (active == this) active = null;
            CloseExit();
            goals.Close();
            StopLoading();
            home = false;
            if (softened != null)
            {
                scenery.texture = null;
                softened.Release();
                if (Application.isPlaying) Destroy(softened);
                else DestroyImmediate(softened);
                softened = null;
            }
            HubHudState.Changed -= RefreshHud;
            HubFacilityLevels.Changed -= RefreshRoomArt;
            GameSession.SignedOut -= ResetHub;
        }

        private void RefreshHud()
        {
            header.Refresh(HubHudState.Current, HubReadClient.IsPreviewSession, HubHudState.ConnectionLost);
            RefreshCards();
            RefreshUpgrade();
            layoutDirty = true;
        }

        private void RefreshCards()
        {
            bool available = GameSession.HasAgency && !HubReadClient.IsPreviewSession;
            bool showProgress = selected < 0 && !guiding && !HubReadClient.IsPreviewSession;
            links.Show(available);
            if (activities.Refresh(HubHudState.Current, showProgress)) reloadArtists = true;
            goals.Refresh(HubHudState.Current, links.Songs, showProgress);
        }

        private void GoToGoal(HubGoal goal)
        {
            switch (goal.code)
            {
                case "FIRST_RECRUIT": OpenRoute("Recruit", "첫 아티스트 영입"); break;
                case "RECRUIT": OpenRoute("PaidRecruit", "아티스트 영입"); break;
                case "TRAIN": OpenRoute("Training", "훈련"); break;
                case "EARN": OpenRoute("Gig", "일감 배정"); break;
                case "UPGRADE_OFFICE": FacilitiesScreen.OpenFor("OFFICE"); break;
                case "AGENCY_LEVEL":
                case "CHALLENGE":
                case "FIRST_SONG":
                case "RECORDING":
                case "RELEASE":
                    var match = Array.Find(links.Songs?.songs ?? Array.Empty<SongsApi.Song>(),
                        song => song.genreName == goal.genreName && song.unlockOrder == goal.unlockOrder);
                    ProductionScreen.RequestedGenre = match?.genreId ?? 0;
                    OpenRoute("Production", "곡 제작");
                    break;
            }
        }

        // Only fetch secondary read models on entry or after expiry. HUD notifications do not trigger them.
        private void UpdateHome()
        {
            bool nowHome = selected < 0 && UIRouter.Top == null;
            bool entering = !home && nowHome;
            if (home != nowHome)
            {
                home = nowHome;
                overview.gameObject.SetActive(home);
                if (!home)
                {
                    goals.Close();
                    StopLoading();
                }
            }
            if (guiding != tutorial.IsGuiding)
            {
                guiding = tutorial.IsGuiding;
                RefreshCards();
                if (!guiding) sync?.RefreshSoon();
            }
            if (!home) return;
            if (entering) sync?.RefreshSoon();
            if (activities.Tick()) sync?.RefreshSoon();
            if (!Application.isPlaying || !GameSession.IsLoggedIn || !GameSession.HasAgency ||
                HubReadClient.IsPreviewSession) return;
            bool expired = links.Tick();
            if (expired) retryLinks = Time.unscaledTime;
            if (entering || loadedVersion != GameSession.Version ||
                loading == null && retryLinks > 0 && Time.unscaledTime >= retryLinks)
            {
                StopLoading();
                loadedVersion = GameSession.Version;
                retryLinks = 0;
                loading = StartCoroutine(LoadHome());
            }
            else if (reloadArtists && loading == null)
            {
                loading = StartCoroutine(LoadArtists());
            }
        }

        private void StopLoading()
        {
            if (loading != null) StopCoroutine(loading);
            loading = null;
        }

        private System.Collections.IEnumerator LoadHome()
        {
            void Retry(ApiError _) => retryLinks = Time.unscaledTime + 15;
            yield return AuctionApi.Get(ApplyAuction, Retry);
            yield return SongsApi.Get(ApplySongs, Retry);
            yield return LoadArtists();
        }

        private System.Collections.IEnumerator LoadArtists()
        {
            reloadArtists = false;
            yield return TrainingApi.Get(ApplyArtists, _ => retryLinks = Time.unscaledTime + 15);
            loading = null;
        }

        private void ApplyAuction(AuctionApi.Board data)
        {
            if (data == null || !data.Valid)
            {
                retryLinks = Time.unscaledTime + 15;
                return;
            }
            links.SetAuction(data);
            // A server timestamp rounded to seconds can still show zero just before rollover.
            if (data.remainingSeconds == 0) retryLinks = Time.unscaledTime + 2;
        }

        private void ApplySongs(SongsApi.Showcase data)
        {
            if (data == null) return;
            links.SetSongs(data);
            RefreshCards();
        }

        private void ApplyArtists(TrainingApi.Board data) => walkers.Refresh(data?.artists);

        /// <summary>Sets the active page's title and one-step back action. Pass null to restore its defaults.</summary>
        public static void SetTitle(string title, Action onBack)
        {
            var page = UIRouter.Top ?? active?.roomTitle;
            if (page == null) return;
            page.Title = title;
            page.OnBack = onBack;
        }

        private void LateUpdate()
        {
            UpdateHome();
            var page = UIRouter.Top ?? roomTitle;
            if (page == displayed && page.Title == displayedTitle) return;
            displayed = page;
            displayedTitle = page.Title;
            // The current KitPage already supplies its own live title and back button in an 84-unit row.
            // Share that row until those screens adopt SetTitle. Their body still starts below the row.
            pageBack = null;
            if (page.Title == null && page.Id is ("Production" or "Showcase" or "Settings") && page.View != null)
            {
                var safe = page.View.GetComponentInChildren<SafePage>();
                if (safe != null && safe.transform.Find("뒤로") is RectTransform back)
                {
                    safe.BelowHud = false;
                    var area = (RectTransform)safe.transform;
                    area.offsetMax = new Vector2(area.offsetMax.x, 0);
                    pageBack = back;
                }
            }
            string title = page.Title ?? (page.Id switch
            {
                "Recruit" => "첫 아티스트 영입",
                "PaidRecruit" or "RecruitCatalog" => "아티스트 영입",
                "Training" => "훈련",
                "Gig" => "일감 배정",
                "Facilities" => "시설 개선",
                "Auction" => "FA 경매",
                "Mail" => "우편함",
                "Notification" => "알림함",
                "Production" or "ProductionPreview" => "곡 제작",
                "Showcase" => "음반 진열장",
                "Settings" => "설정",
                _ => selected >= 0 ? Rooms[selected].Name : null
            });
            header.Navigate(title, pageBack != null);
        }

        private void Back()
        {
            if (goals.Expanded)
            {
                goals.Close();
                return;
            }
            var page = UIRouter.Top ?? roomTitle;
            if (page.OnBack != null) page.OnBack();
            else if (!UIRouter.Close() && selected >= 0) ShowRoom(-1);
        }

        private void AskExit()
        {
            exitDialog = ScreenKit.OverlayCanvas("Exit confirmation", 500);
            var shade = Ui.Fill(Ui.Node(exitDialog, "Dismiss"));
            Ui.Touch(shade, CloseExit).GetComponent<Image>().color = Theme.Alpha(Theme.Bg, .78f);
            var panel = Ui.Card(exitDialog, "Exit dialog");
            panel.sizeDelta = new Vector2(480, 224);
            Ui.Line(panel, "게임을 종료할까요?", Theme.Heading, Theme.Ink, 20, 26, 440, 68,
                true, TextAnchor.MiddleCenter);
            Ui.Place(Ui.Button(panel, "취소", ButtonKind.Secondary, "취소", click: CloseExit), 24, 126, 210, 72);
            Ui.Place(Ui.Button(panel, "종료", ButtonKind.Primary, "종료", click: Application.Quit), 246, 126, 210, 72);
        }

        private void CloseExit()
        {
            if (exitDialog == null) return;
            Destroy(exitDialog.gameObject);
            exitDialog = null;
        }

        private void OpenSettings()
        {
            if (HubReadClient.IsPreviewSession)
            {
                GameSession.SignOut();
                LoginOverlay.Open();
                return;
            }
            OpenRoute("Settings", "설정");
        }

        private void ResetHub()
        {
            StopLoading();
            links.Reset();
            walkers.Refresh(null);
            BgmPlayer.PlayMix(null);
            HubFacilityLevels.Clear();
            CloseExit();
            ReturnHome();
        }

        private void ReturnHome()
        {
            UIRouter.CloseAll();
            ShowRoom(-1);
            sync?.RefreshSoon();
        }

        public void GoToStudio()
        {
            UIRouter.CloseAll();
            ShowRoom(System.Array.FindIndex(Rooms, room => room.Id == HubRoomId.Studio));
        }

        internal RectTransform HomeButton => pageBack != null && pageBack.gameObject.activeInHierarchy ? pageBack : header.Back;

        internal RectTransform GuideTarget(HubRoomId room, out bool inside)
        {
            int index = System.Array.FindIndex(Rooms, item => item.Id == room);
            inside = selected == index;
            if (inside) return action;
            // Another room may already be open when the server returns the first-release step.
            return selected >= 0 ? HomeButton : (RectTransform)hotspots[index].transform;
        }

        private void OpenRoute(string route, string label)
        {
            notice.gameObject.SetActive(false);
            if (route == "Artist" && GameSession.HasAgency && !HubReadClient.IsPreviewSession && GigScreen.OpenRoster())
                return;
            if (route == "Training" && HubReadClient.IsPreviewSession)
            {
                noticeText.text = "로그인하면 훈련을 시작할 수 있어요.";
                notice.gameObject.SetActive(true);
                hideNoticeAt = Time.unscaledTime + 3f;
                return;
            }
            if (route == "Production" && HubReadClient.IsPreviewSession)
                route = "ProductionPreview";
            if (route == "Recruit" && HubReadClient.IsPreviewSession)
                route = "RecruitCatalog";
            if (UIRouter.Open(route))
                return;
            noticeText.text = label + " 화면 연결 대기 중";
            notice.gameObject.SetActive(true);
            hideNoticeAt = Time.unscaledTime + 3f;
        }

        private void ShowRoom(int index)
        {
            selected = index;
            bool atHome = index < 0;
            overview.gameObject.SetActive(atHome);
            scenery.gameObject.SetActive(atHome);
            goals.Close();
            RefreshCards();
            action.gameObject.SetActive(!atHome);
            roomTitle.Title = null;
            roomTitle.OnBack = null;
            displayed = null;
            if (!atHome)
                actionLabel.text = Rooms[index].Action;
            for (int i = 0; i < Rooms.Length; i++)
                hotspots[i].gameObject.SetActive(atHome);
            notice.gameObject.SetActive(false);
            RefreshRoomArt();
            layoutDirty = true;
        }

        private void RefreshUpgrade()
        {
            bool inRoom = selected >= 0 && GameSession.HasAgency && !HubReadClient.IsPreviewSession;
            bool visible = inRoom && Rooms[selected].Id != HubRoomId.Lounge;
            gigs.gameObject.SetActive(inRoom && Rooms[selected].Id == HubRoomId.Lounge);
            upgrade.gameObject.SetActive(visible);
            if (visible)
                upgradeLabel.text = $"시설 개선    Lv.{HubFacilityLevels.GetLevel(Rooms[selected].Id)}";
        }

        private void RefreshRoomArt()
        {
            RefreshUpgrade();
            art.texture = selected < 0 ? building
                : interiors[selected]?.GetTexture(HubFacilityLevels.GetLevel(Rooms[selected].Id));
            art.enabled = art.texture != null;
            for (int i = 0; i < Rooms.Length; i++)
            {
                facades[i].texture = selected < 0
                    ? interiors[i]?.GetOverviewOverlay(HubFacilityLevels.GetLevel(Rooms[i].Id))
                    : null;
                facades[i].enabled = facades[i].texture != null;
            }
            layoutDirty = true;
        }

        private void Update()
        {
            header.Tick();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (exitDialog != null) CloseExit();
                else if (!OverlayVisible())
                {
                    if (goals.Expanded || UIRouter.Top != null || selected >= 0 || roomTitle.OnBack != null) Back();
                    else AskExit();
                }
            }
            if (notice.gameObject.activeSelf && Time.unscaledTime >= hideNoticeAt)
                notice.gameObject.SetActive(false);
            Rect rect = ((RectTransform)canvas.transform).rect;
            if (layoutDirty || rect != previousCanvas || Screen.safeArea != previousSafe)
                Arrange(rect, Screen.safeArea);
        }

        private bool OverlayVisible()
        {
            foreach (var layer in FindObjectsByType<Canvas>())
                if (layer.isRootCanvas && layer.isActiveAndEnabled && layer.sortingOrder > canvas.sortingOrder)
                    return true;
            return false;
        }

        private void Arrange(Rect canvasRect, Rect safeArea)
        {
            if (canvasRect.width < 1 || canvasRect.height < 1 || Screen.width < 1 || Screen.height < 1) return;
            previousCanvas = canvasRect;
            previousSafe = safeArea;
            layoutDirty = false;
            Vector2 min = new(safeArea.xMin / Screen.width, safeArea.yMin / Screen.height);
            Vector2 max = new(safeArea.xMax / Screen.width, safeArea.yMax / Screen.height);
            body.anchorMin = hudSafe.anchorMin = min;
            body.anchorMax = hudSafe.anchorMax = max;
            body.offsetMin = hudSafe.offsetMin = body.offsetMax = hudSafe.offsetMax = Vector2.zero;
            float w = canvasRect.width * (max.x - min.x);
            float h = canvasRect.height * (max.y - min.y);
            bool wide = w >= h;
            header.Arrange(w, wide);
            displayed = null;
            float top = HubHudState.ConnectionLost ? 124 : 100;
            float nw = Mathf.Min(w - 40, 440);
            Place(notice, (w - nw) / 2, top, nw, 48);
            if (selected >= 0)
            {
                float roomHeight = h - Theme.Hud;
                Place(view, 0, Theme.Hud, w, roomHeight);
                float width = Mathf.Min(288, (w - 52) / 2);
                Place(action, w - width - 20, roomHeight - 96, width, 72);
                Place(upgrade, w - 2 * width - 32, roomHeight - 96, width, 72);
                Place(gigs, w - 2 * width - 32, roomHeight - 96, width, 72);
                Rect crop = wide && art.texture != null && art.texture.height > 1.5f * art.texture.width
                    ? new Rect(0, .18f, 1, .67f) : new Rect(0, 0, 1, 1);
                ArrangeRoomArt(w, roomHeight, crop);
                return;
            }

            if (building != null && (softened == null || !softened.IsCreated()))
            {
                // A single small downsample gives the side panels the colours of the scene.
                softened ??= new RenderTexture(28, 42, 0) { filterMode = FilterMode.Bilinear };
                var previous = RenderTexture.active;
                Graphics.Blit(building, softened);
                RenderTexture.active = previous;
                scenery.texture = softened;
            }
            scenery.uvRect = wide ? new Rect(0, .25f, 1, .5f) : new Rect(0, 0, 1, 1);
            float left = wide ? Mathf.Clamp(w * .207f, 252, 292) : w - 40;
            float right = wide ? Mathf.Clamp(w * .19f, 228, 268) : (w - 52) / 2;
            float goalY = wide ? top : h - 181 - activities.Height - 232;
            goals.Arrange(20, goalY, left, 220, w, h);
            activities.Arrange(20, goalY + 232, left);
            links.Arrange(w, h, wide, right, top);

            float space = wide ? w - left - right - 64 : w;
            float height = wide ? h : goalY - 12;
            float aspect = building ? (float)building.width / building.height : 2f / 3;
            // Keep the floors intact and crop the roof first. In a short portrait viewport
            // the centre narrows so neither the HUD nor the music control covers a room.
            float start = wide ? Theme.Hud : top + 76;
            float available = Mathf.Max(1, height - start);
            float widthLimit = available * aspect / .57f;
            float area = Mathf.Min(space, widthLimit);
            float fraction = Mathf.Min(1, aspect * height / Mathf.Max(area, 1));
            float cropY = Mathf.Clamp(.782f - fraction, 0, 1 - fraction);
            Place(view, wide ? left + 32 : 0, 0, space, height);
            ArrangeRoomArt(area, height, new Rect(0, cropY, 1, fraction), (space - area) / 2);
        }

        private void ArrangeRoomArt(float w, float h, Rect crop, float offset = 0)
        {
            // Source rectangles use a top-left origin; RawImage UVs use a bottom-left origin.
            art.uvRect = new Rect(crop.x, 1 - crop.yMax, crop.width, crop.height);
            float ratio = art.texture != null ? (float)art.texture.width / art.texture.height : 2f / 3;
            ratio *= crop.width / crop.height;
            float width = Mathf.Min(w, h * ratio);
            float height = width / ratio;
            Place(art.rectTransform, offset + (w - width) / 2, (h - height) / 2, width, height);
            if (selected >= 0) return;
            for (int i = 0; i < Rooms.Length; i++)
            {
                Rect area = Rooms[i].Bounds;
                float areaW = width * area.width / crop.width;
                float areaH = height * area.height / crop.height;
                float x = width * (area.x - crop.x) / crop.width;
                float y = height * (area.y - crop.y) / crop.height;
                Place(facades[i].rectTransform, x, y, areaW, areaH);
                Place((RectTransform)hotspots[i].transform, x, y, areaW, areaH);
                activities.ArrangeRoom(Rooms[i].Id, areaW, areaH);
            }
        }
    }
}
