using System;
using System.Collections;
using System.Collections.Generic;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Settings;
using MusicTycoon.Features.Summary;
using MusicTycoon.Features.Unlock;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.Features.Production.EditorTools
{
    /// <summary>
    /// Drives Junsu's runtime API code against a running server from the editor, without touching any scene:
    /// guest → agency → Hub → board → production → release → showcase · summary · settings → guest login again.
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
        private const string GuestKeyPref = "musictycoon.guestKey";
        private const string ServerPref = "musictycoon.server";
        private static string previousGuestKey, previousServer;

        [MenuItem("Music Tycoon/API Smoke Test")]
        public static void RunFromMenu() => Start(Argument("-smokeServer") ?? "http://127.0.0.1:8080/", exitWhenDone: false);

        public static void Run() => Start(Argument("-smokeServer") ?? "http://127.0.0.1:8080/", exitWhenDone: true);

        private static bool exitOnFinish;

        private static void Start(string server, bool exitWhenDone)
        {
            if (routine != null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ApiSmoke] Run one test at a time outside Play mode.");
                return;
            }
            exitOnFinish = exitWhenDone;
            failed = false;
            log.Clear();
            stack.Clear();
            previousGuestKey = PlayerPrefs.HasKey(GuestKeyPref) ? GameSession.StoredGuestKey : null;
            previousServer = PlayerPrefs.GetString(ServerPref, "");
            AssemblyReloadEvents.beforeAssemblyReload += RestoreSession;
            EditorApplication.quitting += RestoreSession;
            routine = Steps(server);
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

        private static IEnumerator Steps(string server)
        {
            GameSession.SetServer(server);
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
            GameSession.MarkAgencyCreated();
            yield return HubReadClient.GetHud(hud => HubHudState.Set(hud), Fail);
            Check(GameSession.HasAgency && HubReadClient.HasSession && !HubReadClient.IsPreviewSession
                  && HubHudState.Current is HubHudSnapshot initial && initial.Balance == 600
                  && initial.UnclaimedMail == 0 && initial.Notifications == 0, "new agency HUD: 600 / 0 / 0");

            HubProductionGenre[] genres = null;
            yield return HubReadClient.GetProductionGenres(items => genres = items, Fail);
            Check(genres?.Length == 2 && genres[1].name == "R&B"
                  && string.Join(",", genres[1].sessions) == "보컬,신스패드,베이스,드럼", "Hub R&B slot order");
            if (failed) yield break;

            // A band so all four slots can be filled (dev fixture endpoint).
            yield return ApiClient.Post<DevBand>("api/v1/dev/agency?full=true", null, _ => { }, Error);

            ProductionApi.Board board = null;
            yield return ProductionApi.GetBoard(b => board = b, Error);
            Check(board != null && board.tutorial && board.genres.Length == 2 && board.artists.Length >= 6
                  && board.scoring != null && board.scoring.@base == 15 && board.genres[0].stems.Length == 4,
                "board parsed (tutorial, 2 genres, 6 artists, scoring, 4 stems)");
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
            var current = started?.current;
            Check(current != null && current.secondsLeft >= 0 && current.secondsLeft <= 10 && current.stems?.Length == 4,
                $"tutorial production started ({current?.secondsLeft} s left, {current?.stems?.Length} stems)");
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
            if (failed) yield break;

            yield return HubReadClient.GetHud(hud => HubHudState.Set(hud), Fail);
            Check(result.balance == agency.currency + result.revenue && HubHudState.Current?.Balance == result.balance,
                $"HUD matches the free tutorial release balance: {result.balance}");

            SongsApi.Showcase showcase = null;
            yield return SongsApi.Get(s => showcase = s, Error);
            Check(showcase != null && showcase.totalCount == 6 && showcase.songs[0].title == "첫눈에", "showcase parsed");
            if (failed) yield break;

            // Default lo-fi tracks: free from the start, never part of the unlock count.
            int unlockedBefore = showcase.unlockedCount;
            Check(showcase.tracks?.Length == 3 && showcase.tracks[0].title == "새벽 연습실" && showcase.tracks[2].fullMixKey == "mix/lofi/3"
                  && showcase.currentBgmTrackId == 0, "default tracks parsed");
            if (failed) yield break;
            long lofi = showcase.tracks[1].id;
            SongsApi.Showcase chosen = null;
            yield return SongsApi.SetBgmTrack(lofi, s => chosen = s, Error);
            Check(chosen != null && chosen.currentBgmTrackId == lofi && chosen.currentBgmSongId == 0
                  && chosen.CurrentMixKey == "mix/lofi/2" && chosen.CurrentTitle == "비 오는 창가"
                  && chosen.unlockedCount == unlockedBefore && chosen.totalCount == 6, "default track becomes the BGM without unlocking");
            SettingsApi.Values withTrack = null;
            yield return SettingsApi.Get(v => withTrack = v, Error);
            Check(withTrack?.currentBgmTitle == "비 오는 창가", "settings name the default track");
            SongsApi.Showcase reread = null;
            yield return SongsApi.Get(s => reread = s, Error);
            Check(reread?.CurrentMixKey == "mix/lofi/2", "default track survives a reload");
            ApiError refused = null;
            yield return SongsApi.SetBgmTrack(999999, _ => { }, e => refused = e);
            Check(refused?.code == "TRACK_NOT_FOUND" && reread != null, "unknown track refused");
            // An older client sends only songId: it must still work and clear the track.
            SongsApi.Showcase legacy = null;
            yield return ApiClient.Put<SongsApi.Showcase>("api/v1/songs/bgm", new LegacyBgm { songId = 0 }, s => legacy = s, Error);
            Check(legacy != null && legacy.currentBgmTrackId == 0 && legacy.currentBgmSongId == 0
                  && legacy.CurrentMixKey == null && legacy.CurrentTitle == "", "songId-only request clears the BGM");
            if (failed) yield break;

            SettingsApi.Values settings = null;
            yield return SettingsApi.Get(v => settings = v, Error);
            Check(settings != null && settings.bgmVolume == 80 && settings.provider == "GUEST", "settings parsed");

            SummaryOverlay.Data summary = null;
            yield return ApiClient.Get<SummaryOverlay.Data>("api/v1/summary", d => summary = d, Error);
            Check(summary != null, "summary parsed");

            GameSession.SignOut();
            Check(!HubReadClient.HasSession && !HubHudState.Current.HasValue, "logout clears Hub session and HUD");

            AuthApi.SessionResponse again = null;
            yield return AuthApi.LoginGuest(GameSession.StoredGuestKey, s => again = s, Error);
            Check(again != null && again.hasAgency && !string.IsNullOrEmpty(again.previousLoginAt),
                "guest logs in again with the stored key");
            if (failed) yield break;
            GameSession.Begin(again, true);
            yield return HubReadClient.GetHud(hud => HubHudState.Set(hud), Fail);
            Check(HubHudState.Current?.Balance == result.balance, "guest reconnects to the same Hub balance");
        }

        [Serializable] private sealed class DevBand { public long agencyId; public int artists; }
        [Serializable] private sealed class LegacyBgm { public long songId; }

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

        private static void RestoreSession()
        {
            EditorApplication.update -= Tick;
            EditorApplication.quitting -= RestoreSession;
            AssemblyReloadEvents.beforeAssemblyReload -= RestoreSession;
            routine = null;
            if (GameSession.IsLoggedIn) GameSession.SignOut();
            if (previousGuestKey == null) PlayerPrefs.DeleteKey(GuestKeyPref);
            else PlayerPrefs.SetString(GuestKeyPref, previousGuestKey);
            previousGuestKey = null;
            GameSession.SetServer(previousServer); // Saves both preferences, including an absent server override.
        }

        private static void Finish()
        {
            RestoreSession();
            foreach (var line in log) Debug.Log("[ApiSmoke] " + line);
            Debug.Log(failed ? "[ApiSmoke] RESULT FAILED" : "[ApiSmoke] RESULT PASSED");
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
