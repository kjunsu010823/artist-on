using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Hub;

namespace MusicTycoon.Features.Training
{
    public static class TrainingApi
    {
        private const string Path = "api/v1/trainings";

        [Serializable] public sealed class Board
        {
            public int practiceLevel, seatCapacity, durationSeconds, expGain;
            public long balance, cost;
            internal long Quote => HubHudState.QuoteBalance(balance);
            public Artist[] artists;
            public Active[] active;
            public Result[] recent;
        }

        [Serializable] public sealed class Artist
        {
            public long id;
            public string name, status, potentialGrade;
            public int remainingSeconds;
            public Skill[] skills;
        }

        [Serializable] public sealed class Skill
        {
            public long id;
            public string name;
            public int exp, rank, nextRankExp;
            public bool capped;
        }

        [Serializable] public sealed class Active
        {
            public long id, artistId;
            public string artistName, sessionName;
            public int remainingSeconds, expGain;
        }

        [Serializable] public sealed class Result
        {
            public long id;
            public string artistName, sessionName;
            public int beforeExp, afterExp, beforeRank, afterRank;
            public bool nextRankPossible;
        }

        [Serializable] private sealed class Assignment
        {
            public long artistId, sessionId, expectedCost;
        }

        public static IEnumerator Get(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Get(Path, done, fail);

        public static IEnumerator Start(Artist artist, Skill skill, long cost, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path, new Assignment { artistId = artist.id, sessionId = skill.id, expectedCost = cost },
                done, fail);
    }
}
