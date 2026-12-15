using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>
    /// 창과 전체 화면 덮개가 Android 뒤로 가기에 반응하게 한다. 여러 장이 겹치면 맨 나중에 연 것만 듣는다.
    /// 허브는 덮개가 있으면 뒤로 가기를 무시하고 Update에서 확인하므로, 여기서는 LateUpdate에서 본다.
    /// </summary>
    public sealed class BackKey : MonoBehaviour
    {
        private static readonly List<BackKey> open = new();
        private static int handledAt = -1;
        public Action Pressed;

        private void OnEnable() => open.Add(this);
        private void OnDisable() => open.Remove(this);

        private void LateUpdate()
        {
            if (!Input.GetKeyDown(KeyCode.Escape) || handledAt == Time.frameCount || open[open.Count - 1] != this) return;
            handledAt = Time.frameCount; // 한 번 눌러 두 장이 닫히지 않게 한다
            Pressed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            open.Clear();
            handledAt = -1;
        }
    }
}
