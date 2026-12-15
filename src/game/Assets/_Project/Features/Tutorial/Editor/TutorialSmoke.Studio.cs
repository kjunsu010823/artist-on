using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MusicTycoon.Features.Tutorial.EditorTools
{
    /// <summary>
    /// -smokeStudio: a full band from the development fixture, then board, picker, cancel, recording, release,
    /// unlock, reward, showcase, settings and logout. The first production is free and takes 10 s, also with four parts.
    /// </summary>
    public static partial class TutorialSmoke
    {
        private static IEnumerator StudioSteps()
        {
            bool Visible(string text) => Object.FindObjectsByType<Text>().Any(t => t.text.Contains(text));
            ProductionScreen Studio() => Object.FindAnyObjectByType<ProductionScreen>();

            yield return NewGuest("Studio");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            Band band = null;
            yield return ApiClient.Post<Band>("api/v1/dev/agency?full=true", null, data => band = data, error => failure = error.code);
            Check(band?.artists == 6, "development band");

            yield return Tap("Production room", "hub");
            yield return Tap("Room action", "studio");
            yield return Wait("empty board", () => Studio() != null && Studio().HasBoard);
            Check(Find("제작") == null && Visible("멤버를 넣어 주세요"), "an empty board cannot start");
            yield return Tap("+ 아티스트 투입", "board-empty");
            yield return new WaitForSecondsRealtime(.3f);
            yield return Tap("닫기", "picker");
            yield return Tap("+ 아티스트 투입", "picker-closed");
            yield return Tap("하람  ·  보컬", "picker-again");
            Check(Find("빼기 보컬") != null && Visible("이대로 제작"), "one part can start, with a warning");
            yield return Tap("추천 배치", "board-one");
            yield return Wait("four parts", () => Visible("해금 기준을 모두 넘었어요"));
            yield return new WaitForSecondsRealtime(.3f);
            yield return Capture("board-full");
            yield return Tap("R&B", "before-genre");
            Check(Find("빼기 보컬") != null && Find("빼기 드럼") != null && Find("빼기 피아노") == null, "shared sessions keep their member");
            yield return Tap("발라드", "other-genre");
            yield return Tap("추천 배치", "back-to-ballad");
            yield return Tap("제작", "board-ready");

            yield return Wait("recording", () => Studio().HasProgress);
            yield return Tap("제작 취소", "recording");
            yield return new WaitForSecondsRealtime(.3f);
            yield return Tap("계속 녹음", "cancel");
            yield return Tap("제작 취소", "kept");
            yield return Tap("제작 취소 확정", "cancel-again");
            yield return Wait("board after cancel", () => Studio().HasBoard && Balance(600));
            yield return Tap("추천 배치", "cancelled");
            yield return Tap("제작", "board-again");
            ProductionApi.ReleaseResult released = null;
            void Released(ProductionApi.ReleaseResult value) => released = value;
            ProductionEvents.Released += Released;
            try
            {
                yield return Tap("발매", "recorded");
                yield return Wait("released", () => released != null);
            }
            finally { ProductionEvents.Released -= Released; }
            Check(released.HasUnlock && released.filledSessions == 4, "four trained members unlock the first song");
            yield return new WaitForSecondsRealtime(2);
            yield return Capture("result");
            Check(Visible(released.songTitle) && Visible("해금!"), "the result names the song");
            yield return Tap("보상 보기", "result-again");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Capture("reward");
            yield return Tap("계속", "reward-ready");
            yield return Wait("board after reward", () => Studio() != null && Studio().HasBoard);
            yield return AfterUnlock(released.songTitle, Visible);
        }

        /// <summary>The unlocked song in the showcase, its BGM in the settings, a dragged volume and logout.</summary>
        private static IEnumerator AfterUnlock(string title, System.Func<string, bool> visible)
        {
            UIRouter.CloseAll();
            Check(UIRouter.Open("Showcase"), "showcase opens");
            yield return Wait("showcase", () => Find("Song 1") != null);
            yield return Tap("Song 1", "showcase");
            yield return Tap("재생", "showcase-song");
            yield return Wait("the played song is the BGM", () => visible("지금 BGM") && Find("정지") != null);
            yield return Tap("Song 2", "showcase-playing");
            Check(visible("두 번째 곡 ???") && visible("78 이상"), "the next goal hides its title and shows its targets");
            yield return Tap("발라드 만들러 가기", "showcase-goal");
            yield return Wait("board for the goal", () => visible("두 번째 곡 ???") && Object.FindAnyObjectByType<ProductionScreen>()?.HasBoard == true);
            UIRouter.CloseAll();

            UIRouter.Open("Settings");
            Slider MusicSlider() => Object.FindObjectsByType<Slider>().FirstOrDefault(s => s.name == "음악 크기" && s.isActiveAndEnabled);
            yield return Wait("settings", () => MusicSlider() != null);
            Check(visible(title), "settings name the BGM");
            yield return Capture("settings");
            // The agency name can arrive during capture and redraw Settings. Only use this slider in this frame.
            var music = MusicSlider();
            Check(music != null, "the music slider is still visible");
            var rect = (RectTransform)music.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            pointer.pressPosition = pointer.position;
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Check(hits.Count > 0, "the slider center has a raycast target");
            pointer.pointerPressRaycast = hits[0];
            Check(ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject) == music.gameObject, "the slider takes the press");
            ExecuteEvents.Execute(music.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            float pressedVolume = music.value;
            Check(Mathf.Abs(pressedVolume - 50) <= 1, "a press in the middle means half the volume");
            yield return new WaitForSecondsRealtime(1.5f);
            SettingsApi.Values saved = null;
            yield return SettingsApi.Get(v => saved = v, error => failure = error.code);
            Check(saved != null && saved.bgmVolume == (int)pressedVolume, "the volume is saved");

            yield return Tap("로그아웃", "settings-half");
            yield return new WaitForSecondsRealtime(.3f);
            yield return Tap("계속 플레이", "logout");
            Check(GameSession.IsLoggedIn, "staying keeps the session");
            yield return Tap("로그아웃", "stayed");
            yield return new WaitForSecondsRealtime(.3f);
            yield return Tap("로그아웃 확정", "logout-again");
            yield return Tap("게스트로 이어하기", "login");
            yield return Wait("back in", () => GameSession.HasAgency);
        }
    }
}
