using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>위에서 아래로, Sideways면 왼쪽(Top)에서 오른쪽(Bottom)으로 색을 바꾼다. 텍스처가 필요 없다.</summary>
    public sealed class VerticalGradient : BaseMeshEffect
    {
        public Color Top = Color.white, Bottom = Color.white;
        public bool Sideways;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var rect = graphic.rectTransform.rect;
            UIVertex v = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i);
                v.color = (Color)v.color * Color.Lerp(Bottom, Top, Sideways
                    ? Mathf.InverseLerp(rect.xMax, rect.xMin, v.position.x) : Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y));
                mesh.SetUIVertex(v, i);
            }
        }
    }
}
