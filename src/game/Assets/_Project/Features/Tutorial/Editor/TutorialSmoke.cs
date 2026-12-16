using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Auction;
using MusicTycoon.Features.Facilities;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Recruit;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Training;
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
    /// Add -smokeGuideRecovery to start in the wrong room and follow the guide back to the building.
    /// Add -smokeReleaseTiming to expire only the local clock early and require a server correction.
    /// Add -smokeRecruit to check rerolls, free recruitment, contract and refresh costs with a new guest.
    /// Add -smokeTraining to exercise training and facilities instead, with the local development fixture.
    /// Add -smokeStudio for a full band through board, picker, cancel, recording, release and unlock (fixture).
    /// Add -smokeGigs for lounge eligibility, parallel assignments, booth use and reconnect.
    /// Add -smokeAuction for the next preview or a live auction with a fresh B-grade lot on an isolated server.
    /// Add -smokeMail on a local QA server with MUSIC_TYCOON_MAIL_QA_PASSWORD set in the editor environment.
    /// Add -smokeNotifications to verify real first-release alerts and read state with fresh guest accounts.
    /// </summary>
    public static partial class TutorialSmoke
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
                // Let the editor finish its startup search index before play mode reloads the domain.
                EditorApplication.delayCall += EnterAfterStartup;
            }
            catch
            {
                Restore();
                throw;
            }
        }

        private static void EnterAfterStartup()
        {
            if (!SessionState.GetBool(Prefix + "active", false)) return;
            if (EditorApplication.isUpdating || EditorApplication.isCompiling)
            {
                EditorApplication.delayCall += EnterAfterStartup;
                return;
            }
            EditorApplication.EnterPlaymode();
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
            if (Environment.GetCommandLineArgs().Contains("-smokeNotificationHistory"))
            {
                yield return NotificationHistory();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeNotifications"))
            {
                yield return NotificationSteps();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeMail"))
            {
                yield return MailSteps();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeAuction"))
            {
                yield return AuctionSteps();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeGigs"))
            {
                yield return GigSteps();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeStudio"))
            {
                yield return StudioSteps();
                passed = true;
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-smokeRecruit"))
            {
                yield return RecruitSteps();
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
            if (Environment.GetCommandLineArgs().Contains("-smokeGuideRecovery"))
            {
                // Recreate the room selected before the guide response arrived, without delaying the real server.
                Object.FindAnyObjectByType<AgencyHub>().GoToStudio();
                yield return Capture("unexpected-studio");
                yield return GuideTap(1, "뒤로", "guide-back", "Room action");
            }
            yield return GuideTap(1, "Recruit room", "office", "Production room");
            yield return GuideTap(2, "Room action", "recruit");
            yield return Wait("first card revealed", () => Reachable(Find("Roll 1")) &&
                !Object.FindObjectsByType<RecruitFlip>().Any(f => f.isActiveAndEnabled));
            yield return GuideTap(2, "1번으로 무료 영입", "haram", "뒤로");
            yield return GuideTap(3, "녹음실로", "recruited", "일반 영입");
            yield return GuideTap(3, "Room action", "studio");
            yield return GuideTap(4, "발라드", "genre", "추천 배치");
            yield return GuideTap(4, "+ 아티스트 투입", "slot");
            yield return GuideTap(4, "하람  ·  보컬", "vocal");

            ProductionApi.Current started = null;
            ProductionApi.ReleaseResult released = null;
            void Started(ProductionApi.Current value) => started = value;
            void Released(ProductionApi.ReleaseResult value) => released = value;
            ProductionEvents.Started += Started;
            ProductionEvents.Released += Released;
            try
            {
                yield return GuideTap(5, "제작", "record", "미리듣기");
                yield return Wait("production event", () => started != null);
                Check(started.cost == 0 && started.secondsLeft is > 0 and <= 10 && started.slots?.Length == 1 &&
                    started.slots[0].artistName == "하람" && started.slots[0].sessionName == "보컬",
                    "free first track with Haram on vocals, <= 10 s");
                var studio = Object.FindAnyObjectByType<ProductionScreen>();
                yield return Wait("recording clock", () => studio != null && studio.HasProgress && studio.GuideClock != null);
                CheckRecordingGuide(studio);
                yield return Capture("recording");
                if (Environment.GetCommandLineArgs().Contains("-smokeReleaseTiming"))
                    yield return EarlyCountdown();
                yield return GuideTap(7, "발매", "release", "뒤로");
                yield return Wait("release event and HUD", () => released != null && Balance(780));
                Check(released.productionId == started.id && released.revenue == 180 && released.balance == 780,
                    "same track released, +180, HUD 780");
                yield return GuideTap(7, "안내 마치기", "receipt");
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
            // Skip ends the guide only. Verify the first contract and the server quote without starting a second song.
            yield return Tap("Recruit room", "skipped-hub");
            yield return Tap("Room action", "skipped-office");
            yield return Wait("free roll after skip", () => Reachable(Find("Roll 1")) &&
                !Object.FindObjectsByType<RecruitFlip>().Any(f => f.isActiveAndEnabled));
            yield return Tap("1번으로 무료 영입", "skipped-free-recruit");
            yield return Wait("skip retains free recruitment", () => Reachable(Find("일반 영입")) && Balance(600));
            ProductionApi.Board board = null;
            yield return ProductionApi.GetBoard(data => board = data, error => failure = error.code);
            Check(!GuideVisible() && board?.artists?.Length == 1 && board.artists[0].name == "하람" &&
                board.tutorial && board.plans.Any(p => p.parts == 1 && p.cost == 0 && p.seconds == 10),
                "skip retains one free contract and a free 10-second first production");
            yield return Capture("skipped-recruited");
            passed = true;
        }

        [Serializable] private sealed class Band { public int artists; }

        private static IEnumerator GuideTap(int step, string label, string screenshot, string blocked = null)
        {
            // A fresh canvas can rescale after the guide's LateUpdate. Require a second aligned frame
            // with the same live button so a transient hole in the mask cannot count as a valid target.
            bool finished = label == "안내 마치기";
            Button previous = null;
            yield return Wait("guide target and focus " + label, () =>
            {
                Canvas.ForceUpdateCanvases();
                var button = Find(label);
                var focus = GameObject.Find("First release tutorial/Focus")?.transform as RectTransform;
                if (!Reachable(button) || !(finished ? focus == null : FocusContains(focus, (RectTransform)button.transform)))
                {
                    previous = null;
                    return false;
                }
                if (previous == button) return true;
                previous = button;
                return false;
            });
            CheckGuide(step, finished ? null : (RectTransform)previous.transform, label == "뒤로");
            yield return Tap(label, screenshot, blocked);
        }

        private static bool FocusContains(RectTransform focus, RectTransform target) =>
            target != null && focus != null && RectTransformUtility.RectangleContainsScreenPoint(focus,
                RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)));

        private static void CheckGuide(int step, RectTransform target, bool recovery = false)
        {
            var root = GameObject.Find("First release tutorial");
            Check(root != null, "guide present at step " + step);
            var labels = root.GetComponentsInChildren<Text>();
            string Label(string name) => labels.FirstOrDefault(t => t.name == name)?.text;
            var parts = root.GetComponentsInChildren<RectTransform>();
            var fill = parts.FirstOrDefault(t => t.name == "Progress")?.Find("Value") as RectTransform;
            var focus = parts.FirstOrDefault(t => t.name == "Focus");
            bool finished = step == 7 && target == null;
            string title = step switch
            {
                1 => "첫 멤버를 만나러 가요",
                2 => "마음에 드는 하람을 골라 주세요",
                3 => "녹음실로 가 볼까요?",
                4 => "하람을 보컬에 넣어 봐요",
                5 => "첫 곡은 무료, 10초면 끝나요",
                6 => "거의 다 됐어요",
                7 when finished => "첫 발매 성공!",
                _ => "첫 곡을 발매해요"
            };
            string help = Label("Help");
            Check(Label("Step") == $"첫 발매 {step} / 7" && fill != null &&
                Mathf.Approximately(fill.anchorMax.x, step / 7f), "step number and progress " + step);
            Check(!string.IsNullOrWhiteSpace(help) && (recovery ? help.Contains("뒤로") : Label("Instruction") == title),
                "guide title and help " + step);
            Check(Reachable(Find(finished ? "안내 마치기" : "건너뛰기")), "guide action reachable at " + step);
            if (finished)
            {
                Check(focus == null && help.Contains("+180") && help.Contains("780"), "receipt shows revenue and balance");
                return;
            }
            Check(FocusContains(focus, target), "focus contains " + target?.name);
        }

        private static void CheckRecordingGuide(ProductionScreen studio)
        {
            CheckGuide(6, studio.GuideClock);
            var cancel = Find("제작 취소");
            Check(studio.HasProgress && studio.GuidePrimary == null && Find("발매") == null &&
                cancel != null && !Reachable(cancel) && !Reachable(Find("뒤로")),
                "waiting blocks cancellation, navigation and early release");
        }

        private static IEnumerator EarlyCountdown()
        {
            // Only the editor clock changes. The API, real tap, original deadline and payout checks stay intact.
            var studio = Object.FindAnyObjectByType<ProductionScreen>();
            var timer = typeof(ProductionScreen).GetField("endsAtRealtime",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Check(studio != null && timer != null && (float)timer.GetValue(studio) - Time.realtimeSinceStartup > 3,
                "recording still has time on the server");
            timer.SetValue(studio, Time.realtimeSinceStartup);
            yield return null;
            yield return Wait("correct early countdown", () =>
            {
                if (studio.GuidePrimary != null || Find("발매") != null)
                    throw new InvalidOperationException("release enabled before server confirmation");
                return (float)timer.GetValue(studio) > Time.realtimeSinceStartup;
            });
            yield return Wait("recording guide restored", () => studio.GuideClock != null && Find("제작 취소") != null);
            CheckRecordingGuide(studio);
            yield return Capture("resynced-recording");
        }

        private static IEnumerator AuctionSteps()
        {
            AuctionApi.Board board = null;
            IEnumerator ReadMarket()
            {
                board = null;
                yield return AuctionApi.Get(data => board = data, error => failure = error.code);
                Check(board != null && board.Valid, "valid auction response");
            }

            bool Visible(string text) => Object.FindObjectsByType<Text>().Any(t => t.text.Contains(text));
            string Label(string name) => GameObject.Find(name)?.GetComponent<Text>()?.text;
            bool Ready() => !string.IsNullOrEmpty(Label("Auction clock")) && Reachable(Find("새로고침"));
            bool NoBids() => Enumerable.Range(0, 3).All(i => Find("Auction bid " + i) == null);
            bool Quote(int amount, int remaining) => Label("Auction amount") == amount.ToString() &&
                Label("Auction balance") == remaining.ToString() && Reachable(Find("입찰 확정"));

            IEnumerator Submit(int amount, int remaining)
            {
                yield return Wait("quote " + amount, () => Quote(amount, remaining));
                yield return Capture("confirm-" + amount);
                var send = Find("입찰 확정");
                Check(send != null && Hit(send, out var pointer) == send.gameObject &&
                    ExecuteEvents.Execute(send.gameObject, pointer, ExecuteEvents.pointerClickHandler), "bid " + amount);
                Check((!send.isActiveAndEnabled || !send.IsInteractable()) && Find("입찰 확정") == null,
                    "confirmation locks in the same frame");
                yield return Wait("held " + amount, () => Balance(remaining) && Reachable(Find("Auction held")) &&
                    Visible("내가 최고가예요") && Visible($"묶인 재화   {amount}"));
            }

            yield return NewGuest("Bid");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Auction entry", "market-entry");
            yield return Wait("market clock", Ready);
            yield return Tap("새로고침", "market-refresh");
            yield return ReadMarket();
            Check(board.currency == 600 && board.held == 0 && board.ownedCount == 0, "new guest has no bids or artists");
            if (!board.Open)
            {
                Check(board.preview?.Length == 3 && board.preview.All(l => Visible(l.name) && Visible($"{l.startPrice:N0}")) &&
                    Visible("다음 출품") && Visible("다음 개장까지") && NoBids(), "three previews with starting prices, no bids");
                if (board.lots.Length > 0)
                {
                    yield return Tap("Auction results", "market-closed-preview");
                    yield return Wait("last results", () => board.lots.All(l => Visible(l.name)) &&
                        (Visible("낙찰") || Visible("유찰")) && NoBids());
                    yield return Tap("Auction results", "market-results");
                    yield return Wait("return to preview", () => board.preview.All(l => Visible(l.name)) && NoBids());
                }
                yield return Tap("뒤로", "market-closed");
                yield return Wait("back from preview", () => Reachable(Find("Auction entry")) && Balance(600));
                yield break;
            }

            Check(Visible("마감까지") && Visible("첫 멤버를 영입하면 참여할 수 있어요") && NoBids() &&
                board.lots.All(l => !l.CanBid && !string.IsNullOrEmpty(l.blockedReason)), "no bids before recruitment");
            yield return Tap("영입하러 가기", "first-recruit-required");
            yield return Wait("free roll revealed", () => Reachable(Find("Roll 1")) &&
                !Object.FindObjectsByType<RecruitFlip>().Any(f => f.isActiveAndEnabled));
            yield return Tap("1번으로 무료 영입", "haram");
            yield return Wait("free first artist", () => Reachable(Find("일반 영입")) && Balance(600));
            yield return Tap("뒤로", "recruited");
            yield return Wait("return to eligible market", Ready);
            yield return ReadMarket();
            int index = Array.FindIndex(board.lots, l => l.CanBid && !l.hasBid &&
                l.potentialGrade == "B" && l.startPrice == 500 && l.minimumBid == 500);
            Check(board.Open && board.ownedCount == 1 && index >= 0, "open QA round with at least one unbid B artist");
            var lot = board.lots[index];
            string offer = "Auction bid " + index;
            yield return Tap(offer, "choose-lot");
            yield return Wait("minimum bid", () => Quote(500, 100) && !string.IsNullOrEmpty(Label("Bid clock")));
            Check(Find("Auction decrease") == null, "cannot go below start price");
            yield return Tap("Auction increase", "initial-quote", "뒤로");
            Check(Quote(550, 50), "raising the quote updates remaining funds");
            yield return Tap("Auction increase", "raised-quote");
            Check(Quote(600, 0) && Find("Auction increase") == null, "cannot exceed available funds");
            yield return Tap("Auction decrease", "max-quote");
            string clock = Label("Bid clock");
            yield return Wait("quote survives countdown", () => Label("Bid clock") != clock && Quote(550, 50));
            yield return Tap("닫기", "cancel-bid");
            yield return ReadMarket();
            Check(Balance(600) && board.currency == 600 && board.held == 0 &&
                board.lots.Any(l => l.id == lot.id && l.version == lot.version && !l.hasBid),
                "closing leaves both the public price and guest balance unchanged");

            yield return Tap(offer, "choose-again");
            yield return Submit(500, 100);
            Check(Enumerable.Range(0, 3).All(i => (Find("Auction bid " + i) != null) == (i == index)) &&
                Visible("한 번에 한 명만 입찰할 수 있어요"), "only the leading card permits a raise");
            yield return Tap("Auction held", "held-500");
            Check(Visible(lot.name) && Visible("한 자리 예약 중"), "holding reserves one roster seat");
            yield return Tap("닫기", "reservation");
            yield return Tap(offer, "raise");
            yield return Wait("raise confirmation", () => Quote(550, 50));
            Check(Visible("기존 입찰   500") && Visible("추가 차액   50") && Find("Auction decrease") == null,
                "550 rebid only costs another 50 and cannot go below the minimum");
            yield return Submit(550, 50);
            yield return Tap("뒤로", "held-550");
            yield return Wait("hub after bid", () => Balance(50) && Reachable(Find("Auction entry")));
            Check(GameObject.Find("Auction held") == null, "held funds stay in the auction");
            yield return Capture("hub-after-bid");
            yield return Reconnect("SKIPPED", 50);
            yield return Tap("Auction entry", "restore-entry");
            yield return Wait("restored bid", () => Ready() && Visible("묶인 재화   550"));
            yield return ReadMarket();
            Check(board.Open && board.currency == 50 && board.held == 550 && board.refunds.Length == 0 &&
                board.lots.Count(l => l.mine) == 1 && board.lots.Any(l => l.mine && l.id == lot.id &&
                    l.currentPrice == 550 && l.version == lot.version + 2) && Balance(50),
                "same top bid after login, exactly two accepted bids and no second charge");
            yield return Tap("Auction held", "bid-restored");
            Check(Visible(lot.name) && Visible("한 자리 예약 중"), "reservation survives login");
            yield return Tap("닫기", "restored-reservation");
        }

        private static IEnumerator GigSteps()
        {
            string Label(string name) => GameObject.Find(name)?.GetComponent<Text>()?.text;
            bool Visible(string value) => Object.FindObjectsByType<Text>().Any(t => t.text.Contains(value));
            bool Selected(string name) => Label("Selected artist") == name;
            bool Unassigned() => Label("Gig summary") == null && Find("일 보내기") == null;

            IEnumerator Assign(string member, string job, int pay, int minutes, string next, string shot)
            {
                yield return Tap("Gig " + job, shot);
                yield return Wait("review " + job, () => Reachable(Find("일 보내기")));
                string terms = Label("Gig terms");
                Check(Label("Gig summary") == $"{member} · {job}" && terms != null &&
                    terms.Contains($"보수 +{pay}") && terms.Contains($"{minutes}분") && terms.Contains("취소 불가"),
                    "selected member, job, pay, duration and no cancellation shown before dispatch");
                yield return Capture("send-" + shot);
                var send = Find("일 보내기");
                Check(send != null && Hit(send, out var pointer) == send.gameObject &&
                    ExecuteEvents.Execute(send.gameObject, pointer, ExecuteEvents.pointerClickHandler), "send " + job);
                Check((!send.isActiveAndEnabled || !send.IsInteractable()) && Find("일 보내기") == null,
                    "send locks and blocks a second tap in the same frame");
                yield return Wait("advance after " + job, () => Selected(next) && Unassigned() && Reachable(Find("Gig 알바")));
                Check(Balance(600), "no payment at dispatch");
            }

            yield return NewGuest("Gig");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Artist room", "lounge");
            yield return Wait("empty lounge", () => Reachable(Find("Room action")) && Visible("아직 멤버가 없어요"));
            Check(Find("Gig board entry") == null && Find("Room upgrade") == null, "empty lounge offers recruitment only");
            yield return Tap("Room action", "empty");
            yield return Wait("first recruitment from lounge", () => Reachable(Find("1번으로 무료 영입")));
            yield return Tap("뒤로", "recruit");
            yield return Tap("뒤로", "lounge-to-hub");

            // The empty lounge normally bypasses these screens, but other routes can still open them.
            foreach (bool roster in new[] { true, false })
            {
                string route = roster ? "roster" : "gigs";
                Check(roster ? GigScreen.OpenRoster() : UIRouter.Open("Gig"), "open empty " + route);
                yield return Wait("empty " + route, () => Visible("아직 멤버가 없어요") && Reachable(Find("영입하기")));
                yield return Tap("영입하기", "empty-" + route);
                yield return Wait("first recruitment from " + route, () => Reachable(Find("1번으로 무료 영입")));
                yield return Tap("뒤로", "recruit-from-" + route);
                yield return Wait("return to " + route, () => Reachable(Find("영입하기")));
                yield return Tap("뒤로", "return-" + route);
            }

            Band band = null;
            yield return ApiClient.Post<Band>("api/v1/dev/agency?full=true", null, data => band = data,
                error => failure = error.code);
            Check(band?.artists == 6, "six members for gig assignment");
            yield return Tap("Artist room", "lounge-with-members");
            yield return Wait("gig assignment available", () => Reachable(Find("Gig board entry")));
            yield return Tap("Room action", "reopen");
            yield return Tap("Member 세이지", "roster-stats");
            yield return Tap("훈련 보내기", "roster-training");
            yield return Wait("training inherits roster member", () => Selected("세이지") && Reachable(Find("훈련 시작")));
            yield return Tap("뒤로", "training-selection");
            yield return Wait("roster retains member", () => Selected("세이지") && Reachable(Find("일감 배정")));
            yield return Tap("일감 배정", "roster-assign");
            yield return Wait("gig inherits roster member", () => Selected("세이지") && Reachable(Find("Gig 피아노 행사 대타")));
            Check(Unassigned(), "an offer must be selected before dispatch");
            yield return Tap("정산 기록", "history");
            yield return Wait("no completed jobs", () => Visible("아직 정산된 일감이 없어요"));
            yield return Tap("닫기", "empty-history", "Gig 알바");
            yield return Tap("Gig 피아노 행사 대타", "preview-only");
            yield return Wait("offer preview", () => Reachable(Find("일 보내기")));
            GigApi.Board preview = null;
            yield return GigApi.Get(data => preview = data, error => failure = error.code);
            Check(preview?.active.Length == 0 && preview.occupiedBooths == 0, "selecting a job does not dispatch it");
            yield return Tap("Member 하람", "select-singer");
            Check(Unassigned(), "another member cannot reuse the previous offer");
            yield return Tap("Skill 피아노", "piano");
            Check(Find("Gig 피아노 행사 대타") == null && Visible("실무 필요"), "piano event requires its own rank");
            yield return Tap("Skill 보컬", "vocal");
            Check(Reachable(Find("Gig 보컬 행사 대타")) && Find("Gig 보컬 상위 납품") == null,
                "practical vocal allows event but not premium");
            yield return Assign("하람", "보컬 파트 납품", 150, 15, "세이지", "delivery");
            Check(Visible("녹음실을 쓰고 있어요") && Find("Gig 피아노 파트 납품") == null &&
                Reachable(Find("Gig 피아노 행사 대타")), "full booth blocks delivery but leaves external jobs open");
            yield return Assign("세이지", "피아노 행사 대타", 260, 20, "네이비", "event");
            yield return Assign("네이비", "알바", 80, 10, "플럼", "part-time");
            yield return Tap("뒤로", "three-jobs");
            yield return Tap("Member 하람", "roster-after-jobs");
            Check(Selected("하람") && Visible("일감 중") && Find("훈련 보내기") == null && Find("일감 배정") == null,
                "busy member cannot start training or another job");
            yield return Tap("뒤로", "busy-member");
            yield return Tap("뒤로", "home");
            yield return Reconnect("SKIPPED", 600);
            yield return Tap("Artist room", "lounge-again");
            yield return Tap("Gig board entry", "restore");
            yield return Wait("restored roster", () => Selected("플럼") && Reachable(Find("Gig 알바")));
            GigApi.Board board = null;
            yield return GigApi.Get(data => board = data, error => failure = error.code);
            Check(board != null && board.Valid && board.gigs.Length == 19 && board.active.Length == 3 &&
                board.occupiedBooths == 1 && board.agencyExp == 10 && board.active.Sum(g => g.pay) == 490 &&
                board.active.Any(g => g.artistName == "하람" && g.gigName == "보컬 파트 납품") &&
                board.active.Any(g => g.artistName == "세이지" && g.gigName == "피아노 행사 대타") &&
                board.active.Any(g => g.artistName == "네이비" && g.gigName == "알바") &&
                board.active.All(g => g.remainingSeconds > 0) && board.balance == 600 && Balance(600) && Unassigned(),
                "3 jobs, 1 booth, payout only on completion");
            Check(board.artists.Length == 6 && board.artists.Count(a => a.status == "ON_GIG") == 3 &&
                board.artists.All(a =>
                    a.potentialGrade == (a.name == "하람" ? "A" : "C") &&
                    a.skills.Length == 6 && a.skills.All(s => s.nextRankExp > s.exp) &&
                    (a.status == "IDLE" ? a.remainingSeconds == 0 : a.status == "ON_GIG" &&
                        board.active.Any(g => g.artistId == a.id && g.remainingSeconds == a.remainingSeconds))),
                "roster grades, six next rank thresholds and timers match active assignments");
            yield return Capture("restored");
        }

        private static IEnumerator TrainingSteps()
        {
            bool Seats(int used) => Object.FindObjectsByType<Text>().Any(t => t.text == $"{used} / 2");
            bool Selected(string name) => GameObject.Find("Selected artist")?.GetComponent<Text>()?.text == name;
            bool Session(string name, string skill) =>
                GameObject.Find("Training summary")?.GetComponent<Text>()?.text.Contains($"{name} · {skill}") == true;

            IEnumerator CompareRooms(string selected)
            {
                string[] rooms = { "OFFICE", "PRACTICE", "STUDIO" };
                yield return Wait("facility comparison from " + selected, () =>
                    rooms.All(type => GameObject.Find("Facility " + type) != null));
                Check(rooms.All(type => GameObject.Find("Facility " + type).GetComponentsInChildren<RectTransform>()
                    .Any(t => t.name == "Selected") == (type == selected)), "selected facility " + selected);
            }

            IEnumerator VerifyFacilities(bool training, int balance)
            {
                FacilitiesApi.Board board = null;
                yield return FacilitiesApi.Get(data => board = data, error => failure = error.code);
                Check(board != null && board.Valid && board.agencyLevel == 1 && board.balance == balance && Balance(balance),
                    "facility comparison preserves the starter level and balance");
                foreach (var item in board.facilities)
                {
                    var card = GameObject.Find("Facility " + item.type);
                    var action = card.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == item.Name + " 개선");
                    var labels = card.GetComponentsInChildren<Text>();
                    bool Has(string value) => labels.Any(t => t.text.Contains(value));
                    bool waiting = training && item.type == "PRACTICE";
                    Check(item.level == 1 && item.trainingBlocked == waiting && action != null && !action.IsInteractable(),
                        item.type + " disabled, only practice can be blocked by training");
                    Check(Has("훈련이 끝나면 개선할 수 있어요") == waiting &&
                        (waiting || Has($"기획사 Lv.{item.requiredLevel}") && Has($"{item.cost:N0}")),
                        item.type + " explains its own upgrade restriction");
                }
                if (!training) yield return VerifyFacilityTouchAreas(board);
            }

            // The starter cannot upgrade yet. Render the quote separately, without sending a purchase.
            IEnumerator VerifyFacilityTouchAreas(FacilitiesApi.Board board)
            {
                static float Edge(Button button, bool top)
                {
                    var graphic = button.targetGraphic;
                    var rect = graphic.rectTransform;
                    float y = top ? rect.rect.yMax - graphic.raycastPadding.w : rect.rect.yMin + graphic.raycastPadding.y;
                    return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(0, y, 0)).y;
                }

                var comparison = GameObject.Find("Facility OFFICE").transform.parent;
                var probe = Ui.Fill(Ui.Node(comparison, "Facility touch check"));
                var view = new FacilitiesView(probe, null, null, null, null);
                try
                {
                    var office = board.facilities.Single(f => f.type == "OFFICE");
                    view.Render(board, office.type, "", office, false);
                    yield return null; // Let the new overlay's CanvasScaler apply the device scale.
                    view.Animate();
                    Canvas.ForceUpdateCanvases();
                    float top = Mathf.Max(Edge(Find("개선 확정"), true), Edge(Find("취소"), true));
                    view.Close();
                    view.Render(board, office.type, "", null, false);
                    Canvas.ForceUpdateCanvases();
                    foreach (var room in board.facilities)
                    {
                        var action = probe.GetComponentsInChildren<Button>().Single(b => b.name == room.Name + " 개선");
                        Check(Edge(action, false) > top, room.type + " stays clear of repeated confirm and cancel taps");
                    }
                }
                finally
                {
                    view.Close();
                    Object.Destroy(probe.gameObject);
                }
            }

            // Check the service independently of the current labels, including after cancel and reconnect.
            IEnumerator VerifyBoard(int used, int balance)
            {
                TrainingApi.Board board = null;
                yield return TrainingApi.Get(data => board = data, error => failure = error.code);
                Check(board?.seatCapacity == 2 && board.active.Length == used && board.balance == balance &&
                    Balance(balance) && board.active.All(a => a.remainingSeconds > 0) &&
                    (used < 1 || board.active.Any(a => a.artistName == "하람" && a.sessionName == "드럼")) &&
                    (used < 2 || board.active.Any(a => a.artistName == "세이지" && a.sessionName == "피아노")),
                    $"server and HUD agree on {balance}, {used} assignments in their chosen sessions");
            }

            IEnumerator ConfirmTraining(string screenshot, int balance)
            {
                yield return Wait("training confirmation", () => Reachable(Find("훈련 확정")));
                yield return Capture(screenshot);
                var button = Find("훈련 확정");
                Check(button != null, "training confirmation remains open");
                var quote = button.transform.parent.GetComponentsInChildren<Text>();
                Check(quote.Any(t => t.text.Contains($"{balance} → {balance - 50}")) &&
                    quote.Any(t => t.text.Contains("훈련비 50") && t.text.Contains("5분")) &&
                    quote.Any(t => t.text.Contains("취소할 수 없어요")), "quote shows balance, fee, time and no cancellation");
                Check(Hit(button, out var pointer) == button.gameObject &&
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler), "tap 훈련 확정");
                Check(!button.IsInteractable() || !button.isActiveAndEnabled, "training locks in the same frame");
                yield return new WaitForSecondsRealtime(.1f);
                Check(GameObject.Find("훈련 배정") != null && !Reachable(Find("Skill 베이스")),
                    "a second tap cannot reach the next member through the confirmation");
            }

            yield return NewGuest("Room");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Hub home", "facilities-from-hud");
            yield return CompareRooms("OFFICE");
            yield return VerifyFacilities(false, 600);
            var page = GameObject.Find("Facility OFFICE").GetComponentInParent<SafePage>();
            Rect comparison = ((RectTransform)page.transform).rect;
            if (comparison.width > comparison.height)
            {
                yield return Tap("Facility agency", "agency-level");
                yield return Wait("agency level explanation", () => Object.FindObjectsByType<Text>()
                    .Any(t => t.text.Contains("기획사 경험치")));
            }
            else Check(GameObject.Find("Facility agency") == null, "compact comparison hides the agency chip");
            yield return Tap("뒤로", "starter-facilities");
            yield return Tap("Training room", "practice");
            yield return Tap("Room action", "open-empty");
            yield return Wait("empty roster", () => Reachable(Find("영입하기")));
            yield return Tap("뒤로", "empty");

            Band band = null;
            yield return ApiClient.Post<Band>("api/v1/dev/agency?full=true", null, data => band = data,
                error => failure = error.code);
            Check(band?.artists == 6, "six test artists");
            yield return Tap("Room action", "open-training");
            yield return Wait("training roster", () => Seats(0) && Selected("하람"));
            Check(Find("시설 개선") == null, "facility entry stays in the practice room");
            yield return Tap("훈련 기록", "training-roster");
            yield return Wait("empty history", () => Object.FindObjectsByType<Text>()
                .Any(t => t.text.Contains("아직 완료한 훈련이 없어요")));
            yield return Tap("닫기", "empty-history", "훈련 시작");
            yield return Tap("Skill 드럼", "select-session");
            yield return Tap("훈련 시작", "quote");
            yield return Tap("취소", "cancel-before-start", "Skill 보컬");
            Check(Seats(0) && Session("하람", "드럼"), "cancel keeps the quote selection and both seats free");
            yield return VerifyBoard(0, 600);

            yield return Tap("훈련 시작", "start");
            yield return ConfirmTraining("confirm", 600);
            yield return Wait("first debit", () => Balance(550) && Seats(1));
            Check(Selected("세이지") && Reachable(Find("훈련 시작")), "next idle member selected with a free seat");
            yield return VerifyBoard(1, 550);
            yield return Tap("Skill 피아노", "next-idle");
            yield return Tap("훈련 시작", "second-start");
            yield return ConfirmTraining("second-confirm", 550);
            yield return Wait("second debit", () => Balance(500) && Seats(2));
            Check(Selected("세이지") && Session("세이지", "피아노"), "last seat keeps the assigned member and skill");
            yield return VerifyBoard(2, 500);
            yield return Tap("Member 플럼", "third-artist");
            yield return Wait("full seats", () => Object.FindObjectsByType<Text>()
                .Any(t => t.text.Contains("자리가 모두 찼어요")));
            Check(Find("훈련 시작") == null, "no third seat");
            yield return Tap("뒤로", "full");
            yield return Tap("Training member 0", "practice-active");
            yield return Wait("room shortcut restores the first assignment", () => Selected("하람") && Session("하람", "드럼"));
            Check(Find("Skill 보컬") == null && Find("훈련 시작") == null, "busy member cannot change a session or restart");
            yield return Tap("뒤로", "active-member");
            yield return Tap("Room upgrade", "facilities");
            yield return CompareRooms("PRACTICE");
            yield return VerifyFacilities(true, 500);
            yield return Tap("뒤로", "locked");
            yield return Tap("뒤로", "practice-to-hub");
            foreach (var (room, type) in new[] { ("Recruit room", "OFFICE"), ("Production room", "STUDIO") })
            {
                yield return Tap(room, "enter-" + room);
                yield return Tap("Room upgrade", "upgrade-" + room);
                yield return CompareRooms(type);
                yield return Tap("뒤로", "compare-" + room);
                yield return Tap("뒤로", "hub-from-" + room);
            }
            yield return Tap("Artist room", "lounge");
            Check(Find("Room upgrade") == null, "lounge has no upgrades");
            yield return Tap("뒤로", "home");
            yield return Reconnect("SKIPPED", 500);
            yield return Tap("Hub home", "reconnected-hud");
            yield return CompareRooms("OFFICE");
            yield return VerifyFacilities(true, 500);
            yield return Tap("뒤로", "restored-facilities");
            yield return Tap("Training room", "reconnected");
            yield return Tap("Room action", "reopen");
            yield return Wait("both seats restored", () => Seats(2));
            Check(Find("훈련 시작") == null, "no start action when both seats are occupied");
            yield return VerifyBoard(2, 500);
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
            Object.FindObjectsByType<Text>().Any(t => t.name == "Balance" && t.text == value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));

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

        // The hub and an overlay may both have an active button with the same caption.
        // Prefer the raycast target, retaining a covered match for assertions about blocked input.
        private static Button Find(string label) => Object.FindObjectsByType<Button>().Where(button =>
        {
            if (!button.IsInteractable() || !button.isActiveAndEnabled) return false;
            var text = button.GetComponentInChildren<Text>()?.text.Trim();
            if (label == "+ 아티스트 투입")
                return button.name == label && text == "보컬";
            return button.name == label || text == label || (label == "하람  ·  보컬" && text?.StartsWith(label) == true);
        }).OrderByDescending(Reachable).FirstOrDefault();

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
