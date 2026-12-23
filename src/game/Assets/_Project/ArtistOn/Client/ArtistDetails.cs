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
            internal Picture portrait;
            internal Image portraitFrame;
            internal Text name, grade, energy, score, lesson, tip, status, statusDetail, main, training, trainingXp;
            internal RectTransform stamina, trainingBar;
            internal readonly RectTransform[] panes=new RectTransform[3];
            internal readonly Button[] tabs=new Button[3];
            internal readonly SessionLine[] lines=new SessionLine[6];
            internal readonly Button[] jobs=new Button[5];
            internal Button follow, intensive, puzzle, assign;
            internal int selectedJob;
        }
        MemberSheet details;
        int warmStage;
        int memberTab;
        Page memberOrigin=Page.Home;
        static readonly string[] DetailTabs={"개요","훈련","배치"};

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
            if(details.member!=x)details.selectedJob=x.Room;
            details.member=x;
            SelectMemberTab(memberTab);
            BindMember();
            details.root.gameObject.SetActive(true);
        }

        void OpenMember(Artist member,Page origin)
        {
            memberOrigin=origin;
            memberTab=0;
            artist=member.id;
            focus=member.Room;
            Go(Page.People);
        }

        void CloseMember()
        {
            focus=-1;
            Go(memberOrigin);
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
            Ui.Touch(peek,CloseMember);
            var close=Btn(sheet,"",width-76,12,58,58,CloseMember);
            Ui.Icon(close.transform,"close",28,Theme.Ink,18,18);
            const float pad=20, gap=8, bodyTop=210;
            float inner=width-2*pad, bodyHeight=height-bodyTop-pad;
            var frame=Plate(sheet,"Potential frame",pad,16,88,90,Theme.LineStrong,12);
            d.portraitFrame=frame.GetComponent<Image>();
            var portrait=Ui.Place(Ui.Portrait(frame,Portraits.Find(Names[0]),9),3,3,82,84);
            d.portrait=portrait.GetComponentInChildren<Picture>();
            d.name=Txt(sheet,"",32,Theme.Ink,122,13,width-210,43,true);
            d.grade=Txt(sheet,"",21,Lilac,122,56,width-144,30,true);
            d.score=Txt(sheet,"",19,Theme.Muted,122,88,width-144,29);
            d.energy=Txt(sheet,"",20,Mint,pad,122,inner,29,true);
            d.stamina=(RectTransform)Ui.Place(Ui.Bar(sheet,1,Mint,8),pad,153,inner,8).GetChild(0);
            float tabWidth=(inner-2*gap)/3;
            for(int i=0;i<3;i++)
            {
                int tab=i;
                d.tabs[i]=Btn(sheet,DetailTabs[i],pad+i*(tabWidth+gap),172,tabWidth,47,()=>SelectMemberTab(tab));
                d.panes[i]=Ui.Place(Ui.Node(sheet,"Artist "+DetailTabs[i]),pad,bodyTop+17,inner,bodyHeight-17);
            }

            var overview=d.panes[0];
            float contentHeight=bodyHeight-17;
            float actionY=contentHeight-60;
            float boxHeight=Mathf.Min(138,(actionY-12)/2);
            var status=Plate(overview,"Current activity",0,0,inner,boxHeight,Theme.Raised,14);
            d.status=Txt(status,"",25,Theme.Ink,15,7,inner-30,42,true);
            d.statusDetail=Txt(status,"",20,Mint,15,51,inner-30,34,true);
            d.main=Txt(status,"",19,Theme.Muted,15,85,inner-30,Mathf.Max(25,boxHeight-87));
            var session=Plate(overview,"Training summary",0,boxHeight+9,inner,boxHeight,Theme.Raised,14);
            Txt(session,"현재 훈련 세션",20,Theme.Muted,15,4,inner-30,31,true);
            d.training=Txt(session,"",24,Theme.Ink,15,35,inner-30,36,true);
            d.trainingXp=Txt(session,"",19,Lilac,15,71,inner-30,28);
            d.trainingBar=(RectTransform)Ui.Place(Ui.Bar(session,0,Lilac,7),15,boxHeight-13,inner-30,7).GetChild(0);
            float half=(inner-gap)/2;
            Btn(overview,"업무 변경",0,actionY,half,60,()=>SelectMemberTab(2),1);
            d.puzzle=Btn(overview,"외주 퍼즐",half+gap,actionY,half,60,()=>OpenMemberPuzzle(d.member),3);

            var trainingPane=d.panes[1];
            bool compact=contentHeight<475;
            int cols=compact?2:1, rows=6/cols;
            float cell=(inner-(cols-1)*gap)/cols;
            float row=(contentHeight-106-(rows-1)*gap)/rows;
            for(int i=0;i<6;i++)
            {
                int s=i;
                var button=Btn(trainingPane,"",i%cols*(cell+gap),i/cols*(row+gap),cell,row,()=>{
                    d.member.session=s;
                    ChangeSession();
                });
                var t=button.transform;
                float trackX=compact?12:cell*.49f,trackWidth=cell-trackX-13;
                var track=Ui.Place(Ui.Bar(t,1,Lilac,7),trackX,row-13,trackWidth,7);
                float titleX=compact?40:46;
                d.lines[i]=new SessionLine{
                    face=button.image, icon=Ui.Icon(t,SessionIcons[i],23,Mint,11,10),
                    title=Txt(t,"",20,Mint,titleX,0,compact?cell-titleX-10:cell*.23f,compact?33:row,true),
                    level=Txt(t,"",18,Mint,compact?12:cell*.25f,compact?32:0,compact?cell*.45f:cell*.24f,compact?25:row,true),
                    xp=Txt(t,"",18,Mint,compact?cell*.46f:trackX,compact?32:0,compact?cell*.54f-12:trackWidth,compact?25:row-14,true,true),
                    fill=track.GetChild(0).GetComponent<Image>()
                };
            }
            float y=contentHeight-101;
            d.lesson=Txt(trainingPane,"",19,Theme.Ink,2,y,inner-4,39,true);
            d.follow=Btn(trainingPane,"",0,contentHeight-55,half,55,()=>{d.member.follow=!d.member.follow;ChangeSession();});
            d.intensive=Btn(trainingPane,"",half+gap,contentHeight-55,half,55,()=>{
                if(!a.Intensive)return;
                d.member.intensive=!d.member.intensive;
                ChangeSession();
            });

            var assignment=d.panes[2];
            float jobRow=(contentHeight-102-4*gap)/5;
            for(int i=0;i<5;i++)
            {
                int job=i;
                d.jobs[i]=Btn(assignment,Jobs[i],0,i*(jobRow+gap),inner,jobRow,()=>{
                    d.selectedJob=job;
                    BindAssignment(d);
                });
            }
            d.tip=Txt(assignment,"",18,Theme.Muted,2,contentHeight-98,inner-4,37);
            d.assign=Btn(assignment,"배치하기",0,contentHeight-55,inner,55,()=>AssignMember(d),1);
        }

        void SelectMemberTab(int tab)
        {
            memberTab=tab;
            var d=details;
            if(d==null)return;
            for(int i=0;i<3;i++)
            {
                SetOption(d.tabs[i],DetailTabs[i],i==tab,true);
                d.panes[i].gameObject.SetActive(i==tab);
            }
        }

        void OpenMemberPuzzle(Artist member)
        {
            if(a.rooms[1]==0){Construction(1);return;}
            artist=member.id;Go(Page.Puzzle);
        }

        void AssignMember(MemberSheet d)
        {
            var x=d.member;
            int job=d.selectedJob;
            if(x==null || job==x.Room)return;
            if(job>0 && a.rooms[job]==0){Construction(job);return;}
            if(job==1 && a.Work(x)<=0){OpenMemberPuzzle(x);Notify("퍼즐에 외주 조각을 먼저 배치하세요.");return;}
            WithRecordingWarning(x,job,()=>{
                if(page!=Page.People || details?.member!=x)return;
                double before=a.Income().Net;
                if(!a.Assign(x,job)){Notify(job==4?"이미 회복했거나 쉬고 있어요.":"연습 가능한 세션을 확인하세요.");return;}
                focus=x.Room;
                bool saved=TrySave();
                world.Refresh();
                Go(memberOrigin);
                if(saved)TransferNotice(x,before);
                else Notify("저장에 실패했어요. 기기의 여유 공간을 확인해 주세요.",8);
            });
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
            d.energy.text=$"체력 {energy}/120    ·    {action}";
            d.stamina.anchorMax=new Vector2(energy/120f,1);
            d.status.text=Rooms[x.Room]+"  ·  "+Jobs[x.Room];
            d.statusDetail.text=x.rest>0?"완전 회복까지  "+RemainingTime(a.RestSecondsLeft(x)):
                x.Room==1?"예상 외주 보수  "+Cash(a.Work(x))+"원/분":
                x.Room==2?"30초마다 +"+a.LessonXp(x).ToString("0.##")+" EXP":
                x.Room==3?"정기 녹음 중":"업무 배정을 기다리고 있어요.";
        }

        void BindMember()
        {
            using var marker=BindSheet.Auto();
            var d=details;
            var x=d.member;
            d.name.text=x.name;
            d.grade.text=$"Lv.{x.Level}  ·  종합 {Grades[x.Rank]}  ·  잠재 {Grades[x.potential]}";
            var art=Portraits.Find(x.name);
            if(d.portrait.Texture!=art){d.portrait.Texture=art;d.portrait.SetAllDirty();}
            d.portraitFrame.color=Puzzles.BoardColor(x.potential);
            BindStamina(d);
            d.score.text="종합 점수 "+x.Score.ToString("N0");
            d.main.text="주력 세션  "+Sessions[x.Main]+"  Lv."+x.SessionLevel(x.Main);
            d.training.text=Sessions[x.session]+"  ·  Lv."+x.SessionLevel(x.session)+" "+Skills[x.Skill(x.session)];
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
                if(selected)
                {
                    d.trainingXp.text=line.xp.text;
                    d.trainingBar.anchorMax=new Vector2(fraction,1);
                }
            }
            d.lesson.text=$"{Sessions[x.session]} 연습    +{a.LessonXp(x):0.##} EXP    ·    {Cash(a.LessonCost(x))}원 / 30초";
            SetOption(d.follow,x.follow?"자동 전환 켜짐":"자동 전환 꺼짐",x.follow,true);
            d.intensive.interactable=a.Intensive;
            SetOption(d.intensive,!a.Intensive?"집중 훈련 잠김":x.intensive?"집중 2배":"일반 1배",x.intensive);
            d.puzzle.GetComponentInChildren<Text>(true).text="퍼즐  +"+Cash(a.Work(x))+"/분";
            BindAssignment(d);
        }

        void BindAssignment(MemberSheet d)
        {
            var x=d.member;
            var current=a.Income();
            for(int i=0;i<5;i++)
            {
                bool same=x.Room==i;
                string label=Rooms[i]+"  ·  "+Jobs[i];
                if(same)label+="     현재 배치";
                else if(i>0 && a.rooms[i]==0)label+="     미건설";
                if(!same && a.rooms[i]>0)
                {
                    bool possible=i==4?x.energy<120:i==0 || x.energy>0 && (i!=1 || a.Work(x)>0) && (i!=2 || HasLesson(x));
                    if(possible)label+="     "+SignedRate(a.Income(x,i).Net-current.Net)+"/분";
                }
                SetOption(d.jobs[i],label,d.selectedJob==i,true);
                d.jobs[i].GetComponentInChildren<Text>().fontSize=19;
            }
            int job=d.selectedJob;
            bool currentJob=job==x.Room;
            string blocked=currentJob?null:DropBlock(x.id,job);
            bool construction=job>0 && a.rooms[job]==0;
            bool needsPuzzle=job==1 && a.rooms[1]>0 && a.Work(x)<=0;
            d.tip.text=currentJob?"현재 배치 중  ·  순수익 "+SignedRate(current.Net)+"/분":
                blocked??"선택 후 예상 순수익 "+SignedRate(a.Income(x,job).Net)+"/분";
            Ui.FitAmount(d.tip,18);
            d.assign.interactable=!currentJob && (blocked==null || construction || needsPuzzle);
            d.assign.GetComponentInChildren<Text>().text=currentJob?"현재 배치 중":construction?"시설 건설":needsPuzzle?"외주 퍼즐 설정":"배치하기";
            d.assign.image.color=d.assign.interactable?Theme.Amber:Theme.Track;
            d.assign.GetComponentInChildren<Text>().color=d.assign.interactable?Theme.AmberInk:Theme.Disabled;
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
