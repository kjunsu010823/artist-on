using MusicTycoon.Core.UI;
using MusicTycoon.Features.Ending;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Unlock
{
    /// <summary>
    /// The showcase (SCR-025): every song by genre in unlock order. Unlocked songs can be played and set as the
    /// agency BGM; locked ones show only their place. Opened with <c>UIRouter.Open("Showcase")</c>.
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
            frame.Title.text = $"음반 진열장  {data.unlockedCount}/{data.totalCount}";
            if (data.trueEnding)
            {
                var ending = kit.Row(frame.Content, 50);
                kit.Label(ending, "진엔딩 달성", 22, HubWidgets.Accent).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                kit.Button(ending, "엔딩 보기", HubWidgets.Selected, HubWidgets.Accent, () => EndingOverlay.Show(null), 160);
            }

            string genre = null;
            foreach (var song in data.songs ?? new SongsApi.Song[0])
            {
                if (song.genreName != genre)
                {
                    genre = song.genreName;
                    kit.Paragraph(frame.Content, genre, 24, HubWidgets.Accent);
                }
                var row = kit.Row(frame.Content, 52);
                string name = song.unlocked
                    ? $"{song.unlockOrder}. 「{song.title}」{(song.flagship ? " · 대표곡" : "")}"
                    : $"{song.unlockOrder}. 잠김 — 앞의 곡을 해금하면 열려요";
                kit.Label(row, name, 21, song.unlocked ? HubWidgets.Ink : HubWidgets.Muted)
                    .gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                if (!song.unlocked) continue;
                var choice = song;
                kit.Button(row, playing == song.id ? "정지" : "듣기", HubWidgets.Control, HubWidgets.Ink, () => Toggle(choice), 100);
                bool isBgm = data.currentBgmSongId == song.id;
                kit.Button(row, isBgm ? "BGM 사용 중" : "BGM으로", isBgm ? HubWidgets.Selected : HubWidgets.Control,
                    isBgm ? HubWidgets.Accent : HubWidgets.Ink, () => SetBgm(isBgm ? 0 : choice.id), 150);
            }
            notice = kit.Paragraph(frame.Content, "", 20, HubWidgets.Accent);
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
    }
}
