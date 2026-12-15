using System;
using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Mail;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MusicTycoon.Features.Tutorial.EditorTools
{
    public static partial class TutorialSmoke
    {
        // Only the batch editor talks to the local operator API. Never include credentials in a build or log.
        [Serializable] private sealed class OperatorLogin { public string loginId = "admin", password; }
        [Serializable] private sealed class OperatorSession { public string accessToken; }
        [Serializable] private sealed class TestItem { public long id; public string code, name; }

        private static IEnumerator MailSteps()
        {
            var local = GameSession.Server;
            var password = Environment.GetEnvironmentVariable("MUSIC_TYCOON_MAIL_QA_PASSWORD");
            if (!local.IsLoopback || local.Scheme != "http" || string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Use an isolated loopback server and set MUSIC_TYCOON_MAIL_QA_PASSWORD.");

            string token = null;
            IEnumerator Post(string path, string json, Action<string> read = null)
            {
                using var request = UnityWebRequest.Post(new Uri(local, "admin/api/" + path).AbsoluteUri, json, "application/json");
                request.redirectLimit = 0;
                request.timeout = 10;
                if (token != null) request.SetRequestHeader("Authorization", "Bearer " + token);
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                    throw new InvalidOperationException($"Local operator {path} returned HTTP {request.responseCode}");
                read?.Invoke(request.downloadHandler.text);
            }

            bool Has(string value) => Object.FindObjectsByType<Text>().Any(t => t.text == value);
            bool Count(int n)
            {
                var badge = GameObject.Find("Mail badge");
                return HubHudState.Current?.UnclaimedMail == n && (n == 0
                    ? badge == null
                    : badge != null && badge.GetComponent<Text>()?.text == n.ToString());
            }

            yield return Post("auth/login", JsonUtility.ToJson(new OperatorLogin { password = password }),
                body => token = JsonUtility.FromJson<OperatorSession>(body).accessToken);
            yield return NewGuest("Mail");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Mail", "empty-hud");
            yield return Wait("empty inbox", () => Count(0) && Has("받을 우편이 없어요"));
            Check(Find("모두 받기") == null, "empty inbox cannot claim");
            yield return Tap("보유 아이템", "empty-inbox");
            yield return Wait("empty inventory", () => Has("보유한 아이템이 없어요.") && Reachable(Find("닫기")));
            yield return Tap("닫기", "empty-items");

            long user = GameSession.UserId;
            string path = $"users/{user}/";
            var item = new TestItem { name = "공연 기념 배지", code = "MAIL_" + Guid.NewGuid().ToString("N").ToUpperInvariant() };
            yield return Post("items", JsonUtility.ToJson(item), body => item = JsonUtility.FromJson<TestItem>(body));
            string Qty(int n) => $"{{\"itemId\":{item.id},\"quantity\":{n},\"reason\":\"Mail QA\"}}";
            yield return Post(path + "grant-item", Qty(3));
            yield return Post(path + "grant", "{\"amount\":120,\"reason\":\"Mail QA\"}");
            yield return Post(path + "grant-item", Qty(2));

            GameSession.SignOut();
            LoginOverlay.Open();
            yield return Tap("게스트로 이어하기", "login");
            yield return Wait("summary lists three parcels", () => Reachable(Find("받기")) && Balance(600));
            yield return Tap("받기", "away-summary");
            yield return Wait("mail via summary", () => Count(3) && Reachable(Find("Mail claim 0")));
            Check(GameSession.UserId == user && Balance(600), "operator grant does not credit before claim");
            yield return Tap("Mail claim 0", "unclaimed");
            yield return Wait("one item claimed", () => Count(2) && Has("받음") && Balance(600));
            yield return Tap("보유 아이템", "claimed-one");
            yield return Wait("inventory two", () => Has(item.name) && Has("2개"));
            yield return Tap("우편 목록", "two-items");
            yield return Tap("모두 받기", "before-claim-all");
            yield return Wait("claim all, balance and badge", () => Count(0) && Balance(720) && Has("우편 2건 수령 완료"));
            Check(Find("모두 받기") == null && Find("Mail claim 0") == null &&
                Object.FindObjectsByType<Text>().Count(t => t.text == "받음") == 3, "three receipts without repeat buttons");
            yield return Tap("보유 아이템", "received");
            yield return Wait("combined inventory", () => Has(item.name) && Has("5개"));
            yield return Post(path + "revoke-item", Qty(1));
            yield return Tap("새로고침", "five-items");
            yield return Wait("revoked one", () => Has("4개"));
            yield return Tap("닫기", "four-items");
            yield return Reconnect("SKIPPED", 720);
            yield return Tap("Mail", "reconnected");
            yield return Wait("history", () => Count(0) && Has("받음"));
            yield return Tap("보유 아이템", "history");
            yield return Wait("persisted quantity", () => Has(item.name) && Has("4개"));
            MailApi.Board result = null;
            yield return MailApi.ClaimAll(data => result = data, error => failure = error.code);
            Check(result != null && result.Valid && result.claimedCount == 0 && result.currency == 720 &&
                result.inventory.Single().quantity == 4 && result.mails.Length == 3 && result.mails.All(m => m.claimed),
                "repeated claim-all is a no-op after reconnect");
            yield return Capture("persisted");
        }
    }
}
