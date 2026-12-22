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
            static readonly Color SynergyGold=Theme.Hex(0xFFF0A5);

            // All decorations use non-raycast graphics, so the original cell retains input.
            void MakeEffectBadge(RectTransform cell,bool anchor)
            {
                float size=cell.rect.width;
                float height=Mathf.Min(27,Mathf.Max(12,size*.43f));
                float width=Mathf.Min(51,size-3);
                var badge=Box(cell,"Cell effect",(size-width)/2,anchor?size-height-2:(size-height)/2,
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
                if(!luck && multiplier<2){badge.gameObject.SetActive(false);return;}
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
                    MakeEffectBadge(cell,false);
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
                    SetEffectBadge(cell,anchor+offset,selected.trait,valid && anchor!=NoSlot);
                }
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
                synergyLegend.text="유니온 완성   "+Stars(auraGrade)+"   ·   강화 +"+grid.multiplier.ToString("0%");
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
