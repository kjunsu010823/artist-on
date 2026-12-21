#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Auction;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Recruit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MusicTycoon.Core.Qa
{
    /// <summary>
    /// Plays one user flow by itself on a device, for the automatic platform smoke test (docs/07-tech/qa/qa-test-plan.md,
    /// TW-11). Development builds only; a release build does not contain this file.
    ///
    /// Started only when the flow is named, so a normal development build behaves as before:
    ///   Android  adb shell am start -n &lt;package&gt;/com.unity3d.player.UnityPlayerGameActivity -e qaFlow first-release
    ///   Windows  MusicTycoon.exe -qaFlow first-release -qaProfile 1
    ///
    /// Flows: first-release (new guest: onboarding, first recruit, recording, release), continue (stored guest logs in
    /// by itself), auction (market screen and refresh), pause-resume (the script sends the app to the background and
    /// back), offline-recovery (the script turns the network off and on). tools/qa/android/run.ps1 orders them and
    /// changes the device around them; this class only plays and reports.
    ///
    /// Reports to the log (logcat tag Unity): "[QA] PASS ...", "[QA] WAIT &lt;signal&gt;" when the script must act, and
    /// one "[QA] RESULT PASSED|FAILED flow=..." line at the end. Any exception logged by the game during the flow fails
    /// it: that is how a feature that breaks only on this platform (IL2CPP stripping, a missing permission) shows up.
    /// Screenshots go to Application.persistentDataPath/qa.
    ///
    /// Button captions and names follow Seyoung's editor smoke test (Features/Tutorial/Editor/TutorialSmoke.cs).
    /// When a screen changes, update both.
    /// </summary>
    public sealed class QaAutopilot : MonoBehaviour
    {
        private const string Tag = "[QA] ";
        private const float FlowLimitSeconds = 300;

        private string flow, stage = "start", failure, folder;
        private float waitSeconds = 40, startedAt;
        private int shots;
        private bool finished, paused, resumedAfterPause;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            string name = Option("qaFlow");
            if (string.IsNullOrEmpty(name)) return;
            var go = new GameObject("QA autopilot");
            DontDestroyOnLoad(go);
            var pilot = go.AddComponent<QaAutopilot>();
            pilot.flow = name.Trim();
            if (float.TryParse(Option("qaWait"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var seconds) && seconds >= 5)
                pilot.waitSeconds = seconds;
        }

        /// <summary>Android intent extra, else command-line "-name value" (Windows, editor).</summary>
        internal static string Option(string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity?.Call<AndroidJavaObject>("getIntent");
                string extra = intent?.Call<string>("getStringExtra", name);
                if (!string.IsNullOrEmpty(extra)) return extra;
            }
            catch (Exception e)
            {
                Debug.LogWarning(Tag + "intent not readable: " + e.Message);
            }
#endif
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-" + name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private void Start()
        {
            startedAt = Time.realtimeSinceStartup;
            folder = Path.Combine(Application.persistentDataPath, "qa");
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += OnLog;
            Debug.Log($"{Tag}START flow={flow} platform={Application.platform} device={SystemInfo.deviceModel} " +
                $"os={SystemInfo.operatingSystem} screen={Screen.width}x{Screen.height} server={GameSession.Server}");
            StartCoroutine(Drive(Flow()));
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void OnApplicationPause(bool pause)
        {
            if (pause) paused = true;
            else if (paused) resumedAfterPause = true;
            Debug.Log(Tag + (pause ? "paused" : "resumed"));
        }

        private void OnLog(string message, string trace, LogType type)
        {
            if (finished || message.StartsWith(Tag, StringComparison.Ordinal)) return;
            if (type == LogType.Exception || type == LogType.Assert)
                failure ??= "game exception: " + message.Split('\n')[0];
        }

        private void Update()
        {
            if (!finished && Time.realtimeSinceStartup - startedAt > FlowLimitSeconds)
                failure ??= $"flow took more than {FlowLimitSeconds:0} s";
        }

        private IEnumerator Flow()
        {
            switch (flow)
            {
                case "first-release": return FirstRelease();
                case "continue": return Continue();
                case "auction": return Auction();
                case "pause-resume": return PauseResume();
                case "offline-recovery": return OfflineRecovery();
                default: throw new ArgumentException("unknown qaFlow " + flow);
            }
        }

        // ---- flows ------------------------------------------------------------------------------------------------

        private IEnumerator FirstRelease()
        {
            Check(string.IsNullOrEmpty(GameSession.StoredGuestKey), "fresh install (clear the app data first)");
            yield return Tap("게스트로 시작", "guest");
            yield return Wait("agency name field", () => Object.FindAnyObjectByType<InputField>() != null);
            string agency = "QA" + Guid.NewGuid().ToString("N").Substring(0, 7);
            Object.FindAnyObjectByType<InputField>().text = agency;
            yield return Tap("기획사 만들기", "agency");
            yield return Wait("hub with 600", () => GameSession.HasAgency && Balance() == 600);
            Pass("new agency " + agency + ", balance 600");

            yield return Tap("Recruit room", "office");
            yield return Tap("Room action", "recruit");
            yield return Wait("first card revealed", () => Reachable(Find("Roll 1")) &&
                !Object.FindObjectsByType<RecruitFlip>().Any(f => f.isActiveAndEnabled));
            yield return Tap("1번으로 무료 영입", "recruited");
            yield return Tap("녹음실로", "to-studio");
            yield return Tap("Room action", "studio");
            yield return Tap("발라드", "genre");
            yield return Tap("+ 아티스트 투입", "slot");
            yield return Tap("하람  ·  보컬", "vocal");
            Pass("free recruit and band");

            ProductionApi.Current started = null;
            ProductionApi.ReleaseResult released = null;
            void Started(ProductionApi.Current value) => started = value;
            void Released(ProductionApi.ReleaseResult value) => released = value;
            ProductionEvents.Started += Started;
            ProductionEvents.Released += Released;
            try
            {
                yield return Tap("제작", "record");
                yield return Wait("recording started", () => started != null);
                Check(started.cost == 0 && started.secondsLeft > 0 && started.secondsLeft <= 10,
                    "free first recording, at most 10 s");
                yield return Shot("recording");
                yield return Tap("발매", "release", waitLonger: true);
                yield return Wait("release and balance 780", () => released != null && Balance() == 780);
                Check(released.productionId == started.id && released.balance == 780, "same track released, balance 780");
                yield return Tap("안내 마치기", "receipt");
            }
            finally
            {
                ProductionEvents.Started -= Started;
                ProductionEvents.Released -= Released;
            }
            Pass($"first release, user {GameSession.UserId}");
        }

        private IEnumerator Continue()
        {
            yield return LoggedIn();
            yield return ReadMarket(expectOk: true);
            Pass($"stored guest logged in by itself, user {GameSession.UserId}, balance {Balance()}");
        }

        private IEnumerator Auction()
        {
            yield return LoggedIn();
            yield return Tap("Auction entry", "market");
            yield return Wait("market clock", () => !string.IsNullOrEmpty(Label("Auction clock")) && Reachable(Find("새로고침")));
            yield return Tap("새로고침", "market-refresh");
            yield return ReadMarket(expectOk: true);
            yield return Shot("market");
            Pass("auction screen and refresh");
        }

        private IEnumerator PauseResume()
        {
            yield return LoggedIn();
            long user = GameSession.UserId;
            Signal("background");
            yield return Wait("sent to background and back", () => resumedAfterPause, seconds: 180);
            yield return new WaitForSecondsRealtime(3);
            yield return ReadMarket(expectOk: true, retryFor: 20);
            Check(GameSession.IsLoggedIn && GameSession.UserId == user && !LoginVisible(),
                "same session after resume, no login screen");
            yield return Shot("resumed");
            Pass("resume keeps the session");
        }

        private IEnumerator OfflineRecovery()
        {
            yield return LoggedIn();
            long user = GameSession.UserId;
            Signal("offline");
            yield return Wait("network off", () => Application.internetReachability == NetworkReachability.NotReachable,
                seconds: 120);
            yield return new WaitForSecondsRealtime(2);
            ApiError error = null;
            bool ok = false;
            yield return AuctionApi.Get(_ => ok = true, e => error = e);
            Check(!ok && error != null && error.status == 0 && error.code == "NETWORK", "offline call fails as NETWORK");
            yield return Shot("offline");
            Signal("online");
            yield return Wait("network on", () => Application.internetReachability != NetworkReachability.NotReachable,
                seconds: 120);
            yield return ReadMarket(expectOk: true, retryFor: 30);
            Check(GameSession.IsLoggedIn && GameSession.UserId == user && !LoginVisible(),
                "recovers without logging in again");
            yield return Shot("recovered");
            Pass("offline then recovered");
        }

        // ---- steps ------------------------------------------------------------------------------------------------

        private IEnumerator LoggedIn()
        {
            Check(!string.IsNullOrEmpty(GameSession.StoredGuestKey), "a stored guest (run first-release first)");
            yield return Wait("automatic login", () => GameSession.IsLoggedIn && GameSession.HasAgency && !LoginVisible()
                && Object.FindAnyObjectByType<SessionStartup>() == null && HubHudState.Current != null);
            if (Find("모두 확인") != null) yield return Tap("모두 확인", "summary");
            Pass($"logged in, user {GameSession.UserId}");
        }

        private IEnumerator ReadMarket(bool expectOk, float retryFor = 0)
        {
            float until = Time.realtimeSinceStartup + retryFor;
            while (true)
            {
                AuctionApi.Board board = null;
                ApiError error = null;
                yield return AuctionApi.Get(b => board = b, e => error = e);
                if (board != null && board.Valid) yield break;
                if (Time.realtimeSinceStartup >= until)
                {
                    Check(!expectOk, $"market read ({error?.status} {error?.code})");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(2);
            }
        }

        private IEnumerator Tap(string label, string shot, bool waitLonger = false)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return Wait(label, () => Reachable(Find(label)), waitLonger ? waitSeconds + 20 : waitSeconds);
            yield return Shot(shot);
            var button = Find(label);
            Check(button != null && Hit(button, out var pointer) == button.gameObject &&
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler), "tap " + label);
            yield return null;
        }

        private IEnumerator Wait(string label, Func<bool> ready, float seconds = 0)
        {
            stage = label;
            float until = Time.realtimeSinceStartup + (seconds > 0 ? seconds : waitSeconds);
            while (!ready())
            {
                if (failure != null) throw new InvalidOperationException(failure);
                if (Time.realtimeSinceStartup > until)
                {
                    yield return Shot("timeout");
                    throw new TimeoutException("waited for " + label);
                }
                yield return null;
            }
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string file = $"{flow}-{++shots:D2}-{name}.png";
            // Phones put a relative name under persistentDataPath themselves; an absolute path would be doubled.
            string path = Application.isMobilePlatform ? "qa/" + file : Path.Combine(folder, file);
            try { ScreenCapture.CaptureScreenshot(path); }
            catch (Exception e) { Debug.LogWarning(Tag + "screenshot failed: " + e.Message); }
            yield return null;
        }

        // ---- reading the screen -----------------------------------------------------------------------------------

        // The hub and an overlay can both show a button with the same caption: prefer the one that receives the tap.
        private static Button Find(string label) => Object.FindObjectsByType<Button>().Where(button =>
        {
            if (!button.IsInteractable() || !button.isActiveAndEnabled) return false;
            string text = button.GetComponentInChildren<Text>()?.text.Trim();
            if (label == "+ 아티스트 투입") return button.name == label && text == "보컬";
            return button.name == label || text == label || (label == "하람  ·  보컬" && text?.StartsWith(label) == true);
        }).OrderByDescending(Reachable).FirstOrDefault();

        private static bool Reachable(Button button) => button != null && Hit(button, out _) == button.gameObject;

        // Only the frontmost raycast target may receive a tap; onClick.Invoke would go through overlays.
        private static GameObject Hit(Button button, out PointerEventData pointer)
        {
            var rect = (RectTransform)button.transform;
            var events = EventSystem.current;
            pointer = null;
            if (events == null) return null;
            pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            return hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        }

        private static string Label(string name) => GameObject.Find(name)?.GetComponent<Text>()?.text;
        private static long Balance() => HubHudState.Current?.Balance ?? -1;
        private static bool LoginVisible() => Object.FindAnyObjectByType<LoginOverlay>() != null;

        // ---- reporting ----------------------------------------------------------------------------------------------

        private static void Pass(string what) => Debug.Log(Tag + "PASS " + what);

        private static void Signal(string what) => Debug.Log(Tag + "WAIT " + what);

        private void Check(bool success, string what)
        {
            if (!success) throw new InvalidOperationException(what);
            Pass(what);
        }

        /// <summary>Runs nested steps itself, so a failure anywhere ends the flow with one RESULT line.</summary>
        private IEnumerator Drive(IEnumerator root)
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(root);
            while (steps.Count > 0 && failure == null)
            {
                object current;
                try
                {
                    if (!steps.Peek().MoveNext())
                    {
                        steps.Pop();
                        continue;
                    }
                    current = steps.Peek().Current;
                }
                catch (Exception e)
                {
                    failure ??= e.Message;
                    break;
                }
                if (current is IEnumerator nested) steps.Push(nested);
                else yield return current;
            }
            if (failure != null) yield return Shot("failed");
            finished = true;
            Debug.Log(failure == null
                ? $"{Tag}RESULT PASSED flow={flow} seconds={Time.realtimeSinceStartup - startedAt:0}"
                : $"{Tag}RESULT FAILED flow={flow} stage={stage} reason={failure}");
        }
    }
}
#endif
