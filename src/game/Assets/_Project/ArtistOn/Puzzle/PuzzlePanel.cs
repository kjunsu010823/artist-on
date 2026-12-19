using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed class PuzzlePanel : MonoBehaviour
    {
        internal Action refresh, cancel;
        internal Func<bool> consumeBack;
        void Update() => refresh?.Invoke();
        void OnApplicationPause(bool paused) { if (paused) cancel?.Invoke(); }
    }

    public static partial class Puzzles
    {
        public static bool TryBack(RectTransform parent) =>
            parent && parent.GetComponentInChildren<PuzzlePanel>()?.consumeBack?.Invoke()==true;

        public static void Show(RectTransform parent,Agency a,int artistId,Action save,Action back)
        {
            Init(a);
            var root=Ui.Fill(Ui.Node(parent,"Outsourcing puzzle"));
            var view=new Panel { root=root,agency=a,artist=Member(a,artistId),save=save,back=back };
            var panel=root.gameObject.AddComponent<PuzzlePanel>();
            panel.refresh=view.Update;
            panel.cancel=view.CancelDrag;
            panel.consumeBack=view.TryBack;
            view.Draw();
        }

        sealed partial class Panel
        {
            public RectTransform root;
            public Agency agency;
            public Artist artist;
            public Action save,back;
            PuzzleState State => agency.puzzle;
            static readonly Color Sky=Theme.Hex(0x89DCFF), Gold=Theme.Hex(0xFFD46F), Mint=Theme.Hex(0x75E5C6),
                Deep=Theme.Hex(0x101D31), Card=Theme.Hex(0x192B42), Line=Theme.Hex(0x31516B);
            static readonly Color[] Ink={Gold,Mint,Theme.Rnb,Theme.Ballad,Theme.Coral};
            static readonly Color[] Radiance={Sky,Mint,Theme.Hex(0xC8A3FF),Gold};
            static string Stars(int grade) => new string('★',grade+1);
            RectTransform page, playfield, inventory;
            Vector2 bounds;
            int version, rank, start, turn, target, oldRank, lastTimer=-1, oldQualifications;
            PuzzleBlock selected;
            bool removing, equipped;
            Grid grid, preview;
            string hint;
            Text timer;
            int Encore => artist.id*4+rank;
            int Reward => State.encore[Encore];
            bool Editable => selected!=null && !selected.locked;
            bool SameSlot => selected!=null && selected.owner>=0 && selected.anchor==target && turn==selected.turn;
            bool Modified => removing || (target!=0 && !SameSlot);
            int Qualifications()
            {
                int code=0;
                for (int i=0;i<6;i++) code=4*code+artist.Skill(i);
                return code;
            }

            public bool TryBack()
            {
                if (dragging) {CancelDrag();return true;}
                if (dialog!=Dialog.None) {
                    dialog=dialog is Dialog.Sell or Dialog.Mix or Dialog.Manager ? Dialog.Bag : Dialog.None;
                    Message();
                    return true;
                }
                if (selected==null) return false;
                Select(null);
                return true;
            }

            public void Update()
            {
                bool resized=root.rect.size!=bounds;
                if (resized || (!dragging && (version!=State.revision ||
                    (artist!=null && (oldRank!=artist.Rank || oldQualifications!=Qualifications())))))
                {
                    dragging=false;
                    Draw();
                }
                if (timer && lastTimer!=State.timer) { lastTimer=State.timer; timer.text=Timer(); }
                AnimateStats();
            }

            string Timer()
            {
                int stock=Stock(State), cap=Capacity(agency);
                int left=Math.Max(0,Interval(agency)-State.timer);
                if (stock>cap) return "새 외주 대기   ·   보관함 가득 참";
                return "공용 "+stock+" / "+cap+"     "+(Manager(agency)<0?"매니저 필요":
                    "다음 외주  "+left/60+":"+(left%60).ToString("00"));
            }
            static RectTransform Box(Transform p,string name,float x,float y,float w,float h,Color color,int r=14)
                => Ui.Place(Ui.Shape(p,name,Shapes.Fill(r),color).rectTransform,x,y,w,h);
            static Image Edge(RectTransform p,Color color,int radius=12,float thickness=2,float margin=0)
            {
                var ring=Ui.Shape(p,"Border",Shapes.Ring(radius,thickness),color);
                Ui.Fill(ring.rectTransform,margin,margin,margin,margin);
                return ring;
            }
            static Text Label(Transform p,string text,float x,float y,float w,float h,int size,Color c,
                bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
            {
                var label=Ui.Label(p,text,size,c,bold,align);
                Ui.Place(label.rectTransform,x,y,w,h);
                label.resizeTextForBestFit=true;
                label.resizeTextMinSize=Math.Min(12,size);
                label.resizeTextMaxSize=size;
                label.verticalOverflow=VerticalWrapMode.Truncate;
                return label;
            }
            void Btn(Transform parent,string label,float x,float y,float w,float h,Action action,
                bool active=false,bool enabled=true,bool primary=false)
            {
                var fill=!enabled ? Deep : primary ? Mint : active ? Line : Card;
                var node=Box(parent,label,x,y,w,h,fill,11);
                var img=node.GetComponent<Image>();
                img.raycastTarget=true;
                var button=node.gameObject.AddComponent<Button>();
                button.targetGraphic=img; button.interactable=enabled;
                button.onClick.AddListener(()=>{ if (!dragging && node && node.gameObject.activeInHierarchy) action(); });
                if (active && enabled) Edge(node,Mint,11);
                Label(node,label,4,1,w-8,h-2,20,!enabled ? Theme.Disabled : primary ? Deep : active ? Mint :
                    Theme.Ink,true,TextAnchor.MiddleCenter);
            }
            static void Dispose(RectTransform node)
            {
                if (!node) return;
                node.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(node.gameObject);
                else UnityEngine.Object.DestroyImmediate(node.gameObject);
            }

            void Message(string text=null,bool write=false)
            {
                hint=text;
                if (write) save?.Invoke();
                Draw();
            }
            void Pick(PuzzleBlock p)
            {
                selected=p; turn=p?.turn??0; target=p!=null && p.owner>=0?p.anchor:0;
                hint=null; removing=false;
            }
            void Select(PuzzleBlock p)
            {
                Pick(p);
                Draw();
            }

            public void Draw()
            {
                Dispose(page);
                bounds=root.rect.size;
                version=State.revision;
                timer=null;
                if (bounds.x<100 || bounds.y<100) return;
                // Keep the grid generous on phones; scale the whole composition for foldables.
                bool tall=bounds.y>bounds.x*1.19f;
                float scale=Mathf.Min(1,tall?bounds.y/1110f:bounds.x/1080f);
                float w=bounds.x/scale, h=bounds.y/scale;
                page=Box(root,"Puzzle page",0,0,w,h,Color.white,2);
                page.localScale=Vector3.one*scale;
                page.GetComponent<Image>().raycastTarget=true;
                var gradient=page.gameObject.AddComponent<VerticalGradient>();
                gradient.Top=Theme.Hex(0x14223F); gradient.Bottom=Theme.Hex(0x0D3543);
                Btn(page,"‹  목록",14,10,99,52,()=>back?.Invoke());
                Label(page,"외주 퍼즐",129,7,130,58,27,Theme.Ink,true);
                if (artist==null && agency.artists.Count>0) artist=agency.artists[0];
                if (artist==null) {
                    Label(page,"아티스트를 영입하면 첫 판이 열려요",24,120,w-48,72,26,Theme.Muted);
                    return;
                }
                oldRank=artist.Rank;
                oldQualifications=Qualifications();
                rank=Math.Min(rank,oldRank);
                if (selected!=null && (!State.blocks.Contains(selected) || (selected.owner>=0 &&
                    (selected.owner!=artist.id || selected.board!=rank)))) Pick(null);
                Label(page,artist.name,260,9,Math.Min(180,w-585),53,23,Mint,true);
                float tab=Math.Min(112,(w-405)/4);
                for (int i=0;i<4;i++) {
                    int r=i;
                    Btn(page,Grades[r]+(r>oldRank?" 잠김":" 판"),w-8-(4-i)*tab,10,tab-6,52,
                        ()=>{rank=r; start=0; equipped=false; Select(null);},r==rank,r<=oldRank);
                }

                var before=grid;
                grid=Stats(agency,artist).boards[rank];
                if (grid.Complete && (before==null || !before.Complete || before.rank!=rank)) {
                    equipped=true; start=0;
                }
                preview=Modified ? Preview(State,artist,rank,selected,turn,target,removing) : null;
                float space=h-86;
                float sideH=tall?Mathf.Clamp(space*.45f,520,686):space;
                float leftW=tall?w*.41f:Mathf.Clamp(w*.21f,232,315);
                float rightW=tall?w-leftW-36:Mathf.Clamp(w*.267f,296,402);
                float boardW=tall?w-24:w-leftW-rightW-48, boardH=tall?space-sideH-12:space;
                float y=tall?h-sideH-12:74;
                var board=Box(page,"Board",tall?12:24+leftW,74,boardW,boardH,Theme.Alpha(Deep,.68f),20);
                var stats=Box(page,"Stats",12,y,leftW,sideH,Theme.Alpha(Deep,.94f),18);
                inventory=Box(page,"Inventory",w-12-rightW,y,rightW,sideH,Theme.Alpha(Deep,.94f),18);
                Board(board,boardW,boardH);
                Readout(stats,leftW,sideH);
                Inventory(inventory,rightW,sideH);
                if (dialog!=Dialog.None) Overlay(w,h);
            }

            float unit;
            void Board(RectTransform p,float w,float h)
            {
                var map=grid.map;
                Label(p,map.name,17,4,w*.52f,46,25,Theme.Ink,true);
                Label(p,grid.occupied+" / "+map.cells.Length+"칸   ·   "+(100*grid.occupied/map.cells.Length)+"%",
                    w*.5f,4,w*.5f-17,46,20,Mint,true,TextAnchor.MiddleRight);
                unit=Mathf.Min((w-44)/map.w,(h-184)/map.h);
                float bw=map.w*unit, bh=map.h*unit;
                playfield=Ui.Place(Ui.Node(p,"Canvas"),(w-bw)/2,66+(h-184-bh)/2,bw,bh);
                if (grid.Complete) {
                    var c=Radiance[grid.minimum];
                    Ui.Fill(Ui.Shape(playfield,"Glow",Shapes.Shadow(16),Theme.Alpha(c,.86f)).rectTransform,-30,-30,-30,-30);
                    Box(playfield,"Resonance",-6,-6,bw+12,bh+12,Deep,11);
                    Edge(playfield,Theme.Alpha(c,.35f),14,3,-12);
                    Edge(playfield,c,11,3,-7);
                } else Edge(playfield,Line,11,2,-6);
                foreach (int i in map.cells) {
                    int slot=i;
                    var block=grid.filled[i];
                    var zone=Ink[map.zone[i]];
                    float u=(i-Origin)%Step*unit, v=(i-Origin)/Step*unit;
                    var color=block==null ? Color.Lerp(Card,zone,.24f) : Ink[block.trait];
                    bool picked=block!=null && block==selected;
                    if (picked && Modified) color=Color.Lerp(color,Deep,.62f);
                    if (block!=null && grid.filled[i-1]==block)
                        Box(playfield,"Join",u-6,v+1,12,unit-2,color,2);
                    if (block!=null && grid.filled[i-Step]==block)
                        Box(playfield,"Join",u+1,v-6,unit-2,12,color,2);
                    if (block!=null && grid.filled[i-Step-1]==block && grid.filled[i-Step]==block && grid.filled[i-1]==block)
                        Box(playfield,"Center",u-5,v-5,10,10,color,2);
                    var tile=Box(playfield,"Cell "+i,u+1,v+1,unit-2,unit-2,color,5);
                    if (picked) Edge(tile,removing?Theme.Coral:Color.white,5,2);
                    bool first=block!=null && block.anchor==i;
                    bool condensed=unit<64;
                    float markOffset=first && condensed?unit*.24f:0;
                    if (map.weight[i]==2)
                        Label(tile,"×2",0,markOffset,unit-2,unit-2-markOffset,Mathf.Min(20,(int)(unit*.45f)),block==null?zone:Deep,
                            true,TextAnchor.MiddleCenter);
                    if (block!=null) {
                        if (picked) Box(tile,"Zone",3,unit-7,unit-8,3,zone,1);
                        if (first) Label(tile,condensed?"★"+(block.grade+1):Stars(block.grade),2,1,
                            unit-6,condensed?Mathf.Max(13,unit*.36f):23,condensed?12:16,Deep,true,TextAnchor.MiddleCenter);
                    }
                    Attach(tile,block,slot);
                }
                placedGhost=Modified && !removing?Ghost(playfield,target,preview!=null):null;
                string status=hint ?? (selected==null && grid.Complete?"완성 보상에서 강화할 구역을 고르세요":
                    selected==null?"블록을 끌어 원하는 칸에 놓아 주세요":
                    selected.locked?"잠금을 해제하면 옮길 수 있어요":
                    removing?"회수 미리보기   ·   확정하면 보상이 바뀌어요":
                    Modified && preview==null?"판 밖이거나 다른 블록과 겹쳐요":
                    Modified?"미리보기   ·   확정하면 보상이 반영돼요":"원하는 칸을 누르거나 끌어 놓으세요");
                Label(p,status,12,h-99,w-24,34,18,Modified && preview==null?Theme.Coral:Sky,false,TextAnchor.MiddleCenter);
                float q=(w-38)/5;
                Btn(p,"회전",10,h-62,q,50,()=>ChangeTurn(false),false,Editable&&!removing);
                Btn(p,"반전",16+q,h-62,q,50,()=>ChangeTurn(true),false,Editable&&!removing);
                Btn(p,"취소",22+q*2,h-62,q,50,()=>Select(null),false,selected!=null);
                Btn(p,removing?"회수 확정":"배치 확정",28+q*3,h-62,q*2,50,Commit,false,Editable&&preview!=null,true);
            }

            void ChangeTurn(bool mirror)
            {
                turn=mirror?Mirror(turn):Rotate(turn);
                Sfx.Play("button",mirror?.86f:1.15f);
                Message();
            }
            void Tap(int i)
            {
                var b=grid.filled[i];
                if (b!=null && b!=selected) { Select(b);return; }
                if (!Editable) { Message(selected==null?"블록을 먼저 선택해 주세요":"잠금을 먼저 풀어 주세요");return; }
                removing=false; target=i;
                Message();
            }
            void Commit()
            {
                if (selected==null || preview==null || dragging) return;
                if (removing) {
                    if (!Recall(agency,selected)) { Message("공용 보관함에 자리가 필요해요"); return; }
                    Sfx.Play("button",.74f);
                    equipped=false; Pick(null);
                    Message("보관함에 돌려놓았어요",true); return;
                }
                if (!Manual(State,artist,rank,selected,turn,target)) {Message("위치를 다시 확인해 주세요");return;}
                bool complete=Stats(agency,artist).boards[rank].Complete;
                Sfx.Play(complete?"unlock":"gauge",complete?1f:1f+.06f*selected.grade);
                Pick(null);
                Message(complete?"판 완성! 앙코르로 강화할 항목을 선택하세요":"배치를 확정했어요",true);
            }
        }
    }
}
