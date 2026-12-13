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
    /// The first-unlock reward (FR-009, SCR-013): 「불 꺼진 방」 plays its reward video; the other songs play the full
    /// mix over a small pixel animation. Video from Resources/Video/&lt;key&gt;, audio from Resources/Audio/&lt;key&gt;.
    /// </summary>
    public sealed class RewardOverlay : MonoBehaviour
    {
        private const int Order = 900;
        private Action closed;
        private AudioSource music;
        private VideoPlayer video;
        private RenderTexture target;
        private Button closeButton;

        public static void Show(string title, bool flagship, string fullMixKey, string rewardVideoKey, Action onClosed)
        {
            var root = ScreenKit.OverlayCanvas("Unlock reward", Order);
            root.gameObject.AddComponent<RewardOverlay>().Build(title, flagship, fullMixKey, rewardVideoKey, onClosed);
        }

        private void Build(string title, bool flagship, string fullMixKey, string rewardVideoKey, Action onClosed)
        {
            closed = onClosed;
            BgmPlayer.Duck(true);
            var kit = new ScreenKit();
            var background = HubWidgets.Surface(transform, "Reward background", new Color32(10, 12, 18, 245));
            HubWidgets.Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            var page = HubWidgets.Node(background, "Reward page");
            page.gameObject.AddComponent<SafePage>();
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(24, 24, 24, 24);
            column.spacing = 14;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            kit.Label(page, "새 곡 해금!", 26, HubWidgets.Muted, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            kit.Label(page, $"「{title}」{(flagship ? "  · 대표곡" : "")}", 36, HubWidgets.Accent, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 60;

            var stage = HubWidgets.Surface(page, "Stage", new Color32(20, 24, 32, 255));
            stage.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var clip = string.IsNullOrEmpty(rewardVideoKey) ? null : Resources.Load<VideoClip>("Video/" + rewardVideoKey);
            if (clip != null) PlayVideo(stage, clip);
            else
            {
                StartCoroutine(PixelDance(stage));
                PlayMix(fullMixKey);
            }

            var footer = kit.Row(page, 58);
            closeButton = kit.Button(footer, "확인", HubWidgets.Accent, HubWidgets.CanvasColor, Close);
        }

        private void PlayVideo(RectTransform stage, VideoClip clip)
        {
            target = new RenderTexture((int)clip.width, (int)clip.height, 0);
            var image = HubWidgets.Node(stage, "Video").gameObject.AddComponent<RawImage>();
            HubWidgets.Fill(image.rectTransform);
            image.texture = target;
            image.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            image.GetComponent<AspectRatioFitter>().aspectRatio = (float)clip.width / clip.height;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.clip = clip;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = target;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            var sound = gameObject.AddComponent<AudioSource>();
            sound.volume = AudioPrefs.Bgm;
            video.SetTargetAudioSource(0, sound);
            video.loopPointReached += _ => ScreenKit.SetCaption(closeButton, "계속하기");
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
                    // step in whole pixels-of-the-grid for the pixel-art feel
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
