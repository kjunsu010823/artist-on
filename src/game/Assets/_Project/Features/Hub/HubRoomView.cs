using System;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Facilities;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Training;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // One interior is visible at a time. All coordinates here are relative to the safe area below the HUD.
    internal sealed class HubRoomView
    {
        private readonly RectTransform root, primary, roster, gig, upgrade, prop;
        private readonly Text caption;
        private readonly Image icon;
        private readonly Bubble bubble, work;
        private readonly HubRoomInfo info;
        private readonly RoomActors actors;
        private readonly Action<string, string> open;
        private HubRoomId room;
        private TrainingApi.Board team;
        private ProductionApi.Current recording;
        private GigApi.Board booths;
        private int candidates;
        private bool failed;
        private float width, height;
        private Rect uv;

        internal RectTransform ActionButton => HasLoungeTeam ? roster : primary;
        private static bool Live => GameSession.HasAgency && !HubReadClient.IsPreviewSession;
        private static HubHudSnapshot Hud => HubHudState.Current ?? default;
        private int Count => team?.artists.Length ?? (Hud.HasRoster ? Hud.ArtistCount : -1);
        private bool HasLoungeTeam => room == HubRoomId.Lounge && Live && Count > 0;

        internal HubRoomView(RectTransform parent, Action<string, string> open, UnityAction retry)
        {
            this.open = open;
            root = Ui.Fill(Ui.Node(parent, "Room controls"));
            actors = new RoomActors(root);
            prop = Ui.Node(root, "Room prop");
            MakeTarget(prop, OpenRoom);
            bubble = new Bubble(root, "Room bubble", OpenRoom);
            work = new Bubble(root, "Gig bubble", OpenGigs);
            work.Set("briefcase", "일감", "누구든 맡을 수 있어요", Theme.Amber);
            info = new HubRoomInfo(root, retry);
            upgrade = Button("Room upgrade", ButtonKind.Secondary, "시설 개선", "upgrade",
                () => FacilitiesScreen.OpenFor(room.ToString().ToUpperInvariant()));
            roster = Button("Room action", ButtonKind.Secondary, "명단", "users", OpenRoom);
            gig = Button("Gig board entry", ButtonKind.Primary, "일감 보내기", "briefcase", OpenGigs);
            primary = Button("Room action", ButtonKind.Primary, "영입", "userplus", OpenRoom);
            caption = primary.GetComponentInChildren<Text>();
            icon = primary.Find("Face/Row").GetComponentInChildren<Image>();
            Hide();

            RectTransform Button(string name, ButtonKind kind, string label, string symbol, UnityAction click) =>
                (RectTransform)Ui.Button(root, name, kind, label, symbol, click: click).transform;
        }

        internal static void MakeTarget(RectTransform node, UnityAction click)
        {
            var hit = node.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(click);
        }

        private void OpenGigs() => open("Gig", "일감 배정");

        private void OpenRoom()
        {
            switch (room)
            {
                case HubRoomId.Studio: open("Production", "곡 제작"); break;
                case HubRoomId.Practice: open("Training", "훈련"); break;
                case HubRoomId.Lounge when HasLoungeTeam: open("Artist", "아티스트 명단"); break;
                default: open(Live && Count > 0 ? "PaidRecruit" : "Recruit", "아티스트 영입"); break;
            }
        }

        internal void Show(HubRoomId id)
        {
            room = id;
            root.gameObject.SetActive(true);
            if (!Live || !Application.isPlaying) BeginLoad();
        }

        internal void Hide() => root.gameObject.SetActive(false);

        internal void BeginLoad() => Reset(false);
        internal void Fail() => Reset(true);

        private void Reset(bool error)
        {
            candidates = -1;
            team = null;
            recording = null;
            booths = null;
            failed = error;
            actors.Refresh(room, null, null);
            Refresh();
        }

        internal void ApplyTraining(TrainingApi.Board data)
        {
            if (room != HubRoomId.Practice && room != HubRoomId.Lounge) return;
            failed = false;
            team = data;
            if (data.practiceLevel > 0) HubFacilityLevels.SetLevel(HubRoomId.Practice, data.practiceLevel);
            Array.Sort(team.active, (a, b) => a.remainingSeconds.CompareTo(b.remainingSeconds));
            actors.Refresh(room, team, null);
            info.SetTraining(team);
            Refresh();
        }

        internal void ApplyCandidates(int count)
        {
            failed = false;
            candidates = count;
            Refresh();
        }

        internal void ApplyRecording(ProductionApi.Current current)
        {
            recording = current;
            actors.Refresh(room, null, current);
        }

        internal void ApplyGigs(GigApi.Board data)
        {
            if (room != HubRoomId.Studio) return;
            failed = false;
            booths = data;
            info.SetParticipants(recording);
            Refresh();
        }

        internal void Refresh()
        {
            bool lounge = room == HubRoomId.Lounge, paired = HasLoungeTeam;
            upgrade.gameObject.SetActive(!lounge && Live);
            roster.gameObject.SetActive(paired);
            gig.gameObject.SetActive(paired);
            work.Root.gameObject.SetActive(paired);
            primary.gameObject.SetActive(!paired);
            bool waiting = !Live || failed;
            switch (room)
            {
                case HubRoomId.Office:
                    bool full = Hud.HasRoster && Count >= Hud.ArtistCapacity;
                    string count = candidates > 0 ? $"게시판에 후보 {candidates}명" : "후보 보기";
                    Set("userplus", "아티스트 영입", Count == 0 ? "첫 멤버는 무료" : count, full ? "영입 (보기)" : "영입");
                    if (Hud.HasRoster)
                        info.Line("users", Count == 0 ? "첫 멤버는 무료" : "아티스트 정원",
                            Count == 0 ? "" : $"{Count} / {Hud.ArtistCapacity}" + (full ? " 가득 참" : ""), full);
                    else waiting = true;
                    break;
                case HubRoomId.Studio:
                    bool done = recording?.status == "DONE", active = recording?.status == "IN_PROGRESS";
                    bool busy = booths != null && booths.occupiedBooths >= booths.boothCapacity;
                    Set("mic", done ? "녹음 완료" : active ? "녹음 중" : "곡 제작",
                        done ? "발매할 수 있어요" : active ? "녹음 진행 상황 보기" : "믹싱 콘솔을 누르세요",
                        done ? "발매하기" : active ? "녹음 보기" : "곡 제작", done, active);
                    if (booths == null) waiting = true;
                    else info.Studio(booths, busy, recording != null);
                    break;
                case HubRoomId.Practice:
                    bool filled = team != null && team.active.Length >= team.seatCapacity;
                    Set("train", "훈련", filled ? "자리가 모두 찼어요" : "마이크 앞에서 시작",
                        filled ? "훈련 배정 (보기)" : "훈련 배정");
                    if (team == null) waiting = true;
                    else if (team.active.Length == 0) info.Line("train", "진행 중인 훈련이 없어요");
                    else info.Practice(team.active.Length);
                    break;
                case HubRoomId.Lounge:
                    if (paired)
                    {
                        bubble.Set("users", "아티스트 명단", $"소속 {Count}명", Theme.Ink);
                        if (Hud.Activities != null) info.Lounge(Hud);
                        else waiting = true;
                    }
                    else
                    {
                        Set("userplus", "아티스트 영입", "첫 멤버는 무료", "영입하기");
                        if (Count == 0) info.Line("users", "아직 멤버가 없어요");
                        else waiting = true;
                    }
                    break;
            }
            if (waiting) info.Status(!Live, failed);
            if (width > 0) Arrange(width, height, uv);
        }

        private void Set(string symbol, string title, string hint, string button, bool done = false, bool active = false)
        {
            bubble.Set(symbol, title, hint, Theme.Amber, done, active);
            caption.text = button;
            icon.sprite = Resources.Load<Sprite>("Icons/ic_" + symbol);
        }

        internal void Tick()
        {
            actors.Tick();
            info.Tick();
            float dy = 6 * Mathf.Sin(Time.unscaledTime * (2 * Mathf.PI / 1.6f));
            bubble.Float(dy);
            if (HasLoungeTeam) work.Float(-dy);
        }

        internal void Arrange(float w, float h, Rect crop)
        {
            width = w;
            height = h;
            uv = crop;
            bool wide = w >= h + Theme.Hud;
            bool studio = room == HubRoomId.Studio, practice = room == HubRoomId.Practice;
            actors.Arrange(w, h);
            // The buttons keep their width in landscape. On phones the two rows share the safe width.
            float y = h - (wide ? studio ? 114 : practice ? 94 : 92 : 104);
            float left = wide ? HasLoungeTeam ? 130 : 179 : (w - 52) * .4333f;
            float right = wide ? 240 : w - 52 - left;
            bool single = !Live || (room == HubRoomId.Lounge && !HasLoungeTeam);
            if (single && !wide) right = w - 40;
            Ui.Place(HasLoungeTeam ? gig : primary, w - 20 - right, y, right, 72);
            Ui.Place(HasLoungeTeam ? roster : upgrade, w - 32 - right - left, y, left, 72);
            bool columns = wide && practice && team?.active.Length > 2;
            float cardWidth = wide ? Mathf.Min(columns ? 888 : studio ? 459 : 440, w - right - left - 64) : w - 40;
            info.Arrange(cardWidth, wide ? h - (studio || practice ? 20 : 25) : y - 12, columns);
            float bw = room switch { HubRoomId.Office => 230, HubRoomId.Studio => wide ? 253 : 160, HubRoomId.Lounge => 222, _ => 236 };
            float x = room switch { HubRoomId.Lounge => wide ? .184f : .092f, HubRoomId.Office => wide ? .396f : .276f,
                HubRoomId.Studio => wide ? .396f : .291f, _ => wide ? .425f : .291f };
            float top = room switch { HubRoomId.Office => wide ? 36 : 296, HubRoomId.Studio => wide ? 46 : 206,
                HubRoomId.Lounge => wide ? 86 : 476, _ => wide ? 26 : 336 };
            float scale = wide ? 1 : Mathf.Min(1, h / 1329);
            bubble.Place(w * x, top * scale, bw, room == HubRoomId.Lounge ? 85 : 87);
            work.Place(w * (wide ? .58f : .46f), (wide ? 26 : 276) * scale, 258, 87);

            // Project each clickable prop from the original painting, even when the aspect ratio changes.
            Rect target = room switch
            {
                HubRoomId.Office => new Rect(.18f, .30f, .42f, .28f),
                HubRoomId.Studio => new Rect(.29f, .26f, .46f, .105f),
                HubRoomId.Lounge => new Rect(.18f, .46f, .62f, .21f),
                _ => new Rect(.31f, .33f, .38f, .20f)
            };
            float pw = Mathf.Clamp(target.width * w / crop.width, 82, w);
            float ph = Mathf.Clamp(target.height * h / crop.height, 76, h);
            Ui.Place(prop, Mathf.Clamp((target.x - crop.x) * w / crop.width, 0, w - pw),
                Mathf.Clamp((target.y - (1 - crop.yMax)) * h / crop.height, 0, h - ph), pw, ph);
        }

        private sealed class Bubble
        {
            internal readonly RectTransform Root;
            private readonly Image icon;
            private readonly RectTransform tip;
            private readonly Text title, hint;
            private readonly Equalizer equalizer;
            private Vector2 anchor;
            private string detail;

            internal Bubble(Transform parent, string name, UnityAction click)
            {
                Root = Ui.Card(parent, name, true, 14);
                MakeTarget(Root, click);
                tip = Ui.Shape(Root, "Pointer", Shapes.Fill(2), Theme.Amber).rectTransform;
                tip.SetAsFirstSibling();
                tip.localRotation = Quaternion.Euler(0, 0, 45);
                icon = Ui.Icon(Root, "mic", 32, Theme.Amber);
                equalizer = Ui.Node(Root, "Recording").gameObject.AddComponent<Equalizer>();
                equalizer.color = Theme.Teal;
                equalizer.Bars = 5;
                equalizer.Gap = 2;
                equalizer.raycastTarget = false;
                title = Ui.Label(Root, "", 24, Theme.Ink, true);
                hint = Ui.Label(Root, "", 20, Theme.Muted);
            }

            internal void Set(string symbol, string label, string description, Color color, bool done = false, bool active = false)
            {
                icon.sprite = Resources.Load<Sprite>("Icons/ic_" + symbol);
                icon.color = color;
                icon.gameObject.SetActive(!active);
                equalizer.Playing = active;
                equalizer.gameObject.SetActive(active);
                title.text = label;
                title.color = done ? Theme.Amber : Theme.Ink;
                detail = description;
            }

            internal void Place(float x, float y, float w, float h)
            {
                Ui.Place(Root, x, y, w, h);
                anchor = Root.anchoredPosition;
                Ui.Place(tip, w / 2 - 11, h, 16, 16);
                bool compact = w < 200;
                float offset = compact ? 40 : 56;
                Ui.Place(icon.rectTransform, compact ? 8 : 14, (h - 30) / 2, compact ? 26 : 30, 30);
                Ui.Place(equalizer.rectTransform, compact ? 8 : 14, (h - 30) / 2, 28, 30);
                Ui.Place(title.rectTransform, offset, 10, w - offset - 4, 36);
                Ui.Place(hint.rectTransform, offset, 44, w - offset - 4, 30);
                hint.text = !compact ? detail : equalizer.Playing ? "진행 보기" :
                    title.text == "녹음 완료" ? "발매 가능" : "콘솔 터치";
            }

            internal void Float(float dy) => Root.anchoredPosition = anchor + Vector2.up * dy;
        }
    }
}
