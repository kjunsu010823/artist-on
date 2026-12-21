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
        static readonly int[] SessionSteps=Artist.SessionSteps;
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
            d.grade.text=$"Lv.{x.Level}  {Grades[x.Rank]}  ·  잠재 {Grades[x.potential]}";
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
                line.level.text=$"Lv.{x.SessionLevel(i)} {Skills[skill]}";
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
            bool revealed=false;
            var (count,capacity)=Puzzles.Storage(a);
            bool full=count>=capacity;
            var stock=Plate(view,"Puzzle stock",20,94,201,56,Theme.Alpha(full?Theme.Amber:Mint,.12f),14);
            Txt(stock,"보관함",19,Theme.Ink,12,0,63,56,true);
            Txt(stock,$"{count} / {capacity}",22,full?Theme.AmberTop:Mint,74,0,114,56,true).alignment=TextAnchor.MiddleRight;
            var help=Txt(view,full?"조합하기에서 창고를 확장할 수 있어요.":"멤버를 선택해 퍼즐을 맞춰 보세요.",19,Theme.Muted,236,92,w-432,60);
            Btn(view,"조합하기",w-174,93,154,58,OpenMix,1).interactable=a.artists.Count>0;
            int cols=w>=1030?4:2,rows=4/cols;
            float cw=(w-30)/cols,ch=(h-178)/rows;
            float width=cw-11,height=ch-13;
            bool compact=height<405;
            for(int i=0;i<4;i++)
            {
                var x=a.Find(i);
                float sx=20+i%cols*cw,sy=160+i/cols*ch;
                var tile=Ui.Place(Ui.Card(view,"Puzzle "+Names[i]),sx,sy,width,height);
                if(x==null)
                {
                    Ui.Icon(tile,"lock",46,Theme.Muted,(cw-57)/2,ch/2-73);
                    Txt(tile,Names[i]+"   ·   미영입",22,Theme.Muted,4,ch/2-21,cw-19,47,true,true);
                    Btn(tile,"영입하기",14,ch-97,cw-39,64,()=>Go(Page.Scout));
                    continue;
                }
                Ui.Touch(tile,()=>{artist=x.id;Go(Page.Puzzle);});
                float artWidth=compact?Mathf.Min(width*.4f,width-195):width-20;
                float artHeight=compact?height-20:height-272;
                var portrait=Ui.Place(Ui.Portrait(tile,Portraits.Find(Names[x.id]),13),10,10,artWidth,artHeight);
                PotentialRim(portrait,x.potential);
                bool promoted=x.pendingPotential>0;
                float tagWidth=Mathf.Min(artWidth-20,promoted?124:76);
                var tag=Plate(portrait,"Potential",10,artHeight-43,tagWidth,33,Theme.Hex(0x121A2B,.92f),10);
                Txt(tag,"잠재 "+Grades[x.potential]+(promoted?" 승급":""),18,Puzzles.BoardColor(x.potential),0,0,tagWidth,33,true,true);
                if(promoted)
                {
                    LoungeGleam(portrait.GetComponentInChildren<Picture>());
                    x.pendingPotential=0;
                    revealed=true;
                }
                for(int rank=0;rank<=x.Rank;rank++)
                {
                    if(!Puzzles.HasUpgrade(a,x,rank))continue;
                    Puzzles.UpgradeBadge(tile,cw-35,-8,32);
                    if(!full)help.text="느낌표가 있는 멤버는 상위 성급으로 교체할 수 있어요.";
                    break;
                }
                float left=compact?artWidth+20:15,inner=width-left-15;
                float top=compact?(height-242)*.5f:height-257;
                Txt(tile,$"{x.name}  Lv.{x.Level}  {Grades[x.Rank]}",inner<210?18:22,Theme.Ink,left,top,inner,39,true,true);
                var pay=Plate(tile,"Workshop rate",left,top+41,inner,34,Theme.Alpha(Theme.Amber,.1f),11);
                Txt(pay,"외주  "+Cash(a.Work(x))+"원/분",19,Theme.Amber,4,0,inner-8,34,true,true);
                for(int grade=0;grade<Grades.Length;grade++)
                {
                    var (filled,cells)=Puzzles.BoardProgress(a,x,grade);
                    var color=Puzzles.BoardColor(grade);
                    float y=top+83+grade*41;
                    var row=Plate(tile,"Puzzle grade "+Grades[grade],left,y,inner,36,Theme.Alpha(color,cells>0?.115f:.045f),9);
                    Txt(row,Grades[grade].ToString(),21,color,5,0,32,36,true,true);
                    var n=Txt(row,cells>0?$"{filled} / {cells}":"잠김",19,cells>0?color:Theme.Muted,inner-106,0,96,36,true);
                    n.alignment=TextAnchor.MiddleRight;
                    if(cells==0)Ui.Icon(row,"lock",17,Theme.Muted,inner-68,10);
                    else if(inner>=187)
                    {
                        var bar=Ui.Place(Ui.Bar(row,0,color,7),42,14,inner-150,7);
                        ((RectTransform)bar.GetChild(0)).anchorMax=new Vector2((float)filled/cells,1);
                    }
                }
            }
            if(revealed)Save();
        }
    }
}
