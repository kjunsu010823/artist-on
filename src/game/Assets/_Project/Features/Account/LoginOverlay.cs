using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Start screen (FR-001, SCR-001): continue as the stored guest, start a new guest, or log in with Google.
    /// It opens by itself over the first scene until a Login scene exists, and again after logout or a 401.
    /// After login it loads the volumes, the agency BGM and the away summary.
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
            if (!GameSession.IsLoggedIn) Open();
        }

        private static void OnUnauthorized()
        {
            GameSession.SignOut();
            Open();
        }

        public static void Open()
        {
            if (open != null) return;
            var root = ScreenKit.OverlayCanvas("Login", Order);
            open = root.gameObject.AddComponent<LoginOverlay>();
            open.Build();
        }

        private void Build()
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
            ShowChoices();
        }

        private void ShowChoices()
        {
            ScreenKit.Clear(buttons);
            if (!string.IsNullOrEmpty(GameSession.StoredGuestKey))
                kit.Button(buttons, "이어하기", HubWidgets.Accent, HubWidgets.CanvasColor, ContinueGuest, 0, 60);
            else
                kit.Button(buttons, "게스트로 시작", HubWidgets.Accent, HubWidgets.CanvasColor, NewGuest, 0, 60);
            kit.Button(buttons, GoogleSignIn.Available ? "Google로 로그인" : "Google로 로그인 (준비 중)",
                HubWidgets.Control, HubWidgets.Ink, Google, 0, 56);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Keeps the Hub preview server flow (tools/hub-preview) usable without the API server.
            kit.Button(buttons, "로그인 없이 보기 (개발)", HubWidgets.Panel, HubWidgets.Muted, Close, 0, 48);
#endif
        }

        private void NewGuest() => Run(AuthApi.CreateGuest(Done, Failed), "기획사를 준비하고 있어요.");

        private void ContinueGuest() =>
            Run(AuthApi.LoginGuest(GameSession.StoredGuestKey, Done, error =>
            {
                if (error.code == "GUEST_KEY_INVALID") GameSession.ForgetGuestKey();
                Failed(error);
                ShowChoices();
            }), "접속하고 있어요.");

        private void Google()
        {
            if (busy) return;
            GoogleSignIn.RequestIdToken(token => Run(AuthApi.LoginGoogle(token, Done, Failed), "Google 계정을 확인하고 있어요."),
                message => status.text = message);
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

        private void Done(AuthApi.SessionResponse session)
        {
            busy = false;
            GameSession.Begin(session);
            // The start-up calls outlive this overlay on their own runner.
            SessionStartup.Run(session.previousLoginAt);
            if (session.hasAgency)
            {
                Close();
                return;
            }
            // Agency creation (name, SCR-020) belongs to the agency feature; until it is connected say so.
            status.text = "기획사 만들기 화면이 연결되면 이어서 진행돼요.";
            ScreenKit.Clear(buttons);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Server started with MUSIC_TYCOON_DEV_FIXTURES=true: a test agency with a full band.
            kit.Button(buttons, "개발용 기획사 만들기", HubWidgets.Selected, HubWidgets.Accent, CreateDevAgency, 0, 56);
#endif
            kit.Button(buttons, "확인", HubWidgets.Accent, HubWidgets.CanvasColor, Close, 0, 60);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [System.Serializable] private sealed class DevAgency { public long agencyId; public int artists; }

        private void CreateDevAgency() =>
            Run(ApiClient.Post<DevAgency>("api/v1/dev/agency?full=true", null, created =>
            {
                busy = false;
                GameSession.MarkAgencyCreated();
                SessionStartup.Run(GameSession.PreviousLoginAt);
                Close();
            }, Failed), "테스트 기획사를 만들고 있어요.");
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
