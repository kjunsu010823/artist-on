using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed class PuzzlePanel : MonoBehaviour
    {
        internal Action refresh;
        void Update() => refresh?.Invoke();
    }

    public static partial class Puzzles
    {
        public static void Show(RectTransform parent, Agency a, int artistId, Action save, Action back)
        {
            Init(a);
            var root = Ui.Fill(Ui.Node(parent, "Outsourcing puzzle"));
            var view = new Panel { root=root, agency=a, artist=Member(a,artistId), save=save, back=back };
            root.gameObject.AddComponent<PuzzlePanel>().refresh = view.Update;
            view.Draw();
        }

        sealed partial class Panel
        {
            public RectTransform root;
            public Agency agency;
            public Artist artist;
            public Action save, back;
            PuzzleState State => agency.puzzle;
            static readonly Color[] Ink = {Theme.Amber,Theme.Teal,Theme.Rnb,Theme.Ballad,Theme.Coral};
            RectTransform page;
            Vector2 bounds;
            int version, rank, tab, start, turn, target, oldRank;
            int confirm, checkVersion;
            PuzzleBlock selected;
            Grid grid;
            string hint;
            Text timer;
            int PerPage = 4;
            int Encore => artist.id*4 + rank;

            public void Update()
            {
                if (root.rect.size!=bounds || version!=State.revision || (artist!=null && artist.Rank!=oldRank))
                    Draw();
                if (timer != null && lastTimer != State.timer) { lastTimer = State.timer; timer.text = Timer(); }
            }

            string Timer()
            {
                int k = Stock(State), cap=Capacity(agency);
                if (k>cap) return "새 제안 1건 대기  ·  한 자리를 비워 주세요";
                if (Manager(agency)<0) return "매니저 영입 후 새 외주가 도착해요";
                int left = Math.Max(0,Interval(agency)-State.timer);
                return "공용 보관함  "+k+" / "+cap+"     다음 외주  "+(left/60)+":"+(left%60).ToString("00");
            }
            static RectTransform Box(Transform p,string name,float x,float y,float w,float h, Color color,int r=14)
            {
                var image=Ui.Shape(p,name,Shapes.Fill(r),color);
                return Ui.Place(image.rectTransform,x,y,w,h);
            }
            static Text TextAt(Transform p,string text,float x,float y,float w,float h,int size,Color c,
                bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
            {
                var label=Ui.Label(p,text,size,c,bold,align);
                Ui.Place(label.rectTransform,x,y,w,h);
                label.resizeTextForBestFit=true;
                label.resizeTextMinSize=Math.Min(13,size);
                label.resizeTextMaxSize=size;
                label.verticalOverflow=VerticalWrapMode.Truncate;
                return label;
            }
            static void Hit(RectTransform parent, Action action)
            {
                var img=parent.GetComponent<Image>(); img.raycastTarget=true;
                var btn=parent.gameObject.AddComponent<Button>();
                btn.targetGraphic=img;
                btn.onClick.AddListener(()=>action());
            }
            static void Btn(Transform parent,string label,float x,float y,float w,float h,Action action,
                bool active=false,bool enabled=true, bool primary=false)
            {
                var kind=!enabled ? ButtonKind.Blocked : primary ? ButtonKind.Primary :
                    active ? ButtonKind.Sound : ButtonKind.Secondary;
                var b=Ui.Button(parent,label,kind,label,click:()=>action(),width:w,height:h);
                Ui.Place((RectTransform)b.transform,x,y,w,h);
                b.GetComponent<Image>().raycastPadding=Vector4.zero;
                var text=b.GetComponentInChildren<Text>();
                text.fontSize=Mathf.Clamp(Mathf.FloorToInt((w-19)/Math.Max(1,label.Length)),13,21);
            }

            void Message(string text,bool write=false) {
                hint=text;
                confirm=0;
                if (write) save?.Invoke();
                Draw();
            }
            void Select(PuzzleBlock p) {
                selected=p; target=0; turn=p?.turn ?? 0; tab=0; confirm=0;
                if (p==null) { Message(null); return; }
                if (p.owner>=0) target=p.anchor;
                hint = p.locked ? "잠금을 풀면 이 블록을 편집할 수 있어요" :
                    p.grade>artist.Skill(p.session) ? Sessions[p.session]+" "+Skills[p.grade]+" 이상부터 배치할 수 있어요" :
                    "빈칸을 누른 뒤 배치를 확정하세요";
                Draw();
            }

            public void Draw()
            {
                if (page!=null) {
                    page.gameObject.SetActive(false);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(page.gameObject);
                    else UnityEngine.Object.DestroyImmediate(page.gameObject);
                }
                bounds=root.rect.size;
                version=State.revision;
                timer=null;
                page=Ui.Fill(Ui.Shape(root,"Puzzle page",Shapes.Fill(6),Theme.Bg).rectTransform);
                page.GetComponent<Image>().raycastTarget=true;
                if (bounds.x<100 || bounds.y<100) return;
                if (artist==null && agency.artists.Count>0) artist=agency.artists[0];
                float w=bounds.x, h=bounds.y;
                Btn(page,"돌아가기",16,9,118,56,()=>back?.Invoke());
                TextAt(page,"외주 퍼즐",152,6,175,59,31,Theme.Ink,true);
                if (artist==null) {
                    TextAt(page,"아티스트를 영입하면 첫 판이 열려요",24,120,w-48,72,26,Theme.Muted);
                    return;
                }
                oldRank=artist.Rank;
                rank=Math.Min(rank,oldRank);
                if (selected!=null && (!State.blocks.Contains(selected) || (selected.owner>=0 &&
                    (selected.owner!=artist.id || selected.board!=rank)))) { selected=null; target=0; confirm=0; }
                if (confirm!=0 && checkVersion!=version) {
                    confirm=0; hint="보관함이 바뀌었어요. 재료를 다시 확인해 주세요";
                }
                Btn(page,"‹",w-327,9,60,56,()=>Switch(-1),false,agency.artists.Count>1);
                TextAt(page,artist.name+"  "+Grades[oldRank],w-264,9,180,56,23,Theme.Ink,true,TextAnchor.MiddleCenter);
                Btn(page,"›",w-78,9,60,56,()=>Switch(1),false,agency.artists.Count>1);
                float top=79, gap=16, space=h-top-gap;
                bool wide=w>=h;
                float lw=wide ? (w-3*gap)*.52f : w-2*gap;
                float lh=wide ? space : (space-gap)*.54f;
                float rw=wide ? w-lw-3*gap : lw;
                float rh=wide ? space : space-lh-gap;
                var left=Box(page,"Board",gap,top,lw,lh,Theme.Surface,18);
                var right=Box(page,"Inventory",wide ? lw+2*gap : gap,wide ? top : top+lh+gap,rw,rh,Theme.Surface,18);
                grid=Stats(agency,artist).boards[rank];
                Board(left,lw,lh);
                Inspector(right,rw,rh);
            }
            void Switch(int d) {
                int count=agency.artists.Count;
                artist=agency.artists[(agency.artists.IndexOf(artist)+count+d)%count];
                rank=Math.Min(rank,artist.Rank);
                Select(null);
            }

            void Board(RectTransform p,float w,float h)
            {
                float q=(w-34)/4;
                for(int i=0;i<4;i++){
                    int r=i;
                    Btn(p,Grades[i]+"  "+(i<=artist.Rank?"퍼즐":"잠김"),8+i*(q+6),9,q,48,
                        ()=>{rank=r;Select(null);},rank==r,r<=artist.Rank);
                }
                var map=grid.map;
                TextAt(p,map.name+"    "+grid.occupied+" / "+map.cells.Length,17,60,w*.60f,41,24,Theme.Ink,true);
                TextAt(p,grid.Complete ? Grades[grid.minimum]+" 완성  +"+(grid.multiplier*100).ToString("0")+"%" :
                    "빈칸 "+(map.cells.Length-grid.occupied)+"개",w*.57f,60,w*.43f-16,41,21,Theme.Amber,true,TextAnchor.MiddleRight);
                float size=Mathf.Min((w-32)/map.w,(h-186)/map.h);
                float x0=(w-size*map.w)*.5f, y0=103+(h-186-size*map.h)*.5f;
                bool edit=selected!=null && !selected.locked && artist.Skill(selected.session)>=selected.grade;
                var preview = edit && selected.owner>=0 ? new Grid(State,artist,rank,selected) : grid;
                bool valid=edit && target!=0 && preview.Fits(selected,turn,target);
                foreach(int i in map.cells){
                    int u=(i-Origin)%Step,v=(i-Origin)/Step, index=i;
                    var b=grid.filled[i];
                    var zone=Ink[map.zone[i]];
                    bool ghost=edit && target>0 && Array.IndexOf(Shape(selected,turn),i-target)>=0;
                    Color bg=b==null ? Color.Lerp(Theme.Track,zone,.20f) : Ink[b.trait];
                    if (ghost) bg=valid ? Color.Lerp(Ink[selected.trait],Theme.Ink,.35f) : Theme.Coral;
                    else if (b!=null && b==selected) bg=Color.Lerp(bg,Theme.Track,.35f);
                    var cell=Box(p,"Cell "+u+" "+v,x0+u*size+1,y0+v*size+1,size-2,size-2,bg,5);
                    Hit(cell,()=>Tap(index));
                    bool star=map.weight[i]==2;
                    string glyph=b==null ? (edit&&preview.Fits(selected,turn,i) ? "+" : "") :
                        b.anchor==i ? Grades[b.grade] : "";
                    if (ghost) glyph=valid ? (i==target?Grades[selected.grade]:"") : "×";
                    if (star) glyph+="★";
                    if(glyph.Length>0) TextAt(cell,glyph,0,0,size-2,size-2,Mathf.Min(23,(int)(size*.54f)),
                        b==null&&!ghost?zone:Theme.AmberInk,true,TextAnchor.MiddleCenter);
                    if (b!=null || ghost)
                    {
                        Box(cell,"Zone",3,size-7,size-8,3,zone,1);
                        if (b==selected || ghost)
                            Ui.Fill(Ui.Shape(cell,"Selection",Shapes.Ring(5,2),Theme.Ink).rectTransform);
                    }
                }

                for(int j=0;j<4;j++) {
                    int z=j;
                    bool chosen=State.encore[Encore]==j;
                    var bg=Color.Lerp(Theme.Track,Ink[j],chosen&&grid.Complete?.28f:.12f);
                    var chip=Box(p,Effects[j],8+j*(q+6),h-72,q,62,bg,9);
                    TextAt(chip,(chosen&&grid.Complete?"★ ":"")+Effects[j],1,2,q-2,26,18,Ink[j],true,TextAnchor.MiddleCenter);
                    TextAt(chip,(j==2?"−":"+")+(grid.bonus[j]*100).ToString("0.##")+"%",0,27,q,31,21,Theme.Ink,true,TextAnchor.MiddleCenter);
                    Hit(chip,()=>{
                        if(!grid.Complete){Message("판을 완성하면 한 구역을 앙코르로 강화할 수 있어요");return;}
                        State.encore[Encore]=z;State.revision++;
                        Message(Effects[z]+" 앙코르 적용",true);
                    });
                }
            }

            void Tap(int i) {
                if(grid.filled[i]!=null && (selected==null || selected!=grid.filled[i])) {
                    Select(grid.filled[i]);return;
                }
                if(selected==null){Message("보관함에서 배치할 블록을 먼저 선택하세요");return;}
                if(selected.locked){Message("잠금을 먼저 풀어 주세요");return;}
                if(target==i){Commit();return;}
                target=i;confirm=0;
                Message("같은 칸을 한 번 더 누르면 배치돼요");
            }

            void Commit() {
                if (selected==null || target==0) { Message("도형의 첫 칸을 놓을 위치를 선택하세요");return; }
                if (artist.Skill(selected.session)<selected.grade){
                    Message(Sessions[selected.session]+" "+Skills[selected.grade]+" 이상이 필요해요"); return; }
                if (!Manual(State,artist,rank,selected,turn,target)){
                    Message("판 밖으로 나가거나 다른 블록과 겹쳐요");return;
                }
                selected=null; target=0;
                Message(Stats(agency,artist).boards[rank].Complete?"완성! 아래 구역을 눌러 앙코르를 선택하세요":"배치했어요",true);
            }

            // Remaining page contents are in the inventory view.
        }
    }
}
