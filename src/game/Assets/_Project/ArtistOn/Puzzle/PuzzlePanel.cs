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
        static readonly Color[] BoardColors={Theme.Hex(0xB7E875),Theme.Hex(0x82D6FF),Theme.Hex(0xC7A3FF),Theme.Hex(0xFFDC66)};
        internal static Color BoardColor(int grade)=>BoardColors[grade];

        public static bool TryBack(RectTransform parent) =>
            parent && parent.GetComponentInChildren<PuzzlePanel>()?.consumeBack?.Invoke()==true;

        public static void Show(RectTransform parent,Agency a,int artistId,Action save,Action back,bool mix=false,Action work=null,Func<Artist,string> netChange=null,bool rosterMix=false,bool expand=false)
        {
            Init(a);
            var root=Ui.Fill(Ui.Node(parent,"Outsourcing puzzle"));
            var view=new Panel { root=root,agency=a,artist=Member(a,artistId),save=save,back=back,work=work,netChange=netChange };
            var panel=root.gameObject.AddComponent<PuzzlePanel>();
            panel.refresh=view.Update;
            panel.cancel=view.CancelDrag;
            panel.consumeBack=view.TryBack;
            view.Draw();
            if(expand && view.artist!=null)view.OpenExpansion();
            else if (mix && view.artist!=null) {view.directMix=rosterMix;view.OpenMix();}
        }

        sealed partial class Panel
        {
            public RectTransform root;
            public Agency agency;
            public Artist artist;
            public Action save,back,work;
            public bool directMix;
            void CloseInventory()
            {
                if(directMix){back?.Invoke();return;}
                dialog=Dialog.None;
                Message();
            }
            public Func<Artist,string> netChange;
            int lastJob;
            bool lastAvailable;
            PuzzleState State => agency.puzzle;
            static readonly Color Sky=Theme.Hex(0x89DCFF), Gold=Theme.Hex(0xFFD46F), Mint=Theme.Hex(0x75E5C6),
                Deep=Theme.Hex(0x101D31), Card=Theme.Hex(0x192B42), Line=Theme.Hex(0x31516B);
            static readonly Color[] Ink={Gold,Mint,Theme.Rnb,Theme.Ballad,Theme.Coral};
            static readonly Color[] Radiance={BoardColor(0),BoardColor(1),BoardColor(2),BoardColor(3)};
            static string Stars(int grade) => new string('★',grade+1);
            RectTransform page, playfield, inventory;
            Vector2 bounds;
            int version, rank, turn, target, oldRank, lastTimer=-1, oldQualifications;
            PuzzleBlock selected;
            bool removing, equipped;
            Grid grid, preview;
            string hint;
            Text timer;
            int Encore => artist.id*4+rank;
            int Reward => State.encore[Encore];
            bool Editable => selected!=null && Restriction(selected)==null;
            bool SameSlot => selected!=null && selected.owner>=0 && selected.anchor==target && turn==selected.turn;
            const int NoSlot=int.MinValue;
            bool Modified => selected!=null && (removing || (target!=NoSlot && !SameSlot));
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
                    if (dialog==Dialog.Expand) { dialog=returnDialog; Message(); return true; }
                    if (dialog==Dialog.MixResult) { CloseMixResult(); return true; }
                    if (dialog==Dialog.Manager && CancelMixSelection()) return true;
                    if(directMix && (dialog is Dialog.Manager or Dialog.Bag)){CloseInventory();return true;}
                    dialog=dialog is Dialog.Sell or Dialog.Mix or Dialog.Manager ? Dialog.Bag : Dialog.None;
                    Message();
                    return true;
                }
                if (selected==null) return false;
                Select(null);
                return true;
            }

            bool BoardChanged => version!=State.revision || (artist!=null &&
                (oldRank!=artist.Rank || oldQualifications!=Qualifications() ||
                 lastJob!=artist.Room || lastAvailable!=(agency.CurrentEnergy(artist)>0)));

            public void Update()
            {
                bool resized=root.rect.size!=bounds;
                // 결과를 읽는 동안 스크롤 중인 목록을 유지한다. 닫을 때 뒤의 실시간 재고를 갱신한다.
                if(!resized && dialog==Dialog.MixResult && modal){AnimateMixResult();return;}
                if (resized || (!dragging && BoardChanged) || (dialog==Dialog.Expand && quotedBalance!=agency.money))
                {
                    dragging=false;
                    Draw();
                }
                if (timer && lastTimer!=State.supplyProgress) { lastTimer=State.supplyProgress; timer.text=Timer(); }
                AnimateStats();
                AnimateCompletionAura(Time.unscaledTime);
            }

            string Timer()
            {
                int stock=Stock(State), cap=Capacity(agency);
                int rate=Math.Max(1,SupplyRate(agency));
                int left=(3600-State.supplyProgress+rate-1)/rate;
                if (stock>=cap) return $"공용 {stock} / {cap}   ·   외주 수급 일시정지";
                return "공용 "+stock+" / "+cap+"   ·   "+(Manager(agency)<0?"매니저 필요":
                    "다음 "+left/60+":"+(left%60).ToString("00"));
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
                bool active=false,bool enabled=true,bool primary=false,Color? accent=null)
            {
                Color highlight=accent??Mint;
                var fill=!enabled ? Deep : primary ? Mint : active ? Line : Card;
                var node=Box(parent,label,x,y,w,h,fill,11);
                var img=node.GetComponent<Image>();
                img.raycastTarget=true;
                var button=node.gameObject.AddComponent<Button>();
                button.targetGraphic=img; button.interactable=enabled;
                button.onClick.AddListener(()=>{ if (!dragging && node && node.gameObject.activeInHierarchy) action(); });
                if (active && enabled) Edge(node,highlight,11);
                Label(node,label,4,1,w-8,h-2,20,!enabled ? Theme.Disabled : primary ? Deep : active || accent.HasValue ? highlight :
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
                exchange=snap=null;
                selected=p; turn=p?.turn??0; target=p!=null && p.owner>=0?p.anchor:NoSlot;
                ClearChanges();
                hint=null; removing=false;
            }
            void Select(PuzzleBlock p)
            {
                Pick(p);
                Draw();
            }

            public void Draw()
            {
                RememberScrolls();
                RememberBoardView();
                // A filter tap must not also recreate the board and its entire
                // scrollable inventory. Supply ticks and a resize still rebind both.
                if(dialog!=Dialog.None && modal && modal.gameObject.activeSelf && page &&
                    bounds==root.rect.size && artist!=null && !BoardChanged)
                {
                    Dispose(modal);
                    Overlay(page.rect.width,page.rect.height);
                    return;
                }
                modal=null;
                Dispose(page);
                completionHalo=null;
                bounds=root.rect.size;
                version=State.revision;
                timer=null;
                if (bounds.x<100 || bounds.y<100) return;
                // Keep the grid generous on phones; scale the whole composition for foldables.
                bool tall=bounds.x<bounds.y*1.25f;
                float scale=Mathf.Min(1,tall?bounds.y/1110f:bounds.x/1080f);
                float w=bounds.x/scale, h=bounds.y/scale;
                page=Box(root,"Puzzle page",0,0,w,h,Color.white,2);
                page.localScale=Vector3.one*scale;
                page.GetComponent<Image>().raycastTarget=true;
                var gradient=page.gameObject.AddComponent<VerticalGradient>();
                gradient.Top=Theme.Hex(0x14223F); gradient.Bottom=Theme.Hex(0x0D3543);
                Btn(page,"‹  이전",14,10,99,52,()=>back?.Invoke());
                Label(page,"외주 퍼즐",129,7,130,58,27,Theme.Ink,true);
                if (artist==null && agency.artists.Count>0) artist=agency.artists[0];
                if (artist==null) {
                    Label(page,"아티스트를 영입하면 첫 판이 열려요",24,120,w-48,72,26,Theme.Muted);
                    return;
                }
                oldRank=artist.Rank;
                lastJob=artist.Room;
                lastAvailable=agency.CurrentEnergy(artist)>0;
                oldQualifications=Qualifications();
                if (selected!=null && (!State.blocks.Contains(selected) || (selected.owner>=0 &&
                    (selected.owner!=artist.id || selected.board!=rank)))) Pick(null);
                Label(page,artist.name,260,9,Math.Min(180,w-585),53,23,Mint,true);
                float tab=Math.Min(112,(w-405)/4);
                bool upgrades=false;
                for (int i=0;i<4;i++) {
                    int r=i;
                    Btn(page,Grades[r]+(r>oldRank?" 잠김":" 판"),w-8-(4-i)*tab,10,tab-6,52,
                        ()=>{rank=r; inventoryScroll=null; equipped=false; zoomed=false; Select(null);},r==rank,
                        accent:r>oldRank?Theme.Muted:BoardColor(r));
                    if(HasUpgrade(agency,artist,r))
                    {
                        UpgradeBadge(page,w-8-(3-i)*tab-24,1,26);
                        if(r==rank)upgrades=true;
                    }
                }
                if(rank>oldRank) { LockedBoard(w,h);return; }

                grid=Stats(agency,artist).boards[rank];
                Array.Clear(roomByShape,0,roomByShape.Length);
                preview=Modified ? Preview(State,artist,rank,selected,turn,target,removing) : null;
                exchange=null;
                if(Modified && !removing && preview==null && selected.owner<0)
                    preview=PreviewUpgrade(State,artist,rank,selected,turn,target,out exchange);
                float space=h-86;
                float sideH=tall?Mathf.Clamp(space*.39f,402,570):space;
                float rightW=tall?w-24:Mathf.Clamp(w*.35f,409,640);
                float railW=Mathf.Clamp(w*.17f,214,256);
                float boardW=w-railW-(tall?36:rightW+48), boardH=tall?space-sideH-12:space;
                float y=tall?h-sideH-12:74;
                var rail=Box(page,"Board effects",12,74,railW,boardH,Theme.Alpha(Deep,.94f),18);
                var board=Box(page,"Board",24+railW,74,boardW,boardH,Theme.Alpha(Deep,.68f),20);
                inventory=Box(page,"Inventory",w-12-rightW,y,rightW,sideH,Theme.Alpha(Deep,.94f),18);
                Readout(rail,railW,boardH);
                Board(board,boardW,boardH,upgrades);
                Inventory(inventory,rightW,sideH);
                if (dialog!=Dialog.None) Overlay(w,h);
            }

            float unit;
            void Board(RectTransform p,float w,float h,bool upgrades)
            {
                var map=grid.map;
                FrameBoard(p,w,h,map);
                float bw=map.w*unit, bh=map.h*unit;
                if(grid.Complete)DrawCompletionAura(bw,bh);
                else Edge(playfield,Line,11,2,-6);
                foreach (int i in map.cells) {
                    int slot=i;
                    var block=grid.filled[i];
                    var zone=Ink[map.zone[i]];
                    float u=(i-Origin)%Step*unit, v=(i-Origin)/Step*unit;
                    var color=block==null ? Color.Lerp(Card,zone,.24f) : Ink[block.trait];
                    if (block!=null && grid.filled[i-1]==block)
                        Box(playfield,"Join",u-6,v+1,12,unit-2,color,2);
                    if (block!=null && grid.filled[i-Step]==block)
                        Box(playfield,"Join",u+1,v-6,unit-2,12,color,2);
                    if (block!=null && grid.filled[i-Step-1]==block && grid.filled[i-Step]==block && grid.filled[i-1]==block)
                        Box(playfield,"Center",u-5,v-5,10,10,color,2);
                    var tile=Box(playfield,"Cell "+i,u+1,v+1,unit-2,unit-2,color,5);
                    bool first=block!=null && block.anchor==i;
                    bool condensed=unit<78;
                    bool split=first && block!=null && map.Multiplier(i,block.trait)>1;
                    if(block==null && map.weight[i]==2)
                        Label(tile,"×2",0,0,unit-2,unit-2,Mathf.Clamp((int)(unit*.40f),10,20),zone,true,TextAnchor.MiddleCenter);
                    if(block!=null && map.Multiplier(i,block.trait)>1)
                    {
                        MakeEffectBadge(tile,first);
                        SetEffectBadge(tile,i,block.trait,true);
                    }
                    if (first)
                        Label(tile,condensed?"★"+(block.grade+1):Stars(block.grade),1,0,unit-4,
                            split?unit*.46f:Mathf.Min(32,unit-2),Mathf.Clamp((int)(unit*.36f),10,17),
                            Deep,true,TextAnchor.MiddleCenter).verticalOverflow=VerticalWrapMode.Overflow;
                    Attach(tile,block,slot);
                }
                if(Editable)
                {
                    if(Modified)ShowSynergyTargets();
                    if (Modified && !removing) {
                        HideOrigin();
                        placedGhost=Ghost(playfield,target,preview!=null);
                    } else if(selected.owner>=0) MarkSelected();
                    if(exchange!=null)ConfirmExchange(p,w,h);
                    else
                    {
                        if(!Modified)ShowTargets();
                        ActionTray(p,w,h);
                    }
                }
                string status=hint ?? (selected==null && upgrades?"느낌표가 있는 블록을 길게 눌러 교체할 자리를 확인하세요":
                    selected==null && grid.Complete?"강화 선택을 눌러 한 구역의 효과를 높이세요":
                    selected==null?"블록과 빈 칸을 차례로 누르거나, 블록을 길게 눌러 끌어 보세요":
                    selected.locked?"잠금을 해제하면 옮길 수 있어요":
                    !Editable?Restriction(selected)+"  ·  다른 블록이나 판을 선택하세요":
                    Modified?"놓을 수 없어요. 빨간 블록을 옮기거나 회전하세요.":
                    selected.owner>=0?"바로 끌어 옮기세요. 목록에 놓으면 장착이 해제돼요":"원하는 칸을 누르거나 선택한 블록을 바로 끌어 놓으세요");
                if(Editable && !Modified && CanReplace(selected))status=GuideHint;
                else if(zoomed && !Modified && hint==null && (selected==null || Editable))status="밀어서 이동  ·  블록은 길게 눌러 배치";
                long change=0;
                if(preview!=null)status=PreviewIncome(out change);
                string synergy=Editable && !removing && preview!=null?PlacementSynergy(target,turn):"";
                if(synergy.Length>0)synergyLegend.text="배치 시   "+synergy;
                statusLabel=Label(p,status,12,h-42,w-24,36,preview==null?18:21,
                    (Modified && preview==null) || change<0?Theme.Coral:preview!=null?Mint:Sky,preview!=null,TextAnchor.MiddleCenter);
                DrawChanges(p,w,h);
            }

            void ChangeTurn()
            {
                if(!Editable || removing)return;
                int next=Rotate(turn);
                if(target!=NoSlot)
                    target+=FrameStart(selected,next)-FrameStart(selected,turn);
                turn=next;
                Sfx.Play("button",1.15f);
                Message();
            }
            void Tap(int i)
            {
                var b=grid.filled[i];
                if(UpgradeFits(grid,artist,selected,b,out int matchingTurn))
                {
                    turn=matchingTurn;
                    target=b.anchor;
                    removing=false;
                    Message();
                    return;
                }
                if (b!=null && (b!=selected || !Modified)) { Select(b);return; }
                if (!Editable) { Message(selected==null?"블록을 먼저 선택해 주세요":Restriction(selected));return; }
                removing=false; target=i;
                Message();
            }
            void Commit()
            {
                if (!Editable || preview==null || dragging || rank>artist.Rank) return;
                var before=grid;
                long oldPay=agency.Work(artist);
                bool recalled=removing,swapped=exchange!=null;
                if (recalled) {
                    if (!Recall(agency,selected)) { Message("블록의 잠금과 장착 상태를 확인하세요"); return; }
                    Sfx.Play("button",.74f);
                    equipped=false;
                }
                else {
                    bool applied=swapped?SwapUpgrade(State,artist,rank,selected,turn,target,exchange)
                        :Manual(State,artist,rank,selected,turn,target);
                    if(!applied){Message("위치를 다시 확인해 주세요");return;}
                    Sfx.Play(Stats(agency,artist).boards[rank].Complete?"unlock":"gauge",1f+.06f*selected.grade);
                }
                var after=Stats(agency,artist).boards[rank];
                if(after.Complete && (!before.Complete || after.minimum>before.minimum))
                {
                    completionStartedAt=Time.unscaledTime;
                    completionStartedBoard=rank;
                }
                Pick(null);
                RecordChanges(before,after,oldPay,agency.Work(artist));
                Message(swapped?"교체 완료   ·   기존 블록은 보관함으로 돌아갔어요":recalled?"보관함에 돌려놓았어요":after.Complete?"퍼즐 완성   ·   보상을 선택하세요":"배치를 확정했어요",true);
            }
        }
    }
}
