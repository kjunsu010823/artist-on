using LitMotion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    // 새 화면에서만 명시적으로 활성화하며 기존 Press는 독립적으로 동작한다.
    public sealed class UiMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        MotionHandle press, entrance;
        RectTransform rect;
        Button button;
        CanvasGroup group;

        public static void Attach(Button target)
        {
            if (!Application.isPlaying || !target.interactable) return;
            var rt = (RectTransform)target.transform;
            var delta = Vector2.one * .5f - rt.pivot;
            rt.anchoredPosition += Vector2.Scale(delta, rt.rect.size);
            rt.pivot = Vector2.one * .5f;
            var motion = target.gameObject.AddComponent<UiMotion>();
            motion.rect = rt;
            motion.button = target;
        }

        public static void Reveal(RectTransform panel)
        {
            if (!Application.isPlaying) return;
            var m = panel.gameObject.AddComponent<UiMotion>();
            m.group = panel.gameObject.AddComponent<CanvasGroup>();
            m.group.alpha = .25f;
            m.entrance = LMotion.Create(.25f, 1f, Theme.EnterTime)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).WithEase(Ease.OutCubic)
                .Bind(m.group, (v, g) => g.alpha = v);
        }

        public static MotionHandle Fill(RectTransform bar, float value)
        {
            if (!Application.isPlaying)
            {
                bar.anchorMax = new Vector2(value, 1);
                return default;
            }
            return LMotion.Create(bar.anchorMax.x, value, Theme.GaugeTime)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).WithEase(Ease.OutQuad)
                .Bind(bar, (v, rt) => rt.anchorMax = new Vector2(v, 1))
                .AddTo(bar.gameObject);
        }

        void Scale(float to, float duration)
        {
            press.TryCancel();
            press = LMotion.Create(rect.localScale.x, to, duration)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale).WithEase(Ease.OutQuad)
                .Bind(rect, (v, rt) => rt.localScale = new Vector3(v, v, 1));
        }
        public void OnPointerDown(PointerEventData e)
        {
            if (button && button.IsInteractable()) Scale(.96f, Theme.PressTime);
        }
        public void OnPointerUp(PointerEventData e) { if (button) Scale(1, Theme.ReleaseTime); }
        public void OnPointerExit(PointerEventData e) { if (button) Scale(1, Theme.ReleaseTime); }
        void OnDisable()
        {
            press.TryCancel();
            entrance.TryCancel();
            if (rect) rect.localScale = Vector3.one;
            if (group) group.alpha = 1;
        }
    }
}
