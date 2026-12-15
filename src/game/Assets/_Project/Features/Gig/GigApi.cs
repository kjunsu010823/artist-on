using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Gig
{
    public static class GigApi
    {
        private const string Path = "api/v1/gigs";
        internal static string Rank(int rank) => rank switch
        {
            0 => "입문",
            1 => "실무",
            2 => "숙련",
            3 => "전문",
            _ => "미확인"
        };

        [Serializable] public sealed class Board
        {
            public long balance;
            public int boothCapacity, occupiedBooths, agencyExp;
            public Gig[] gigs;
            public Artist[] artists;
            public Active[] active;
            public Result[] recent;

            public bool Full => occupiedBooths >= boothCapacity;

            public bool Valid => boothCapacity > 0 && occupiedBooths >= 0 && balance >= 0 && agencyExp >= 0 &&
                gigs != null && gigs.Length > 0 && !Array.Exists(gigs, g => g == null || g.id <= 0 ||
                    string.IsNullOrEmpty(g.name) || g.minutes <= 0 || g.pay < 0 || g.expGain < 0 ||
                    g.requiredRank < 0 || g.requiredRank > 3 || (g.kind == "PART_TIME" ? g.sessionId != 0 :
                        (g.kind != "EVENT" && g.kind != "DELIVERY") || g.sessionId <= 0)) &&
                artists != null && !Array.Exists(artists, a => a == null || a.id <= 0 ||
                    string.IsNullOrEmpty(a.name) || a.skills == null || a.skills.Length == 0 ||
                    Array.Exists(a.skills, s => s == null || s.id <= 0 || string.IsNullOrEmpty(s.name) ||
                        s.rank < 0 || s.rank > 3)) &&
                active != null && !Array.Exists(active, a => a == null || a.remainingSeconds < 0) &&
                recent != null && !Array.Exists(recent, r => r == null || r.pay < 0 || r.expGain < 0 ||
                    r.beforeRank < 0 || r.beforeRank > 3 || r.afterRank < 0 || r.afterRank > 3);

            // The job's own session determines eligibility, regardless of the selected tab.
            public string Blocked(Artist artist, Gig gig)
            {
                if (artist == null) return "영입 필요";
                if (artist.status != "IDLE") return artist.Status;
                if (gig.sessionId != 0)
                {
                    var skill = Array.Find(artist.skills, s => s.id == gig.sessionId);
                    if (skill == null || skill.rank < gig.requiredRank) return Rank(gig.requiredRank) + " 필요";
                }
                if (gig.usesBooth && Full) return "부스 만석";
                return null;
            }
        }

        [Serializable] public sealed class Gig
        {
            public long id, sessionId, pay;
            public string kind, name, sessionName;
            public int requiredRank, minutes, expGain;
            public bool usesBooth;
        }

        [Serializable] public sealed class Artist
        {
            public long id;
            public string name, status, potentialGrade;
            public int remainingSeconds;
            public Skill[] skills;

            internal string Status => status switch
            {
                "IDLE" => "대기",
                "PRODUCING" => "녹음 중",
                "TRAINING" => "훈련 중",
                "ON_GIG" => "일감 중",
                _ => "배정 불가"
            };
        }

        [Serializable] public sealed class Skill
        {
            public long id;
            public string name;
            public int rank, exp, nextRankExp;
        }

        [Serializable] public sealed class Active
        {
            public long id, artistId, gigId, pay;
            public string artistName, gigName;
            public int remainingSeconds, agencyExp;
            public bool usesBooth;
        }

        [Serializable] public sealed class Result
        {
            public long id, pay;
            public string artistName, gigName;
            public int expGain, beforeRank, afterRank, agencyExp;
        }

        [Serializable] private sealed class Assignment
        {
            public long artistId, gigId, expectedPay;
            public int expectedMinutes;
        }

        public static IEnumerator Get(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Get(Path, done, fail);

        public static IEnumerator Start(Artist artist, Gig gig, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path, new Assignment
            {
                artistId = artist.id, gigId = gig.id, expectedPay = gig.pay, expectedMinutes = gig.minutes
            }, done, fail);
    }
}
