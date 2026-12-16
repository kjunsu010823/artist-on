using System;
using System.Collections;
using MusicTycoon.Core.Telemetry;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace MusicTycoon.Features.Unlock
{
    /// <summary>
    /// The unlock reward (FR-009, SCR-013): 「불 꺼진 방」 plays its reward video, the other songs show a turning record
    /// over their full mix. Music and video repeat until the player leaves. [계속] opens after a second so that the
    /// press that opened the reward cannot close it. Also replayed from the showcase.
    /// Video from Resources/Video/&lt;key&gt;, audio from Resources/Audio/&lt;key&gt;.
    /// </summary>
    public sealed class RewardOverlay : MonoBehaviour
    {
        public struct Reward
        {
            public long SongId;
            public string Title, GenreName, FullMixKey, VideoKey;
            public bool Flagship, IsBgm;
            /// <summary>Opened from the showcase: the song is not new.</summary>
            public bool Replay;
            /// <summary>This unlock completes every song, so the ending follows.</summary>
            public bool EndingNext;
        }

        private const int Order = 900;
        private const float OpenAfter = 1, VideoTimeout = 5, FadeOut = .3f;

        private KitStage stage;
        private Reward reward;
        private Action closed;
        private AudioSource sound;
        private VideoPlayer video;
        private RenderTexture target;
        private RectTransform record;
        private Button continueButton;
        private string note;
        private bool saving, leaving, ready;
        private float openedAt;

        public static void Show(Reward reward, Action onClosed)
        {
            var root = ScreenKit.OverlayCanvas("Unlock reward", Order);
            PlayTracker.Cover("Reward", root.gameObject);
            root.gameObject.AddComponent<RewardOverlay>().Begin(reward, onClosed);
        }

        private void Begin(Reward value, Action onClosed)
        {
            (reward, closed) = (value, onClosed);
            openedAt = Time.unscaledTime;
            BgmPlayer.Duck(true);
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.volume = AudioPrefs.Bgm;
            var clip = string.IsNullOrEmpty(reward.VideoKey) ? null : Resources.Load<VideoClip>("Video/" + reward.VideoKey);
            if (clip != null) PlayVideo(clip);
            else PlayMix();
            stage = new KitStage(transform, Leave);
            Draw();
        }

        private void Update()
        {
            if (stage.Resized()) Draw();
            float age = Time.unscaledTime - openedAt;
            if (record != null) record.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 90 % 360);
            if (!ready && age >= OpenAfter)
            {
                ready = true;
                continueButton.interactable = true;
            }
            if (video != null && !video.isPrepared && age > VideoTimeout) NoVideo();
        }

        // ---------- sound and video ----------

        private void PlayMix()
        {
            var clip = string.IsNullOrEmpty(reward.FullMixKey) ? null : Resources.Load<AudioClip>("Audio/" + reward.FullMixKey);
            if (clip == null) return;
            sound.clip = clip;
            sound.loop = true;
            sound.Play();
        }

        private void PlayVideo(VideoClip clip)
        {
            target = new RenderTexture((int)clip.width, (int)clip.height, 0);
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.clip = clip;
            video.isLooping = true;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = target;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            video.SetTargetAudioSource(0, sound);
            video.errorReceived += (_, _) => NoVideo();
            video.Play();
        }

        /// <summary>The phone could not play the clip: the record and the full mix take its place.</summary>
        private void NoVideo()
        {
            if (video == null) return;
            video.Stop();
            Destroy(video);
            video = null;
            PlayMix();
            Draw();
        }

        // ---------- drawing ----------

        private void Draw()
        {
            stage.Clear();
            record = null;
            Color genre = Theme.Genre(reward.GenreName);
            if (video != null) DrawVideo();
            else DrawRecord(genre);

            var body = stage.Body;
            bool tall = stage.Tall;
            float left = 30, row = stage.Height - 96, side = 240;
            float main = tall ? stage.Width - left * 2 - side - 12 : 220;
            float x = tall ? left : stage.Width - 36 - main - 12 - side;
            var bgm = Ui.Button(body, "BGM으로 설정", reward.IsBgm ? ButtonKind.Sound : ButtonKind.Secondary,
                reward.IsBgm ? "지금 BGM" : "BGM으로 설정", reward.IsBgm ? "check" : "music", null, SetBgm);
            bgm.interactable = !reward.IsBgm && !saving;
            Ui.Place(bgm, x, row, side, 72);
            continueButton = Ui.Button(body, "계속", ButtonKind.Primary, reward.EndingNext ? "엔딩 보기" : "계속", "play", null, Leave);
            continueButton.interactable = ready;
            Ui.Place(continueButton, x + side + 12, row, main, 72);
        }

        private void DrawVideo()
        {
            // The whole picture stays visible on a tall screen; a dark copy of it fills the space around.
            void Frame(float x, float y, float w, float h, Color tint)
            {
                var picture = Ui.Place(Ui.Node(stage.Back, "Video"), x, y, w, h).gameObject.AddComponent<Picture>();
                (picture.Texture, picture.Radius, picture.FocusY, picture.color, picture.raycastTarget) = (target, 0, .5f, tint, false);
            }
            float w = stage.FullWidth, h = stage.FullHeight;
            if (stage.Tall)
            {
                Frame(0, 0, w, h, new Color(.2f, .2f, .22f));
                float picture = w * target.height / target.width;
                Frame(0, (h - picture) * .4f, w, picture, Color.white);
            }
            else Frame(0, 0, w, h, Color.white);
            stage.Shade(0, h * .5f, w, h * .5f + 2, 0, .95f, false);
            float y = stage.Height - (stage.Tall ? 310 : 228);
            float width = stage.Tall ? stage.Width - 60 : stage.Width - 600;
            Words(30, y, width, false, stage.Tall ? 76 : 84);
        }

        private void DrawRecord(Color genre)
        {
            var glow = Ui.Fill(Ui.Node(stage.Back, "Glow")).gameObject.AddComponent<Image>();
            glow.raycastTarget = false;
            var gradient = glow.gameObject.AddComponent<VerticalGradient>();
            gradient.Top = Color.Lerp(Theme.Bg, genre, .34f);
            gradient.Bottom = Theme.Bg;

            bool tall = stage.Tall;
            float area = stage.Height - 120;
            float cover = tall ? Mathf.Min(340, stage.Width * .52f) : Mathf.Min(360, area - 60);
            float group = cover * 1.5f, textWidth = tall ? stage.Width - 60 : Mathf.Min(520, stage.Width - group - 160);
            float x = tall ? (stage.Width - group) / 2 : (stage.Width - group - 64 - textWidth) / 2;
            float y = tall ? Mathf.Max(60, (area - cover - 300) / 2) : 30 + (area - cover) / 2;
            float disc = cover * .92f;
            var holder = Ui.Isolate(Ui.Place(Ui.Node(stage.Body, "Record area"), x + group - disc, y + (cover - disc) / 2, disc, disc));
            record = Ui.Fill(Ui.Node(holder, "Turning"));
            Ui.Place(Ui.Record(record, disc, genre), 0, 0, disc, disc);
            Ui.Place(Ui.Shape(record, "Hole", Shapes.Circle, Theme.Bg, Image.Type.Simple), disc / 2 - 8, disc / 2 - 8, 16, 16);
            Ui.Place(Ui.Shape(record, "Notch", Shapes.Fill(3), Theme.Alpha(Theme.Bg, .45f)), disc / 2 - 3, disc * .35f, 6, disc * .07f);
            // The record has a canvas of its own, so the cover gets one too and is certain to stay in front.
            var front = Ui.Isolate(Ui.Place(Ui.Node(stage.Body, "Cover area"), x, y, cover, cover));
            Ui.Fill(Ui.Cover(front, genre));

            if (tall) Words(30, y + cover + 48, textWidth, true, 72);
            else Words(x + group + 64, y + (cover - 230) / 2, textWidth, false, 72);
        }

        /// <summary>Tag, title, sound bars (not over a video) and where the song went.</summary>
        private void Words(float x, float y, float w, bool center, int size)
        {
            var body = stage.Body;
            var align = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            var chip = Ui.Chip(body, $"{reward.GenreName}{(reward.Flagship ? " 대표곡" : "")}{(reward.Replay ? "" : " 해금")}", Theme.Amber, "award");
            Ui.Place(chip, center ? x + (w - chip.sizeDelta.x) / 2 : x, y, chip.sizeDelta.x, 40);
            var title = Ui.Line(body, reward.Title, size, Theme.Ink, x, y + 48, w, size * 1.25f, false, align, Ui.DisplayFor(reward.Title));
            Ui.Shrink(title, 34);
            y += 56 + size * 1.25f;
            if (video == null)
            {
                float bars = Mathf.Min(w, 420);
                var equalizer = Ui.Fill(Ui.Node(Ui.Isolate(Ui.Place(Ui.Node(body, "Sound"), center ? x + (w - bars) / 2 : x, y, bars, 44)),
                    "Equalizer")).gameObject.AddComponent<Equalizer>();
                (equalizer.Bars, equalizer.color, equalizer.Playing, equalizer.raycastTarget) = (28, Theme.Teal, sound.isPlaying, false);
                y += 54;
            }
            Ui.Line(body, note ?? (reward.EndingNext ? "마지막 곡이에요. 이어서 엔딩이 나와요"
                : reward.Replay ? "음반 진열장에 있는 곡이에요" : "음반 진열장에 추가됐어요. 언제든 다시 들을 수 있어요"),
                Theme.Caption, note != null && !reward.IsBgm ? Theme.Coral : Theme.Ink, x, y, w, 34, false, align);
        }

        // ---------- buttons ----------

        private void SetBgm()
        {
            if (saving || reward.IsBgm) return;
            saving = true;
            Draw();
            StartCoroutine(SongsApi.SetBgm(reward.SongId, showcase =>
            {
                saving = false;
                BgmPlayer.PlayMix(showcase.Find(reward.SongId)?.fullMixKey); // starts when this overlay closes
                reward.IsBgm = true;
                note = "이제 기획사에서 이 곡이 흘러요";
                Draw();
            }, error =>
            {
                saving = false;
                note = error.message;
                Draw();
            }));
        }

        private void Leave()
        {
            if (leaving || !ready) return;
            leaving = true;
            StartCoroutine(FadeAway());
        }

        private IEnumerator FadeAway()
        {
            var group = gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            float from = sound.volume;
            for (float t = 0; t < FadeOut; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1 - t / FadeOut;
                sound.volume = from * group.alpha;
                yield return null;
            }
            var next = closed;
            closed = null;
            BgmPlayer.Duck(false);
            gameObject.SetActive(false);
            Destroy(gameObject);
            next?.Invoke();
        }

        private void OnDestroy()
        {
            if (target != null) target.Release();
        }
    }
}
