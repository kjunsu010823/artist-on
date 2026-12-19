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
            RectTransform tray,originMask;
            Text statusLabel;
            Rect pieceBounds;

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
                var range=new Rect(0,0,map.w,map.h);
                bool hasTarget=Editable && (removing || target!=NoSlot);
                if(hasTarget)
                {
                    pieceBounds=RotationBounds(removing?selected.anchor:target);
                    // Reserve every orientation once. Repeated turns never move
                    // the playfield or the controls, even on a cutout or edge.
                    range=Rect.MinMaxRect(Mathf.Min(0,pieceBounds.xMin),Mathf.Min(0,pieceBounds.yMin),
                        Mathf.Max(map.w,pieceBounds.xMax),Mathf.Max(map.h,pieceBounds.yMax));
                }
                unit=Mathf.Min((w-44)/range.width,(h-174)/range.height);
                float x=(w-range.width*unit)/2-range.xMin*unit;
                float y=57+(h-174-range.height*unit)/2-range.yMin*unit;
                playfield=Ui.Place(Ui.Node(p,"Canvas"),x,y,map.w*unit,map.h*unit);
                if(hasTarget)pieceBounds=new Rect(x+pieceBounds.x*unit,y+pieceBounds.y*unit,
                    pieceBounds.width*unit,pieceBounds.height*unit);
            }

            void ActionTray(RectTransform p,float w,float h)
            {
                bool attached=selected.owner>=0, onGrid=target!=NoSlot || removing;
                int buttons=removing?2:attached?3:2;
                float size=56,step=64,width=step*buttons+6;
                float cx=onGrid?pieceBounds.center.x:w/2;
                float x=Mathf.Clamp(cx-width/2,6,w-width-6);
                float y=onGrid?Mathf.Min(pieceBounds.yMax+5,h-111):h-111;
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
                    var zone=Ink[grid.map.zone[slot]];
                    int d=slot-Origin;
                    var cell=Box(originMask,"Source",Col(d)*unit,Row(d)*unit,unit,unit,Deep,2);
                    Box(cell,"Zone",1,1,unit-2,unit-2,Color.Lerp(Card,zone,.24f),5);
                    if(grid.map.weight[slot]==2)
                        Label(cell,"×2",0,0,unit,unit,17,zone,true,TextAnchor.MiddleCenter);
                }
            }
            void MarkSelected()
            {
                originMask=Ui.Fill(Ui.Node(playfield,"Selected origin"));
                foreach(int offset in Shape(selected,selected.turn))
                {
                    int d=selected.anchor-Origin+offset;
                    var edge=Ui.Shape(originMask,"Selected",Shapes.Ring(5,3),removing?Theme.Coral:Color.white);
                    Ui.Place(edge,Col(d)*unit+1,Row(d)*unit+1,unit-2,unit-2);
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
                int threshold=rank==1?750:rank==2?15800:108000;
                Label(panel,Grades[rank]+" 랭크에 열려요",12,height-111,width-24,45,25,Gold,true,TextAnchor.MiddleCenter);
                Label(panel,"현재 종합 "+artist.Score.ToString("N0")+"  /  "+threshold.ToString("N0"),12,height-66,width-24,39,
                    21,Theme.Muted,false,TextAnchor.MiddleCenter);
            }
        }
    }
}
