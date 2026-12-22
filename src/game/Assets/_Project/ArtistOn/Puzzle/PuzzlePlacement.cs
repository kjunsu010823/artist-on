using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            RectTransform tray,originMask,boardViewport;
            Text statusLabel;
            Text synergyLegend;
            Rect pieceBounds;
            bool zoomed;
            ScrollRect boardPan;
            Vector2 boardCenter;

            void RememberBoardView()
            {
                if(!zoomed || !boardPan || !playfield)return;
                // 뷰포트 중심을 칸 단위로 기록하여 회전, 배치, 갱신 후에도 같은 영역을 볼 수 있게 한다.
                var offset=boardPan.content.anchoredPosition+playfield.anchoredPosition;
                boardCenter=(boardPan.viewport.rect.size*.5f+new Vector2(-offset.x,offset.y))/unit;
            }

            void ToggleBoardZoom()
            {
                zoomed=!zoomed;
                boardCenter=new Vector2(grid.map.w,grid.map.h)*.5f;
                if(Editable && target!=NoSlot)boardCenter=RotationBounds(target).center;
                Draw();
            }

            // Offset x ranges from -4 to +4. For an anchor reached with a grab
            // offset the padded board also admits negative rows and columns.
            static int Row(int offset) => Mathf.FloorToInt((offset+5)/(float)Step);
            static int Col(int offset) => offset-Row(offset)*Step;
            Rect RotationBounds(int anchor)
            {
                // Resolve padded board coordinates first. A matrix corner can
                // be farther outside the board than an occupied anchor.
                int d=anchor-Origin,start=FrameStart(selected,removing?selected.turn:turn);
                int x=Col(d)-start%Step,y=Row(d)-start/Step;
                int left=FrameSide,right=0,top=FrameSide,bottom=0;
                for(int t=0;t<4;t++)
                foreach(int offset in Shape(selected,t))
                {
                    int at=FrameStart(selected,t)+offset;
                    left=Math.Min(left,at%Step);right=Math.Max(right,at%Step);
                    top=Math.Min(top,at/Step);bottom=Math.Max(bottom,at/Step);
                }
                return Rect.MinMaxRect(x+left,y+top,x+right+1,y+bottom+1);
            }

            void FrameBoard(RectTransform p,float w,float h,Map map)
            {
                bool hasTarget=Editable && (removing || target!=NoSlot);
                if(hasTarget)pieceBounds=RotationBounds(removing?selected.anchor:target);
                // Keep the action and status area reserved even before selection.
                // Selection, rotation and placement must never reframe the board.
                const float legendHeight=44;
                Btn(p,zoneView?"블록 보기":"구역 보기",8,4,110,36,()=>{zoneView=!zoneView;Draw();},zoneView);
                synergyLegend=Label(p,zoneView?"색상별 효과 구역   ·   특수 칸 ×2":"색상 일치 ×2  ·  특수 칸 ×2",126,4,w-134,36,17,Theme.Ink,true,TextAnchor.MiddleCenter);
                float height=h-114-legendHeight;
                const float framePadding=44;
                unit=Mathf.Min((w-framePadding)/map.w,(height-framePadding)/map.h);
                boardViewport=Box(p,"Board viewport",0,legendHeight,w,height,zoomed?Deep:Color.clear,13);
                boardViewport.GetComponent<Image>().raycastTarget=true;
                boardViewport.gameObject.AddComponent<RectMask2D>();
                p=boardViewport;
                boardPan=null;
                if(zoomed)
                {
                    // 확대 후 밀어서 지도를 이동할 수 있으며 길게 누르면 기존 퍼즐 드래그 흐름이 실행된다.
                    unit=Mathf.Max(unit*1.6f,57/page.localScale.x);
                    boardPan=boardViewport.gameObject.AddComponent<ScrollRect>();
                    boardPan.viewport=boardViewport;
                    boardPan.inertia=false;
                    boardPan.movementType=ScrollRect.MovementType.Clamped;
                    boardPan.scrollSensitivity=52;
                    float fullW=Mathf.Max(w,map.w*unit+framePadding),fullH=Mathf.Max(height,map.h*unit+framePadding);
                    float panX=(fullW-map.w*unit)*.5f+boardCenter.x*unit-w/2;
                    float panY=(fullH-map.h*unit)*.5f+boardCenter.y*unit-height/2;
                    p=Ui.Place(Ui.Node(boardViewport,"Zoom surface"),-Mathf.Clamp(panX,0,fullW-w),-Mathf.Clamp(panY,0,fullH-height),fullW,fullH);
                    boardPan.content=p;
                    w=fullW;height=fullH;
                }
                float x=(w-map.w*unit)/2;
                float y=(height-map.h*unit)/2;
                playfield=Ui.Place(Ui.Node(p,"Canvas"),x,y,map.w*unit,map.h*unit);
                if(hasTarget)pieceBounds=new Rect(x+pieceBounds.x*unit,y+legendHeight+pieceBounds.y*unit,
                    pieceBounds.width*unit,pieceBounds.height*unit);
            }

            void ActionTray(RectTransform p,float w,float h)
            {
                bool attached=selected.owner>=0, onGrid=!zoomed && (target!=NoSlot || removing);
                int buttons=removing?2:attached?3:2;
                float size=56,step=64,width=step*buttons+6;
                float cx=onGrid?pieceBounds.center.x:w/2;
                float x=Mathf.Clamp(cx-width/2,6,w-width-6);
                // Confirmation controls never cover the synergy badges.
                float y=h-111;
                tray=Box(p,"Block actions",x,y,width,66,Theme.Hex(0x0B1324,.93f),30);
                Edge(tray,Theme.Hex(0x3B5367),30,1.5f);
                int index=0;
                void Add(string name,string icon,Color c,Action press,bool enabled=true)
                {
                    float pos=7+step*index++;
                    var face=Ui.Shape(tray,name,Shapes.Circle,enabled?Card:Deep,Image.Type.Simple);
                    Ui.Place(face,pos,5,size,size);
                    face.raycastTarget=true;
                    var btn=face.gameObject.AddComponent<Button>();
                    btn.targetGraphic=face;btn.interactable=enabled;
                    btn.onClick.AddListener(()=>{if(!dragging && btn && btn.isActiveAndEnabled && btn.interactable)press();});
                    var tint=enabled?c:Theme.LineStrong;
                    Edge(face.rectTransform,tint,28,2.5f,1);
                    Ui.Icon(face.transform,icon,31,tint,12.5f,12.5f);
                }
                if(attached)Add("취소","close",Theme.Coral,()=>Select(null));
                if(!removing)Add("회전","replay",Theme.Ink,ChangeTurn);
                Add(removing?"회수 확정":"배치 확정","check",Gold,Commit,preview!=null);
            }

            void HideOrigin()
            {
                if(selected.owner<0)return;
                originMask=Ui.Fill(Ui.Node(playfield,"Moving from"));
                foreach(int offset in Shape(selected,selected.turn))
                {
                    int slot=selected.anchor+offset;
                    int d=slot-Origin;
                    var cell=Box(originMask,"Source",Col(d)*unit,Row(d)*unit,unit,unit,Deep,2);
                    var baseTile=Box(cell,"Zone",1,1,unit-2,unit-2,ZoneColor(slot),5);
                    SpecialMarker(baseTile,slot);
                }
            }
            void MarkSelected()
            {
                originMask=Ui.Fill(Ui.Node(playfield,"Selected origin"));
                foreach(int offset in Shape(selected,selected.turn))
                {
                    int slot=selected.anchor+offset;
                    int d=slot-Origin;
                    var tile=Ui.Place(Ui.Node(originMask,"Selected"),Col(d)*unit+1,Row(d)*unit+1,unit-2,unit-2);
                    int multiplier=grid.map.Multiplier(slot,selected.trait);
                    bool special=grid.map.LuckBonus(slot,selected.trait) || multiplier==4;
                    Color border=removing?Theme.Coral:special?SynergyGold:multiplier==2?Color.white:Theme.Muted;
                    Edge(tile,border,5,special?3.5f:2);
                }
            }

            void LockedBoard(float w,float h)
            {
                var map=Layout(artist.id,rank);
                var panel=Box(page,"Locked board",12,74,w-24,h-86,Theme.Alpha(Deep,.86f),20);
                float width=w-24,height=h-86;
                float unit=Mathf.Min((width-60)/map.w,(height-188)/map.h);
                Label(panel,Grades[rank]+"   ·   "+map.name+"   /   "+map.cells.Length+"칸",16,12,width-32,46,
                    26,Theme.Muted,true,TextAnchor.MiddleCenter);
                var field=Ui.Place(Ui.Node(panel,"Locked template"),(width-map.w*unit)/2,65,
                    map.w*unit,map.h*unit);
                foreach(int i in map.cells)
                {
                    var color=Color.Lerp(Theme.Hex(0x202C40),Ink[map.zone[i]],.11f);
                    var t=Box(field,"Locked cell",Col(i-Origin)*unit+1,Row(i-Origin)*unit+1,unit-2,unit-2,color,5);
                    if(map.weight[i]==2)Label(t,"×2",0,0,unit,unit,16,Theme.Muted,true,TextAnchor.MiddleCenter);
                }
                var lockIcon=Ui.Shape(field,"Lock",Shapes.Circle,Theme.Hex(0x101A2B,.94f),Image.Type.Simple);
                Ui.Place(lockIcon,map.w*unit/2-48,map.h*unit/2-48,96,96);
                Ui.Icon(lockIcon.transform,"lock",50,Theme.Muted,23,23);
                int threshold=Agency.Milestones[rank];
                Label(panel,Grades[rank]+" 랭크에 열려요",12,height-111,width-24,45,25,Gold,true,TextAnchor.MiddleCenter);
                Label(panel,"현재 종합 "+artist.Score.ToString("N0")+"  /  "+threshold.ToString("N0"),12,height-66,width-24,39,
                    21,Theme.Muted,false,TextAnchor.MiddleCenter);
            }
        }
    }
}
