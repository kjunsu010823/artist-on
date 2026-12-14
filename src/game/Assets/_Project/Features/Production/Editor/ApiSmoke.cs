using System;
using System.Collections;
using System.Collections.Generic;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Settings;
using MusicTycoon.Features.Summary;
using MusicTycoon.Features.Unlock;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.Features.Production.EditorTools
{
    /// <summary>
    /// Drives Junsu's runtime API code against a running server from the editor, without touching any scene:
    /// guest → agency → board → production → release → showcase · summary · settings → guest login again.
    /// It checks real JSON through JsonUtility and the bearer handling, not the screen layout.
    ///
    ///   Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Production.EditorTools.ApiSmoke.Run
    ///         -smokeServer http://127.0.0.1:18080/   (server started with MUSIC_TYCOON_DEV_FIXTURES=true)
    ///
    /// Exit code 0 when every step passes. Also in the menu: Music Tycoon/API Smoke Test.
    /// </summary>
    public static class ApiSmoke
    {
        private static IEnumerator routine;
        private static readonly Stack<IEnumerator> stack = new();
        private static readonly List<string> log = new();
        private static bool failed;
        private static double startedAt;

        [MenuItem("Music Tycoon/API Smoke Test")]
        public static void RunFromMenu() => Start(Argument("-smokeServer") ?? "http://127.0.0.1:8080/", exitWhenDone: false);

        public static void Run() => Start(Argument("-smokeServer") ?? "http://127.0.0.1:8080/", exitWhenDone: true);

        private static bool exitOnFinish;

        private static void Start(string server, bool exitWhenDone)
        {
            exitOnFinish = exitWhenDone;
            failed = false;
            log.Clear();
            stack.Clear();
            GameSession.SetServer(server);
            GameSession.ForgetGuestKey();
            routine = Steps();
            stack.Push(routine);
            startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            Debug.Log("[ApiSmoke] server " + server);
        }

        /// <summary>Steps nested coroutines by hand; an AsyncOperation is waited until done.</summary>
        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - startedAt > 120) { Fail("timed out"); Finish(); return; }
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (top.Current is AsyncOperation op && !op.isDone) return;
                bool more;
                try { more = top.MoveNext(); }
                catch (Exception e) { Fail(e.ToString()); Finish(); return; }
                if (!more) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                return;
            }
            Finish();
        }

        private static IEnumerator Steps()
        {
            AuthApi.SessionResponse session = null;
            yield return AuthApi.CreateGuest(s => session = s, Error);
            Check(session != null && !string.IsNullOrEmpty(session.accessToken) && !string.IsNullOrEmpty(session.guestKey),
                "guest created");
            if (failed) yield break;
            GameSession.Begin(session, true);
            Check(!session.hasAgency, "new guest has no agency");

            AgencyApi.NameCheck check = null;
            yield return AgencyApi.CheckName("운영자 기획", c => check = c, Error);
            Check(check != null && !check.available && check.code == "NAME_BANNED", "banned name refused");

            string name = "스모크" + UnityEngine.Random.Range(1000, 9999);
            AgencyApi.Created agency = null;
            yield return AgencyApi.Create(name, a => agency = a, Error);
            Check(agency != null && agency.currency == 600, $"agency {name} with 600");
            if (failed) yield break;

            // A band so all four slots can be filled (dev fixture endpoint).
            yield return ApiClient.Post<DevBand>("api/v1/dev/agency?full=true", null, _ => { }, Error);

            ProductionApi.Board board = null;
            yield return ProductionApi.GetBoard(b => board = b, Error);
            Check(board != null && board.tutorial && board.genres.Length == 2 && board.artists.Length >= 6
                  && board.scoring != null && board.scoring.@base == 15 && board.genres[0].stems.Length == 8,
                "board parsed (tutorial, 2 genres, 6 artists, scoring, 8 stems)");
            if (failed) yield break;

            var ballad = board.genres[0];
            var slots = new List<ProductionApi.SlotRequest>();
            var used = new HashSet<long>();
            foreach (var session2 in ballad.sessions)
                foreach (var artist in board.artists)
                    if (!used.Contains(artist.id) && artist.status == "IDLE" && artist.RankIn(session2.id) >= 1)
                    {
                        slots.Add(new ProductionApi.SlotRequest { sessionId = session2.id, artistId = artist.id });
                        used.Add(artist.id);
                        break;
                    }
            Check(slots.Count == 4, "four 실무 artists found for 발라드");
            int expected = board.scoring.Score(new[] { 1, 1, 1, 1 });

            ProductionApi.Started started = null;
            yield return ProductionApi.Start(ballad.id, slots.ToArray(), s => started = s, Error);
            Check(started != null && started.current.secondsLeft <= 10 && started.current.stems.Length == 4,
                "tutorial production started (10 s, 4 stems)");
            if (failed) yield break;

            var until = EditorApplication.timeSinceStartup + 11.5;
            while (EditorApplication.timeSinceStartup < until) yield return null;

            ProductionApi.ReleaseResult result = null;
            yield return ProductionApi.Release(started.productionId, r => result = r, Error);
            Check(result != null && result.score == expected && result.filledSessions == 4 && result.requiredScore == 66,
                $"released: score {result?.score} (expected {expected}), revenue {result?.revenue}");
            Check(result != null && result.unlockPassed == (result.score >= 66 && result.revenue >= 650),
                "unlock decision matches the requirements");
            Check(result == null || result.HasUnlock == result.unlockPassed, "first pass gives the reward");

            SongsApi.Showcase showcase = null;
            yield return SongsApi.Get(s => showcase = s, Error);
            Check(showcase != null && showcase.totalCount == 6 && showcase.songs[0].title == "임시 1", "showcase parsed");

            SettingsApi.Values settings = null;
            yield return SettingsApi.Get(v => settings = v, Error);
            Check(settings != null && settings.bgmVolume == 80 && settings.provider == "GUEST", "settings parsed");

            SummaryOverlay.Data summary = null;
            yield return ApiClient.Get<SummaryOverlay.Data>("api/v1/summary", d => summary = d, Error);
            Check(summary != null, "summary parsed");

            AuthApi.SessionResponse again = null;
            yield return AuthApi.LoginGuest(GameSession.StoredGuestKey, s => again = s, Error);
            Check(again != null && again.hasAgency && !string.IsNullOrEmpty(again.previousLoginAt),
                "guest logs in again with the stored key");
        }

        [Serializable] private sealed class DevBand { public long agencyId; public int artists; }

        private static void Error(ApiError e) => Fail($"API {e.status} {e.code}: {e.message}");

        private static void Check(bool ok, string what)
        {
            log.Add((ok ? "PASS " : "FAIL ") + what);
            if (!ok) failed = true;
        }

        private static void Fail(string why)
        {
            log.Add("FAIL " + why);
            failed = true;
        }

        private static void Finish()
        {
            EditorApplication.update -= Tick;
            foreach (var line in log) Debug.Log("[ApiSmoke] " + line);
            Debug.Log(failed ? "[ApiSmoke] RESULT FAILED" : "[ApiSmoke] RESULT PASSED");
            GameSession.SignOut();
            if (exitOnFinish) EditorApplication.Exit(failed ? 1 : 0);
        }

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
