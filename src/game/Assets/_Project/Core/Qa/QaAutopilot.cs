#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Auction;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Mail;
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
    /// Flows that stand in for the manual cases (qa-test-plan 9.3 · 9.4 · 9.5, a script hook changes the server around
    /// them): ops-watch (MC-04), auction-cross (MC-02), same-account (MC-03), outage-watch (RES-05), kill-release and
    /// kill-mail then after-kill (LC-02), clock-before then clock-after (LC-04), token-renew (LC-06).
    ///
    /// Reports to the log (logcat tag Unity): "[QA] PASS ...", "[QA] WAIT &lt;signal&gt;" when the script must act, and
    /// one "[QA] RESULT PASSED|FAILED flow=..." line at the end. Any exception logged by the game during the flow fails
    /// it: that is how a feature that breaks only on this platform (IL2CPP stripping, a missing permission) shows up.
    /// "[QA] MEASURE name seconds=..." lines are timings for the report; they never fail a flow by themselves.
    /// After "WAIT name ..." a flow that needs the script to finish first waits for the file qa/go-name, which the
    /// script creates. Screenshots, qa/session.txt (user and guest key, for the script's second session) and
    /// qa/state.txt (what a flow leaves for the next one) go to Application.persistentDataPath/qa.
    ///
    /// Button captions and names follow Seyoung's editor smoke test (Features/Tutorial/Editor/TutorialSmoke.cs).
    /// When a screen changes, update both.
    /// </summary>
    public sealed class QaAutopilot : MonoBehaviour
    {
        private const string Tag = "[QA] ";

        private string flow, stage = "start", failure, folder;
        private float waitSeconds = 40, startedAt, flowLimitSeconds = 300;
        private int shots;
        private bool finished, paused, resumedAfterPause;
        private double resumedAt;
        private readonly List<double> callMs = new();
        private int callErrors, callNetwork;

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
            if (float.TryParse(Option("qaLimit"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var limit) && limit >= 60)
                pilot.flowLimitSeconds = limit;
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
            ApiClient.Answered += OnCall;
            Debug.Log($"{Tag}START flow={flow} platform={Application.platform} device={SystemInfo.deviceModel} " +
                $"os={SystemInfo.operatingSystem} screen={Screen.width}x{Screen.height} server={GameSession.Server} " +
                $"clock={DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}");
            StartCoroutine(Drive(Flow()));
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            ApiClient.Answered -= OnCall;
        }

        private void OnApplicationPause(bool pause)
        {
            if (pause) paused = true;
            else if (paused)
            {
                resumedAfterPause = true;
                resumedAt = Time.realtimeSinceStartupAsDouble;
            }
            Debug.Log(Tag + (pause ? "paused" : "resumed"));
        }

        // Every game call while the flow runs: the client's own view of latency and errors (MC-05, NET-07).
        private void OnCall(string method, string path, long status, double ms, string code)
        {
            if (finished) return;
            callMs.Add(ms);
            if (status == 0) callNetwork++;
            else if (status >= 400) callErrors++;
            if (status == 0 || status >= 500 || ms > 3000)
                Debug.Log($"{Tag}CALL {method} {path} status={status} ms={ms:0} code={code}");
        }

        private string CallSummary()
        {
            if (callMs.Count == 0) return "calls=0";
            var sorted = callMs.OrderBy(x => x).ToList();
            double p95 = sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * .95) - 1)];
            return $"calls={sorted.Count} p50={sorted[sorted.Count / 2]:0} p95={p95:0} max={sorted[sorted.Count - 1]:0} " +
                $"errors={callErrors} network={callNetwork}";
        }

        private void OnLog(string message, string trace, LogType type)
        {
            if (finished || message.StartsWith(Tag, StringComparison.Ordinal)) return;
            if (type == LogType.Exception || type == LogType.Assert)
                failure ??= "game exception: " + message.Split('\n')[0];
        }

        private void Update()
        {
            if (!finished && Time.realtimeSinceStartup - startedAt > flowLimitSeconds)
                failure ??= $"flow took more than {flowLimitSeconds:0} s";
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
                case "ops-watch": return OpsWatch();
                case "auction-cross": return AuctionCross();
                case "same-account": return SameAccount();
                case "outage-watch": return OutageWatch();
                case "kill-release": return KillRelease();
                case "kill-mail": return KillMail();
                case "after-kill": return AfterKill();
                case "clock-before": return ClockBefore();
                case "clock-after": return ClockAfter();
                case "token-renew": return TokenRenew();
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
            WriteSession();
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
            string token = GameSession.AccessToken;
            Signal("background");
            yield return Wait("sent to background and back", () => resumedAfterPause,
                seconds: Mathf.Max(180, flowLimitSeconds - 60));
            yield return new WaitForSecondsRealtime(3);
            yield return ReadMarket(expectOk: true, retryFor: 20);
            Check(GameSession.IsLoggedIn && GameSession.UserId == user && !LoginVisible(),
                "same session after resume, no login screen");
            // LC-01: the hub must show fresh values, not the ones from before the pause.
            yield return Wait("hub refreshed after resume", () => Hud() is HubHudSnapshot h && h.ReceivedAt > resumedAt, 30);
            Measure("hub refreshed after resume", resumedAt);
            long wallet = -1;
            yield return Wallet(v => wallet = v);
            yield return Wait("hub balance equals the server", () => Balance() == wallet, 30);
            Pass($"hub balance {Balance()} equals the server, token {(GameSession.AccessToken == token ? "kept" : "renewed")}");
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

        // ---- flows for the manual cases: the script hook changes the server around them -----------------------------

        /// <summary>MC-04: a campaign mail, a mail channel lock and a maintenance window, as the player sees them.</summary>
        private IEnumerator OpsWatch()
        {
            yield return LoggedIn();
            long mail = Hud()?.UnclaimedMail ?? -1;
            Check(mail >= 0, "hub shows the mail count");
            yield return Await("campaign");
            double t = Now();
            yield return Wait("campaign mail on the hub", () => (Hud()?.UnclaimedMail ?? -1) > mail, 60);
            Measure("campaign mail shown on the hub", t);
            yield return Shot("campaign");

            yield return Await("lock-mail");
            yield return Tap("Mail", "mailbox");
            yield return Tap("Mail claim 0", "claim-locked");
            t = Now();
            yield return Wait("lock message on the mail screen", () => Showing("QA 우편 잠금"), 20);
            Measure("lock message after the tap", t);
            yield return Shot("locked");
            yield return Await("unlock-mail");
            long before = -1, after = -1;
            yield return Wallet(v => before = v);
            yield return Tap("Mail claim 0", "claim-unlocked");
            for (double until = Now() + 20; Now() < until && after <= before;)
            {
                yield return new WaitForSecondsRealtime(1);
                yield return Wallet(v => after = v);
            }
            Check(after > before, $"claim works after unlock ({before} -> {after})");
            UIRouter.CloseAll();

            yield return Await("maintenance-on");
            t = Now();
            yield return Wait("maintenance visible on the hub", () => HubHudState.ConnectionLost || Showing("점검"), 60);
            Measure("maintenance visible on the hub", t);
            Pass("hub shows: " + (ShowingText("점검") ?? ShowingText("연결") ?? "?"));
            yield return Shot("maintenance-hub");
            yield return Tap("Auction entry", "market");
            t = Now();
            yield return Wait("maintenance message on the market screen", () => Showing("점검"), 30);
            Measure("maintenance message on the market screen", t);
            Pass("market shows: " + ShowingText("점검"));
            yield return Shot("maintenance-market");
            yield return Await("maintenance-off");
            t = Now();
            bool MarketNormal() => !string.IsNullOrEmpty(Label("Auction clock")) && !Showing("점검");
            for (double until = Now() + 30; Now() < until && !MarketNormal();) yield return null;
            if (MarketNormal()) Measure("market screen normal by itself after maintenance off", t);
            else
            {
                // A screen opened during maintenance has no board to refresh: it waits for the player.
                Debug.Log($"{Tag}OBSERVE market screen still shows \"{ShowingText("점검")}\" 30 s after maintenance ended");
                yield return Shot("stale-market");
                yield return Tap("다시 확인", "retry");
                yield return Wait("market screen normal after 다시 확인", MarketNormal, 20);
                Measure("market screen normal after the player taps 다시 확인", t);
            }
            UIRouter.CloseAll();
            yield return Wait("hub banner gone", () => !HubHudState.ConnectionLost, 60);
            Measure("hub normal after maintenance off", t);
            yield return Shot("normal");
            Pass("operator actions shown and cleared");
        }

        /// <summary>MC-02: my bid, another player's higher bid on the same lot, and my refund, on the market screen.</summary>
        private IEnumerator AuctionCross()
        {
            yield return LoggedIn();
            yield return Await("fund");
            MailApi.Board box = null;
            yield return MailApi.ClaimAll(b => box = b, _ => { });
            Check(box != null, "operator funds claimed");
            yield return Tap("Auction entry", "market");
            AuctionApi.Board board = null;
            yield return Market(b => board = b);
            Check(board != null && board.Open, "an auction round is open");
            int index = Array.FindIndex(board.lots, l => l.CanBid && !l.mine && l.minimumBid <= board.currency);
            Check(index >= 0, "a lot I can afford");
            long lotId = board.lots[index].id, before = board.currency;
            yield return Wait("lot buttons", () => Reachable(Find("Auction bid " + index)), 20);
            yield return Tap("Auction bid " + index, "bid");
            yield return Tap("입찰 확정", "bid-confirm");
            for (double until = Now() + 15; Now() < until && !(board?.lots?[index].mine ?? false);)
            {
                yield return new WaitForSecondsRealtime(1);
                yield return Market(b => board = b);
            }
            Check(board.lots[index].mine, "my bid through the screen is the highest");
            long paid = before - board.currency;
            yield return Shot("highest");
            yield return Await("outbid", $"lot={lotId} round={board.roundId}");
            double t = Now();
            yield return Wait("other bid shown on the market screen", () => Showing("최고가 갱신") || Showing("다시 입찰"), 30);
            Measure("another player's bid shown on my screen", t);
            yield return Shot("outbid");
            for (double until = Now() + 30; Now() < until && (board?.refunds?.Length ?? 0) == 0;)
            {
                yield return new WaitForSecondsRealtime(1);
                yield return Market(b => board = b);
            }
            Check(board.refunds.Length > 0, "a refund waits for me");
            yield return Tap("Auction refunds", "refunds");
            yield return Tap("Auction claim 0", "refund-claim");
            for (double until = Now() + 15; Now() < until && board.currency < before;)
            {
                yield return new WaitForSecondsRealtime(1);
                yield return Market(b => board = b);
            }
            Check(board.currency == before, $"refund returns the whole bid ({paid}): {board.currency} = {before}");
            yield return Shot("refunded");
        }

        /// <summary>MC-03: the same account in a second session (the script) claims the same mail as this screen.</summary>
        private IEnumerator SameAccount()
        {
            yield return LoggedIn();
            yield return Await("second-session");
            MailApi.Board box = null;
            for (double until = Now() + 30; Now() < until && (box == null || box.unclaimedCount != 1);)
            {
                yield return MailApi.Get(b => box = b, _ => { });
                yield return new WaitForSecondsRealtime(1);
            }
            Check(box != null && box.unclaimedCount == 1, "exactly one mail to claim");
            var letter = box.mails.First(m => !m.claimed);
            long before = box.currency;
            yield return Tap("Mail", "mailbox");
            yield return Wait("mail card", () => Reachable(Find("Mail claim 0")), 20);
            yield return Await("race", $"mail={letter.mailId}");
            yield return Tap("Mail claim 0", "claim-race");
            yield return new WaitForSecondsRealtime(4);
            yield return Shot("after-race");
            yield return MailApi.Get(b => box = b, _ => { });
            Check(box.mails.First(m => m.mailId == letter.mailId).claimed, "the mail is claimed");
            Check(box.currency == before + letter.currencyAmount,
                $"paid once: {before} + {letter.currencyAmount} = {box.currency}");
            Pass("mail screen says: " + (ShowingText("이미") ?? ShowingText("받았") ?? "(no message)"));
            yield return ReadMarket(expectOk: true);
            Pass("this session still works after the second login: both sessions are allowed");
            UIRouter.CloseAll();
            double t = Now();
            long wallet = box.currency;
            yield return Wait("hub balance equals the server", () => Balance() == wallet, 30);
            Measure("hub caught up with the other session", t);
        }

        /// <summary>RES-05: what the player sees while RES-02 breaks the database (the script runs it).</summary>
        private IEnumerator OutageWatch()
        {
            yield return LoggedIn();
            yield return Await("outage");
            string over = Path.Combine(folder, "go-outage-over");
            double start = Now(), nextRead = 0, nextShot = 0;
            bool sawError = false, sawLogin = false, sawBanner = false;
            var messages = new HashSet<string>();
            while (!File.Exists(over))
            {
                if (Now() - start > flowLimitSeconds - 100) throw new TimeoutException("the outage did not end");
                sawLogin |= LoginVisible();
                sawBanner |= HubHudState.ConnectionLost;
                if (Now() >= nextRead)
                {
                    nextRead = Now() + 5;
                    AuctionApi.Board board = null;
                    ApiError error = null;
                    double sent = Now();
                    yield return AuctionApi.Get(b => board = b, e => error = e);
                    Debug.Log($"{Tag}OBSERVE t={Now() - start:0} status={(board != null ? 200 : error?.status ?? -1)} " +
                        $"code={error?.code} ms={(Now() - sent) * 1000:0} banner={HubHudState.ConnectionLost}");
                    if (error != null)
                    {
                        if (!sawError) yield return Shot("first-error");
                        sawError = true;
                        if (!string.IsNullOrEmpty(error.message)) messages.Add(error.message);
                    }
                }
                if (Now() >= nextShot)
                {
                    nextShot = Now() + 30;
                    yield return Shot("outage");
                }
                yield return null;
            }
            TryDelete(over);
            Pass($"seen during the outage: banner={sawBanner}, messages: {string.Join(" | ", messages)}");
            Check(sawError, "the client saw the outage");
            Check(!sawLogin, "never sent to the login screen");
            double t = Now();
            yield return ReadMarket(expectOk: true, retryFor: 60);
            Measure("calls work again after the outage", t);
            yield return Wait("hub banner gone", () => !HubHudState.ConnectionLost, 60);
            Measure("hub normal after the outage", t);
            yield return Shot("recovered");
            Check(GameSession.IsLoggedIn && !LoginVisible(), "same session after the outage");
        }

        /// <summary>LC-02 part 1: the release request leaves, then the script kills the app before the answer.</summary>
        private IEnumerator KillRelease()
        {
            yield return LoggedIn();
            yield return Await("prepare-release");
            ProductionApi.Current current = null;
            for (double until = Now() + 150; Now() < until && !(current != null && current.id > 0 && current.secondsLeft <= 0);)
            {
                yield return new WaitForSecondsRealtime(2);
                yield return ProductionApi.GetCurrent(c => current = c, _ => { });
            }
            Check(current != null && current.id > 0 && current.secondsLeft <= 0, "a finished recording to release");
            Releases list = null;
            yield return ApiClient.Get<Releases>("api/v1/productions/releases", r => list = r, _ => { });
            long before = -1;
            yield return Wallet(v => before = v);
            Check(list?.items != null && before >= 0, "release history and balance read");
            SaveState($"kind=release\nid={current.id}\nbalance={before}\nreleases={list.items.Length}\n");
            yield return Await("slow");
            bool answered = false;
            StartCoroutine(ProductionApi.Release(current.id, _ => answered = true, _ => answered = true));
            yield return new WaitForSecondsRealtime(1);
            Check(!answered, "release request in flight");
            Signal("kill");
            yield return new WaitForSecondsRealtime(40);
            throw new InvalidOperationException("the script did not stop the app");
        }

        /// <summary>LC-02 part 1: the mail claim is tapped, then the script kills the app before the answer.</summary>
        private IEnumerator KillMail()
        {
            yield return LoggedIn();
            yield return Await("prepare-mail");
            MailApi.Board box = null;
            for (double until = Now() + 30; Now() < until && (box == null || box.unclaimedCount != 1);)
            {
                yield return MailApi.Get(b => box = b, _ => { });
                yield return new WaitForSecondsRealtime(1);
            }
            Check(box != null && box.unclaimedCount == 1, "exactly one mail to claim");
            var letter = box.mails.First(m => !m.claimed);
            SaveState($"kind=mail\nid={letter.mailId}\nbalance={box.currency}\namount={letter.currencyAmount}\n");
            yield return Tap("Mail", "mailbox");
            yield return Wait("mail card", () => Reachable(Find("Mail claim 0")), 20);
            yield return Await("slow");
            yield return Tap("Mail claim 0", "claim");
            yield return new WaitForSecondsRealtime(1);
            Signal("kill");
            yield return new WaitForSecondsRealtime(40);
            throw new InvalidOperationException("the script did not stop the app");
        }

        /// <summary>LC-02 part 2: after the restart the server did it once or not at all, and the screen agrees.</summary>
        private IEnumerator AfterKill()
        {
            yield return LoggedIn();
            var state = LoadState();
            long id = long.Parse(state["id"]), before = long.Parse(state["balance"]), wallet = -1;
            if (state["kind"] == "release")
            {
                int had = int.Parse(state["releases"]);
                Releases list = null;
                yield return ApiClient.Get<Releases>("api/v1/productions/releases", r => list = r, _ => { });
                int added = list.items.Length - had;
                Pass(added == 1 ? "the release reached the server before the kill" : $"the server has {added} new releases");
                if (added == 0)
                {
                    ProductionApi.ReleaseResult result = null;
                    yield return ProductionApi.Release(id, r => result = r, _ => { });
                    Check(result != null, "release works after the restart");
                    yield return ApiClient.Get<Releases>("api/v1/productions/releases", r => list = r, _ => { });
                    added = list.items.Length - had;
                }
                Check(added == 1, "released exactly once");
                long revenue = list.items.OrderByDescending(r => r.id).First().revenue;
                yield return Wallet(v => wallet = v);
                Check(wallet == before + revenue, $"paid once: {before} + {revenue} = {wallet}");
            }
            else
            {
                long amount = long.Parse(state["amount"]);
                MailApi.Board box = null;
                yield return MailApi.Get(b => box = b, _ => { });
                bool claimed = box.mails.First(m => m.mailId == id).claimed;
                Pass(claimed ? "the claim reached the server before the kill" : "the claim did not reach the server");
                if (!claimed) yield return MailApi.Claim(id, b => box = b, _ => { });
                yield return MailApi.Get(b => box = b, _ => { });
                wallet = box.currency;
                Check(wallet == before + amount, $"paid once: {before} + {amount} = {wallet}");
            }
            double t = Now();
            yield return Wait("hub balance equals the server", () => Balance() == wallet, 30);
            Measure("hub shows the server's balance after the restart", t);
            yield return Shot("after-kill");
        }

        /// <summary>LC-04 part 1: a long recording runs; then the script moves the phone's clock a day ahead.</summary>
        private IEnumerator ClockBefore()
        {
            yield return LoggedIn();
            yield return Await("prepare-long-production");
            ProductionApi.Current current = null;
            for (double until = Now() + 30; Now() < until && !(current != null && current.id > 0);)
            {
                yield return ProductionApi.GetCurrent(c => current = c, _ => { });
                yield return new WaitForSecondsRealtime(1);
            }
            Check(current != null && current.secondsLeft > 600, "a long recording is running");
            long before = -1;
            yield return Wallet(v => before = v);
            SaveState($"kind=clock\nid={current.id}\nbalance={before}\nleft={current.secondsLeft}\n");
            Pass($"recording {current.id}, {current.secondsLeft} s left, balance {before}");
            yield return Await("clock-forward");
        }

        /// <summary>LC-04 part 2: with the clock a day ahead the server still decides; nothing is paid early.</summary>
        private IEnumerator ClockAfter()
        {
            Pass($"phone clock now {DateTimeOffset.Now:yyyy-MM-dd HH:mm}");
            yield return LoggedIn();
            var state = LoadState();
            long id = long.Parse(state["id"]), before = long.Parse(state["balance"]), left = long.Parse(state["left"]);
            ProductionApi.Current current = null;
            yield return ProductionApi.GetCurrent(c => current = c, _ => { });
            Check(current != null && current.id == id && current.secondsLeft > 0 && current.secondsLeft <= left &&
                current.secondsLeft >= left - 900, $"server still counts the recording ({current?.secondsLeft} s left)");
            ApiError refused = null;
            yield return ProductionApi.Release(id, _ => { }, e => refused = e);
            Check(refused != null && refused.code == "PRODUCTION_NOT_DONE", $"early release refused ({refused?.code})");
            long wallet = -1;
            yield return Wallet(v => wallet = v);
            Check(wallet == before, $"balance unchanged ({before} -> {wallet})");
            // The session keeper compares the token's end with the phone clock: count how often it renews.
            string token = GameSession.AccessToken;
            int renewals = 0;
            for (double until = Now() + 60; Now() < until;)
            {
                if (GameSession.AccessToken != token) { renewals++; token = GameSession.AccessToken; }
                yield return null;
            }
            Debug.Log($"{Tag}MEASURE token renewals in 60 s with the clock ahead count={renewals}");
            Check(GameSession.IsLoggedIn && !LoginVisible(), "still logged in");
            yield return Shot("clock-ahead");
            yield return Await("clock-restore");
        }

        /// <summary>LC-06: with a short token lifetime the game renews by itself and the player never sees a login.</summary>
        private IEnumerator TokenRenew()
        {
            yield return LoggedIn();
            long user = GameSession.UserId;
            string token = GameSession.AccessToken;
            double minutes = (GameSession.ExpiresAt - DateTimeOffset.UtcNow).TotalMinutes;
            Check(minutes < 7, $"short token lifetime in effect ({minutes:0.0} min)");
            double t = Now();
            yield return Wait("token renewed by itself", () => GameSession.IsLoggedIn && GameSession.AccessToken != token, 180);
            Measure("token renewed", t);
            Check(GameSession.UserId == user && !LoginVisible(), "same player, no login screen");
            yield return ReadMarket(expectOk: true);
            token = GameSession.AccessToken;
            int renewals = 0;
            for (double until = Now() + 70; Now() < until;)
            {
                if (GameSession.AccessToken != token) { renewals++; token = GameSession.AccessToken; }
                yield return null;
            }
            Debug.Log($"{Tag}MEASURE token renewals in the next 70 s count={renewals}");
            Check(renewals <= 2 && !LoginVisible(), "no renewal storm");
        }

        // ---- steps ------------------------------------------------------------------------------------------------

        private IEnumerator LoggedIn()
        {
            Check(!string.IsNullOrEmpty(GameSession.StoredGuestKey), "a stored guest (run first-release first)");
            yield return Wait("automatic login", () => GameSession.IsLoggedIn && GameSession.HasAgency && !LoginVisible()
                && Object.FindAnyObjectByType<SessionStartup>() == null && HubHudState.Current != null);
            if (Find("모두 확인") != null) yield return Tap("모두 확인", "summary");
            WriteSession();
            Pass($"logged in, user {GameSession.UserId}");
        }

        /// <summary>Signals the script and waits until it has done its part (it creates qa/go-name).</summary>
        private IEnumerator Await(string name, string detail = "", float seconds = 240)
        {
            string go = Path.Combine(folder, "go-" + name);
            TryDelete(go);
            Signal(string.IsNullOrEmpty(detail) ? name : name + " " + detail);
            yield return Wait("script: " + name, () => File.Exists(go), seconds);
            TryDelete(go);
        }

        private static IEnumerator Market(Action<AuctionApi.Board> done)
        {
            AuctionApi.Board board = null;
            yield return AuctionApi.Get(b => board = b, _ => { });
            if (board != null && board.Valid) done(board);
        }

        /// <summary>The server's balance, from the mail board (the same wallet the hub shows).</summary>
        private static IEnumerator Wallet(Action<long> done)
        {
            MailApi.Board board = null;
            yield return MailApi.Get(b => board = b, _ => { });
            done(board != null && board.Valid ? board.currency : -1);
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
        private static HubHudSnapshot? Hud() => HubHudState.Current;
        private static bool LoginVisible() => Object.FindAnyObjectByType<LoginOverlay>() != null;
        private static double Now() => Time.realtimeSinceStartupAsDouble;

        private static bool Showing(string part) => ShowingText(part) != null;

        private static string ShowingText(string part) => Object.FindObjectsByType<Text>()
            .Where(t => t.isActiveAndEnabled && t.text != null && t.text.Contains(part))
            .Select(t => t.text.Replace('\n', ' ')).FirstOrDefault();

        // ---- files shared with the script ---------------------------------------------------------------------------

        [Serializable] private sealed class Releases { public ReleaseItem[] items; }
        [Serializable] private sealed class ReleaseItem { public long id, revenue; }

        private void WriteSession()
        {
            try
            {
                File.WriteAllText(Path.Combine(folder, "session.txt"),
                    $"user={GameSession.UserId}\nguestKey={GameSession.StoredGuestKey}\n");
            }
            catch (Exception e) { Debug.LogWarning(Tag + "session file: " + e.Message); }
        }

        private void SaveState(string text) => File.WriteAllText(Path.Combine(folder, "state.txt"), text);

        private Dictionary<string, string> LoadState() => File.ReadAllLines(Path.Combine(folder, "state.txt"))
            .Select(line => line.Split(new[] { '=' }, 2)).Where(kv => kv.Length == 2)
            .ToDictionary(kv => kv[0].Trim(), kv => kv[1].Trim());

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception e) { Debug.LogWarning(Tag + "cannot delete " + Path.GetFileName(path) + ": " + e.Message); }
        }

        private static void Measure(string what, double since) =>
            Debug.Log($"{Tag}MEASURE {what} seconds={Now() - since:0.0}");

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
                ? $"{Tag}RESULT PASSED flow={flow} seconds={Time.realtimeSinceStartup - startedAt:0} {CallSummary()}"
                : $"{Tag}RESULT FAILED flow={flow} stage={stage} reason={failure} {CallSummary()}");
        }
    }
}
#endif
