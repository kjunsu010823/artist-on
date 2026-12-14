using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Settings
{
    /// <summary>/api/v1/settings: volumes saved on the server and the login provider for the Google button.</summary>
    public static class SettingsApi
    {
        [Serializable]
        public sealed class Values
        {
            public int sfxVolume;
            public int bgmVolume;
            public string provider;
            public bool googleLinked;
            /// <summary>Empty when no BGM is chosen.</summary>
            public string currentBgmTitle;
        }

        [Serializable] private sealed class Volumes { public int sfxVolume; public int bgmVolume; }

        public static IEnumerator Get(Action<Values> ok, Action<ApiError> fail) =>
            ApiClient.Get("api/v1/settings", ok, fail);

        public static IEnumerator Save(int sfx, int bgm, Action<Values> ok, Action<ApiError> fail) =>
            ApiClient.Put("api/v1/settings", new Volumes { sfxVolume = sfx, bgmVolume = bgm }, ok, fail);
    }
}
