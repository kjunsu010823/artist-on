using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Unlock
{
    /// <summary>/api/v1/songs: the showcase, BGM choice and ending state.</summary>
    public static class SongsApi
    {
        [Serializable]
        public sealed class Song
        {
            public long id;
            public long genreId;
            public string genreName;
            public string title;
            public int unlockOrder;
            public bool flagship;
            public bool unlocked;
            /// <summary>The genre's next song to unlock: its requirements are shown as the hint.</summary>
            public bool next;
            public string unlockedAt;
            public int requiredScore;
            public long requiredRevenue;
            public string fullMixKey;
            public string rewardVideoKey;
        }

        [Serializable]
        public sealed class Showcase
        {
            public long currentBgmSongId;
            public bool trueEnding;
            public string trueEndingAt;
            public int unlockedCount;
            public int totalCount;
            public Song[] songs;

            public Song Find(long id)
            {
                foreach (var song in songs ?? Array.Empty<Song>()) if (song.id == id) return song;
                return null;
            }
        }

        [Serializable] private sealed class Bgm { public long songId; }

        public static IEnumerator Get(Action<Showcase> ok, Action<ApiError> fail) =>
            ApiClient.Get("api/v1/songs", ok, fail);

        /// <summary>songId 0 goes back to no BGM.</summary>
        public static IEnumerator SetBgm(long songId, Action<Showcase> ok, Action<ApiError> fail) =>
            ApiClient.Put("api/v1/songs/bgm", new Bgm { songId = songId }, ok, fail);
    }
}
