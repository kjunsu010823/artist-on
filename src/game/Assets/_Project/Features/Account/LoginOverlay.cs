using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.Telemetry;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Start screen (FR-001, SCR-001): guest or Google. A stored guest continues by itself; a new account then names
    /// its agency. It opens over the first scene until a Login scene exists, and again after logout or when a session
    /// cannot be renewed. After login it loads the volumes, the agency BGM and the away summary.
    /// Development builds open their extra buttons by pressing the version five times.
    /// </summary>
    public sealed class LoginOverlay : MonoBehaviour
    {
        private enum Step { Choices, Name, Tools }

        private const int Order = 1000, NameLimit = 12;
        private const string NameHint = "2~12자. 한 번 정하면 바꿀 수 없어요";
        private static LoginOverlay open;

        private KitStage stage;
        private Step step;
        private bool busy, busyGoogle, offline;
        private string failure;

#if !ARTIST_ON_LOCAL
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
#endif
        private static void OpenOnStart()
        {
            ApiClient.Unauthorized += OnUnauthorized;
            if (!GameSession.IsLoggedIn) Open(continueSession: true);
        }

        private static void OnUnauthorized() => SessionKeeper.RenewOrLogin();

        public static void Open() => Open(continueSession: false);

        System.Action studioReturn;
        System.Action<string> studioAgencyCreated;
        internal static void OpenForStudio(System.Action onReturn,System.Action<string> onAgencyCreated=null) =>
            Open(false,onReturn,onAgencyCreated);

        private static void Open(bool continueSession, System.Action onReturn = null,System.Action<string> onAgencyCreated=null)
        {
            if (open != null) return;
            var root = ScreenKit.OverlayCanvas("Login", Order);
            PlayTracker.Cover("Login", root.gameObject);
            open = root.gameObject.AddComponent<LoginOverlay>();
            open.studioReturn = onReturn;
            open.studioAgencyCreated=onAgencyCreated;
            open.Begin(continueSession);
        }

        private void Begin(bool continueSession)
        {
            stage = new KitStage(transform, GoBack);
            Draw();
            // Returning players need no tap: the stored guest key, or the Google account used here before.
            if (continueSession && HasGuest) ContinueGuest();
            else if (continueSession && GameSession.RemembersGoogle && GoogleSignIn.SilentProvider != null) ContinueGoogle();
            else if (studioReturn == null) BgmPlayer.PlayMix(null);
        }

        private void Update()
        {
            if (stage.Resized()) Draw();
            if (step == Step.Name && checkAt > 0 && Time.unscaledTime >= checkAt) CheckName();
        }

        private static bool HasGuest => !string.IsNullOrEmpty(GameSession.StoredGuestKey);

        private void GoBack()
        {
            if (busy) return;
            if (step == Step.Choices) { if (studioReturn != null) Close(); return; }
            if (step == Step.Name) LeaveNaming();
            else Show(Step.Choices);
        }

        private void Show(Step next)
        {
            step = next;
            failure = null;
            Draw();
        }

        // ---------- drawing ----------

        private void Draw()
        {
            string typed = nameField != null ? nameField.text : typedName;
            stage.Clear();
            if (step != Step.Choices) stage.Building();
            nameField = null;
            if (step == Step.Name) DrawName(typed);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            else if (step == Step.Tools) DrawTools();
#endif
            else DrawChoices();
        }

        private void DrawChoices()
        {
            var body = stage.Body;
            // Someone who plays with Google here must not start a second, empty guest agency by mistake.
            bool google = GoogleSignIn.Available, googleFirst = google && GameSession.RemembersGoogle && !HasGuest;
            float buttons = google ? 160 : 72;
            var choices = LoginTitle.Draw(stage, buttons, failure != null);
            float x = choices.x, y = choices.y, w = choices.width;
            if (failure != null)
            {
                Ui.Line(body, failure, Theme.Caption, Theme.Coral, x, y - 76, w, 60, true, TextAnchor.MiddleCenter);
            }
            string guest = HasGuest ? "게스트로 이어하기" : "게스트로 시작";
            void Guest(float at) => Choice(guest, offline && !busyGoogle ? "다시 시도" : guest, "play", !googleFirst,
                busy && !busyGoogle, HasGuest ? ContinueGuest : NewGuest, x, at, w);
            void Google(float at)
            {
                string caption = googleFirst ? "Google 계정으로 이어하기" : "Google 계정으로 시작";
                Choice(caption, caption, null, googleFirst, busy && busyGoogle, StartGoogle, x, at, w, white: !googleFirst);
            }
            if (google) Google(googleFirst ? y : y + 88);
            Guest(googleFirst ? y + 88 : y);
            Ui.Line(body, google ? "게스트 기록은 이 기기에만 남아요.\n설정에서 언제든 Google과 연동할 수 있어요."
                    : "게스트 기록은 이 기기에만 남아요.\n앱을 지우면 기록도 사라져요.",
                Theme.Caption, Theme.Muted, x, y + buttons + 14, w, 56, false, TextAnchor.MiddleCenter);
            if (studioReturn != null)
                Choice("Studio", "돌아가기", "back", false, false, GoBack, 18, 16, 170);
            Version();
        }

        private void Choice(string name, string caption, string icon, bool primary, bool waiting, System.Action click,
            float x, float y, float w, bool white = false)
        {
            var button = Ui.Button(stage.Body, name, primary ? ButtonKind.Primary : ButtonKind.Secondary,
                waiting ? "연결하는 중" : caption, waiting ? null : icon, null, () => click());
            Ui.Place(button, x, y, w, Theme.ButtonHeight);
            button.interactable = !busy;
            if (white)
            {
                button.transform.Find("Face/Surface").GetComponent<Image>().color = Color.white;
                button.transform.Find("Face/Line").gameObject.SetActive(false);
                button.GetComponentInChildren<Text>().color = Theme.Hex(0x1F1F1F);
            }
            if (busy && !waiting) button.gameObject.AddComponent<CanvasGroup>().alpha = .45f;
        }

        // ---------- sign in ----------

        private void NewGuest() => Run(AuthApi.CreateGuest(s => Done(s, true), Failed));

        private void ContinueGuest() =>
            Run(AuthApi.LoginGuest(GameSession.StoredGuestKey, s => Done(s, true), error =>
            {
                if (error.code == "GUEST_KEY_INVALID") GameSession.ForgetGuestKey();
                Failed(error);
            }));

        private void StartGoogle()
        {
            if (busy) return;
            GoogleSignIn.RequestIdToken(token => Run(AuthApi.LoginGoogle(token, s => Done(s, false, true), Failed), true),
                message =>
                {
                    failure = message;
                    Draw();
                });
        }

        private void ContinueGoogle()
        {
            if (busy) return;
            busy = busyGoogle = true;
            Draw();
            GoogleSignIn.RequestIdTokenSilently(token =>
            {
                busy = false;
                Run(AuthApi.LoginGoogle(token, s => Done(s, false, true), Failed), true);
            }, _ =>
            {
                // The account is gone or no longer allowed: the player picks one again with the button.
                busy = busyGoogle = false;
                GameSession.ForgetGoogle();
                Draw();
            });
        }

        private void Run(IEnumerator call, bool google = false)
        {
            if (busy) return;
            busy = true;
            busyGoogle = google;
            offline = false;
            failure = null;
            Draw();
            StartCoroutine(call);
        }

        private void Failed(ApiError error)
        {
            busy = false;
            offline = error.code == "NETWORK" || error.status >= 500;
            failure = offline ? "서버에 연결하지 못했어요.\n인터넷을 확인해 주세요." : error.message;
            Draw();
            busyGoogle = false;
        }

        private void Done(AuthApi.SessionResponse session, bool viaGuestKey, bool viaGoogle = false)
        {
            busy = busyGoogle = offline = false;
            GameSession.Begin(session, viaGuestKey, viaGoogle);
            // The start-up calls outlive this overlay on their own runner.
            if (studioReturn == null) SessionStartup.Run(session.previousLoginAt);
            if (session.hasAgency) Close();
            else Show(Step.Name);
        }

        // ---------- agency name ----------

        private InputField nameField;
        private Text nameNote, nameCount;
        private Image nameLine;
        private RectTransform nameCard;
        private Button create;
        private string typedName = "", checkedName;
        private bool nameOk;
        private float checkAt;

        private void DrawName(string typed)
        {
            var body = stage.Body;
            bool tall = stage.Tall;
            float w = tall ? stage.Width - 48 : Mathf.Min(560, stage.Width * .42f), x = tall ? 24 : stage.Width - 20 - w;
            // The upper half stays free of the keyboard on both orientations.
            nameCard = Ui.Place(Ui.Card(body, "Name card"), x, tall ? 110 : 20, w, 292);
            float inner = w - 56;
            Ui.Line(nameCard, "기획사 이름을 정해 주세요", tall ? 30 : Theme.Heading, Theme.Ink, 28, 22, inner, 44, true);

            var box = Ui.Place(Ui.Node(nameCard, "Agency name"), 28, 78, inner, 76);
            nameField = Field(box, "예: 달빛기획", NameLimit, out nameLine);
            ((RectTransform)nameField.textComponent.transform).offsetMax = new Vector2(-96, -4);
            nameCount = Ui.Line(box, "", Theme.Caption, Theme.Muted, inner - 96, 0, 78, 76, false, TextAnchor.MiddleRight);
            nameNote = Ui.Line(nameCard, "", Theme.Caption, Theme.Muted, 28, 160, inner, 34);
            nameField.text = typed;
            nameField.onValueChanged.AddListener(_ => NameChanged());
            nameField.onSubmit.AddListener(_ => CreateAgency());

            var back = Ui.Button(body, "처음으로", ButtonKind.Secondary, "처음으로", null, null, LeaveNaming);
            back.GetComponentInChildren<Text>().fontSize = Theme.Caption;
            Ui.Place(back, x, (tall ? 110 : 20) + 304, 130, 56);
            back.interactable = !busy;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Server started with MUSIC_TYCOON_DEV_FIXTURES=true: an agency named 개발<id> with a full test band.
            var dev = Ui.Button(body, "개발용: 테스트 밴드와 바로 시작", ButtonKind.Secondary, "개발용: 테스트 밴드와 바로 시작", null, null, CreateDevAgency);
            dev.GetComponentInChildren<Text>().fontSize = Theme.Caption;
            Ui.Place(dev, x + w - 340, (tall ? 110 : 20) + 304, 340, 56);
#endif
            ShowName();
        }

        private InputField Field(RectTransform box, string hint, int limit, out Image line)
        {
            var face = box.gameObject.AddComponent<Image>();
            face.sprite = Shapes.Fill(14);
            face.type = Image.Type.Sliced;
            face.color = Theme.Bg;
            line = Ui.Shape(box, "Line", Shapes.Ring(14, 2.5f), Theme.Amber);
            Ui.Fill(line.rectTransform);
            Text Inner(string name, string copy, Color color, bool bold)
            {
                var text = Ui.Label(box, copy, Theme.Title, color, bold);
                text.name = name;
                Ui.Fill(text.rectTransform, 20, 4, 20, 4);
                return text;
            }
            var field = box.gameObject.AddComponent<InputField>();
            field.transition = Selectable.Transition.None;
            field.placeholder = Inner("Placeholder", hint, Theme.Disabled, false);
            field.textComponent = Inner("Text", "", Theme.Ink, true);
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            field.targetGraphic = face;
            field.customCaretColor = true;
            field.caretColor = Theme.Amber;
            field.caretWidth = 3;
            field.selectionColor = Theme.Alpha(Theme.Amber, .35f);
            return field;
        }

        /// <summary>Typing stops for half a second, then the server says whether the name is free.</summary>
        private void NameChanged()
        {
            typedName = nameField.text;
            if (typedName.Trim() == checkedName) return;
            failure = null;
            nameOk = false;
            checkedName = null;
            checkAt = typedName.Trim().Length >= 2 ? Time.unscaledTime + .5f : 0;
            ShowName();
        }

        private void CheckName()
        {
            checkAt = 0;
            string name = typedName.Trim();
            StartCoroutine(AgencyApi.CheckName(name, check =>
            {
                if (step != Step.Name || typedName.Trim() != name || busy) return;
                (checkedName, nameOk, failure) = (name, check.available, check.available ? null : check.message);
                ShowName();
            }, _ =>
            {
                // The check is only a convenience. Creating the agency checks again.
                if (step != Step.Name || typedName.Trim() != name || busy) return;
                (checkedName, nameOk) = (name, true);
                ShowName();
            }));
        }

        private void ShowName()
        {
            if (nameField == null) return;
            int length = nameField.text.Trim().Length;
            bool bad = failure != null, good = nameOk && !bad;
            nameCount.text = $"{length} / {NameLimit}";
            nameCount.color = length == 1 ? Theme.Coral : Theme.Muted;
            nameNote.text = bad ? failure : good ? "쓸 수 있는 이름이에요. 한 번 정하면 바꿀 수 없어요" : NameHint;
            nameNote.color = bad ? Theme.Coral : good ? Theme.Teal : Theme.Muted;
            nameLine.color = bad ? Theme.Coral : good ? Theme.Teal : Theme.Amber;
            nameField.interactable = !busy;

            if (create != null)
            {
                create.gameObject.SetActive(false);
                Destroy(create.gameObject);
            }
            bool ready = nameOk && !busy;
            create = Ui.Button(nameCard, "기획사 만들기", ready || busy ? ButtonKind.Primary : ButtonKind.Blocked,
                busy ? "만드는 중" : "기획사 만들기", busy ? null : "check", null, CreateAgency);
            create.interactable = ready;
            Ui.Place(create, 28, 200, nameCard.sizeDelta.x - 56, Theme.ButtonHeight);
        }

        private void CreateAgency()
        {
            if (busy || !nameOk) return;
            busy = true;
            failure = null;
            ShowName();
            string submitted=typedName.Trim();
            StartCoroutine(AgencyApi.Create(submitted,created=>AgencyReady(created?.name??submitted),NameFailed));
        }

        private void NameFailed(ApiError error)
        {
            busy = false;
            if (error.code == "AGENCY_EXISTS")
            {
                AgencyReady(); // the first answer was lost on the way
                return;
            }
            // After a lost connection the same name may simply be sent again.
            nameOk = error.code == "NETWORK";
            failure = nameOk ? "서버에 연결하지 못했어요. 다시 눌러 주세요" : error.message;
            ShowName();
        }

        /// <summary>Picked the wrong way in: nothing is made yet, so the player may still choose Google instead.</summary>
        private void LeaveNaming()
        {
            if (busy) return;
            typedName = "";
            nameField = null;
            nameOk = false;
            checkedName = null;
            checkAt = 0;
            GameSession.SignOut();
            Show(Step.Choices);
        }

        private void AgencyReady(string createdName=null)
        {
            busy = false;
            GameSession.MarkAgencyCreated();
            if(!string.IsNullOrWhiteSpace(createdName))studioAgencyCreated?.Invoke(createdName);
            if (studioReturn == null) SessionStartup.Run(GameSession.PreviousLoginAt);
            var hud = FindAnyObjectByType<HubHudSync>();
            if (hud != null) hud.RefreshSoon();
            Close();
        }

        // ---------- version and development tools ----------

        private void Version()
        {
            var version = Ui.Line(stage.Body, "v" + Application.version, Theme.Caption, Theme.Disabled,
                stage.Width - 140, stage.Height - 50, 120, 30, false, TextAnchor.MiddleRight);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            version.text += " 개발";
            Ui.Touch(Ui.Place(Ui.Node(stage.Body, "Version"), stage.Width - 160, stage.Height - 76, 160, 76), () =>
            {
                if (busy || ++versionTaps < 5) return;
                versionTaps = 0;
                Show(Step.Tools);
            });
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private int versionTaps;

        /// <summary>
        /// The Hub preview without the API server (tools/hub-preview), and another API address: a phone without
        /// `adb reverse` (iPhone) needs the HTTPS test server, whose address changes.
        /// </summary>
        private void DrawTools()
        {
            bool tall = stage.Tall;
            float w = tall ? stage.Width - 48 : 560, x = tall ? 24 : stage.Width - 20 - w, inner = w - 56;
            var card = Ui.Place(Ui.Card(stage.Body, "Tools"), x, tall ? 110 : 20, w, 468);
            Ui.Line(card, "개발 도구", Theme.Heading, Theme.Ink, 28, 20, inner, 44, true);
            Ui.Line(card, "지금 서버  " + GameSession.Server.AbsoluteUri, Theme.Caption, Theme.Muted, 28, 64, inner, 30);
            var note = Ui.Line(card, "", Theme.Caption, Theme.Coral, 28, 182, inner, 30);
            var field = Field(Ui.Place(Ui.Node(card, "Server address"), 28, 102, inner, 76), "https://", 0, out _);
            field.keyboardType = TouchScreenKeyboardType.URL;
            float half = (inner - 12) / 2;
            Ui.Place(Ui.Button(card, "저장", ButtonKind.Primary, "저장", "check", null, () =>
            {
                if (!GameSession.IsAllowedServer(field.text))
                {
                    note.text = "https://로 시작하는 주소를 넣어 주세요.";
                    return;
                }
                GameSession.SetServer(field.text);
                Show(Step.Choices);
            }), 28, 216, half, 72);
            Ui.Place(Ui.Button(card, "기본 주소로", ButtonKind.Secondary, "기본 주소로", null, null, () =>
            {
                GameSession.SetServer("");
                Show(Step.Choices);
            }), 40 + half, 216, half, 72);
            Ui.Place(Ui.Button(card, "로그인 없이 보기", ButtonKind.Secondary, "로그인 없이 보기", null, null, () =>
            {
                HubReadClient.BeginPreview();
                Close();
            }), 28, 300, inner, 72);
            Ui.Place(Ui.Button(card, "닫기", ButtonKind.Quiet, "닫기", null, null, () => Show(Step.Choices)), 28, 384, inner, 64);
        }

        [System.Serializable] private sealed class DevAgency { public long agencyId; public int artists; }

        private void CreateDevAgency()
        {
            if (busy) return;
            busy = true;
            ShowName();
            StartCoroutine(ApiClient.Post<DevAgency>("api/v1/dev/agency?full=true", null, _ => AgencyReady(), error =>
            {
                busy = false;
                failure = error.message;
                ShowName();
            }));
        }
#endif

        private void Close()
        {
            open = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            studioReturn?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => open = null;
    }
}
