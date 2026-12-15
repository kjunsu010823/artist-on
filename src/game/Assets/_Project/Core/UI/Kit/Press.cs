using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>누르면 면이 4유닛 내려간다.</summary>
    public sealed class Press : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform Face;
        public float Depth = 5;

        public void OnPointerDown(PointerEventData e) { if (GetComponent<Button>().interactable) Move(-4); }
        public void OnPointerUp(PointerEventData e) => Move(0);
        public void OnPointerExit(PointerEventData e) => Move(0);

        private void Move(float y)
        {
            Face.offsetMin = new Vector2(0, Depth + y);
            Face.offsetMax = new Vector2(0, y);
        }
    }
}
