using MusicTycoon.Core.UI.Kit;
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
            PuzzleBlock exchange,snap;
            RectTransform guide;
            bool CanReplace(PuzzleBlock piece)
            {
                if(piece==null || piece.owner>=0 || piece.grade==0)return false;
                foreach(var b in State.blocks)
                    if(OnThisBoard(b) && UpgradeFits(grid,artist,piece,b,out _))return true;
                return false;
            }

            string GuideHint => "★"+(selected.grade+1)+" 블록   ·   금색 자리를 누르거나 끌어 놓아 교체하세요";

            // 클릭 영역이 없는 표시만 겹쳐 그린다. 손가락을 움직이지 않고 오래 누를 때는 기존 제스처 컴포넌트를 유지한다.
            void ShowTargets()
            {
                ShowSynergyTargets();
                Dispose(guide);
                guide=null;
                if(!CanReplace(selected))return;
                guide=Ui.Fill(Ui.Node(playfield,"Upgrade targets"));
                var shadow=Theme.Hex(0x081629,.54f);
                foreach(int slot in grid.map.cells)
                {
                    var old=grid.filled[slot];
                    int d=slot-Origin;
                    float x=Col(d)*unit,y=Row(d)*unit;
                    if(!UpgradeFits(grid,artist,selected,old,out _))
                    {
                        if(old!=null)Box(guide,"Dim",x,y,unit,unit,shadow,4);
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

            void ConfirmExchange(RectTransform p,float w,float h)
            {
                const float width=324;
                float x=(w-width)*.5f;
                float y=h-111;
                tray=Box(p,"Block actions",x,y,width,66,Theme.Hex(0x0B1324,.96f),17);
                Btn(tray,"취소",6,6,85,54,()=>Select(null));
                Btn(tray,"★"+(exchange.grade+1)+" → ★"+(selected.grade+1)+"   교체 확정",98,6,width-104,54,Commit,false,true,true);
            }
        }
    }
}
