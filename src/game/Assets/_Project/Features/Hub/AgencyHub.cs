using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Account;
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
            public readonly string Name, Floor, Action, Route;
            public readonly Rect Bounds;

            public Room(HubRoomId id, string name, string floor, Rect bounds, string action, string route)
            {
                Id = id;
                Name = name;
                Floor = floor;
                Bounds = bounds;
                Action = action;
                Route = route;
            }
        }

        // The field prototype's room bounds are normalized from the top-left of the building image.
        private static readonly Room[] Rooms =
        {
            new(HubRoomId.Studio, "녹음실", "2F", new Rect(.027f, .218f, .467f, .256f), "곡 제작", "Production"),
            new(HubRoomId.Office, "기획실", "2F", new Rect(.520f, .218f, .453f, .256f), "아티스트 영입", "Recruit"),
            new(HubRoomId.Lounge, "대기실", "1F", new Rect(.028f, .503f, .421f, .267f), "아티스트 명단", "Artist"),
            new(HubRoomId.Practice, "연습실", "1F", new Rect(.562f, .503f, .411f, .267f), "훈련 배정", "Training")
        };

        private Canvas canvas;
        private RectTransform body, hudSafe, view, controls, notice, exitDialog;
        private HubHeader header;
        private RectTransform pageBack;
        private UIRouter.Entry displayed;
        private string displayedTitle;
        private readonly UIRouter.Entry roomTitle = new(null);
        private static AgencyHub active;
        private Text heading, noticeText, actionLabel;
        private RawImage art;
        private RectTransform upgrade, gigs, auction;
        private Text upgradeLabel;
        private RectTransform showcase, action;
        private readonly Button[] shortcuts = new Button[Rooms.Length];
        private readonly Button[] hotspots = new Button[Rooms.Length];
        private readonly RawImage[] facades = new RawImage[Rooms.Length];
        private readonly RectTransform[] signs = new RectTransform[Rooms.Length];
        private readonly RoomBackground[] interiors = new RoomBackground[Rooms.Length];
        private Texture2D building;
        private int selected = -1;
        private Rect previousSafe, previousCanvas;
        private bool layoutDirty = true;
        private float hideNoticeAt;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            var ui = new HubWidgets(Theme.Regular);
            building = Resources.Load<Texture2D>("Hub/AgencyBuilding");
            for (int i = 0; i < Rooms.Length; i++)
                interiors[i] = RoomBackground.Load(Rooms[i].Id);

            var backdrop = Surface(transform, "Agency backdrop", CanvasColor);
            backdrop.SetAsFirstSibling();
            Fill(backdrop);
            body = Node(backdrop, "Safe play area");
            view = Surface(body, "Room view", new Color32(27, 31, 39, 255));
            art = Node(view, "Room artwork").gameObject.AddComponent<RawImage>();
            art.raycastTarget = false;
            upgrade = (RectTransform)ui.CaptionButton(view, "Room upgrade", "시설 개선", Panel, Accent,
                () => FacilitiesScreen.OpenFor(Rooms[selected].Id.ToString().ToUpperInvariant()), out upgradeLabel).transform;
            gigs = (RectTransform)ui.CaptionButton(view, "Gig board entry", "일감 배정", Panel, Accent,
                () => OpenRoute("Gig", "일감 배정"), out _).transform;
            controls = Surface(body, "Room navigation", Panel);
            heading = ui.Text(controls, "Current room", "", 32, Ink);
            showcase = (RectTransform)ui.CaptionButton(controls, "Showcase", "진열장", Selected, Accent,
                () => OpenRoute("Showcase", "음반 진열장"), out _).transform;
            for (int i = 0; i < Rooms.Length; i++)
            {
                int index = i;
                Room room = Rooms[i];
                facades[i] = Node(art.transform, room.Id + " facade").gameObject.AddComponent<RawImage>();
                facades[i].raycastTarget = false;
                hotspots[i] = ui.Button(art.transform, room.Route + " hotspot", Color.clear, () => ShowRoom(index));
                signs[i] = Surface(hotspots[i].transform, "Room sign", new Color32(23, 27, 36, 230));
                Fill(ui.Text(signs[i], "Name", room.Name, 20, Ink, TextAnchor.MiddleCenter).rectTransform);
                shortcuts[i] = ui.CaptionButton(controls, room.Route + " room", room.Floor + "   " + room.Name,
                    Control, Ink, () => ShowRoom(index), out _);
            }
            action = (RectTransform)ui.CaptionButton(controls, "Room action", "", Accent, CanvasColor,
                () => OpenRoute(Rooms[selected].Route, Rooms[selected].Action), out actionLabel).transform;
            auction = (RectTransform)ui.CaptionButton(controls, "Auction entry", "FA 시장  ·  경매", Accent, CanvasColor,
                () => OpenRoute("Auction", "스토브리그 경매"), out _).transform;

            // Keep the HUD reachable above registered feature screens. Only its buttons intercept touches.
            hudSafe = Node(transform, "Safe HUD area");
            header = new HubHeader(hudSafe, () => FacilitiesScreen.OpenFor("OFFICE"), Back,
                () => OpenRoute("Mail", "우편함"), () => OpenRoute("Notification", "알림함"), OpenSettings);
            notice = Surface(hudSafe, "Route status", new Color32(69, 57, 46, 252));
            noticeText = ui.Text(notice, "Message", "", 21, Ink, TextAnchor.MiddleCenter);
            Fill(noticeText.rectTransform);
            notice.gameObject.SetActive(false);
            ShowRoom(-1);
            gameObject.AddComponent<FirstReleaseTutorial>();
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
            HubHudState.Changed -= RefreshHud;
            HubFacilityLevels.Changed -= RefreshRoomArt;
            GameSession.SignedOut -= ResetHub;
        }

        private void RefreshHud()
        {
            header.Refresh(HubHudState.Current, HubReadClient.IsPreviewSession, HubHudState.ConnectionLost);
            showcase.gameObject.SetActive(selected < 0 && !HubReadClient.IsPreviewSession);
            RefreshUpgrade();
        }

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
            HubFacilityLevels.Clear();
            CloseExit();
            ReturnHome();
        }

        private void ReturnHome()
        {
            UIRouter.CloseAll();
            ShowRoom(-1);
            GetComponent<HubHudSync>().RefreshSoon();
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
            return inside ? action : (RectTransform)shortcuts[index].transform;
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
            heading.text = atHome ? "기획사 전경" : "방 이동";
            action.gameObject.SetActive(!atHome);
            roomTitle.Title = null;
            roomTitle.OnBack = null;
            displayed = null;
            showcase.gameObject.SetActive(atHome && !HubReadClient.IsPreviewSession);
            if (!atHome)
                actionLabel.text = Rooms[index].Action;
            for (int i = 0; i < Rooms.Length; i++)
            {
                hotspots[i].gameObject.SetActive(atHome);
                shortcuts[i].image.color = i == index ? Selected : Control;
            }
            notice.gameObject.SetActive(false);
            RefreshRoomArt();
            layoutDirty = true;
        }

        private void RefreshUpgrade()
        {
            bool showAuction = selected < 0 && GameSession.HasAgency && !HubReadClient.IsPreviewSession;
            if (auction.gameObject.activeSelf != showAuction) layoutDirty = true;
            auction.gameObject.SetActive(showAuction);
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
                    if (UIRouter.Top != null || selected >= 0 || roomTitle.OnBack != null) Back();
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
            float gap = Mathf.Clamp(w * .014f, 10, 20);
            float bar = HudHeight(wide);
            header.Arrange(w, wide);
            displayed = null;
            float y = bar + gap;
            float vh = Mathf.Max(1, h - y - gap);
            float vw = w - 2 * gap;
            float cw, ch, cx, cy;
            if (wide)
            {
                cw = Mathf.Clamp(w * .28f, 245, 370);
                ch = vh;
                vw -= cw + gap;
                cx = 2 * gap + vw;
                cy = y;
            }
            else
            {
                cw = vw;
                ch = Mathf.Min(vh * .48f, (selected < 0 && !auction.gameObject.activeSelf ? 3 : 4) * Theme.MinTouch + 20);
                vh -= ch + gap;
                cx = gap;
                cy = y + vh + gap;
            }
            Place(view, gap, y, vw, vh);
            Place(upgrade, vw - 202, 14, 188, 52);
            Place(gigs, vw - 202, 14, 188, 52);
            Place(controls, cx, cy, cw, ch);
            ArrangeRoomArt(vw, vh, wide);
            ArrangeControls(cw, ch, wide);
            float nw = Mathf.Min(w - gap * 2, 440);
            Place(notice, (w - nw) / 2, y + 5, nw, 48);
        }

        private void ArrangeControls(float w, float h, bool wide)
        {
            // Give the header, each shortcut row and the action separate hit areas, including padding.
            const float pad = 14, gap = 8;
            bool hasAction = selected >= 0 || auction.gameObject.activeSelf;
            int extra = hasAction ? 2 : 1;
            int columns = wide && h >= (Rooms.Length + extra) * Theme.MinTouch ? 1 : 2;
            int rows = Rooms.Length / columns;
            float step = Mathf.Min(Theme.MinTouch, h / (rows + extra));
            float top = (h - step * (rows + extra)) / 2;
            float rowHeight = step - gap;
            float titleY = top + (step - 52) / 2;
            Place(heading.rectTransform, pad, titleY, w - 132, 52);
            Place(showcase, w - pad - 98, titleY, 98, 52);
            float navY = top + step + gap / 2;
            float buttonWidth = (w - 2 * pad - (columns - 1) * gap) / columns;
            for (int i = 0; i < Rooms.Length; i++)
                Place((RectTransform)shortcuts[i].transform, pad + (i % columns) * (buttonWidth + gap),
                    navY + (i / columns) * step, buttonWidth, rowHeight);
            Place(action, pad, navY + rows * step, w - pad * 2, rowHeight);
            Place(auction, pad, navY + rows * step, w - pad * 2, rowHeight);
        }

        private void ArrangeRoomArt(float w, float h, bool wide)
        {
            Rect crop;
            if (selected < 0)
                crop = wide ? new Rect(0, .16f, 1, .68f) : new Rect(0, 0, 1, 1);
            else if (wide && art.texture != null && art.texture.height > 1.5f * art.texture.width)
                crop = new Rect(0, .18f, 1, .67f);
            else
                crop = new Rect(0, 0, 1, 1);
            // Source rectangles use a top-left origin; RawImage UVs use a bottom-left origin.
            art.uvRect = new Rect(crop.x, 1 - crop.yMax, crop.width, crop.height);
            float ratio = art.texture != null ? (float)art.texture.width / art.texture.height : 2f / 3;
            ratio *= crop.width / crop.height;
            float width = Mathf.Min(w, h * ratio);
            float height = width / ratio;
            Place(art.rectTransform, (w - width) / 2, (h - height) / 2, width, height);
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
                float tagWidth = Mathf.Min(92, areaW);
                Place(signs[i], (areaW - tagWidth) / 2, Mathf.Max(0, areaH - 37), tagWidth, 30);
            }
        }
    }
}
