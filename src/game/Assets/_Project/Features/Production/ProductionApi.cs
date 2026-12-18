using System;
using System.Collections;
using System.Collections.Generic;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Production
{
    /// <summary>/api/v1/productions. Field names match the server JSON (JsonUtility).</summary>
    public static class ProductionApi
    {
        [Serializable] public sealed class Session { public long id; public string code; public string name; public int slotOrder; }

        [Serializable]
        public sealed class Target
        {
            public long songId;
            public string title;
            public int unlockOrder;
            public bool flagship;
            public int requiredScore;
            public long requiredRevenue;
            public bool allUnlocked;
            public double bpm;          // the song's bar grid (NFR-007); 0 from an older server
            public int firstBeatMs;
        }

        [Serializable] public sealed class Stem { public long sessionId; public int soundLevel; public string audioKey; }

        [Serializable]
        public sealed class Genre
        {
            public long id;
            public string code;
            public string name;
            public Session[] sessions;
            public Target target;
            public Stem[] stems;
            public int streakPenaltyPercent;
        }

        /// <summary>Same formula as the server, so the board can show the expected score and revenue (SCR-010).</summary>
        [Serializable]
        public sealed class Scoring
        {
            public int @base;
            public int[] rankBonus;
            public long revenuePerPoint;
            public double agencyMultiplier;

            public int Score(IEnumerable<int> ranks)
            {
                int total = 0;
                foreach (int rank in ranks)
                    total += @base + (rankBonus != null && rank >= 0 && rank < rankBonus.Length ? rankBonus[rank] : 0);
                return total;
            }

            public long Revenue(int score, int streakPenaltyPercent) =>
                (long)Math.Floor(score * revenuePerPoint * agencyMultiplier * (100 - streakPenaltyPercent) / 100.0);
        }

        [Serializable] public sealed class Skill { public long sessionId; public int rank; }

        [Serializable]
        public sealed class Artist
        {
            public long id;
            public string name;
            public string potentialGrade;
            public string status;
            public Skill[] skills;

            public int RankIn(long sessionId)
            {
                foreach (var skill in skills ?? Array.Empty<Skill>())
                    if (skill.sessionId == sessionId) return skill.rank;
                return 0;
            }
        }

        [Serializable] public sealed class Plan { public int parts; public long cost; public long seconds; }

        [Serializable]
        public sealed class CurrentSlot
        {
            public long sessionId;
            public string sessionName;
            public long artistId;
            public string artistName;
            public int rank;
        }

        [Serializable]
        public sealed class Current
        {
            public long id;
            public long genreId;
            public string genreName;
            public string songTitle;
            public string status;
            public string startedAt;
            public string endsAt;
            public long secondsLeft;
            public long cost;
            public CurrentSlot[] slots;
            public Stem[] stems;
            public double bpm;
            public int firstBeatMs;
        }

        [Serializable]
        public sealed class Board
        {
            public bool tutorial;
            public bool hasCurrent;
            public Current current;
            public Genre[] genres;
            public Artist[] artists;
            public Plan[] plans;
            public Scoring scoring;
        }

        [Serializable] public sealed class Started { public long productionId; public Current current; }

        [Serializable]
        public sealed class UnlockedSong
        {
            public long id;
            public string title;
            public int unlockOrder;
            public bool flagship;
            public string fullMixKey;
            public string rewardVideoKey;
        }

        [Serializable]
        public sealed class ReleaseResult
        {
            public long releaseId;
            public long productionId;
            public string genreName;
            public string songTitle;
            public int filledSessions;
            public int score;
            public long revenue;
            public int streakPenaltyPercent;
            public long balance;
            public int requiredScore;
            public long requiredRevenue;
            public int agencyExp;
            public bool unlockPassed;
            /// <summary>Passed, but this song was unlocked before: badge only, no reward (SCR-012).</summary>
            public bool alreadyUnlocked;
            public UnlockedSong unlockedSong;
            public bool trueEnding;
            public string coverKey;

            /// <summary>JsonUtility always creates nested objects; an absent song comes back with id 0.</summary>
            public bool HasUnlock => unlockedSong != null && unlockedSong.id > 0;
        }

        [Serializable] public sealed class SlotRequest { public long sessionId; public long artistId; }
        [Serializable] private sealed class StartRequest { public long genreId; public SlotRequest[] slots; }

        public static IEnumerator GetBoard(Action<Board> ok, Action<ApiError> fail) =>
            ApiClient.Get("api/v1/productions/board", ok, fail);

        public static IEnumerator GetCurrent(Action<Current> ok, Action<ApiError> fail) =>
            ApiClient.Get("api/v1/productions/current", ok, fail);

        public static IEnumerator Start(long genreId, SlotRequest[] slots, Action<Started> ok, Action<ApiError> fail) =>
            ApiClient.Post("api/v1/productions", new StartRequest { genreId = genreId, slots = slots }, ok, fail);

        [Serializable] public sealed class Cancelled { public long productionId; public long refund; public long balance; }

        /// <summary>Only while it is still running: half the cost comes back (D-11).</summary>
        public static IEnumerator Cancel(long productionId, Action<Cancelled> ok, Action<ApiError> fail) =>
            ApiClient.Post<Cancelled>($"api/v1/productions/{productionId}/cancel", null, ok, fail);

        public static IEnumerator Release(long productionId, Action<ReleaseResult> ok, Action<ApiError> fail) =>
            ApiClient.Post<ReleaseResult>($"api/v1/productions/{productionId}/release", null, ok, fail);

        public static readonly string[] RankNames = { "입문", "실무", "숙련", "전문" };
    }

    /// <summary>
    /// Production moments for other features. The tutorial (Seyoung) listens to these instead of touching the
    /// production screens.
    /// </summary>
    public static class ProductionEvents
    {
        public static event Action<ProductionApi.Current> Started;
        public static event Action<ProductionApi.ReleaseResult> Released;

        internal static void RaiseStarted(ProductionApi.Current current) => Started?.Invoke(current);
        internal static void RaiseReleased(ProductionApi.ReleaseResult result) => Released?.Invoke(result);

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Started = null;
            Released = null;
        }
    }
}
