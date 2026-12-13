using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Playback;
using MusicTycoon.Features.Settings;
using MusicTycoon.Features.Summary;
using MusicTycoon.Features.Unlock;
using UnityEngine;

namespace MusicTycoon.Features.Account
{
    /// <summary>After login: volumes, BGM, then the away summary. Each step is optional when it fails.</summary>
    public sealed class SessionStartup : MonoBehaviour
    {
        internal static void Run(string previousLoginAt)
        {
            var go = new GameObject("Session start-up");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<SessionStartup>();
            runner.StartCoroutine(runner.Steps(previousLoginAt));
        }

        private IEnumerator Steps(string since)
        {
            yield return SettingsApi.Get(v => AudioPrefs.Set(v.sfxVolume, v.bgmVolume), _ => { });
            if (GameSession.HasAgency)
            {
                yield return SongsApi.Get(showcase =>
                    BgmPlayer.PlayMix(showcase.Find(showcase.currentBgmSongId)?.fullMixKey), _ => { });
                yield return SummaryOverlay.ShowIfAny(since);
            }
            Destroy(gameObject);
        }
    }
}
