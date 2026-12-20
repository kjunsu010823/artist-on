using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly int[] SessionSteps={0,120,13162,51562};
        static readonly string[] SessionIcons={"mic","piano","strings","drum","synth","bass"};
        static readonly string[] Jobs={"대기","외주","연습","정기 녹음","휴식"};

        static readonly ProfilerMarker BuildSheet=new("ArtistOn.Details.Build");
        static readonly ProfilerMarker BindSheet=new("ArtistOn.Details.Bind");
        sealed class SessionLine
        {
            internal Image face, icon, fill;
            internal Text title, level, xp;
        }
        // One retained sheet for all artists. Callbacks read the current binding,
        // never a character from when the sheet was first constructed.
        sealed class MemberSheet
        {
            internal RectTransform root;
            internal Vector2 screen;
            internal Artist member;
            internal Text name, grade, energy, score, lesson, tip;
            internal RectTransform stamina;
            internal readonly SessionLine[] lines=new SessionLine[6];
            internal readonly Button[] jobs=new Button[5];
            internal Button follow, intensive, puzzle;
        }
        MemberSheet details;
        int warmStage;

        void DetailLayout(out float width,out float height,out Vector2 cameraArea)
        {
            bool side=w>=980;
            width=side?Mathf.Clamp(w*.48f,578,730):w;
            height=side?h:Mathf.Clamp(h*.64f,Math.Min(640,h-139),885);
            cameraArea=side?new Vector2(w-width,h):new Vector2(w,h-height);
        }

        void WarmArtistDetails(bool immediate=false)
        {
            if(!immediate && (warmStage>=2 || Time.unscaledTime-touched<.45f || Input.touchCount!=0))return;
            DetailLayout(out float width,out float height,out var cameraArea);
            if(warmStage==0 || immediate)
            {
                world.WarmDetailSurface(cameraArea.x/cameraArea.y);
                warmStage=1;
                if(!immediate)return;
            }
            EnsureMemberSheet(width,height,cameraArea);
            warmStage=2;
        }

        void DetachArtistDetails()
        {
            warmStage=0;
            if(details==null || !details.root)return;
            details.root.gameObject.SetActive(false);
            details.member=null;
        }

        void People()
        {
            var x=a.Find(artist)??a.artists[0];
            focus=x.Room;
            DetailLayout(out float width,out float height,out var cameraArea);
            Ui.Place(scene,0,0,cameraArea.x,cameraArea.y);
            world.Focus(focus,false);
            EnsureMemberSheet(width,height,cameraArea);
            details.member=x;
            BindMember();
            details.root.gameObject.SetActive(true);
        }

        void EnsureMemberSheet(float width,float height,Vector2 cameraArea)
        {
            var size=new Vector2(w,h);
            if(details!=null && details.root && details.screen==size)return;
            using var marker=BuildSheet.Auto();
            if(details!=null && details.root)
            {
                details.root.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(details.root.gameObject);
                else DestroyImmediate(details.root.gameObject);
            }
            var d=details=new MemberSheet{root=Ui.Fill(Ui.Node(safe,"Member sheet")),screen=size};
            d.root.gameObject.SetActive(false);
            var sheet=Plate(d.root,"Artist details",w-width,h-height,width,height,Theme.Hex(0x151B2B),0);
            var peek=Ui.Place(Ui.Node(d.root,"Dismiss detail"),0,0,cameraArea.x,cameraArea.y);
            void Close(){focus=-1;Go(Page.Home);}
            Ui.Touch(peek,Close);
            var close=Btn(sheet,"",width-82,10,64,64,Close);
            Ui.Icon(close.transform,"close",28,Theme.Ink,18,18);
            d.name=Txt(sheet,"",31,Theme.Ink,22,7,154,53,true);
            d.grade=Txt(sheet,"",20,Lilac,180,11,width-270,45,true);
            d.energy=Txt(sheet,"",19,Mint,23,60,width*.48f,35,true);
            d.score=Txt(sheet,"",19,Theme.Muted,width*.51f,60,width*.49f-86,35,false,true);
            d.stamina=(RectTransform)Ui.Place(Ui.Bar(sheet,1,Mint,8),22,102,width-44,8).GetChild(0);
            float row=Math.Min(88,(height-354)/6);
            for(int i=0;i<6;i++)
            {
                int s=i;
                var button=Btn(sheet,"",18,125+i*row,width-36,row-5,()=>{
                    d.member.session=s;
                    ChangeSession();
                });
                var t=button.transform;
                float len=width-332;
                var track=Ui.Place(Ui.Bar(t,1,Lilac,8),276,row*.66f,len,8);
                d.lines[i]=new SessionLine{
                    face=button.image, icon=Ui.Icon(t,SessionIcons[i],26,Mint,13,(row-31)/2),
                    title=Txt(t,"",20,Mint,46,0,116,row-5,true),
                    level=Txt(t,"",19,Mint,163,0,109,row-5,true),
                    xp=Txt(t,"",18,Mint,276,0,len,row*.63f,true,true),
                    fill=track.GetChild(0).GetComponent<Image>()
                };
            }
            float y=128+row*6;
            d.lesson=Txt(sheet,"",19,Theme.Ink,22,y,width-44,38,true);
            d.follow=Btn(sheet,"",20,y+44,width*.36f-22,59,()=>{d.member.follow=!d.member.follow;ChangeSession();});
            d.intensive=Btn(sheet,"",width*.36f+5,y+44,width*.26f-10,59,()=>{
                if(!a.Intensive)return;
                d.member.intensive=!d.member.intensive;
                ChangeSession();
            });
            d.puzzle=Btn(sheet,"",width*.62f+3,y+44,width*.38f-22,59,()=>{
                if(a.rooms[1]==0){Construction(1);return;}
                artist=d.member.id;Go(Page.Puzzle);
            },3);
            d.tip=Txt(sheet,"",18,Theme.Muted,22,y+106,width-46,43);
            for(int i=0;i<5;i++)
            {
                int job=i;
                d.jobs[i]=Btn(sheet,Jobs[i],18+i*(width-30)/5,y+150,(width-30)/5-6,61,()=>{
                    var x=d.member;
                    if(job>0 && a.rooms[job]==0){Construction(job);return;}
                    if(job==x.Room)return;
                    if(job==1 && a.Work(x)<=0){artist=x.id;Go(Page.Puzzle);Notify("퍼즐에 외주 조각을 먼저 배치하세요.");return;}
                    WithRecordingWarning(x,job,()=>{
                        double before=a.Income().Net;
                        if(!a.Assign(x,job)){Notify(job==4?"이미 회복했거나 쉬고 있어요.":"연습 가능한 세션을 확인하세요.");return;}
                        focus=x.Room;
                        bool saved=TrySave();
                        world.Refresh();
                        Go(Page.Home);
                        if(saved)TransferNotice(x,before);
                        else Notify("저장에 실패했어요. 기기의 여유 공간을 확인해 주세요.",8);
                    });
                });
            }
        }

        void ChangeSession()
        {
            Save();
            BindMember();
        }

        static void SetOption(Button button,string label,bool selected,bool mint=false)
        {
            button.image.color=!button.interactable?Theme.Track:selected?mint?Theme.Hex(0x21403E):Theme.Amber:Theme.Raised;
            var caption=button.GetComponentInChildren<Text>(true);
            caption.color=!button.interactable?Theme.Disabled:selected?mint?Mint:Theme.AmberInk:Theme.Ink;
            caption.text=label;
        }

        void BindStamina(MemberSheet d)
        {
            var x=d.member;
            int energy=a.CurrentEnergy(x);
            string action=x.rest>0?"회복 "+RemainingTime(a.RestSecondsLeft(x)):Jobs[x.job];
            d.energy.text=$"{action}    체력 {energy}/120";
            d.stamina.anchorMax=new Vector2(energy/120f,1);
        }

        void BindMember()
        {
            using var marker=BindSheet.Auto();
            var d=details;
            var x=d.member;
            d.name.text=x.name;
            d.grade.text=Grades[x.Rank]+" 랭크   ·   잠재 "+Grades[x.potential];
            BindStamina(d);
            d.score.text="종합 "+x.Score.ToString("N0")+"   ·   "+Rooms[x.Room];
            for(int i=0;i<6;i++)
            {
                var line=d.lines[i];
                int skill=x.Skill(i),cap=x.Cap(i);
                bool selected=x.session==i,limit=x.xp[i]>=cap;
                int start=SessionSteps[skill],end=skill==3?cap:Math.Min(SessionSteps[skill+1],cap);
                line.face.color=selected?Theme.Hex(0x21403E):Theme.Raised;
                line.icon.color=line.title.color=line.level.color=selected?Mint:Theme.Ink;
                line.title.text=(x.Main==i?"★ ":"")+Sessions[i];
                line.level.text="Lv."+(skill+1)+" "+Skills[skill];
                line.xp.text=limit?"MAX  ·  "+cap.ToString("N0"):((int)x.xp[i]).ToString("N0")+" / "+end.ToString("N0")+" EXP";
                line.xp.color=selected?Mint:Theme.Muted;
                line.fill.color=selected?Mint:Lilac;
                float fraction=limit?1:Mathf.InverseLerp(start,end,(float)x.xp[i]);
                line.fill.rectTransform.anchorMax=new Vector2(fraction,1);
            }
            d.lesson.text=$"{Sessions[x.session]} 연습    +{a.LessonXp(x):0.##} EXP    ·    {Cash(a.LessonCost(x))}원 / 30초";
            SetOption(d.follow,x.follow?"자동 전환 켜짐":"자동 전환 꺼짐",x.follow,true);
            d.intensive.interactable=a.Intensive;
            SetOption(d.intensive,!a.Intensive?"집중 훈련 잠김":x.intensive?"집중 2배":"일반 1배",x.intensive);
            d.puzzle.GetComponentInChildren<Text>(true).text="퍼즐  +"+Cash(a.Work(x))+"/분";
            d.tip.text=x.rest>0?"다른 업무를 누르면 휴식이 끝나요.   ·   분당 순수익 변화":"업무별 분당 순수익 변화   ·   현재 "+SignedRate(a.Income().Net)+"/분";
            var current=a.Income();
            for(int i=0;i<5;i++)
            {
                bool same=x.Room==i;
                string label=i==3?"녹음":Jobs[i];
                if(!same && a.rooms[i]>0)
                {
                    bool possible=i==4?x.energy<120:i==0 || x.energy>0 && (i!=1 || a.Work(x)>0) && (i!=2 || HasLesson(x));
                    if(possible)label+="\n"+SignedRate(a.Income(x,i).Net-current.Net);
                }
                SetOption(d.jobs[i],label,same);
                d.jobs[i].GetComponentInChildren<Text>().fontSize=19;
            }
        }

        void PuzzleRoster()
        {
            Header("외주 퍼즐");
            var help=Txt(view,"외주 배정 시 분당 보수와 해금된 퍼즐의 전체 완성도예요.",20,Theme.Muted,25,87,w-50,46);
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
                for(int rank=0;rank<=x.Rank;rank++)
                {
                    if(!Puzzles.HasUpgrade(a,x,rank))continue;
                    Puzzles.UpgradeBadge(tile,cw-35,-8,32);
                    help.text="느낌표가 뜬 멤버는 더 높은 성급의 블록으로 교체할 수 있어요.";
                    break;
                }
                var (filled,cells)=Puzzles.Progress(a,x);
                float ratio=cells>0?(float)filled/cells:0;
                Txt(tile,x.name+"   "+Grades[x.Rank],25,Theme.Ink,9,ch-175,cw-29,37,true,true);
                float tagWidth=Math.Min(cw-35,255);
                var pay=Plate(tile,"Workshop rate",(cw-11-tagWidth)/2,ch-136,tagWidth,35,Theme.Alpha(Theme.Amber,.1f),12);
                Txt(pay,"외주  "+Cash(a.Work(x))+"원/분",20,Theme.Amber,6,0,tagWidth-12,35,true,true);
                Txt(tile,filled+" / "+cells+"칸",18,Theme.Muted,14,ch-100,cw-39,32,false,true);
                Ui.Place(Ui.Bar(tile,ratio,ratio>=1?Theme.Amber:Mint,10),19,ch-65,cw-49,10);
                Txt(tile,"완성도  "+(ratio*100).ToString("0.#")+"%",21,Mint,8,ch-54,cw-27,36,true,true);
            }
        }
    }
}
