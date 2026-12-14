using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Start screen (FR-001, SCR-001): Google or guest. A stored guest continues by itself; a new account then names
    /// its agency (SCR-001 name modal). It opens over the first scene until a Login scene exists, and again after
    /// logout or when a session cannot be renewed. After login it loads the volumes, the agency BGM and the away summary.
    /// </summary>
    public sealed class LoginOverlay : MonoBehaviour
    {
        private const int Order = 1000;
        private static LoginOverlay open;

        private ScreenKit kit;
        private RectTransform buttons;
        private Text status;
        private bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OpenOnStart()
        {
            ApiClient.Unauthorized += OnUnauthorized;
            if (!GameSession.IsLoggedIn) Open(continueSession: true);
        }

        private static void OnUnauthorized() => SessionKeeper.RenewOrLogin();

        public static void Open() => Open(continueSession: false);

        private static void Open(bool continueSession)
        {
            if (open != null) return;
            var root = ScreenKit.OverlayCanvas("Login", Order);
            open = root.gameObject.AddComponent<LoginOverlay>();
            open.Build(continueSession);
        }

        private void Build(bool continueSession)
        {
            kit = new ScreenKit();
            var background = HubWidgets.Surface(transform, "Login background", HubWidgets.CanvasColor);
            HubWidgets.Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            var page = HubWidgets.Node(background, "Login page");
            page.gameObject.AddComponent<SafePage>();
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(48, 48, 40, 40);
            column.spacing = 14;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            HubWidgets.Node(page, "Top").gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            kit.Label(page, "음악 타이쿤", 48, HubWidgets.Accent, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 72;
            kit.Label(page, "작은 기획사에서 시작하는 음악 경영", 22, HubWidgets.Muted, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
            HubWidgets.Node(page, "Middle").gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;

            buttons = HubWidgets.Node(page, "Buttons");
            var list = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 10;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            status = kit.Label(page, "", 20, HubWidgets.Ink, TextAnchor.MiddleCenter);
            status.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
            kit.Label(page, "게스트 데이터는 기기를 바꾸면 사라질 수 있어요.\n설정에서 언제든 Google 계정과 연동할 수 있어요.", 17,
                HubWidgets.Muted, TextAnchor.MiddleCenter).gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            ShowChoices();
            if (!continueSession) return;
            // Returning players need no tap: the stored guest key, or the Google account used here before.
            if (!string.IsNullOrEmpty(GameSession.StoredGuestKey)) ContinueGuest();
            else if (GameSession.RemembersGoogle && GoogleSignIn.SilentProvider != null) ContinueGoogle();
        }

        private void ShowChoices()
        {
            ScreenKit.Clear(buttons);
            kit.Button(buttons, GoogleSignIn.Available ? "Google 계정으로 시작" : "Google 계정으로 시작 (준비 중)",
                HubWidgets.Ink, HubWidgets.CanvasColor, Google, 0, 60);
            if (!string.IsNullOrEmpty(GameSession.StoredGuestKey))
                kit.Button(buttons, "게스트로 이어하기", HubWidgets.Control, HubWidgets.Ink, ContinueGuest, 0, 58);
            else
                kit.Button(buttons, "게스트로 시작", HubWidgets.Control, HubWidgets.Ink, NewGuest, 0, 58);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Keeps the Hub preview server flow (tools/hub-preview) usable without the API server.
            kit.Button(buttons, "로그인 없이 보기 (개발)", HubWidgets.Panel, HubWidgets.Muted, () =>
            {
                if (busy) return;
                HubReadClient.BeginPreview();
                Close();
            }, 0, 48);
            kit.Button(buttons, "서버 주소 바꾸기 (개발)", HubWidgets.Panel, HubWidgets.Muted, ShowServerForm, 0, 48);
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>A phone without `adb reverse` (iPhone) needs the HTTPS test server, whose address changes.</summary>
        private void ShowServerForm()
        {
            if (busy) return;
            status.text = "지금 서버: " + GameSession.Server.AbsoluteUri;
            ScreenKit.Clear(buttons);
            var field = InputBox(buttons, "Server address", "https://", 0);
            field.keyboardType = TouchScreenKeyboardType.URL;
            kit.Button(buttons, "저장", HubWidgets.Accent, HubWidgets.CanvasColor, () =>
            {
                if (!GameSession.IsAllowedServer(field.text))
                {
                    status.text = "https://로 시작하는 주소를 넣어 주세요.";
                    return;
                }
                GameSession.SetServer(field.text);
                BackToChoices();
            }, 0, 60);
            kit.Button(buttons, "기본 주소로", HubWidgets.Control, HubWidgets.Ink, () =>
            {
                GameSession.SetServer("");
                BackToChoices();
            }, 0, 58);
            kit.Button(buttons, "닫기", HubWidgets.Panel, HubWidgets.Muted, BackToChoices, 0, 48);
        }

        private void BackToChoices()
        {
            status.text = "서버: " + GameSession.Server.AbsoluteUri;
            ShowChoices();
        }
#endif

        private void NewGuest() => Run(AuthApi.CreateGuest(s => Done(s, true), Failed), "기획사를 준비하고 있어요.");

        private void ContinueGuest() =>
            Run(AuthApi.LoginGuest(GameSession.StoredGuestKey, s => Done(s, true), error =>
            {
                if (error.code == "GUEST_KEY_INVALID") GameSession.ForgetGuestKey();
                Failed(error);
                ShowChoices();
            }), "이어서 접속하고 있어요.");

        private void Google()
        {
            if (busy) return;
            GoogleSignIn.RequestIdToken(token => Run(AuthApi.LoginGoogle(token, s => Done(s, false, true), Failed),
                    "Google 계정을 확인하고 있어요."),
                message => status.text = message);
        }

        private void ContinueGoogle()
        {
            if (busy) return;
            busy = true;
            status.text = "Google 계정으로 이어서 접속하고 있어요.";
            GoogleSignIn.RequestIdTokenSilently(token =>
            {
                busy = false;
                Run(AuthApi.LoginGoogle(token, s => Done(s, false, true), Failed), "Google 계정을 확인하고 있어요.");
            }, _ =>
            {
                // The account is gone or no longer allowed: the player picks one again with the button.
                busy = false;
                GameSession.ForgetGoogle();
                status.text = "";
            });
        }

        private void Run(IEnumerator call, string message)
        {
            if (busy) return;
            busy = true;
            status.text = message;
            StartCoroutine(call);
        }

        private void Failed(ApiError error)
        {
            busy = false;
            status.text = error.message;
        }

        private void Done(AuthApi.SessionResponse session, bool viaGuestKey, bool viaGoogle = false)
        {
            busy = false;
            GameSession.Begin(session, viaGuestKey, viaGoogle);
            // The start-up calls outlive this overlay on their own runner.
            SessionStartup.Run(session.previousLoginAt);
            if (session.hasAgency)
            {
                Close();
                return;
            }
            ShowAgencyForm();
        }

        // ---------- agency name (SCR-020) ----------

        private InputField nameField;

        private void ShowAgencyForm()
        {
            status.text = "기획사 이름을 정해 주세요. 한 번 정하면 바꿀 수 없어요.";
            ScreenKit.Clear(buttons);
            nameField = InputBox(buttons, "Agency name", "기획사 이름 (2~12자)", 12);
            nameField.onEndEdit.AddListener(_ => CheckName());
            kit.Button(buttons, "기획사 만들기", HubWidgets.Accent, HubWidgets.CanvasColor, CreateAgency, 0, 60);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Server started with MUSIC_TYCOON_DEV_FIXTURES=true: an agency named 개발<id> with a full test band.
            kit.Button(buttons, "개발용: 테스트 밴드와 바로 시작", HubWidgets.Panel, HubWidgets.Muted, CreateDevAgency, 0, 48);
#endif
        }

        /// <param name="limit">Most characters; 0 means no limit.</param>
        private InputField InputBox(Transform parent, string objectName, string hint, int limit)
        {
            var box = HubWidgets.Surface(parent, objectName, HubWidgets.Control);
            box.GetComponent<Image>().raycastTarget = true;
            box.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
            Text Inner(string name, string copy, Color color)
            {
                var text = kit.Label(box, copy, 26, color);
                text.name = name;
                HubWidgets.Fill(text.rectTransform);
                text.rectTransform.offsetMin = new Vector2(16, 4);
                text.rectTransform.offsetMax = new Vector2(-16, -4);
                return text;
            }
            var placeholder = Inner("Placeholder", hint, HubWidgets.Muted);
            var value = Inner("Text", "", HubWidgets.Ink);
            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = value;
            field.placeholder = placeholder;
            field.characterLimit = limit;
            field.lineType = InputField.LineType.SingleLine;
            field.targetGraphic = box.GetComponent<Image>();
            return field;
        }

        private void CheckName()
        {
            string name = nameField.text.Trim();
            if (busy || name.Length == 0) return;
            StartCoroutine(AgencyApi.CheckName(name, check =>
            {
                if (!busy) status.text = check.message;
            }, _ => { }));
        }

        private void CreateAgency()
        {
            string name = nameField.text.Trim();
            if (name.Length == 0)
            {
                status.text = "기획사 이름을 입력해 주세요.";
                return;
            }
            Run(AgencyApi.Create(name, created => AgencyReady(), Failed), "기획사를 만들고 있어요.");
        }

        private void AgencyReady()
        {
            busy = false;
            GameSession.MarkAgencyCreated();
            SessionStartup.Run(GameSession.PreviousLoginAt);
            var hud = Object.FindAnyObjectByType<HubHudSync>();
            if (hud != null) hud.RefreshSoon();
            Close();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [System.Serializable] private sealed class DevAgency { public long agencyId; public int artists; }

        private void CreateDevAgency() =>
            Run(ApiClient.Post<DevAgency>("api/v1/dev/agency?full=true", null, _ => AgencyReady(), Failed),
                "테스트 기획사를 만들고 있어요.");
#endif

        private void Close()
        {
            open = null;
            Destroy(gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => open = null;
    }
}
