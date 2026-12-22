using MusicTycoon.Core.UI.Kit;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static void UpgradeBadge(Transform parent,float x,float y,float size)
        {
            var rim=Ui.Shape(parent,"Upgrade available",Shapes.Circle,Theme.Hex(0x101725),Image.Type.Simple);
            Ui.Place(rim,x,y,size,size);
            var circle=Ui.Shape(rim.transform,"Alert",Shapes.Circle,Theme.Hex(0xDE3843),Image.Type.Simple);
            Ui.Fill(circle.rectTransform,2,2,2,2);
            var mark=Ui.Label(circle.transform,"!",Mathf.RoundToInt(size*.64f),Color.white,true,TextAnchor.MiddleCenter);
            Ui.Fill(mark.rectTransform);
        }

        sealed partial class Panel
        {
            readonly List<PuzzleBlock> exchange=new(),dragOverlaps=new(),markedDisplaced=new();
            PuzzleBlock snap;
            RectTransform guide,exchangeMarks;
            bool CanReplace(PuzzleBlock piece)
            {
                if(piece==null || piece.owner>=0 || piece.grade==0)return false;
                foreach(var b in State.blocks)
                    if(OnThisBoard(b) && UpgradeFits(grid,artist,piece,b,out _))return true;
                return false;
            }

            string GuideHint => "금색 자리는 승급 교체 · 원하는 위치로 끌어 놓을 수도 있어요";

            // 클릭 영역이 없는 표시만 겹쳐 그린다. 손가락을 움직이지 않고 오래 누를 때는 기존 제스처 컴포넌트를 유지한다.
            void ShowTargets()
            {
                ShowSynergyTargets();
                Dispose(guide);
                guide=null;
                if(!CanReplace(selected))return;
                guide=Ui.Fill(Ui.Node(playfield,"Upgrade targets"));
                foreach(int slot in grid.map.cells)
                {
                    var old=grid.filled[slot];
                    int d=slot-Origin;
                    float x=Col(d)*unit,y=Row(d)*unit;
                    if(!UpgradeFits(grid,artist,selected,old,out _))
                    {
                        continue;
                    }
                    float line=Mathf.Clamp(unit*.07f,2,4);
                    if(grid.filled[slot-1]!=old)Box(guide,"Left",x,y,line,unit,Gold,1);
                    if(grid.filled[slot+1]!=old)Box(guide,"Right",x+unit-line,y,line,unit,Gold,1);
                    if(grid.filled[slot-Step]!=old)Box(guide,"Top",x,y,unit,line,Gold,1);
                    if(grid.filled[slot+Step]!=old)Box(guide,"Bottom",x,y+unit-line,unit,line,Gold,1);
                    if(old.anchor!=slot)continue;
                    float width=Mathf.Clamp(unit*.92f,28,54);
                    float height=Mathf.Clamp(unit*.44f,18,29);
                    var flag=Box(guide,"Equipped stars",x+(unit-width)/2,y+line,width,height,Theme.Hex(0x142135),7);
                    Label(flag,"★"+(old.grade+1),1,0,width-2,height,18,Gold,true,TextAnchor.MiddleCenter);
                }
            }

            void MarkDisplaced(List<PuzzleBlock> pieces)
            {
                bool same=pieces.Count==markedDisplaced.Count;
                for(int i=0;same && i<pieces.Count;i++)same=pieces[i]==markedDisplaced[i];
                if(same)return;
                markedDisplaced.Clear();
                markedDisplaced.AddRange(pieces);
                Dispose(exchangeMarks);
                exchangeMarks=null;
                if(pieces.Count==0)return;
                exchangeMarks=Ui.Fill(Ui.Node(playfield,"Displaced pieces"));
                foreach(int slot in grid.map.cells)
                {
                    var resident=grid.filled[slot];
                    if(resident==null || !pieces.Contains(resident))continue;
                    int d=slot-Origin;
                    var mark=Box(exchangeMarks,"Displaced cell",Col(d)*unit+1,Row(d)*unit+1,unit-2,unit-2,
                        Theme.Hex(0x102233,.62f),5);
                    Edge(mark,Gold,5,2);
                }
            }

            void ConfirmExchange(RectTransform p,float w,float h)
            {
                float width=Mathf.Min(444,w-12);
                float x=(w-width)*.5f;
                float y=h-111;
                tray=Box(p,"Block actions",x,y,width,66,Theme.Hex(0x0B1324,.96f),17);
                Label(tray,"겹치는 블록 "+exchange.Count+"개를 보관함으로 회수하고 배치할까요?",8,0,width-16,28,17,Gold,true,TextAnchor.MiddleCenter);
                Btn(tray,"취소",6,30,64,32,()=>Select(null));
                Btn(tray,"회전",76,30,64,32,ChangeTurn);
                bool upgrade=exchange.Count==1 && UpgradeAt(grid,artist,selected,turn,target)==exchange[0];
                string label=upgrade?"★"+(exchange[0].grade+1)+" → ★"+(selected.grade+1)+"   교체 확정":
                    exchange.Count+"개 회수 · 교체 확정";
                Btn(tray,label,146,30,width-152,32,Commit,false,true,true);
            }
        }
    }
}
