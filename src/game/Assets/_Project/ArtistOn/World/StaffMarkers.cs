using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        public System.Action<int> StaffTapped;
        readonly StaffMarker[] staffMarkers=new StaffMarker[Agency.Staff.Length];
        RectTransform staffLayer;

        bool CanPickStaff=>Interactive && StaffTapped!=null && !roomView && !RainVisible && show==null;

        // 名牌与人物都从同一个镜头投影。图层不接收射线，滑动、双指缩放仍由 WorldGestures 处理。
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

        bool PickStaff(Vector2 uv)
        {
            if(!CanPickStaff)return false;
            var area=image.rectTransform.rect;
            UpdateStaffMarkers(area);
            var point=new Vector2(uv.x*area.width,(1-uv.y)*area.height);
            int picked=-1;
            float best=float.PositiveInfinity;
            for(int i=0;i<staffMarkers.Length;i++)
            {
                var marker=staffMarkers[i];
                if(marker==null)continue;
                if(marker.LabelHit(point))
                {
                    StaffTapped(i);
                    return true;
                }
                float distance=marker.Distance(point);
                if(distance<best){best=distance;picked=i;}
            }
            if(picked<0)return false;
            // 缩略图中的最小触控范围可能相交，按实际中心距离区分相邻艺人。
            if(ArtistTapped!=null)
                foreach(var actor in people)
                    if(ActorDistance(actor,uv,area.size)<best)return false;
            StaffTapped(picked);
            return true;
        }

        sealed class StaffMarker
        {
            const float Height=28, Edge=4;
            readonly int id;
            readonly RectTransform root,tip;
            readonly float width;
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
                width=3+badgeWidth+Mathf.Ceil(role.preferredWidth)+14;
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

                // 小屏时将相邻员工的名牌分列在桌子中线两侧，并让出艺人头顶的活动图标。
                float left=Mathf.Clamp(x-width*.5f,safe.xMin,safe.xMax-width);
                if(id<2 && pair)
                {
                    float mid=room.center.x*frame.x;
                    left=id==0?Mathf.Min(left,mid-3-width):Mathf.Max(left,mid+3);
                }
                // 训练师靠着电梯，窄屏不能遮住层号和钢琴手的演奏图标。
                if(id==2)left=Mathf.Max(left,room.xMin*frame.x-scale);
                float top=(1-room.yMax)*frame.y;
                float gap=Mathf.Clamp(scale*.14f,7,16);
                float bottom=Mathf.Lerp(Mathf.Min(y-gap,top+scale*(id==2?.88f:1.15f)),y-gap,Mathf.InverseLerp(45,85,scale));
                // 六层远景中可借用楼板厚度，避免标签压住发顶或被直接隐藏。
                label=new Rect(Mathf.Round(left),Mathf.Round(Mathf.Max(top-.5f*scale,bottom-Height)),width,Height);
                bool visible=label.yMin>=safe.yMin && label.yMax+Edge<Mathf.Min(safe.yMax,y) &&
                    label.xMin>=safe.xMin && label.xMax<=safe.xMax && x>=label.xMin+Edge && x<=label.xMax-Edge;
                if(root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
                if(!visible)return;
                Ui.Place(root,label.x,label.y,width,Height);
                tip.anchoredPosition=new Vector2(Mathf.Clamp(Mathf.Round(x-label.x),9,width-9),2-Height);
            }

            internal bool LabelHit(Vector2 p)=>root.gameObject.activeSelf && label.Contains(p);
            internal float Distance(Vector2 p)=>figure.Contains(p)?(figure.center-p).sqrMagnitude:float.PositiveInfinity;
        }
    }
}
