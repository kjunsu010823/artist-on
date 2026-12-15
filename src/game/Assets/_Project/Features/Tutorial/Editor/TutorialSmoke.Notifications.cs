using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Notification;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Recruit;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MusicTycoon.Features.Tutorial.EditorTools
{
    public static partial class TutorialSmoke
    {
        private enum ReadVia { Inbox, All, Toast }

        // Optional multi-page scenario. Only run against a disposable local database.
        private static IEnumerator NotificationHistory()
        {
            yield return NewGuest("NTest");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Notifications", "hub");
            yield return Wait("empty inbox", () => Object.FindObjectsByType<Text>().Any(t => t.text == "새 소식이 없어요"));
            Debug.Log("[TutorialSmoke] Seed notification history now, user " + GameSession.UserId);
            yield return Wait("35 seeded alerts", () => HubHudState.Current?.Notifications == 35 &&
                Reachable(Find("Notification item 0")));
            var scroll = GameObject.Find("Notification list").GetComponent<ScrollRect>();
            yield return Capture("first-page");
            Check(Find("Notification item 29") != null && Find("Notification item 30") == null,
                "first page contains 30 alerts");
            scroll.verticalNormalizedPosition = 0;
            yield return Wait("automatic second page", () => Find("Notification item 34") != null);
            scroll = GameObject.Find("Notification list").GetComponent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0;
            yield return Capture("second-page");
            Check(Find("더 보기") == null && Reachable(Find("Notification item 34")), "last five alerts are reachable");
            scroll.verticalNormalizedPosition = 1;

            string[] routes = { "Auction", "Training", "Gig" };
            for (int i = 0; i < routes.Length; i++)
            {
                string route = routes[i];
                yield return Tap("Notification item " + i, "open-" + route);
                yield return Wait(route, () => UIRouter.Current != null &&
                    UIRouter.Current.name.StartsWith(route) && Reachable(Find("뒤로")));
                Check(HubHudState.Current?.Notifications == 34 - i, "one read before opening " + route);
                yield return Tap("뒤로", route);
                yield return Wait("back to inbox", () => Reachable(Find("Notification item 0")));
            }
            yield return Tap("Notification item 3", "no-destination");
            yield return Wait("read without navigation", () => HubHudState.Current?.Notifications == 31);
            Check(Object.FindAnyObjectByType<NotificationScreen>() != null, "unlinked alert stays in inbox");
            yield return Tap("모두 읽음", "bulk");
            yield return Wait("all pages read", () => HubHudState.Current?.Notifications == 0);
            var results = new System.Collections.Generic.HashSet<long>();
            long cursor = 0;
            do
            {
                NotificationApi.Page page = null;
                yield return NotificationApi.Get(cursor, data => page = data, error => failure = error.code);
                Check(page != null && page.Valid && page.unreadCount == 0 &&
                    page.notifications.All(item => item.read && results.Add(item.notificationId)),
                    "page contains unique read alerts");
                cursor = page.nextBeforeId;
            } while (cursor != 0);
            Check(results.Count == 35, "read all includes the next page");
            yield return Capture("read-all");
            yield return Tap("닫기", "close-inbox");
            yield return Tap("Auction entry", "original-hub");
            yield return Wait("original auction", () => UIRouter.Top?.Id == "Auction" && Reachable(Find("Notifications")));
            var original = UIRouter.Current;
            yield return Tap("Notifications", "original-auction");
            yield return Wait("history from auction", () => Reachable(Find("Notification item 0")));
            yield return Tap("Notification item 0", "auction-alert");
            yield return Wait("linked auction", () => UIRouter.Top?.Id == "Auction" &&
                UIRouter.Current != original && Reachable(Find("뒤로")));
            yield return Tap("뒤로", "linked-auction");
            yield return Wait("back to source inbox", () => Reachable(Find("Notification item 0")));
            yield return Tap("닫기", "source-inbox");
            yield return Wait("original auction restored", () => UIRouter.Current == original &&
                original != null && Reachable(Find("뒤로")));
            yield return Capture("restored-auction");
        }

        private static IEnumerator NotificationSteps()
        {
            // Each new guest gets a real free 10-second production. No direct DB writes or dev fixture.
            foreach (var path in new[] { ReadVia.Inbox, ReadVia.All, ReadVia.Toast })
            {
                if (path != ReadVia.Inbox)
                {
                    GameSession.SignOut();
                    GameSession.ForgetGuestKey();
                    LoginOverlay.Open();
                }
                yield return NotificationGuest(path);
            }
        }

        private static IEnumerator NotificationGuest(ReadVia path)
        {
            const string toast = "Notification toast";
            const string row = "Notification item 0";
            bool Has(string text) => Object.FindObjectsByType<Text>().Any(t => t.text == text);
            bool Hud(int count)
            {
                var badge = Object.FindObjectsByType<Text>().FirstOrDefault(t => t.name == "Notification count");
                return HubHudState.Current?.Notifications == count &&
                    (count == 0 ? badge == null : badge != null && badge.text == count.ToString());
            }
            void Fail(ApiError error) => failure = path + " " + stage + " " + error.code;

            yield return NewGuest("Bell");
            yield return Tap("건너뛰기", path + "-skip");
            yield return Wait("guide dismissed", () => !GuideVisible() && Hud(0));
            yield return Tap("Notifications", path + "-hub");
            yield return Wait("empty notification inbox", () => Has("새 소식이 없어요") && Reachable(Find("닫기")));
            Check(Find(row) == null && Find("모두 읽음") == null, path + " new guest has no other guest's alerts");
            yield return Tap("닫기", path + "-empty");
            yield return Wait("back on hub", () => Reachable(Find("Production room")));

            stage = "recruit and produce";
            FirstRecruitApi.Result recruit = null;
            yield return FirstRecruitApi.Open(_ => { }, Fail);
            yield return FirstRecruitApi.Confirm(1, data => recruit = data, Fail);
            Check(recruit?.Recruited == true, path + " first artist recruited");
            ProductionApi.Board board = null;
            yield return ProductionApi.GetBoard(data => board = data, Fail);
            var ballad = board.genres.Single(g => g.code == "BALLAD");
            var vocal = ballad.sessions.Single(s => s.code == "VOCAL");
            var slot = new ProductionApi.SlotRequest { sessionId = vocal.id, artistId = recruit.artistId };
            ProductionApi.Started started = null;
            yield return ProductionApi.Start(ballad.id, new[] { slot }, data => started = data, Fail);
            Check(started?.current != null && started.current.cost == 0 && started.current.secondsLeft <= 10,
                path + " first production started");
            // The server rounds secondsLeft up. Its scheduler may finish just before our release request.
            var deadline = Time.realtimeSinceStartup + started.current.secondsLeft;
            float appeared = 0;
            yield return new WaitForSecondsRealtime(Mathf.Max(0, started.current.secondsLeft - 1f));
            while (Time.realtimeSinceStartup < deadline)
            {
                if (appeared == 0 && GameObject.Find(toast) != null)
                    appeared = Time.realtimeSinceStartup;
                yield return null;
            }
            // The toast scenario needs a completed track. A local timer cannot establish
            // that the server has reached the deadline. Poll reads only, never retry release.
            var until = Time.realtimeSinceStartup + 5f;
            while (true)
            {
                ProductionApi.Board fresh = null;
                yield return ProductionApi.GetBoard(data => fresh = data, Fail);
                if (failure != null) yield break;
                if (fresh?.current == null || fresh.current.id != started.productionId)
                    throw new System.InvalidOperationException(path + " production changed before release");
                if (fresh.current.status == "DONE" && fresh.current.secondsLeft == 0) break;
                if (Time.realtimeSinceStartup >= until)
                    throw new System.TimeoutException(path + " production not ready on server");
                Debug.Log($"[TutorialSmoke] {path} server has {fresh.current.secondsLeft}s left");
                yield return new WaitForSecondsRealtime(0.15f);
            }
            ProductionApi.ReleaseResult released = null;
            yield return ProductionApi.Release(started.productionId, data => released = data, Fail);
            Check(released?.productionId == started.productionId, path + " production released");

            yield return Wait("production toast", () => Reachable(Find(toast)));
            if (appeared == 0) appeared = Time.realtimeSinceStartup;
            yield return Wait("one unread alert on HUD", () => Hud(1));
            if (path == ReadVia.Toast)
            {
                yield return Tap(toast, "tap-toast");
            }
            else
            {
                yield return Capture(path + "-toast");
                yield return Wait("toast automatically hidden", () => GameObject.Find(toast) == null);
                float duration = Time.realtimeSinceStartup - appeared;
                Check(duration >= 2.7f && duration < 4f && Hud(1),
                    $"{path} toast dismissed after {duration:F2}s without reading");
                yield return Tap("Notifications", path + "-unread-hud");
                yield return Wait("unread notification", () => Reachable(Find(row)) && Reachable(Find("모두 읽음")));
                Check(Hud(1), path + " opening inbox does not mark read");
                yield return Tap(path == ReadVia.All ? "모두 읽음" : row, path + "-unread");
            }

            yield return Wait("HUD read", () => Hud(0));
            if (path != ReadVia.All)
            {
                yield return Wait("production destination", () => Object.FindAnyObjectByType<ProductionScreen>() != null
                    && Reachable(Find("추천 배치")));
                Check(GameObject.Find(toast) == null, path + " production opened without lingering toast");
                yield return Tap("뒤로", path + "-production");
                if (path == ReadVia.Inbox)
                    yield return Wait("return to inbox", () => Reachable(Find(row)));
                else
                {
                    yield return Wait("return to toast origin", () => Reachable(Find("Production room")) &&
                        Object.FindAnyObjectByType<NotificationScreen>() == null);
                    yield return Tap("Notifications", path + "-back");
                }
            }
            yield return Wait("read notification in history", () => Reachable(Find(row)) && Find("모두 읽음") == null);
            NotificationApi.Page saved = null;
            yield return NotificationApi.Get(0, data => saved = data, Fail);
            Check(saved != null && saved.unreadCount == 0 && saved.notifications.Length == 1 &&
                saved.notifications[0].type == "PRODUCTION_DONE" && saved.notifications[0].read,
                path + " server records one read production alert");
            yield return Tap("닫기", path + "-read");
            yield return Reconnect("SKIPPED", checked((int)released.balance));
            yield return Tap("Notifications", path + "-reconnected");
            yield return Wait("read history restored", () => Reachable(Find(row)) && Hud(0));
            NotificationApi.Page restored = null;
            yield return NotificationApi.Get(0, data => restored = data, Fail);
            Check(restored != null && restored.unreadCount == 0 && restored.notifications.Length == 1 &&
                restored.notifications[0].notificationId == saved.notifications[0].notificationId &&
                restored.notifications[0].read && Find("모두 읽음") == null && GameObject.Find(toast) == null,
                path + " same read alert after login without replay");
            yield return Tap("닫기", path + "-persisted");
        }
    }
}
