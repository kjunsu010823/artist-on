using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Hub;

namespace MusicTycoon.Features.Recruit
{
    internal static class PaidRecruitApi
    {
        private const string Path = "api/v1/artists/recruit/";

        [Serializable] internal class Artist
        {
            public long artistId;
            public string name, potentialGrade;
        }

        [Serializable] internal sealed class Candidate : Artist
        {
            public long id;
            public int requiredLevel, cost;
            public bool recruited;
            public FirstRecruitApi.Skill[] skills;
        }

        [Serializable] internal sealed class Board
        {
            public long boardId, balance;
            internal long Quote => HubHudState.QuoteBalance(balance);
            public int remainingSeconds, refreshCost, agencyLevel, ownedCount, capacity, reserved;
            public Candidate[] items;
            public Artist[] roster;
            public bool Full => ownedCount + reserved >= capacity;

            public string Blocked(Candidate option)
            {
                if (option.recruited) return "영입 완료";
                if (Full) return reserved > 0 ? "경매 자리 예약 중" : "정원 가득 참";
                if (agencyLevel < option.requiredLevel) return $"기획사 Lv.{option.requiredLevel} 필요";
                if (Quote < option.cost) return $"재화 {option.cost - Quote} 부족";
                return null;
            }
        }

        [Serializable] private sealed class RefreshRequest { public long boardId; public int expectedCost; }
        [Serializable] private sealed class Contract { public long candidateId; public int expectedCost; }

        internal static IEnumerator Open(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "open", null, done, fail);

        internal static IEnumerator Refresh(Board board, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "refresh", new RefreshRequest { boardId = board.boardId, expectedCost = board.refreshCost }, done, fail);

        internal static IEnumerator Confirm(Candidate candidate, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "confirm", new Contract { candidateId = candidate.id, expectedCost = candidate.cost }, done, fail);
    }
}
