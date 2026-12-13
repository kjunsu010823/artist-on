using System;
using System.Globalization;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Ending;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Unlock
{
    /// <summary>
    /// The showcase (SCR-014 · 025): every song by genre in unlock order. Unlocked songs can be played, set as the
    /// agency BGM and their reward scene replayed; the next locked song shows its requirements as a hint, later ones
    /// stay "커밍순". Opened with <c>UIRouter.Open("Showcase")</c>.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class ShowcaseScreen : MonoBehaviour
    {
        private ScreenKit kit;
        private ScreenKit.Frame frame;
        private SongsApi.Showcase data;
        private AudioSource listen;
        private long playing;
        private Text notice;
        private int version;

        private void Awake()
        {
            kit = new ScreenKit();
            frame = kit.Page(transform, "음반 진열장", "돌아가기", () => UIRouter.Close(), belowHud: true);
            listen = gameObject.AddComponent<AudioSource>();
            listen.playOnAwake = false;
            kit.Button(frame.Footer, "새로고침", HubWidgets.Control, HubWidgets.Ink, Reload);
        }

        private void OnEnable() => Reload();

        private void OnDisable()
        {
            version++;
            StopAllCoroutines();
            StopListening();
        }

        private void Reload()
        {
            int mine = ++version;
            ScreenKit.Clear(frame.Content);
            kit.Paragraph(frame.Content, "진열장을 불러오고 있어요.", 22, HubWidgets.Muted);
            StartCoroutine(SongsApi.Get(showcase =>
            {
                if (mine != version) return;
                data = showcase;
                Build();
            }, error =>
            {
                if (mine != version) return;
                ScreenKit.Clear(frame.Content);
                kit.Paragraph(frame.Content, error.message, 22, HubWidgets.Ink);
            }));
        }

        private void Build()
        {
            ScreenKit.Clear(frame.Content);
            frame.Title.text = "음반 진열장";
            kit.Paragraph(frame.Content, $"해금 {data.unlockedCount} / {data.totalCount}   ·   모두 해금하면 진엔딩", 21, HubWidgets.Muted);
            if (data.trueEnding)
            {
                var ending = kit.Row(frame.Content, 50);
                kit.Label(ending, "진엔딩 달성", 22, HubWidgets.Accent).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                kit.Button(ending, "진엔딩 다시 보기", HubWidgets.Selected, HubWidgets.Accent, () => EndingOverlay.Show(null), 200);
            }

            string genre = null;
            foreach (var song in data.songs ?? Array.Empty<SongsApi.Song>())
            {
                if (song.genreName != genre)
                {
                    genre = song.genreName;
                    kit.Paragraph(frame.Content, genre, 24, HubWidgets.Accent);
                }
                if (!song.unlocked)
                {
                    string hint = song.next
                        ? $"{song.unlockOrder}. ???   ·   해금 조건  4파트 + 평점 {song.requiredScore} + 매출 {Money(song.requiredRevenue)}"
                        : $"{song.unlockOrder}. 커밍순   ·   앞의 곡을 해금하면 열려요";
                    kit.Paragraph(frame.Content, hint, 20, HubWidgets.Muted);
                    continue;
                }
                var row = kit.Row(frame.Content, 52);
                string when = DateTimeOffset.TryParse(song.unlockedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
                    ? at.ToLocalTime().ToString("MM/dd", CultureInfo.InvariantCulture) + " 해금" : "";
                kit.Label(row, $"{song.unlockOrder}. 「{song.title}」{(song.flagship ? " · 대표곡" : "")}  {when}", 21, HubWidgets.Ink)
                    .gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                var choice = song;
                kit.Button(row, playing == song.id ? "정지" : "재생", HubWidgets.Control, HubWidgets.Ink, () => Toggle(choice), 90);
                bool isBgm = data.currentBgmSongId == song.id;
                kit.Button(row, isBgm ? "현재 BGM" : "BGM으로", isBgm ? HubWidgets.Selected : HubWidgets.Control,
                    isBgm ? HubWidgets.Accent : HubWidgets.Ink, () => SetBgm(isBgm ? 0 : choice.id), 130);
                kit.Button(row, "보상 씬", HubWidgets.Control, HubWidgets.Ink, () => Replay(choice), 110);
            }
            notice = kit.Paragraph(frame.Content, "", 20, HubWidgets.Accent);
        }

        private void Replay(SongsApi.Song song)
        {
            StopListening();
            Build();
            RewardOverlay.Show(song.id, song.title, song.flagship, song.fullMixKey, song.rewardVideoKey, false, Reload);
        }

        private void Toggle(SongsApi.Song song)
        {
            if (playing == song.id)
            {
                StopListening();
                Build();
                return;
            }
            StopListening();
            var clip = Resources.Load<AudioClip>("Audio/" + song.fullMixKey);
            if (clip == null)
            {
                notice.text = "완성 음원 파일이 아직 없어요.";
                return;
            }
            BgmPlayer.Duck(true);
            listen.clip = clip;
            listen.volume = AudioPrefs.Bgm;
            listen.Play();
            playing = song.id;
            Build();
        }

        private void StopListening()
        {
            if (playing == 0) return;
            listen.Stop();
            playing = 0;
            BgmPlayer.Duck(false);
        }

        private void SetBgm(long songId)
        {
            int mine = version;
            StartCoroutine(SongsApi.SetBgm(songId, showcase =>
            {
                if (mine != version) return;
                data = showcase;
                BgmPlayer.PlayMix(data.Find(songId)?.fullMixKey);
                Build();
            }, error =>
            {
                if (mine == version && notice != null) notice.text = error.message;
            }));
        }

        private static string Money(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
