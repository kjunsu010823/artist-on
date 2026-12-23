using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // Kept outside the moving world so the drop cursor stays under the finger.
        sealed class DropZone
        {
            internal RectTransform area;
            internal Image stroke,wash;
            internal Text caption;
            internal string blocked;
            internal bool workSetup;
        }

        readonly DropZone[] dropZones=new DropZone[Rooms.Length];
        RectTransform dragLayer,dragCard;
        Image dragRim,dragPin,dragTint;
        Picture dragPortrait;
        Text dragName,dragHint;
        int dragged=-1,dragSource=-1,hoverRoom=-2;
        Vector2 dragUV,pickupUV;
        bool overWorld,waitForAim;
        float checkDropsAt;

        void BuildDragLayer()
        {
            dragLayer=Ui.Isolate(Ui.Fill(Ui.Node(safe,"Artist transfer")));
            dragLayer.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
            for(int i=0;i<Rooms.Length;i++)
            {
                var area=Ui.Node(dragLayer,"Destination "+i);
                var zone=dropZones[i]=new DropZone {area=area};
                zone.wash=Ui.Shape(area,"Tint",Shapes.Fill(11),Color.clear);
                zone.stroke=Ui.Shape(area,"Border",Shapes.Ring(11,3),Mint);
                Ui.Fill(zone.wash.rectTransform);
                Ui.Fill(zone.stroke.rectTransform);
                var badge=Plate(area,"Room name",6,6,92,32,Theme.Hex(0x101928,.95f),8);
                zone.caption=Txt(badge,Rooms[i],19,Mint,0,0,92,32,true,true);
            }
            dragPin=Ui.Shape(dragLayer,"Touch point",Shapes.Ring(15,4),Mint);
            dragCard=Plate(dragLayer,"Moving artist",0,0,278,84,Theme.Hex(0x121B2C,.98f),18);
            dragRim=Ui.Shape(dragCard,"Outline",Shapes.Ring(18,2),Mint);
            Ui.Fill(dragRim.rectTransform);
            dragTint=Plate(dragCard,"Portrait tint",8,8,68,68,Theme.Surface,12).GetComponent<Image>();
            var face=Ui.Fill(Ui.Portrait(dragTint.transform,Resources.Load<Texture2D>(CardArt[dragged]),12));
            dragPortrait=face.GetComponentInChildren<Picture>();
            dragPortrait.FocusY=1;
            dragName=Txt(dragCard,"",22,Theme.Ink,90,8,174,31,true);
            dragHint=Txt(dragCard,"",19,Mint,90,39,174,34,true);
        }

        void ShowDrag(int id,Vector2 uv,bool over)
        {
            if(!CanExplore || page!=Page.Home || a.Find(id)==null)return;
            if(dragged<0)
            {
                ClearToast();
                dragged=id;
                dragSource=a.Find(id).Room;
                hoverRoom=-2;
                checkDropsAt=0;
                // When zooming out, a different floor may pass under a stationary
                // finger. Require a deliberate move before accepting a destination.
                waitForAim=world.IsZoomed;
                pickupUV=uv;
                if(waitForAim)FitBuilding();
                if(!dragLayer)BuildDragLayer();
                dragLayer.SetAsLastSibling();
                dragLayer.gameObject.SetActive(true);
                dragPortrait.Texture=Resources.Load<Texture2D>(CardArt[id]);
                dragPortrait.SetAllDirty();
                dragTint.color=Theme.Hex(CardTints[id]);
                dragName.text=a.Find(id).name;
            }
            dragUV=uv;
            if(waitForAim && Vector2.Scale(uv-pickupUV,new Vector2(w,h)).sqrMagnitude>=18*18)
                waitForAim=false;
            overWorld=over;
            RefreshDrag();
        }

        void RefreshDrag()
        {
            if(dragged<0)return;
            int room=overWorld && !waitForAim?world.ProjectedRoom(dragUV):-1;
            bool recheck=Time.unscaledTime>=checkDropsAt;
            bool changed=room!=hoverRoom || recheck;
            if(recheck)checkDropsAt=Time.unscaledTime+.25f;
            for(int i=0;i<dropZones.Length;i++)
            {
                var zone=dropZones[i];
                bool visible=world.TryRoomRect(i,out var r);
                if(zone.area.gameObject.activeSelf!=visible)zone.area.gameObject.SetActive(visible);
                if(!visible)continue;
                Ui.Place(zone.area,r.xMin*w+2,(1-r.yMax)*h+2,r.width*w-4,r.height*h-4);
                if(!changed)continue;
                if(recheck)
                {
                    zone.blocked=DropBlock(dragged,i);
                    zone.workSetup=CanOpenWorkPuzzle(dragged,i);
                }
                bool origin=dragSource==i,chosen=room==i;
                Color c=origin||zone.workSetup?Theme.AmberTop:zone.blocked==null?Mint:chosen?Theme.Coral:Theme.Muted;
                zone.stroke.color=Theme.Alpha(c,chosen?1:.64f);
                zone.wash.color=chosen?Theme.Alpha(c,.16f):Theme.Hex(0x081127,(zone.blocked==null || zone.workSetup) ? .04f : .27f);
                zone.caption.color=c;
            }

            hoverRoom=room;
            if(changed)
            {
                bool cancel=room<0 || room==dragSource;
                string blocked=cancel?null:dropZones[room].blocked;
                bool workSetup=!cancel && dropZones[room].workSetup;
                bool warning=!cancel && (a.Find(dragged).joinNextRecording ||
                    room==3 || dragSource==3);
                Color color=cancel||workSetup?Theme.AmberTop:blocked!=null?Theme.Coral:warning?Theme.AmberTop:Mint;
                dragHint.text=waitForAim?"옮길 방으로 끌기":cancel?"놓으면 취소":workSetup?"놓아서 외주 퍼즐 설정":blocked??(Rooms[room]+(warning?" · 변경 확인":"에 놓기"));
                dragHint.color=dragRim.color=dragPin.color=color;
                float width=Mathf.Clamp(dragHint.preferredWidth+110,228,408);
                dragHint.rectTransform.sizeDelta=new Vector2(width-104,34);
                dragName.rectTransform.sizeDelta=new Vector2(width-104,31);
                dragCard.sizeDelta=new Vector2(width,84);
            }
            float x=w*dragUV.x,y=h*(1-dragUV.y);
            float cardWidth=dragCard.sizeDelta.x;
            Ui.Place(dragCard,Mathf.Clamp(x-cardWidth*.5f,8,w-8-cardWidth),y<148?y+50:y-136,cardWidth,84);
            Ui.Place(dragPin.rectTransform,x-15,y-15,30,30);
        }

        void EndDrag(int id,int destination)
        {
            if(dragged<0)return;
            bool valid=!waitForAim && id==dragged && destination>=0 && destination!=dragSource;
            dragged=-1;
            dragLayer.gameObject.SetActive(false);
            if(!valid || !CanExplore)return;
            if(a.Find(id)?.Room!=dragSource){Notify("배정 상태가 바뀌었어요. 다시 선택하세요.");return;}
            DropArtist(id,destination);
        }
    }
}
