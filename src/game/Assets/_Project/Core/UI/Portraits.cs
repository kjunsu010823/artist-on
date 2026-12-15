using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.Core.UI
{
    public static class Portraits
    {
        /// <summary>서버 이름으로 확정 일러스트를 찾는다. 미등록이거나 리소스가 없으면 null.</summary>
        public static Texture2D Find(string name) => name switch
        {
            "하람" or "윤하람" => Resources.Load<Texture2D>("Portraits/haram"),
            "세이지" => Resources.Load<Texture2D>("Portraits/sage"),
            "플럼" => Resources.Load<Texture2D>("Portraits/plum"),
            "네이비" => Resources.Load<Texture2D>("Portraits/navy"),
            _ => null
        };

        // 기존 카드의 여백과 원본 비율을 유지하고, 그림이 없는 칸은 Kit의 실루엣으로 채운다.
        internal static void Draw(RectTransform slot, string name, float inset = 0, string objectName = "Character")
        {
            var texture = Find(name);
            var portrait = Ui.Portrait(slot, texture, 0);
            portrait.name = objectName;
            if (texture == null)
            {
                Ui.Fill(portrait, inset, inset, inset, inset);
                return;
            }

            var size = slot.rect.size;
            float scale = Mathf.Min((size.x - 2 * inset) / texture.width, (size.y - 2 * inset) / texture.height);
            float width = texture.width * scale, height = texture.height * scale;
            Ui.Place(portrait, (size.x - width) / 2, (size.y - height) / 2, width, height);
        }
    }
}
