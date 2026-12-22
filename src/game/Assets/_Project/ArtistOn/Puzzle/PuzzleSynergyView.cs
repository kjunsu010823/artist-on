using UnityEngine;
using UnityEngine.UI;
using MusicTycoon.Core.UI.Kit;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            RectTransform synergyTargets;
            bool zoneView;
            static readonly Color SynergyGold=Theme.Hex(0xFFF0A5);
            RectTransform boardIdleControls;

            Color ZoneColor(int slot) => Color.Lerp(Deep,Ink[grid.map.zone[slot]],zoneView?.66f:.45f);

            void SpecialMarker(RectTransform tile,int slot)
            {
                if(grid.map.weight[slot]!=2)return;
                float size=tile.rect.width;
                var tint=zoneView?Deep:Ink[grid.map.zone[slot]];
                var mark=Label(tile,"×2",0,0,size,size,Mathf.Clamp(Mathf.RoundToInt(size*.36f),10,20),
                    tint,true,TextAnchor.MiddleCenter);
                mark.verticalOverflow=VerticalWrapMode.Overflow;
            }

            void DrawBoardArt()
            {
                var map=grid.map;
                foreach(int slot in map.cells)
                {
                    int d=slot-Origin;
                    var tile=Box(playfield,"Cell "+slot,Col(d)*unit+1,Row(d)*unit+1,unit-2,unit-2,ZoneColor(slot),5);
                    var resident=grid.filled[slot];
                    if(resident==null || zoneView)SpecialMarker(tile,slot);
                    Attach(tile,resident,slot);
                }

                // The footprint layer stays on the original coordinates. Its
                // decorative graphics never replace or intercept the tile input.
                var pieces=Ui.Fill(Ui.Node(playfield,"Piece art"));
                float inset=Mathf.Clamp(unit*.085f,2.5f,7);
                float line=Mathf.Clamp(unit*.065f,2,4);
                foreach(int slot in map.cells)
                {
                    var block=grid.filled[slot];
                    if(block==null)continue;
                    int d=slot-Origin;
                    float x=Col(d)*unit,y=Row(d)*unit;
                    Color tint=Ink[block.trait];
                    bool left=grid.filled[slot-1]==block,right=grid.filled[slot+1]==block;
                    bool above=grid.filled[slot-Step]==block,below=grid.filled[slot+Step]==block;
                    if(zoneView)
                    {
                        // Show contiguous block contours over the true zone colors.
                        if(!left)Box(pieces,"Piece outline",x+1,y+1,line,unit-2,tint,2);
                        if(!right)Box(pieces,"Piece outline",x+unit-line-1,y+1,line,unit-2,tint,2);
                        if(!above)Box(pieces,"Piece outline",x+1,y+1,unit-2,line,tint,2);
                        if(!below)Box(pieces,"Piece outline",x+1,y+unit-line-1,unit-2,line,tint,2);
                        continue;
                    }

                    // Individual shapes remain connected while the field color
                    // is visible in the gaps and around the silhouette.
                    float face=unit-2*inset;
                    // Overlap the inner rounded corners with a square bridge.
                    // This produces one uninterrupted silhouette per piece.
                    if(left)Box(pieces,"Piece join",x-2*inset,y+inset,4*inset,face,tint,0);
                    if(above)Box(pieces,"Piece join",x+inset,y-2*inset,face,4*inset,tint,0);
                    if(left && above && grid.filled[slot-Step-1]==block)
                        Box(pieces,"Piece join",x-2*inset,y-2*inset,4*inset,4*inset,tint,0);
                    Box(pieces,"Piece face",x+inset,y+inset,face,face,tint,Mathf.RoundToInt(inset));
                }
            }

            void BoardIdleControls(RectTransform panel,float width,float height)
            {
                boardIdleControls=Ui.Place(Ui.Node(panel,"Board tools"),8,height-111,width-16,66);
                bool canRecall=State.blocks.Exists(block=>OnThisBoard(block) && !block.locked);
                float toolWidth=canRecall?106:0;
                float legendWidth=width-20-toolWidth;
                int columns=legendWidth>=330?4:2;
                float itemWidth=legendWidth/columns;
                float rowHeight=columns==4?54:32;
                for(int i=0;i<4;i++)
                {
                    float left=i%columns*itemWidth;
                    float top=i/columns*rowHeight+(columns==4?6:0);
                    Box(boardIdleControls,"Zone key",left+4,top+(rowHeight-12)/2,12,12,Ink[i],3);
                    Label(boardIdleControls,Effects[i],left+21,top,itemWidth-23,rowHeight,17,Theme.Ink);
                }
                if(canRecall)
                    Btn(boardIdleControls,"모두 해제",width-118,7,100,52,()=>{dialog=Dialog.RecallAll;Draw();});
            }

            // All decorations use non-raycast graphics, so the original cell retains input.
            void MakeEffectBadge(RectTransform cell)
            {
                float size=cell.sizeDelta.x;
                float height=Mathf.Min(27,Mathf.Max(12,size*.43f));
                float width=Mathf.Min(51,size-3);
                var badge=Box(cell,"Cell effect",(size-width)/2,(size-height)/2,
                    width,height,Deep,5);
                var label=Label(badge,"",0,0,width,height,Mathf.Clamp(Mathf.RoundToInt(size*.38f),9,20),
                    Color.white,true,TextAnchor.MiddleCenter);
                label.resizeTextMinSize=Mathf.Min(9,label.fontSize);
                label.verticalOverflow=VerticalWrapMode.Overflow;
                label.horizontalOverflow=HorizontalWrapMode.Overflow;
                badge.gameObject.SetActive(false);
            }

            void SetEffectBadge(RectTransform cell,int slot,int trait,bool valid)
            {
                var badge=cell.Find("Cell effect") as RectTransform;
                if(badge==null)return;
                bool show=valid && (uint)slot<Size && grid.map.weight[slot]>0;
                if(!show){badge.gameObject.SetActive(false);return;}
                var map=grid.map;
                bool luck=map.LuckBonus(slot,trait);
                int multiplier=map.Multiplier(slot,trait);
                // Ordinary ×2 cells are identified by matching outlines and the
                // summary above the board. Reserve on-piece labels for special cells.
                if(!luck && multiplier<4){badge.gameObject.SetActive(false);return;}
                badge.gameObject.SetActive(true);
                var label=badge.GetComponentInChildren<Text>();
                label.text=luck?"+1%":"×"+multiplier;
                bool special=multiplier==4 || luck;
                badge.GetComponent<Image>().color=special?SynergyGold:Theme.Hex(0x122536,.94f);
                label.color=special?Deep:Color.white;
            }

            void ShowSynergyTargets()
            {
                Dispose(synergyTargets);
                synergyTargets=null;
                if(!Editable || removing)return;
                synergyTargets=Ui.Fill(Ui.Node(playfield,"Synergy targets"));
                foreach(int slot in grid.map.cells)
                {
                    var block=grid.filled[slot];
                    if(block!=null)continue;
                    var map=grid.map;
                    bool luck=map.LuckBonus(slot,selected.trait);
                    if(!luck && map.zone[slot]!=selected.trait)continue;
                    int d=slot-Origin;
                    float x=Col(d)*unit+1,y=Row(d)*unit+1,size=unit-2;
                    bool special=luck || map.weight[slot]==2;
                    var tint=special?SynergyGold:Ink[selected.trait];
                    var cell=Box(synergyTargets,"Synergy target "+slot,x,y,size,size,Theme.Alpha(tint,.22f),5);
                    Edge(cell,tint,5,special?3:2);
                    MakeEffectBadge(cell);
                    SetEffectBadge(cell,slot,selected.trait,true);
                }
            }

            string PlacementSynergy(int anchor,int orientation)
            {
                int doubles=0,quadruples=0,luck=0;
                foreach(int offset in Shape(selected,orientation))
                {
                    int slot=anchor+offset;
                    if((uint)slot>=Size || grid.map.weight[slot]==0)continue;
                    if(grid.map.LuckBonus(slot,selected.trait))luck++;
                    switch(grid.map.Multiplier(slot,selected.trait))
                    {
                        case 2:doubles++;break;
                        case 4:quadruples++;break;
                    }
                }
                string message=quadruples>0?"×4 "+quadruples+"칸   ":"";
                if(doubles>0)message+="×2 "+doubles+"칸   ";
                if(luck>0)message+="운 +"+luck+"%";
                return message.Trim();
            }

            void GhostEffects(int anchor,int orientation,bool valid)
            {
                int index=0;
                foreach(int offset in Shape(selected,orientation))
                {
                    var cell=(RectTransform)ghost.GetChild(index++);
                    SetGhostEffect(cell,anchor+offset,valid && anchor!=NoSlot);
                }
            }

            void SetGhostEffect(RectTransform cell,int slot,bool valid)
            {
                SetEffectBadge(cell,slot,selected.trait,valid);
                var edge=cell.Find("Border");
                if(edge==null)return;
                if(!valid || (uint)slot>=Size || grid.map.weight[slot]==0)
                {
                    edge.GetComponent<Image>().color=removing?Gold:Theme.Hex(0xFFC7BF);
                    return;
                }
                var map=grid.map;
                int multiplier=map.Multiplier(slot,selected.trait);
                Color tint=map.LuckBonus(slot,selected.trait) || multiplier==4?SynergyGold:
                    multiplier==2?Color.white:Theme.Alpha(Deep,.55f);
                edge.GetComponent<Image>().color=tint;
            }

            Image completionHalo,completionRim;
            Image[] completionSparks;
            int auraGrade;
            float completionStartedAt=-10;
            int completionStartedBoard=-1;

            void DrawCompletionAura(float width,float height)
            {
                auraGrade=grid.minimum;
                var tint=Radiance[auraGrade];
                completionHalo=Ui.Shape(playfield,"Glow",Shapes.Shadow(14),tint);
                float spread=19+auraGrade*3;
                Ui.Fill(completionHalo.rectTransform,-spread,-spread,-spread,-spread);
                Box(playfield,"Resonance",-6,-6,width+12,height+12,Deep,11);
                completionRim=Edge(playfield,tint,11,2+auraGrade*.55f,-7);
                if(auraGrade>=2)Edge(playfield,Theme.Alpha(tint,.6f),13,2,-12);
                int count=new[]{0,4,8,12}[auraGrade];
                var sparks=Ui.Fill(Ui.Node(playfield,"Completion sparks"));
                completionSparks=new Image[count];
                for(int i=0;i<count;i++)
                {
                    float position=(i+.5f)/count*4;
                    int side=Mathf.FloorToInt(position);
                    float t=position-side;
                    Vector2 point=side switch
                    {
                        0=>new Vector2(width*t,-8),
                        1=>new Vector2(width+8,height*t),
                        2=>new Vector2(width*(1-t),height+8),
                        _=>new Vector2(-8,height*(1-t))
                    };
                    float size=(auraGrade==3?25:18)+(i%3)*3;
                    var spark=Ui.Shape(sparks,"Completion glint",ScoutArt.Star,Color.Lerp(tint,Color.white,.65f),
                        Image.Type.Simple);
                    Ui.Place(spark,point.x-size/2,point.y-size/2,size,size);
                    completionSparks[i]=spark;
                }
                synergyLegend.text="퍼즐 완성   "+Stars(auraGrade)+"   ·   강화 +"+grid.multiplier.ToString("0%");
                synergyLegend.color=tint;
                AnimateCompletionAura(Application.isPlaying?Time.unscaledTime:0);
            }

            void AnimateCompletionAura(float time)
            {
                if(completionHalo==null || !completionHalo.gameObject.activeInHierarchy)return;
                float pulse=.5f+.5f*Mathf.Sin(time*2);
                float burst=completionStartedBoard==rank?Mathf.Clamp01(1-(time-completionStartedAt)/.8f):0;
                completionHalo.canvasRenderer.SetAlpha(Mathf.Clamp01(.36f+auraGrade*.14f+pulse*.12f+burst*.24f));
                completionRim.canvasRenderer.SetAlpha(Mathf.Clamp01(.74f+pulse*.25f+burst*.18f));
                for(int i=0;i<completionSparks.Length;i++)
                {
                    float flicker=.5f+.5f*Mathf.Sin(time*(1.8f+auraGrade*.17f)+i*2.4f);
                    completionSparks[i].canvasRenderer.SetAlpha(Mathf.Clamp01(.24f+.76f*flicker+burst*.55f));
                    completionSparks[i].rectTransform.localScale=Vector3.one*(1+burst*.35f);
                }
            }
        }
    }
}
