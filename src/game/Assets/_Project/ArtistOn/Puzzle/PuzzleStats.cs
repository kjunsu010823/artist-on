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
            RectTransform changes;
            float changesUntil;
            const float ChangeDuration=3.4f;
            readonly Text[] totals=new Text[7];
            bool settled;
            readonly System.Collections.Generic.List<(string label,double first,double last,string suffix,string delta)> diff=new();

            double Union(Grid g,int i) => 100*(g.bonus[i]-(i==Reward?g.completion:0));
            string PreviewIncome(out long change)
            {
                var boards=Stats(agency,artist).boards;
                double pay=0, bonus=0;
                for(int i=0;i<=artist.Rank;i++)
                {
                    var b=i==rank?preview:boards[i];
                    pay+=b.pay;
                    bonus+=b.bonus[0];
                }
                long current=agency.Work(artist), next=agency.WorkRate(pay>0?pay+500:0,bonus);
                change=next-current;
                return (removing?"회수 후":exchange.Count>0?"교체 후":"배치 후")+" 분당 보수   "+current.ToString("N0")+" → "+
                    next.ToString("N0")+"원   ("+(next-current).ToString("+#,0;-#,0;변동 없음")+")";
            }

            void ClearChanges()
            {
                if(changes)changes.gameObject.SetActive(false);
                if(boardIdleControls!=null)boardIdleControls.gameObject.SetActive(true);
                diff.Clear();
                changesUntil=0;
            }

            void RecordChanges(Grid before,Grid after,long oldPay,long newPay)
            {
                diff.Clear();
                void Add(string label,double first,double last,string suffix,string unit)
                {
                    double d=last-first;
                    if(Math.Abs(d)<.005)return;
                    diff.Add((label,first,last,suffix,Math.Abs(d).ToString("#,0.##")+unit));
                }
                Add("외주 / 분",oldPay,newPay,"원","원");
                for(int i=0;i<4;i++)Add(i==2?"훈련비 절감":Effects[i],Union(before,i),Union(after,i),"%","%p");
                Add("운",100*before.bonus[4],100*after.bonus[4],"","");
                Add("완성 보너스",100*before.completion,100*after.completion,"%p","%p");
                changesUntil=Time.unscaledTime+ChangeDuration;
                settled=false;
            }

            void DrawChanges(RectTransform board,float w,float h)
            {
                if(diff.Count==0 || Time.unscaledTime>=changesUntil)return;
                float width=Mathf.Min(500,w-24);
                const float step=41;
                float height=step*diff.Count+12;
                changes=Box(board,"Confirmed changes",(w-width)/2,h-height-47,width,height,Theme.Hex(0x081929,.96f),16);
                Edge(changes,Line,16);
                if(boardIdleControls!=null)boardIdleControls.gameObject.SetActive(false);
                for(int i=0;i<diff.Count;i++)
                {
                    var row=diff[i];
                    float y=6+i*step;
                    bool positive=row.last>row.first;
                    var color=positive?Mint:Theme.Coral;
                    Label(changes,row.label,14,y,width*.31f,step,19,Theme.Ink,true);
                    totals[i]=Label(changes,row.last.ToString("#,0.##")+row.suffix,
                        width*.32f,y,width*.32f,step,19,Theme.Ink,true,TextAnchor.MiddleRight);
                    totals[i].name="Confirmed total "+i;
                    Label(changes,(positive?"▲  +":"▼  −")+row.delta,width*.65f,y,width*.35f-15,step,19,color,true,TextAnchor.MiddleRight);
                }
                if(Application.isPlaying)AnimateStats();
            }

            void AnimateStats()=>AnimateStats(Time.unscaledTime);

            internal void AnimateStats(float now)
            {
                if(!changes || !changes.gameObject.activeSelf)return;
                float remaining=changesUntil-now;
                if(remaining<=0){ClearChanges();return;}
                if(settled)return;
                float t=Mathf.Clamp01((ChangeDuration-remaining)/.28f);
                for(int i=0;i<diff.Count;i++)
                {
                    var row=diff[i];
                    double value=row.last+(row.first-row.last)*(1-t)*(1-t);
                    totals[i].text=value.ToString(row.suffix=="원"?"#,0":"#,0.##")+row.suffix;
                }
                settled=t>=1;
            }

            void Readout(RectTransform rail,float w,float h)
            {
                // 왼쪽 영역에는 확정된 현재 퍼즐만 집계한다. 총 보수는 별도로 계산하며 배치 전 미리보기를 유지한다.
                int statCount=rank==3?6:5;
                float line=Mathf.Clamp((h-388)/statCount,work!=null?28:36,51);
                float buttons=134+statCount*line;
                var p=Ui.Place(Ui.Node(rail,"Stats"),0,0,w,buttons);
                var color=BoardColor(rank);
                Label(p,Grades[rank]+"   "+grid.map.name,14,8,w-28,39,23,color,true);
                int total=grid.map.cells.Length;
                Label(p,grid.occupied+" / "+total+"칸",14,45,w-28,33,20,Theme.Ink,true);
                var meter=Ui.Place(Ui.Bar(p,0,color,8),14,81,w-28,8);
                ((RectTransform)meter.GetChild(0)).anchorMax=new Vector2((float)grid.occupied/total,1);
                Label(p,"이 판의 효과",14,98,w-28,32,19,Theme.Muted,true);
                for(int i=0;i<statCount;i++)
                {
                    float y=130+i*line;
                    string name=i==0?"기본액":i==3?"훈련비 절감":Effects[i-1];
                    double value=i==0?grid.pay:grid.bonus[i-1]*100;
                    string amount=value==0?"–":"+"+value.ToString("#,0.##")+(i==0?"원":i==5?"":"%");
                    var tint=i==0?Theme.Ink:StatInk(i-1);
                    Box(p,"Key",14,y+(line-14)/2,6,14,tint,3);
                    Label(p,name,27,y,96,line,18,Theme.Ink);
                    float split=i==0?89:123;
                    Label(p,amount,split,y,w-split-14,line,19,value==0?Theme.Muted:tint,true,TextAnchor.MiddleRight);
                }
                float half=(w-30)/2;
                Btn(rail,"효과 보기  ›",10,buttons,half,48,()=>{dialog=Dialog.Effects;Draw();});
                Btn(rail,zoomed?"전체 보기":"판 확대",20+half,buttons,half,48,ToggleBoardZoom,zoomed);
                if(grid.Complete)Btn(rail,"강화 선택",10,buttons+56,w-20,48,()=>{dialog=Dialog.Encore;Draw();},false,true,true);
                if(selected!=null || work==null)return;
                long rate=agency.Work(artist);
                bool active=artist.Room==1 && lastAvailable && rate>0;
                bool ready=rate>0 && lastAvailable && !active;
                var bar=Box(rail,"Work rate",10,h-144,w-20,134,Card,14);
                Label(bar,active?"외주 중":"예상 보수",9,3,74,35,18,Theme.Ink,true);
                Label(bar,rate.ToString("N0")+"원/분",84,3,w-113,35,19,Mint,true,TextAnchor.MiddleRight);
                Label(bar,ready && netChange!=null?netChange(artist):"전체 퍼즐 합산",8,35,w-36,35,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                string verb=active?"돌아가기":rate<=0?"먼저 블록 배치":!lastAvailable?"체력 1 필요":founding?"첫 외주 시작":artist.name+" 외주 시작";
                Btn(bar,verb,7,73,w-34,54,active?back:work,false,active||ready,ready);
            }

            bool OnThisBoard(PuzzleBlock b) => b.owner==artist.id && b.board==rank;

            void RecallPrompt(RectTransform parent,float width,float height)
            {
                float w=Mathf.Min(width-36,626),h=374;
                var p=Box(parent,"Recall review",(width-w)/2,(height-h)/2,w,h,Deep,20);
                Edge(p,Line,20);
                int count=0, locked=0;
                foreach(var b in State.blocks)
                {
                    if(!OnThisBoard(b))continue;
                    if(b.locked)locked++;else count++;
                }
                int stock=Stock(State),cap=Capacity(agency);
                Label(p,grid.map.name+"  ·  모두 해제",26,14,w-52,48,25,Theme.Ink,true);
                Label(p,"이 판의 블록 "+count+"개를 보관함으로 옮길까요?",26,70,w-52,43,23,Theme.Ink,true);
                Label(p,locked>0?"잠긴 블록 "+locked+"개는 이 판에 남아요.":"다른 퍼즐판의 블록은 그대로 유지돼요.",
                    26,111,w-52,34,18,Sky);
                var summary=Box(p,"Stock after recall",24,158,w-48,92,Card,12);
                Label(summary,"공용 보관함",16,6,161,38,19,Theme.Ink,true);
                Label(summary,stock+"  →  "+(stock+count)+" / "+cap+"개",180,6,w-244,38,22,stock+count>=cap?Gold:Mint,true,TextAnchor.MiddleRight);
                Label(summary,stock+count>=cap?"빈자리가 생길 때까지 새 외주 수급이 멈춰요.":"회수한 블록을 다시 배치할 수 있어요.",16,45,w-80,34,18,Theme.Ink);
                Label(p,"회수한 블록은 자동 조합에서 보호돼요.",24,255,w-48,36,18,Sky);
                float half=(w-58)/2;
                Btn(p,"취소",24,297,half,56,()=>{dialog=Dialog.None;Draw();});
                Btn(p,"해제 확정",34+half,297,half,56,RecallBoard,false,count>0,true);
            }

            void RecallBoard()
            {
                if(dialog!=Dialog.RecallAll || rank>artist.Rank)return;
                var before=grid;
                long oldPay=agency.Work(artist);
                int count=0;
                foreach(var b in State.blocks)
                    if(OnThisBoard(b) && !b.locked && Recall(agency,b))count++;
                dialog=Dialog.None;
                if(count==0){Message("해제할 블록이 없어요");return;}
                equipped=false;
                inventoryScroll=null;
                Pick(null);
                var after=Stats(agency,artist).boards[rank];
                RecordChanges(before,after,oldPay,agency.Work(artist));
                MusicTycoon.Features.Playback.Sfx.Play("button",.74f);
                Message("블록 "+count+"개를 회수했어요. 자동 조합에서 보호돼요.",true);
            }

            int previewGrade;
            void CompletionInfo(RectTransform parent,float width,float height)
            {
                float w=Mathf.Min(width-36,824),h=638;
                var p=Box(parent,"Board completion stats",(width-w)/2,(height-h)/2,w,h,Deep,22);
                Edge(p,Line,22,2);
                Label(p,"퍼즐 완성 보너스",24,12,w-162,52,27,Theme.Ink,true);
                Btn(p,"닫기",w-115,13,94,48,()=>{dialog=Dialog.None;Draw();});
                var stats=Box(p,"Base stats",20,76,w-40,164,Card,14);
                Label(stats,Grades[rank]+"판  "+grid.map.name+"  ·  기본 효과",16,6,w-310,42,20,BoardColor(rank),true);
                Label(stats,grid.occupied+" / "+grid.map.cells.Length+"칸",w-270,6,212,42,19,Mint,true,TextAnchor.MiddleRight);
                Box(stats,"Rule",16,50,w-72,1,Line,1);
                float col=(w-72)/3;
                for(int i=0;i<(rank==3?6:5);i++)
                {
                    float x=16+(i%3)*col,y=57+(i/3)*48;
                    string name=i==0?"분당 보수":i==3?"훈련비 절감":Effects[i-1];
                    string amount=i==0?grid.pay.ToString("#,0.##")+"원":Union(grid,i-1).ToString("0.##")+(i==5?"":"%");
                    Box(stats,"Key",x,y+15,6,14,i==0?Color.white:StatInk(i-1),3);
                    Label(stats,name,x+12,y,col*.51f-12,44,17,Theme.Ink);
                    Label(stats,amount,x+col*.51f,y,col*.49f-14,44,19,Theme.Ink,true,TextAnchor.MiddleRight);
                }

                float left=(w-56)*.46f,right=w-56-left;
                Label(p,"최저 성급",23,250,left,41,20,Sky,true);
                for(int i=0;i<4;i++)
                {
                    int g=i;
                    bool active=grid.Complete && grid.minimum==g;
                    bool chosen=previewGrade==g;
                    var tint=Radiance[g];
                    var row=Box(p,"Tier "+(g+1),20,299+66*g,left,58,chosen?Theme.Hex(0x204654):Card,12);
                    if(chosen || active)Edge(row,tint,12,chosen?2.5f:1.5f);
                    Label(row,Stars(g),14,0,left*.39f,58,22,tint,true);
                    string tier="+"+Grid.CompletionRate(g).ToString("0%");
                    Label(row,tier,left*.44f,0,left*.27f,rank==3?30:58,20,tint,true,TextAnchor.MiddleCenter);
                    if(rank==3)Label(row,"운 +"+Grid.CompletionLuck(rank,g),left*.40f,29,left*.35f,27,17,Gold,true,TextAnchor.MiddleCenter);
                    if(active)Label(row,"적용 중",left*.73f,0,left*.27f-10,58,16,Mint,true,TextAnchor.MiddleRight);
                    BagClick(row,()=>{previewGrade=g;Draw();});
                }
                var effect=Box(p,"Tier effect",36+left,299,right,256,Theme.Hex(0x102F40),14);
                bool applied=grid.Complete && previewGrade==grid.minimum;
                Label(p,applied?"현재 적용 효과":"완성 효과 미리보기",39+left,250,right,41,20,Sky,true);
                double raw=Union(grid,Reward), rate=Grid.CompletionRate(previewGrade);
                string stat=Reward==2?"훈련비 절감":Effects[Reward];
                void LineValue(string label,string value,float y,Color tint)
                {
                    Label(effect,label,18,y,right*.51f-18,46,19,Theme.Ink);
                    Label(effect,value,right*.51f,y,right*.49f-18,46,21,tint,true,TextAnchor.MiddleRight);
                }
                Edge(effect,Radiance[previewGrade],14,2);
                Label(effect,stat+"  ·  "+Stars(previewGrade),18,8,right-36,48,22,Radiance[previewGrade],true);
                LineValue("기본 효과",raw.ToString("0.##")+"%",63,Theme.Ink);
                LineValue("추가 효과","+"+(raw*rate).ToString("0.##")+"%p",110,Mint);
                Box(effect,"Rule",18,168,right-36,1,Line,1);
                LineValue("강화 후",(raw*(1+rate)).ToString("0.##")+"%",184,Gold);
                string progress=grid.Complete?"모든 칸 완성  ·  왼쪽 성급은 강화 효과를 미리 볼 수 있어요.":
                    "완성까지 "+(grid.map.cells.Length-grid.occupied)+"칸  ·  최저 성급 기준으로 보너스를 받아요.";
                Label(p,progress,20,566,w-40,30,18,Theme.Ink,true,TextAnchor.MiddleCenter);
                Label(p,rank==3?"S판이 완성되면 최저 성급만큼 운을 자동 획득해요.":"미리보기는 실제 강화 선택에 영향을 주지 않아요.",20,596,w-40,29,17,Theme.Muted,false,TextAnchor.MiddleCenter);
            }

        }
    }
}
