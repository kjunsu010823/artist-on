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

        /// <summary>A default lo-fi song: free from the start, never part of the unlock count or the ending.</summary>
        [Serializable]
        public sealed class Track
        {
            public long id;
            public string title;
            public string fullMixKey;
        }

        [Serializable]
        public sealed class Showcase
        {
            public long currentBgmSongId;
            /// <summary>The chosen default track, 0 when a song or the default theme plays.</summary>
            public long currentBgmTrackId;
            public bool trueEnding;
            public string trueEndingAt;
            public int unlockedCount;
            public int totalCount;
            public Song[] songs;
            public Track[] tracks;

            public Song Find(long id)
            {
                foreach (var song in songs ?? Array.Empty<Song>()) if (song.id == id) return song;
                return null;
            }

            public Track FindTrack(long id)
            {
                foreach (var track in tracks ?? Array.Empty<Track>()) if (track.id == id) return track;
                return null;
            }

            /// <summary>What the hub BGM should play: the chosen song or default track, null for the default theme.</summary>
            public string CurrentMixKey => currentBgmTrackId > 0 ? FindTrack(currentBgmTrackId)?.fullMixKey
                : Find(currentBgmSongId) is { unlocked: true } song ? song.fullMixKey : null;

            /// <summary>Title of the chosen BGM, empty for the default theme.</summary>
            public string CurrentTitle => currentBgmTrackId > 0 ? FindTrack(currentBgmTrackId)?.title ?? ""
                : Find(currentBgmSongId) is { unlocked: true } song ? song.title : "";
        }

        [Serializable] private sealed class Bgm { public long songId; public long trackId; }

        public static IEnumerator Get(Action<Showcase> ok, Action<ApiError> fail) =>
            ApiClient.Get("api/v1/songs", ok, fail);

        /// <summary>songId 0 goes back to no BGM.</summary>
        public static IEnumerator SetBgm(long songId, Action<Showcase> ok, Action<ApiError> fail) =>
            ApiClient.Put("api/v1/songs/bgm", new Bgm { songId = songId }, ok, fail);

        /// <summary>Plays a default track as the BGM. trackId 0 goes back to no BGM.</summary>
        public static IEnumerator SetBgmTrack(long trackId, Action<Showcase> ok, Action<ApiError> fail) =>
            ApiClient.Put("api/v1/songs/bgm", new Bgm { trackId = trackId }, ok, fail);
    }
}
