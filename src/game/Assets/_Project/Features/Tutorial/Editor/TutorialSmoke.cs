using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Production;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MusicTycoon.Features.Tutorial.EditorTools
{
    /// <summary>
    /// Run with -batchmode -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run
    /// [-smokeServer http://127.0.0.1:18080/] [-smokeScreens absoluteFolder]. Do not pass -quit.
    /// Creates two new guests on the local development server. No fixture or device required.
    /// Add -smokeTraining to exercise training and facilities instead, with the local development fixture.
    /// Add -smokeGigs for lounge eligibility, parallel assignments, booth use and reconnect.
    /// </summary>
    public static class TutorialSmoke
    {
        private const string Prefix = "TutorialSmoke.";
        private const string Guest = "musictycoon.guestKey";
        private const string Google = "musictycoon.google";
        private const string Server = "musictycoon.server";
        private static string stage, failure, directory;
        private static bool running, passed;
        private static int sequence;

        [Serializable] private sealed class Status { public string state; }

        public static void Run()
        {
            if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run TutorialSmoke from a new batch editor.");
            var server = new Uri(Arg("-smokeServer") ?? "http://127.0.0.1:18080/");
            if (!server.IsLoopback || server.Scheme != "http")
                throw new ArgumentException("Use a local HTTP development server.");
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Hub.unity");
            foreach (var key in new[] { Guest, Google, Server })
            {
                SessionState.SetBool(Prefix + key + ".exists", PlayerPrefs.HasKey(key));
                if (key == Google) SessionState.SetInt(Prefix + key, PlayerPrefs.GetInt(key));
                else SessionState.SetString(Prefix + key, PlayerPrefs.GetString(key));
            }
            SessionState.SetFloat(Prefix + "start", (float)EditorApplication.timeSinceStartup);
            SessionState.SetBool(Prefix + "active", true);
            Attach();
            try
            {
                PlayerPrefs.DeleteKey(Guest);
                PlayerPrefs.DeleteKey(Google);
                GameSession.SetServer(server.AbsoluteUri);
                EditorApplication.EnterPlaymode();
            }
            catch
            {
                Restore();
                throw;
            }
        }

        private static string Arg(string key)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, key);
            return index < 0 ? null : args.ElementAtOrDefault(index + 1);
        }

        // EnterPlaymode can reload the editor assembly. SessionState survives that transition.
        [InitializeOnLoadMethod]
        private static void Attach()
        {
            if (!SessionState.GetBool(Prefix + "active", false)) return;
            EditorApplication.quitting += Restore;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        private static void Restore()
        {
            if (!SessionState.GetBool(Prefix + "active", false)) return;
            EditorApplication.quitting -= Restore;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            foreach (var key in new[] { Guest, Google, Server })
            {
                if (!SessionState.GetBool(Prefix + key + ".exists", false)) PlayerPrefs.DeleteKey(key);
                else if (key == Google) PlayerPrefs.SetInt(key, SessionState.GetInt(Prefix + key, 0));
                else PlayerPrefs.SetString(key, SessionState.GetString(Prefix + key, ""));
                SessionState.EraseString(Prefix + key);
            }
            PlayerPrefs.Save();
            SessionState.SetBool(Prefix + "active", false);
        }

        private static void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Assert) failure ??= message;
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Prefix + "start", 0) > 150)
                failure ??= "150 s timeout";
            if (failure != null || passed)
            {
                Restore();
                Debug.Log(failure == null ? "[TutorialSmoke] RESULT PASSED" :
                    $"[TutorialSmoke] RESULT FAILED at {stage}: {failure}");
                EditorApplication.Exit(failure == null ? 0 : 1);
                return;
            }
            if (running || !Application.isPlaying || EventSystem.current == null) return;
            var hub = Object.FindAnyObjectByType<AgencyHub>();
            if (hub == null || Object.FindAnyObjectByType<LoginOverlay>() == null) return;
            running = true;
            hub.StartCoroutine(Steps());
        }

        private static IEnumerator Steps()
        {
            directory = Arg("-smokeScreens");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) directory = null;
            if (directory != null) Directory.CreateDirectory(directory);
            Debug.Log($"[TutorialSmoke] Hub {Screen.width}x{Screen.height}");
            if (Environment.GetCommandLineArgs().Contains("-smokeGigs"))
            {
                yield return GigSteps();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeTraining"))
            {
                yield return TrainingSteps();
                passed = true;
                yield break;
            }
            yield return NewGuest("Play");
            yield return Tap("Recruit room", "office", "Production room");
            yield return Tap("아티스트 영입", "recruit");
            yield return Tap("1번으로 무료 영입", "haram", "기획실로");
            yield return Tap("다시 고르기", "review");
            yield return Tap("1번으로 무료 영입", "selected");
            yield return Tap("영입 확정", "confirm");
            yield return Tap("녹음실로", "recruited", "일반 영입");
            yield return Tap("곡 제작", "studio");
            yield return Tap("발라드", "genre", "추천 배치");
            yield return Tap("+ 아티스트 투입", "slot");
            yield return Tap("하람  ·  보컬", "vocal");

            ProductionApi.Current started = null;
            ProductionApi.ReleaseResult released = null;
            void Started(ProductionApi.Current value) => started = value;
            void Released(ProductionApi.ReleaseResult value) => released = value;
            ProductionEvents.Started += Started;
            ProductionEvents.Released += Released;
            try
            {
                yield return Tap("제작", "record", "미리듣기");
                yield return Wait("production event", () => started != null);
                Check(started.cost == 0 && started.secondsLeft <= 10 && started.slots?.Length == 1 &&
                    started.slots[0].artistName == "하람", "free first track, one artist, <= 10 s");
                yield return Capture("recording");
                yield return Tap("발매", "release", "허브");
                yield return Wait("release event and HUD", () => released != null && Balance(780));
                Check(released.revenue == 180 && released.balance == 780, "release +180, HUD 780");
                yield return Tap("안내 마치기", "receipt");
            }
            finally
            {
                ProductionEvents.Started -= Started;
                ProductionEvents.Released -= Released;
            }
            yield return Reconnect("COMPLETED", 780);
            GameSession.SignOut();
            GameSession.ForgetGuestKey();
            LoginOverlay.Open();
            yield return NewGuest("Skip");
            yield return Tap("건너뛰기", "skip", "Production room");
            yield return Reconnect("SKIPPED", 600);
            passed = true;
        }

        [Serializable] private sealed class Band { public int artists; }

        private static IEnumerator GigSteps()
        {
            yield return NewGuest("Gig");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Artist room", "lounge");
            Check(Reachable(Find("아티스트 명단")) && Find("Room upgrade") == null, "lounge still has roster");
            yield return Tap("일감 배정", "entry");
            yield return Wait("empty roster", () => Reachable(Find("영입하기")));
            yield return Tap("뒤로", "empty");

            Band band = null;
            yield return ApiClient.Post<Band>("api/v1/dev/agency?full=true", null, data => band = data,
                error => failure = error.code);
            Check(band?.artists == 6, "six members for gig assignment");
            yield return Tap("아티스트 명단", "reopen");
            yield return Tap("Member 세이지", "roster-stats");
            yield return Tap("일감 배정", "roster-assign");
            yield return Wait("selected member's session", () => Reachable(Find("Gig 피아노 행사 대타")));
            yield return Tap("Member 하람", "roster");
            yield return Tap("Skill 피아노", "singer");
            Check(Find("Gig 피아노 행사 대타") == null && GameObject.Find("실무 필요") != null,
                "piano event requires its own rank");
            yield return Tap("Skill 보컬", "piano");
            Check(Reachable(Find("Gig 보컬 행사 대타")) && Find("Gig 보컬 상위 납품") == null,
                "practical vocal allows event but not premium");
            yield return Tap("Gig 보컬 파트 납품", "delivery");
            yield return Tap("취소", "cancel-quote");
            yield return Tap("Gig 보컬 파트 납품", "retry-delivery");
            yield return Tap("배정 확정", "assign-delivery");
            yield return Wait("delivery occupies booth", () => GameObject.Find("일감 중") != null &&
                Reachable(Find("Member 세이지")));
            yield return Tap("Member 세이지", "occupied");
            Check(GameObject.Find("부스 만석") != null && Find("Gig 피아노 파트 납품") == null &&
                Reachable(Find("Gig 피아노 행사 대타")) && Reachable(Find("Gig 알바")), "external gigs still available");
            yield return Tap("Gig 피아노 행사 대타", "event");
            yield return Tap("배정 확정", "assign-event");
            yield return Wait("event confirmed", () => Reachable(Find("Member 플럼")));
            yield return Tap("Member 플럼", "third-artist");
            yield return Tap("Gig 알바", "part-time");
            yield return Tap("배정 확정", "assign-part-time");
            yield return Wait("three confirmed", () => Reachable(Find("Member 모리")) && Find("Gig 알바") == null);
            yield return Tap("뒤로", "three-jobs");
            yield return Tap("Hub home", "home");
            yield return Reconnect("SKIPPED", 600);
            yield return Tap("Artist room", "lounge-again");
            yield return Tap("일감 배정", "restore");
            yield return Wait("restored roster", () => Reachable(Find("Member 하람")));
            GigApi.Board board = null;
            yield return GigApi.Get(data => board = data, error => failure = error.code);
            Check(board != null && board.Valid && board.gigs.Length == 19 && board.active.Length == 3 &&
                board.occupiedBooths == 1 && board.agencyExp == 10 && board.active.Sum(g => g.pay) == 490 &&
                board.active.All(g => g.remainingSeconds > 0) && Balance(600), "3 jobs, 1 booth, payout only on completion");
            yield return Capture("restored");
        }

        private static IEnumerator TrainingSteps()
        {
            yield return NewGuest("Room");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Training room", "practice");
            yield return Tap("훈련 배정", "open-empty");
            yield return Wait("empty roster", () => Reachable(Find("영입하기")));
            yield return Tap("뒤로", "empty");

            Band band = null;
            yield return ApiClient.Post<Band>("api/v1/dev/agency?full=true", null, data => band = data,
                error => failure = error.code);
            Check(band?.artists == 6, "six test artists");
            yield return Tap("훈련 배정", "open-training");
            yield return Tap("Skill 드럼", "select-session");
            yield return Tap("훈련 시작", "quote");
            yield return Tap("취소", "cancel-before-start", "Skill 보컬");
            Check(Balance(600), "closing confirmation leaves balance unchanged");
            yield return Tap("훈련 시작", "start");
            yield return Tap("훈련 확정", "confirm");
            yield return Wait("training debit", () => Balance(550) && Find("훈련 시작") == null);
            yield return Tap("Member 세이지", "second-artist");
            yield return Tap("Skill 피아노", "second-session");
            yield return Tap("훈련 시작", "second-start");
            yield return Tap("훈련 확정", "second-confirm");
            yield return Wait("second debit", () => Balance(500));
            yield return Tap("Member 플럼", "third-artist");
            Check(Find("훈련 시작") == null, "no third seat");
            yield return Tap("시설 개선", "facilities");
            yield return Wait("training blocks upgrade", () => GameObject.Find("모든 훈련 종료 후 가능") != null);
            Check(Find("모든 훈련 종료 후 가능") == null, "practice upgrade disabled");
            yield return Tap("뒤로", "locked");
            yield return Wait("return to training", () => Find("Member 플럼") != null);
            yield return Tap("뒤로", "return");
            foreach (string room in new[] { "Training room", "Recruit room", "Production room" })
            {
                yield return Tap(room, "enter-" + room);
                yield return Tap("Room upgrade", "upgrade-" + room);
                yield return Wait("all facility cards", () => GameObject.Find("Facility OFFICE") != null &&
                    GameObject.Find("Facility PRACTICE") != null && GameObject.Find("Facility STUDIO") != null);
                yield return Tap("뒤로", "compare-" + room);
            }
            yield return Tap("Artist room", "lounge");
            Check(Find("Room upgrade") == null, "lounge has no upgrades");
            yield return Tap("Hub home", "home");
            yield return Reconnect("SKIPPED", 500);
            yield return Tap("Training room", "reconnected");
            yield return Tap("훈련 배정", "reopen");
            yield return Wait("both seats restored", () => Object.FindObjectsByType<Text>()
                .Any(t => t.text == "훈련 좌석   2 / 2"));
            Check(Balance(500) && Find("훈련 시작") == null, "two trainings persist without a repeat charge");
            yield return Capture("restored");
        }

        private static IEnumerator NewGuest(string prefix)
        {
            yield return Tap("게스트로 시작", prefix + "-guest");
            yield return Wait("agency name", () => Object.FindAnyObjectByType<InputField>() != null);
            string name = prefix + Guid.NewGuid().ToString("N").Substring(0, 7);
            Object.FindAnyObjectByType<InputField>().text = name;
            yield return Tap("기획사 만들기", prefix + "-name");
            yield return Wait(name + " hub", () => GameSession.HasAgency && GuideVisible() && Balance(600));
            Debug.Log($"[TutorialSmoke] PASS new agency {name}, HUD 600");
        }

        private static bool GuideVisible() => GameObject.Find("First release tutorial") != null;

        private static bool Balance(int value) => HubHudState.Current?.Balance == value &&
            Object.FindObjectsByType<Text>().Any(t => t.name == "Balance" && t.text == $"재화  {value}");

        private static IEnumerator Reconnect(string expected, int balance)
        {
            yield return Wait("guide dismissed", () => !GuideVisible());
            long account = GameSession.UserId;
            GameSession.SignOut();
            LoginOverlay.Open();
            yield return Tap("게스트로 이어하기", expected + "-login");
            yield return Wait(expected + " HUD", () => GameSession.HasAgency && Balance(balance)
                && Object.FindAnyObjectByType<SessionStartup>() == null);
            if (Find("모두 확인") != null) yield return Tap("모두 확인", expected + "-summary");
            Status status = null;
            yield return ApiClient.Post<Status>("api/v1/tutorial/open", null,
                value => status = value, error => failure = error.code);
            yield return Capture(expected + "-resumed");
            Check(GameSession.UserId == account && status?.state == expected && !GuideVisible()
                && Reachable(Find("Production room")), expected + " survives login, no guide, HUD " + balance);
        }

        private static Button Find(string label) => Object.FindObjectsByType<Button>().FirstOrDefault(button =>
        {
            if (!button.IsInteractable() || !button.isActiveAndEnabled) return false;
            var text = button.GetComponentInChildren<Text>()?.text.Trim();
            if (label.StartsWith("Gig ") && button.transform.parent.name == label)
                return text == "배정하기";
            if (label == "+ 아티스트 투입")
                return text == label && button.transform.parent.GetComponentInChildren<Text>().text.Contains("보컬");
            return button.name == label || text == label || (label == "하람  ·  보컬" && text?.StartsWith(label) == true);
        });

        private static bool Reachable(Button button)
        {
            if (button == null) return false;
            return Hit(button, out _) == button.gameObject;
        }

        // Only the frontmost raycast may receive a click. A direct onClick.Invoke would bypass the mask.
        private static GameObject Hit(Button button, out PointerEventData pointer)
        {
            var rect = (RectTransform)button.transform;
            var events = EventSystem.current;
            pointer = new PointerEventData(events)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            return hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        }

        private static IEnumerator Tap(string label, string screenshot, string blocked = null)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return Wait(label, () => Reachable(Find(label)));
            yield return Capture(screenshot);
            if (blocked != null)
            {
                var other = Find(blocked);
                Check(other != null && !Reachable(other), blocked + " blocked");
            }
            var button = Find(label);
            Check(button != null && Hit(button, out var pointer) == button.gameObject &&
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler), "tap " + label);
            yield return null;
        }

        private static IEnumerator Wait(string label, Func<bool> ready)
        {
            stage = label;
            var until = Time.realtimeSinceStartup + 25;
            while (!ready())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    yield return Capture("timeout");
                    throw new TimeoutException(label);
                }
                yield return null;
            }
        }

        private static IEnumerator Capture(string name)
        {
            yield return null;
            if (directory == null) yield break;
            string path = Path.Combine(directory, $"{++sequence:D2}-{name}.png");
            if (Application.isBatchMode) CaptureOverlays(path);
            else ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
        }

        // Batch editors do not present the back buffer. Render the current overlay canvases to a camera instead.
        private static void CaptureOverlays(string path)
        {
            var layers = Object.FindObjectsByType<Canvas>().Where(c => c.isRootCanvas &&
                c.renderMode == RenderMode.ScreenSpaceOverlay && c.isActiveAndEnabled).ToArray();
            var scales = layers.Select(c => c.scaleFactor).ToArray();
            var target = RenderTexture.GetTemporary(Screen.width * 2, Screen.height * 2, 24);
            var previous = RenderTexture.active;
            var camera = new GameObject("QA capture").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.targetTexture = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    layers[i].renderMode = RenderMode.ScreenSpaceCamera;
                    layers[i].worldCamera = camera;
                    layers[i].scaleFactor = scales[i] * 2;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    layers[i].renderMode = RenderMode.ScreenSpaceOverlay;
                    layers[i].worldCamera = null;
                    layers[i].scaleFactor = scales[i];
                }
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(camera.gameObject);
                Object.Destroy(image);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static void Check(bool success, string what)
        {
            if (!success) throw new InvalidOperationException(what);
            Debug.Log("[TutorialSmoke] PASS " + what);
        }
    }
}
