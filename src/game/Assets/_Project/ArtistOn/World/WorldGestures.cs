using UnityEngine;
using UnityEngine.EventSystems;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        internal System.Action<int,Vector2,bool> ArtistDrag;
        internal System.Action<int,int> ArtistRelease;
        internal bool DraggingArtist=>gestures && gestures.Carrying;
        internal void CancelTouches(){if(gestures)gestures.Cancel();}

        internal int DraggableAt(Vector2 uv)
        {
            if(!Interactive || ArtistDrag==null || ArtistRelease==null || height<=0 ||
               roomView || RainVisible || show!=null || StaffAt(uv)>=0)return -1;
            var actor=ArtistAt(uv);
            return actor!=null && actor.OnStage && agency.Find(actor.ArtistId)?.Room==actor.Room
                ?actor.ArtistId:-1;
        }
    }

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
        int candidate=-1;
        internal bool Carrying {get;private set;}
        RectTransform Frame => (RectTransform)transform;

        internal void Cancel()
        {
            first = second = None;
            moved = false;
            ClearCandidate(-1);
        }

        void ClearCandidate(int destination)
        {
            int artist=candidate;
            bool drop=Carrying;
            Carrying=false;
            candidate=-1;
            if(drop && world)world.ArtistRelease?.Invoke(artist,destination);
        }

        void OnDisable() => Cancel();
        void OnApplicationFocus(bool focused){if(!focused)Cancel();}

        void Update()
        {
            // A second finger on a HUD button does not reach this object's OnPointerDown.
            if(first!=None && second==None && Input.touchCount>1 && candidate>=0)
            {
                moved=true;
                ClearCandidate(-1);
            }
        }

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
                candidate=world.DraggableAt(Viewport(pressed));
            }
            else if (second == None && first != e.pointerId)
            {
                second = e.pointerId;
                b = Local(e);
                moved = true;
                ClearCandidate(-1);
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
                if (!moved && (p - pressed).sqrMagnitude < (candidate>=0?144:64)) return;
                moved = true;
                if(candidate>=0)
                {
                    Carrying=true;
                    world.ArtistDrag?.Invoke(candidate,Viewport(p),OverWorld(e,p));
                }
                else world.Move(Viewport(a), Viewport(p), 1f);
                a = p;
            }
        }

        bool OverWorld(PointerEventData e,Vector2 point)
            =>e.pointerCurrentRaycast.gameObject==gameObject && Frame.rect.Contains(point);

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
            bool over = world && world.Interactive && OverWorld(e,p);
            bool tap = over && !moved && (pressed-p).sqrMagnitude < (candidate>=0?144:64);
            if(Carrying)
            {
                int destination=over && Input.touchCount<=1 ? world.ProjectedRoom(Viewport(p)) : -1;
                first=second=None;
                moved=false;
                ClearCandidate(destination);
                return;
            }
            Cancel();
            if (tap) world.Pick(Viewport(p));
        }

        public void OnScroll(PointerEventData e)
        {
            if (!world || !world.Interactive || first!=None || e.scrollDelta.y == 0) return;
            var pivot = Viewport(Local(e));
            world.Move(pivot, pivot, Mathf.Pow(1.17f, Mathf.Clamp(e.scrollDelta.y, -5, 5)));
        }
    }
}
