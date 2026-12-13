using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Recruit
{
    // The client sends only a roll count or selection. The server owns the stats and hidden limits.
    internal static class FirstRecruitApi
    {
        private const string Path = "api/v1/artists/first-recruit/";

        [Serializable] internal sealed class Skill
        {
            public string code, name;
            public int exp, rank;
        }

        [Serializable] internal sealed class Roll
        {
            public int rollNumber;
            public Skill[] skills;
        }

        [Serializable] internal sealed class Result
        {
            public string status, name, potentialGrade;
            public long artistId;
            public int remainingRerolls, selectedRollNumber;
            public Roll[] rolls;
            public bool Recruited => status == "RECRUITED";
        }

        [Serializable] private sealed class RerollRequest { public int expectedRollCount; }
        [Serializable] private sealed class ConfirmRequest { public int rollNumber; }

        internal static IEnumerator Open(Action<Result> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "open", null, done, fail);

        internal static IEnumerator Reroll(int count, Action<Result> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "reroll", new RerollRequest { expectedRollCount = count }, done, fail);

        internal static IEnumerator Confirm(int number, Action<Result> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "confirm", new ConfirmRequest { rollNumber = number }, done, fail);
    }
}
