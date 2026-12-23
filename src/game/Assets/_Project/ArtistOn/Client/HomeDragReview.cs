#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        internal Vector2 ReviewGrabPoint(int id)
        {
            var actor=people.Single(p=>p.OnStage && p.ArtistId==id);
            return lens.WorldToViewportPoint(stage.TransformPoint(actor.SeatPosition+Vector3.up*1.25f));
        }
    }

    public sealed partial class ArtistOnApp
    {
        // Send down, drag and release through the same screen-to-local conversion as a phone.
        void CheckDrag(string label)
        {
            var gesture=scene.GetComponentInChildren<WorldGestures>();
            var ray=new RaycastResult {gameObject=gesture.gameObject,module=canvas.GetComponent<GraphicRaycaster>()};
            float now=10;
            void Require(bool valid,string why)
            {
                if(!valid)throw new InvalidOperationException($"{label} {w}x{h}: {why}");
            }
            void Frame()
            {
                Canvas.ForceUpdateCanvases();
                world.RenderFrame(now+=.2f);
                if(dragged>=0)RefreshDrag();
                Canvas.ForceUpdateCanvases();
            }
            Vector2 ScreenPoint(Vector2 uv)=>Vector2.Scale(uv,new Vector2(w,h));
            PointerEventData Press(Vector2 uv,int finger=0)
            {
                var pointer=new PointerEventData(EventSystem.current)
                {
                    position=ScreenPoint(uv),pointerId=finger,pointerPressRaycast=ray,pointerCurrentRaycast=ray
                };
                gesture.OnInitializePotentialDrag(pointer);
                gesture.OnPointerDown(pointer);
                return pointer;
            }
            PointerEventData Grab(int id,int destination)
            {
                var pointer=Press(world.ReviewGrabPoint(id));
                Require(world.TryRoomRect(destination,out var target),"destination missing");
                pointer.position=ScreenPoint(target.center);
                gesture.OnDrag(pointer);
                Frame();
                int expected=waitForAim?-1:destination;
                Require(dragged==id && world.DraggingArtist && hoverRoom==expected,$"carry {id} to {destination}, got {dragged} in {hoverRoom}");
                Require(!dragLayer.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget),"drag blocks ray");
                return pointer;
            }
            void Release(PointerEventData pointer)
            {
                gesture.OnPointerUp(pointer);
                Frame();
                Require(dragged==-1 && !world.DraggingArtist && !dragLayer.gameObject.activeSelf,"stale drag");
            }

            for(int i=0;i<4;i++)
            {
                Require(world.DraggableAt(world.ReviewGrabPoint(i))==i,"wrong artist "+i);
                Require(world.DraggableAt(world.ReviewStaffPoint(i))<0,"NPC draggable "+i);
            }
            switch(label)
            {
                case "HQDragStart":return;
                case "HQDragCancel":
                {
                    var pointer=Grab(2,0);
                    pointer.position=new Vector2(-1,50);
                    Release(pointer);
                    pointer=Grab(2,0);
                    pointer.pointerCurrentRaycast=new RaycastResult{gameObject=view.gameObject};
                    Release(pointer);
                    pointer=Grab(2,0);
                    var pinch=Press(new Vector2(.5f,.5f),1);
                    gesture.OnPointerUp(pinch);
                    Release(pointer);
                    pointer=Grab(2,0);
                    world.CancelTouches();
                    Release(pointer);
                    pointer=Grab(2,0);
                    pointer.position=ScreenPoint(world.ReviewGrabPoint(2));
                    Release(pointer);
                    Require(a.Find(2).Room==2 && page==Page.Home && !world.IsZoomed,"unexpected placement");
                    return;
                }
                case "HQDragRoute":
                {
                    foreach(int target in new[]{0,1,4,2,3,0})
                    {
                        Release(Grab(0,target));
                        if(recordingWarning)
                        {
                            TapSeat(target==3?"녹음 시작":"초기화하고 변경");
                            Frame();
                        }
                        Require(a.Find(0).Room==target && page==Page.Home,$"route {target}, {dragHint.text}");
                        VerifyHomeIncome();
                        Require(world.DraggableAt(world.ReviewGrabPoint(0))==0,"lost target "+target);
                    }
                    return;
                }
                case "HQDragBlocked":
                {
                    var p=Grab(2,4);
                    Require(dragHint.text.Contains("가득"),"full energy allowed");
                    Release(p);
                    Require(a.Find(2).Room==2,"blocked transfer");
                    return;
                }
                case "HQDragWarning":
                case "HQDragWarningFresh":
                    Release(Grab(2,3));
                    Require(recordingWarning && a.Find(2).Room==2 &&
                        a.studioTicks==(label=="HQDragWarningFresh"?0:6) && !CanExplore &&
                        recordingWarning.GetComponentsInChildren<Button>().Any(b=>b.name=="다음 녹음에 합류 예약" && b.interactable),
                        "recording protection");
                    return;
                case "HQDragFirst":
                    Release(Grab(2,3));
                    Require(recordingWarning && a.Find(2).Room==2 && !CanExplore &&
                        recordingWarning.GetComponentsInChildren<Button>().Any(b=>b.name=="녹음 시작" && b.interactable),
                        "first recording confirmation");
                    return;
                case "HQDragBooked":
                    Release(Grab(2,3));
                    Require(recordingWarning &&
                        recordingWarning.GetComponentsInChildren<Button>().Any(b=>b.name=="예약 유지" && b.interactable),
                        "reserved member drag did not offer the current reservation");
                    TapSeat("예약 유지");
                    Frame();
                    Require(a.Find(2).Room==2 && a.Find(2).joinNextRecording && a.studioTicks==6,
                        "keeping a reservation changed the current recording");
                    Release(Grab(2,3));
                    TapSeat("초기화하고 변경");
                    Frame();
                    Require(a.Find(2).Room==3 && !a.Find(2).joinNextRecording && a.studioTicks==0,
                        "reserved member could not join immediately");
                    VerifyHomeIncome();
                    return;
                case "HQDragHover":
                case "HQDragHigh":
                    Grab(2,3);
                    Require(a.Find(2).Room==2 && dragHint.text.Contains("녹음실"),"premature transfer");
                    return;
                case "HQDragZoom":
                    OnWorldRoomTapped(2);
                    Frame();
                    Frame();
                    Require(world.IsZoomed,"zoom");
                    var still=Grab(2,2);
                    Frame();
                    Require(waitForAim && hoverRoom<0,"camera pan accepted as drop");
                    Release(still);
                    Require(a.Find(2).Room==2,"moved without aim");
                    OnWorldRoomTapped(2);
                    Frame();
                    Frame();
                    var move=Grab(2,2);
                    Frame();
                    Require(!world.IsZoomed,"zoom did not return to overview");
                    world.TryRoomRect(0,out var office);
                    move.position=ScreenPoint(office.center);
                    gesture.OnDrag(move);
                    Release(move);
                    Require(a.Find(2).Room==0,"drag from zoom");
                    return;
                default:
                    int member=label[label.Length-1]-'0';
                    Release(Grab(member,3));
                    TapSeat("녹음 시작");
                    Frame();
                    Require(a.Find(member).Room==3 && a.artists.Count(x=>x.Room==2)==3 &&
                        world.DraggableAt(world.ReviewGrabPoint(member))==member,"wrong member moved");
                    VerifyHomeIncome();
                    return;
            }
        }
    }
}
#endif
