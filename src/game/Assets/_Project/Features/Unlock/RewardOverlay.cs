using System;
using System.Collections;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace MusicTycoon.Features.Unlock
{
    /// <summary>
    /// The unlock reward (FR-009, SCR-013): 「불 꺼진 방」 plays its reward video; the other songs play the full mix over
    /// a small pixel animation. [계속] opens after 3 seconds; [BGM 설정] makes the song the agency BGM on the spot.
    /// Also replayed from the showcase. Video from Resources/Video/&lt;key&gt;, audio from Resources/Audio/&lt;key&gt;.
    /// </summary>
    public sealed class RewardOverlay : MonoBehaviour
    {
        private const int Order = 900;
        private const float SkipAfter = 3f;

        private Action closed;
        private AudioSource music;
        private VideoPlayer video;
        private RenderTexture target;
        private Button continueButton, bgmButton;
        private Text note;
        private long songId;
        private float openedAt;

        /// <param name="endingNext">true when this unlock completes every song: the note says the ending follows</param>
        public static void Show(long songId, string title, bool flagship, string fullMixKey, string rewardVideoKey,
            bool endingNext, Action onClosed)
        {
            var root = ScreenKit.OverlayCanvas("Unlock reward", Order);
            root.gameObject.AddComponent<RewardOverlay>()
                .Build(songId, title, flagship, fullMixKey, rewardVideoKey, endingNext, onClosed);
        }

        private void Build(long id, string title, bool flagship, string fullMixKey, string rewardVideoKey, bool endingNext,
            Action onClosed)
        {
            songId = id;
            closed = onClosed;
            openedAt = Time.unscaledTime;
            BgmPlayer.Duck(true);
            var kit = new ScreenKit();
            var background = HubWidgets.Surface(transform, "Reward background", new Color32(10, 12, 18, 245));
            HubWidgets.Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            var page = HubWidgets.Node(background, "Reward page");
            page.gameObject.AddComponent<SafePage>();
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(24, 24, 24, 24);
            column.spacing = 12;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            kit.Label(page, "해금 완료", 34, HubWidgets.Accent, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 50;

            var stage = HubWidgets.Surface(page, "Stage", new Color32(20, 24, 32, 255));
            stage.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var clip = string.IsNullOrEmpty(rewardVideoKey) ? null : Resources.Load<VideoClip>("Video/" + rewardVideoKey);
            if (clip != null) PlayVideo(stage, clip);
            else
            {
                StartCoroutine(PixelDance(stage));
                PlayMix(fullMixKey);
            }

            kit.Label(page, $"「{title}」{(flagship ? "  · 대표곡" : "")}", 30, HubWidgets.Ink, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
            note = kit.Label(page, "음반 진열장에 추가되었어요", 20, HubWidgets.Muted, TextAnchor.MiddleCenter);
            note.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;

            var footer = kit.Row(page, 58);
            bgmButton = kit.Button(footer, "BGM 설정", HubWidgets.Control, HubWidgets.Ink, SetBgm);
            continueButton = kit.Button(footer, "계속", HubWidgets.Accent, HubWidgets.CanvasColor, Close);
            continueButton.interactable = false;
            if (endingNext)
                kit.Label(page, "모든 곡을 해금했어요. [계속]을 누르면 진엔딩이 이어져요.", 18, HubWidgets.Muted, TextAnchor.MiddleCenter)
                    .gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
        }

        private void Update()
        {
            if (continueButton == null || continueButton.interactable) return;
            float wait = SkipAfter - (Time.unscaledTime - openedAt);
            if (wait <= 0)
            {
                continueButton.interactable = true;
                ScreenKit.SetCaption(continueButton, video != null && video.isPlaying ? "건너뛰기" : "계속");
            }
            else ScreenKit.SetCaption(continueButton, $"계속 ({Mathf.CeilToInt(wait)})");
        }

        private void SetBgm()
        {
            bgmButton.interactable = false;
            StartCoroutine(SongsApi.SetBgm(songId, showcase =>
            {
                BgmPlayer.PlayMix(showcase.Find(songId)?.fullMixKey); // starts when this overlay closes
                note.text = "기획사 BGM으로 정했어요";
            }, error =>
            {
                bgmButton.interactable = true;
                note.text = error.message;
            }));
        }

        private void PlayVideo(RectTransform stage, VideoClip clip)
        {
            target = new RenderTexture((int)clip.width, (int)clip.height, 0);
            var image = HubWidgets.Node(stage, "Video").gameObject.AddComponent<RawImage>();
            HubWidgets.Fill(image.rectTransform);
            image.texture = target;
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)clip.width / clip.height;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.clip = clip;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = target;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            var sound = gameObject.AddComponent<AudioSource>();
            sound.volume = AudioPrefs.Bgm;
            video.SetTargetAudioSource(0, sound);
            video.loopPointReached += _ =>
            {
                continueButton.interactable = true;
                ScreenKit.SetCaption(continueButton, "계속");
            };
            video.Play();
        }

        private void PlayMix(string fullMixKey)
        {
            var clip = string.IsNullOrEmpty(fullMixKey) ? null : Resources.Load<AudioClip>("Audio/" + fullMixKey);
            if (clip == null) return;
            music = gameObject.AddComponent<AudioSource>();
            music.clip = clip;
            music.volume = AudioPrefs.Bgm;
            music.Play();
        }

        /// <summary>Placeholder pixel animation: notes hopping across the stage until the art is ready.</summary>
        private IEnumerator PixelDance(RectTransform stage)
        {
            var notes = new RectTransform[8];
            for (int i = 0; i < notes.Length; i++)
            {
                notes[i] = HubWidgets.Surface(stage, "Pixel note", i % 2 == 0 ? HubWidgets.Accent : HubWidgets.Ink);
                notes[i].anchorMin = notes[i].anchorMax = new Vector2((i + .5f) / notes.Length, .5f);
                notes[i].sizeDelta = new Vector2(18, 18);
            }
            while (true)
            {
                float t = Time.unscaledTime;
                for (int i = 0; i < notes.Length; i++)
                {
                    // step in whole grid units for the pixel-art feel
                    float hop = Mathf.Round(Mathf.Abs(Mathf.Sin(t * 3 + i * .7f)) * 6) * 8;
                    notes[i].anchoredPosition = new Vector2(0, hop);
                }
                yield return null;
            }
        }

        private void Close()
        {
            if (video != null) video.Stop();
            if (music != null) music.Stop();
            BgmPlayer.Duck(false);
            var callback = closed;
            closed = null;
            Destroy(gameObject);
            callback?.Invoke();
        }

        private void OnDestroy()
        {
            if (target != null) target.Release();
        }
    }
}
