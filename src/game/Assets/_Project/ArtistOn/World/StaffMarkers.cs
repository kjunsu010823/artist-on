using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        public System.Action<int> StaffTapped;
        readonly StaffMarker[] staffMarkers=new StaffMarker[Agency.Staff.Length];
        RectTransform staffLayer;

        bool CanPickStaff=>Interactive && StaffTapped!=null && !roomView && !RainVisible && show==null && !DraggingArtist;

        // 명패와 캐릭터는 동일 카메라로 투영한다. 레이어는 레이캐스트를 받지 않으며 스와이프와 핀치는 WorldGestures에서 처리한다.
        void UpdateStaffMarkers(Rect area)
        {
            if(!CanPickStaff)
            {
                if(staffLayer!=null && staffLayer.gameObject.activeSelf)staffLayer.gameObject.SetActive(false);
                return;
            }
            float scale=area.height/(2*lens.orthographicSize);
            bool pair=agency.staff[0]>=0 && agency.staff[1]>=0;
            int selected=SelectedRoom;
            var safe=Rect.MinMaxRect(4,Mathf.Max(4,homeTop),area.width-Mathf.Max(4,homeSide),
                area.height-(IsZoomed?Mathf.Max(4,homeBottom):4));
            for(int i=0;i<staffMarkers.Length;i++)
            {
                int room=StudioStaff.RoomOf(i);
                if(agency.staff[i]<0 || selected>=0 && selected!=room || !staff.TryFigure(i,out var head,out var feet) ||
                   !TryRoomRect(room,out var bounds))
                {
                    staffMarkers[i]?.Hide();
                    continue;
                }
                if(staffLayer==null)staffLayer=Ui.Isolate(Ui.Fill(Ui.Node(image.rectTransform,"Staff markers")));
                if(!staffLayer.gameObject.activeSelf)staffLayer.gameObject.SetActive(true);
                var tag=staffMarkers[i]??=new StaffMarker(staffLayer,i);
                tag.Place(area.size,safe,scale,bounds,lens.WorldToViewportPoint(head),lens.WorldToViewportPoint(feet),pair);
            }
        }

        int StaffAt(Vector2 uv)
        {
            if(!CanPickStaff)return -1;
            var area=image.rectTransform.rect;
            UpdateStaffMarkers(area);
            var point=new Vector2(uv.x*area.width,(1-uv.y)*area.height);
            int picked=-1;
            float best=float.PositiveInfinity;
            for(int i=0;i<staffMarkers.Length;i++)
            {
                var marker=staffMarkers[i];
                if(marker==null)continue;
                if(marker.LabelHit(point))return i;
                float distance=marker.Distance(point);
                if(distance<best){best=distance;picked=i;}
            }
            if(picked<0)return -1;
            // 축소 화면에서 최소 터치 영역이 서로 겹칠 수 있으므로 실제 중심 간 거리로 인접 아티스트를 구분한다.
            if(ArtistTapped!=null)
                foreach(var actor in people)
                    if(ActorDistance(actor,uv,area.size)<best)return -1;
            return picked;
        }

        sealed class StaffMarker
        {
            const float Height=28, Edge=4;
            readonly int id;
            readonly RectTransform root,tip;
            readonly float fullWidth;
            Rect label,figure;

            internal StaffMarker(RectTransform parent,int id)
            {
                this.id=id;
                root=Ui.Node(parent,"Staff tag "+id);
                tip=Ui.Shape(root,"Pointer",null,Theme.AmberTop).rectTransform;
                tip.anchorMin=tip.anchorMax=Vector2.up;
                tip.sizeDelta=new Vector2(8,8);
                tip.localRotation=Quaternion.Euler(0,0,45);
                Ui.Fill(Ui.Shape(root,"Face",Shapes.Fill(9),Theme.Hex(0x191923,.97f)).rectTransform);
                Ui.Fill(Ui.Shape(root,"Edge",Shapes.Ring(9,1.4f),Theme.AmberTop).rectTransform);
                var badge=Ui.Shape(root,"Type",Shapes.Fill(6),Theme.AmberTop);
                var npc=Ui.Label(badge.transform,"NPC",18,Theme.AmberInk,true,TextAnchor.MiddleCenter);
                var role=Ui.Label(root,Agency.Staff[id],18,Theme.Ink,true,TextAnchor.MiddleCenter);
                npc.horizontalOverflow=role.horizontalOverflow=HorizontalWrapMode.Overflow;
                float badgeWidth=Mathf.Ceil(npc.preferredWidth)+7;
                fullWidth=3+badgeWidth+Mathf.Ceil(role.preferredWidth)+14;
                Ui.Place(badge,3,3,badgeWidth,Height-6);
                Ui.Fill(npc.rectTransform);
                Ui.Fill(role.rectTransform,badgeWidth+3,0,1,0);
            }

            internal void Hide()
            {
                figure=default;
                if(root.gameObject.activeSelf)root.gameObject.SetActive(false);
            }

            internal void Place(Vector2 frame,Rect safe,float scale,Rect room,Vector2 head,Vector2 feet,bool pair)
            {
                float x=head.x*frame.x, y=(1-head.y)*frame.y;
                float bodyHeight=(head.y-feet.y)*frame.y;
                float radius=Mathf.Max(20,scale*.66f);
                float reach=Mathf.Max(22,bodyHeight*.52f);
                figure=new Rect(x-radius,y+bodyHeight*.5f-reach,2*radius,2*reach);

                // 6층 전체 화면에서 명패 세 개가 같은 줄에 오면 내부 여백을 점차 줄이고 왼쪽으로 이동시켜 트레이너의 위치를 확보한다.
                float compact=Mathf.InverseLerp(22,17.3f,scale);
                float width=fullWidth-Mathf.Round(10*compact);
                float left=Mathf.Clamp(x-width*.5f,safe.xMin,safe.xMax-width);
                if(id<2 && pair)
                {
                    float mid=room.center.x*frame.x-5.5f*compact;
                    float pad=3-compact;
                    left=id==0?Mathf.Min(left,mid-pad-width):Mathf.Max(left,mid+pad);
                }
                if(id==2)left=Mathf.Max(left,room.xMin*frame.x+Edge+2*compact);
                float top=(1-room.yMax)*frame.y;
                float gap=Mathf.Clamp(scale*.14f,7,16);
                float bottom=Mathf.Lerp(Mathf.Min(y-gap,top+scale*(id==2?.88f:1.15f)),y-gap,Mathf.InverseLerp(45,85,scale));
                // 6층 원거리 구도에서는 바닥판 두께를 활용해 라벨이 정수리를 가리거나 그대로 숨겨지는 것을 방지한다.
                label=new Rect(Mathf.Round(left),Mathf.Round(Mathf.Max(top-.5f*scale,bottom-Height)),width,Height);
                bool visible=label.yMin>=safe.yMin && label.yMax+Edge<Mathf.Min(safe.yMax,y) &&
                    label.xMin>=safe.xMin && label.xMax<=safe.xMax && x>=label.xMin+Edge && x<=label.xMax-Edge;
                if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
                if(!visible)return;
                Ui.Place(root,label.x,label.y,width,Height);
                tip.anchoredPosition=new Vector2(Mathf.Clamp(Mathf.Round(x-label.x),9,width-9),2-Height);
            }

            internal bool LabelHit(Vector2 p)=>root.gameObject.activeSelf && label.Contains(p);
            // Place restores the name next frame. Keep the figure hit area during short gains.
            internal void YieldName(Rect box)
            {
                if(root.gameObject.activeSelf && label.Overlaps(box))root.gameObject.SetActive(false);
            }
            internal float Avoid(Rect box)=>root.gameObject.activeInHierarchy && label.Overlaps(box)?label.yMin-box.height-3:box.y;
            internal float BeforeLabel(Rect box)=>root.gameObject.activeInHierarchy && label.Overlaps(box)?label.xMin-4:box.xMax;
            internal float Distance(Vector2 p)=>figure.Contains(p)?(figure.center-p).sqrMagnitude:float.PositiveInfinity;
        }
    }
}
