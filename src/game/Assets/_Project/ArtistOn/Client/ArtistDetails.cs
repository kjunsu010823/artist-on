using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly int[] SessionSteps={0,120,13162,51562};
        static readonly string[] SessionIcons={"mic","piano","strings","drum","synth","bass"};
        static readonly string[] Jobs={"대기","외주","연습","정기 녹음","휴식"};

        void People()
        {
            var x=a.Find(artist)??a.artists[0];
            focus=x.Room;
            bool side=w>=980;
            float width=side?Mathf.Clamp(w*.48f,578,730):w;
            float height=side?h:Mathf.Clamp(h*.64f,Math.Min(640,h-139),885);
            Ui.Place(scene,0,0,side?w-width:w,side?h:h-height);
            world.Focus(focus,false);
            world.Refresh();
            var sheet=Plate(view,"Artist details",w-width,h-height,width,height,Theme.Hex(0x151B2B),0);
            var peek=Ui.Place(Ui.Node(view,"Dismiss detail"),0,0,side?w-width:w,side?h:h-height);
            Ui.Touch(peek,()=>{focus=-1;Go(Page.Home);});
            var close=Btn(sheet,"",width-82,10,64,64,()=>{focus=-1;Go(Page.Home);});
            Ui.Icon(close.transform,"close",28,Theme.Ink,18,18);
            Txt(sheet,x.name,31,Theme.Ink,22,7,154,53,true);
            Txt(sheet,Grades[x.Rank]+" 랭크   ·   잠재 "+Grades[x.potential]+"   ·   특성 ?",20,Lilac,180,11,width-270,45,true);
            string action=x.rest>0?"회복 중 "+Math.Ceiling(.5*x.rest)+"분":Jobs[x.job];
            Txt(sheet,$"{action}    체력 {x.energy}/120",19,Mint,23,60,width*.48f,35,true);
            Txt(sheet,"종합 "+x.Score.ToString("N0")+"   ·   "+Rooms[x.Room],19,Theme.Muted,width*.51f,60,width*.49f-86,35,false,true);
            Ui.Place(Ui.Bar(sheet,x.energy/120f,Mint,8),22,102,width-44,8);
            float row=Math.Min(88,(height-354)/6);
            for(int i=0;i<6;i++)
            {
                int s=i,skill=x.Skill(i),cap=x.Cap(i);
                bool selected=x.session==s,limit=x.xp[i]>=cap;
                int start=SessionSteps[skill],end=skill==3?cap:Math.Min(SessionSteps[skill+1],cap);
                var t=Btn(sheet,"",18,125+i*row,width-36,row-5,()=>{
                    x.session=s;
                    Done();
                },selected?2:0).transform;
                Color tint=selected?Mint:Theme.Ink;
                Ui.Icon(t,SessionIcons[i],26,tint,13,(row-31)/2);
                Txt(t,(x.Main==i?"★ ":"")+Sessions[i],20,tint,46,0,116,row-5,true);
                Txt(t,"Lv."+(skill+1)+" "+Skills[skill],19,tint,163,0,109,row-5,true);
                float len=width-332;
                string xp=limit?"MAX  ·  "+cap.ToString("N0"):((int)x.xp[i]).ToString("N0")+" / "+end.ToString("N0")+" EXP";
                Txt(t,xp,18,selected?Mint:Theme.Muted,276,0,len,row*.63f,true,true);
                float fraction=limit?1:Mathf.InverseLerp(start,end,(float)x.xp[i]);
                Ui.Place(Ui.Bar(t,fraction,selected?Mint:Lilac,8),276,row*.66f,len,8);
            }
            float y=128+row*6;
            Txt(sheet,$"{Sessions[x.session]} 연습    +{a.LessonXp(x):0.##} EXP    ·    {Cash(a.LessonCost(x))}원 / 30초",19,Theme.Ink,22,y,width-44,38,true);
            Btn(sheet,x.follow?"만렙 시 세션 전환":"선택 세션만 연습",20,y+44,width*.36f-22,59,()=>{x.follow=!x.follow;Done();},x.follow?2:0);
            Btn(sheet,!a.Intensive?"집중 훈련 잠김":x.intensive?"집중 2배":"일반 1배",width*.36f+5,y+44,width*.26f-10,59,
                !a.Intensive?null:()=>{x.intensive=!x.intensive;Done();},x.intensive?1:0);
            Btn(sheet,"퍼즐  +"+Cash(a.Work(x))+"/분",width*.62f+3,y+44,width*.38f-22,59,()=>{
                if(a.rooms[1]==0){Construction(1);return;}
                artist=x.id;Go(Page.Puzzle);
            },3);
            Txt(sheet,x.rest>0?"회복 후 돌아갈 업무를 선택하세요.":"업무 배정    ·    세션을 선택한 뒤 연습을 누르세요.",18,Theme.Muted,22,y+106,width-46,43);
            for(int i=0;i<5;i++)
            {
                int job=i;
                Btn(sheet,Jobs[i],18+i*(width-30)/5,y+150,(width-30)/5-6,61,()=>{
                    if(job>0 && a.rooms[job]==0){Construction(job);return;}
                    if(job==1 && a.Work(x)<=0){artist=x.id;Go(Page.Puzzle);Notify("퍼즐에 외주 조각을 먼저 배치하세요.");return;}
                    if(!a.Assign(x,job)){Notify(job==4?"이미 회복했거나 쉬고 있어요.":"연습 가능한 세션을 확인하세요.");return;}
                    focus=x.Room;
                    Done(x.name+"   ·   "+Jobs[job]+" 배정 완료",Page.Home);
                },x.job==job?1:0);
            }
        }

        void PuzzleRoster()
        {
            Header("외주 퍼즐");
            Txt(view,"해금된 퍼즐의 전체 칸을 기준으로 계산해요.",20,Theme.Muted,25,87,w-50,46);
            int cols=Wide?4:2,rows=4/cols;
            float cw=(w-30)/cols,ch=(h-158)/rows;
            for(int i=0;i<4;i++)
            {
                var x=a.Find(i);
                float sx=20+i%cols*cw,sy=140+i/cols*ch;
                var tile=Ui.Place(Ui.Card(view,"Puzzle "+Names[i]),sx,sy,cw-11,ch-13);
                if(x==null)
                {
                    Ui.Icon(tile,"lock",46,Theme.Muted,(cw-57)/2,ch/2-73);
                    Txt(tile,Names[i]+"   ·   미영입",22,Theme.Muted,4,ch/2-21,cw-19,47,true,true);
                    Btn(tile,"영입하기",14,ch-97,cw-39,64,()=>Go(Page.Scout));
                    continue;
                }
                Ui.Touch(tile,()=>{artist=x.id;Go(Page.Puzzle);});
                Portraits.Draw(Ui.Place(Ui.Node(tile,"Portrait"),10,10,cw-31,ch-185),x.name);
                var (filled,cells)=Puzzles.Progress(a,x);
                float ratio=cells>0?(float)filled/cells:0;
                Txt(tile,x.name+"   "+Grades[x.Rank],25,Theme.Ink,9,ch-172,cw-29,50,true,true);
                Txt(tile,filled+" / "+cells+"칸",19,Theme.Muted,14,ch-122,cw-39,37,false,true);
                Ui.Place(Ui.Bar(tile,ratio,ratio>=1?Theme.Amber:Mint,10),19,ch-79,cw-49,10);
                Txt(tile,"완성도  "+(ratio*100).ToString("0.#")+"%",22,Mint,8,ch-67,cw-27,46,true,true);
            }
        }
    }
}
