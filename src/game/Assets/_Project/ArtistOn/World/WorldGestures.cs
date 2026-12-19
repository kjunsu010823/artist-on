using UnityEngine;
using UnityEngine.EventSystems;

namespace MusicTycoon.ArtistOn
{
    // Only pointers pressed on the room image belong to the camera. HUD presses
    // must never select performers or participate in a pinch underneath a sheet.
    public sealed class WorldGestures : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler, IScrollHandler
    {
        const int None = int.MinValue;
        internal AgencyWorld world;
        int first = None, second = None;
        Vector2 a, b, pressed;
        bool moved;
        RectTransform Frame => (RectTransform)transform;

        internal void Cancel()
        {
            first = second = None;
            moved = false;
        }

        void OnDisable() => Cancel();

        Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Frame, e.position, e.pressEventCamera, out var p);
            return p;
        }

        Vector2 Viewport(Vector2 point) => Rect.PointToNormalized(Frame.rect, point);

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !world || !world.Interactive) return;
            if (first == None)
            {
                first = e.pointerId;
                pressed = a = Local(e);
                moved = false;
            }
            else if (second == None && first != e.pointerId)
            {
                second = e.pointerId;
                b = Local(e);
                moved = true;
            }
        }

        public void OnDrag(PointerEventData e)
        {
            if (first == None || !world || !world.Interactive) return;
            if (e.pointerId != first && e.pointerId != second) return;
            var p = Local(e);
            if (second != None)
            {
                var pivot = (a + b) * .5f;
                float length = Vector2.Distance(a, b);
                if (e.pointerId == first) a = p;
                else b = p;
                var span = Vector2.Distance(a, b);
                world.Move(Viewport(pivot), Viewport((a + b) * .5f), Mathf.Max(14, span) / Mathf.Max(14, length));
            }
            else
            {
                if (!moved && (p - pressed).sqrMagnitude < 64) return;
                moved = true;
                world.Move(Viewport(a), Viewport(p), 1f);
                a = p;
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (first == None || (e.pointerId != first && e.pointerId != second)) return;
            if (second != None)
            {
                if (e.pointerId == first) { first = second; a = b; }
                second = None;
                return;
            }
            var p = Local(e);
            bool tap = !moved && (pressed - p).sqrMagnitude < 64 && e.pointerCurrentRaycast.gameObject == gameObject;
            Cancel();
            if (tap && world && world.Interactive) world.Pick(Viewport(p));
        }

        public void OnScroll(PointerEventData e)
        {
            if (!world || !world.Interactive || e.scrollDelta.y == 0) return;
            var pivot = Viewport(Local(e));
            world.Move(pivot, pivot, Mathf.Pow(1.17f, Mathf.Clamp(e.scrollDelta.y, -5, 5)));
        }
    }
}
