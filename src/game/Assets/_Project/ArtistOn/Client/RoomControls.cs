using System;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        int roomId;
        Action refreshRoom;
        Text roomTimer;
        RectTransform recordingWarning;

        void OpenRoom(int id)
        {
            if(Guiding || RewardsOpen || id<0 || id>=Rooms.Length || a.rooms[id]==0)return;
            roomId=id;
            focus=-1;
            world.ResetView();
            Go(Page.Room);
        }

        void RoomControls()
        {
            DetailLayout(out float width,out float height,out var area);
            Ui.Place(scene,0,0,area.x,area.y);
            world.Focus(roomId,false,roomSheet:true);
            world.Refresh();
            void Close()=>Go(Page.Home);
            Ui.Touch(Ui.Place(Ui.Node(view,"Dismiss room"),0,0,area.x,area.y),Close);
            var sheet=Plate(view,"Room controls",w-width,h-height,width,height,Theme.Hex(0x141A28),0);
            const float pad=22;
            float inner=width-2*pad;
            var close=Btn(sheet,"",width-82,9,64,64,Close);
            close.name="Close room";
            Ui.Icon(close.transform,"close",28,Theme.Ink,18,18);
            Txt(sheet,Rooms[roomId],32,Theme.Ink,pad,8,110,62,true);
            Txt(sheet,"Lv."+a.rooms[roomId],22,Mint,135,9,80,62,true);
            wallet=Txt(sheet,Cash(a.money)+" 원",21,Theme.AmberTop,width-322,9,218,62,true);
            wallet.alignment=TextAnchor.MiddleRight;

            // 进度、计时和全队收益只在列表上方显示一次。
            var header=Ui.Place(Ui.Node(sheet,"Room activity"),pad,80,inner,88);
            var summary=Txt(header,"",24,Mint,0,0,inner-222,36,true);
            var detail=Txt(header,"",20,Theme.Ink,0,36,inner,38);
            roomTimer=Txt(header,"",21,Theme.Ink,inner-220,0,220,36,true);
            roomTimer.alignment=TextAnchor.MiddleRight;
            RectTransform studioFill=null;
            if(roomId==3)
            {
                var bar=Ui.Place(Ui.Bar(header,0,Mint,5),0,79,inner,5);
                studioFill=(RectTransform)bar.GetChild(0);
            }
            refreshRoom=()=>{
                var active=a.artists.Where(x=>x.Room==roomId).ToArray();
                int n=active.Length;
                summary.text=roomId switch {
                    0=>"관리직  "+a.staff.Count(x=>x>=0)+" / 4명",
                    1=>"외주 중  "+n+" / 4명",
                    2=>"연습 중  "+n+" / 4명",
                    3=>"정기 녹음  "+n+" / 4명",
                    _=>"회복 중  "+n+" / 4명"
                };
                detail.text=roomId switch {
                    0=>"공용 보관함  "+a.puzzle.blocks.Count(b=>b.owner<0)+" / "+Puzzles.StorageCapacity(a,a.rooms[0])+"칸",
                    1=>n==0?"외주 퍼즐에 블록을 놓고 일을 시작하세요.":"분당 수입  "+Cash(active.Sum(a.Work))+"원",
                    2=>n==0?"멤버를 선택하고 연습할 파트를 정하세요.": "30초마다  +"+active.Sum(a.LessonXp).ToString("0.##")+" EXP    ·    연습비  "+Cash(active.Sum(a.LessonCost))+"원",
                    3=>n==0?"한 명부터 녹음할 수 있어요.":"팀 진행률  "+(100*a.studioTicks/a.Cycle)+"%    ·    누적 녹음  "+a.contracts+"건",
                    _=>"완전 회복 최대 "+FullRestSeconds(a.rooms[4])/60+"분    ·    "+(a.Automated?"회복 후 자동 복귀":"회복 후 대기")
                };
                if(studioFill!=null)studioFill.anchorMax=new Vector2(n==0?0:a.studioTicks/(float)a.Cycle,1);
                UpdateRoomTimer();
            };

            float pitch=(height-268)/4;
            var list=Ui.Place(Ui.Node(sheet,"Roster"),pad,176,inner,4*pitch);
            int rows=roomId==0?(a.rank==0?1:4):Math.Min(4,a.artists.Count+1);
            Plate(list,"Members",0,0,inner,pitch*rows,Theme.Hex(0x1C2332),18);
            for(int i=0;i<rows;i++)
            {
                if(i>0)Plate(list,"Divider",14,i*pitch-1,inner-28,1,Theme.Hex(0x343D4D),0);
                var row=Ui.Place(Ui.Node(list,"Room slot "+i),0,i*pitch,inner,pitch);
                if(roomId==0)StaffSlot(row,i);
                else if(i<a.artists.Count)ArtistSlot(row,a.artists[i]);
                else
                {
                    float mid=pitch/2;
                    Ui.Icon(row,"userplus",30,Theme.Muted,30,mid-15);
                    Txt(row,"빈자리  "+(4-i)+"명",21,Theme.Muted,91,mid-23,inner-245,46,true);
                    Btn(row,"영입하기",inner-144,mid-32,130,64,()=>Go(Page.Scout),2);
                }
            }
            if(roomId==0 && a.rank==0)StaffUnlock(list,0,pitch+12,inner,Math.Min(pitch*1.4f,174));
            var label=roomId switch {0=>"아티스트 영입",1=>"외주 퍼즐",2=>"트레이너 관리",3=>"정식 발매",_=>"시설 관리"};
            string tip=roomId switch {
                0=>"새 멤버를 찾아보세요.",
                1=>"블록을 놓으면 외주를 시작할 수 있어요.",
                2=>"파트를 눌러 연습 설정을 바꾸세요.",
                3=>"곡을 해금하려면 네 파트가 필요해요.",
                _=>"쉬는 중에도 다른 방으로 옮길 수 있어요."
            };
            Txt(sheet,tip,19,Theme.Muted,pad,height-82,width-248,72);
            Btn(sheet,label+"   ›",width-214,height-79,192,66,()=>{
                if(roomId==4){Construction(4);return;}
                Go(roomId switch {0=>Page.Scout,1=>Page.PuzzleRoster,2=>Page.Office,_=>Page.Studio});
            },roomId==3?1:0);
            refreshRoom();
        }

        static string RemainingTime(long seconds)=>$"{seconds/60:00}:{seconds%60:00}";

        void RefreshRestStatus()
        {
            if(RewardsOpen || review)return;
            if(page==Page.Room)
            {
                if(roomId>0 && a.artists.Any(x=>x.rest>0))refreshRoom?.Invoke();
                else UpdateRoomTimer();
            }
            else if(page==Page.People && details!=null && details.member!=null && details.member.rest>0)
                BindStamina(details);
        }

        void UpdateRoomTimer()
        {
            if(!roomTimer)return;
            if(roomId==0){roomTimer.text=a.Automated?"자동 운영 중":"수동 운영";return;}
            long seconds=0;
            int resting=0;
            foreach(var x in a.artists)
            {
                if(x.Room!=roomId)continue;
                if(roomId==4)
                {
                    resting++;
                    int left=a.RestSecondsLeft(x);
                    seconds=seconds==0?left:Math.Min(seconds,left);
                }
                else
                {
                    int ticks=roomId==3?a.Cycle-a.studioTicks:1;
                    seconds=ticks*30-Math.Clamp(Now-a.clock,0L,29L);
                    break;
                }
            }
            if(seconds==0 || (roomId==4 && resting<2)){roomTimer.text="";return;}
            roomTimer.text=(roomId==4?"다음 회복까지 ":roomId==3?"완료까지 ":"정산 ")+RemainingTime(seconds);
        }

        void StaffUnlock(RectTransform parent,float x,float y,float width,float height)
        {
            var tile=Plate(parent,"Staff requirement",x,y,width,height,Theme.Hex(0x1C2332),14);
            float mid=height/2;
            Ui.Icon(tile,"lock",34,Theme.Muted,24,mid-17);
            Txt(tile,"B 랭크에서 세 직무가 열려요",23,Theme.Ink,78,mid-46,width-265,44,true);
            Txt(tile,"스카우터  ·  트레이너  ·  프로듀서",19,Theme.Muted,78,mid,width-265,42);
            Btn(tile,"승급 조건  ›",width-168,mid-30,150,60,()=>Go(Page.Profile),2);
        }

        void StaffSlot(RectTransform row,int i)
        {
            float width=row.rect.width,mid=row.rect.height/2;
            int grade=a.staff[i];
            string action=grade==3?"최고 등급":grade<0?"채용":"승급";
            string cost=grade==3?"":i==0 && grade<0?"무료":Cash(StaffCost(grade))+"원";
            Txt(row,Staff[i],23,Theme.Ink,17,mid-29,120,33,true);
            Txt(row,grade<0?"미채용":Grades[grade]+" 랭크",19,grade<0?Theme.Muted:Mint,17,mid+1,120,29,true);
            Txt(row,Role[i],20,Theme.Ink,143,mid-29,width-294,32,true);
            Txt(row,grade>=a.rank && grade<3?"기획사 "+Grades[grade+1]+"부터 승급":cost,18,grade>=a.rank?Theme.Muted:Theme.Amber,143,mid+2,width-294,29);
            if(grade>=a.rank)return;
            Btn(row,action,width-130,mid-27,118,54,()=>{
                var error=a.Hire(i);
                if(error!=""){Notify(error);return;}
                Done(Staff[i]+"   ·   "+Grades[a.staff[i]]+" 랭크");
            },grade<0?1:2);
        }

        void ArtistSlot(RectTransform row,Artist x)
        {
            float width=row.rect.width,mid=row.rect.height/2;
            const float left=183;
            float body=width-left-153;
            bool editable=roomId==2 || roomId==1;
            float textWidth=body-(editable?28:10);
            bool compact=editable && textWidth<210;
            float side=compact?51:61;
            float nameX=side+27;
            Ui.Place(Ui.Portrait(row,Portraits.Find(x.name),12),14,mid-side/2,side,side);
            Txt(row,x.name,23,Theme.Ink,nameX,mid-34,104,37,true);
            var state=Txt(row,"",19,Theme.Muted,nameX,mid+3,193-nameX,31);
            var middle=Ui.Place(Ui.Node(row,"Room assignment"),left,mid-37,body,74);
            var title=Txt(middle,"",21,Theme.Ink,5,3,textWidth,32,true);
            var energyLabel=editable && !compact?Txt(middle,"",18,Theme.Muted,textWidth-69,4,74,32):null;
            if(energyLabel!=null)energyLabel.alignment=TextAnchor.MiddleRight;
            var line=Txt(middle,"",18,Theme.Muted,5,35,textWidth,29);
            var progress=Ui.Place(Ui.Bar(middle,0,Mint,4),5,66,textWidth,4);
            var fill=(RectTransform)progress.GetChild(0);
            Text arrow=null;
            if(editable)
            {
                var hit=Ui.Place(Ui.Node(middle,"Choose "+x.id),0,0,body,74);
                Ui.Touch(hit,()=>{if(roomId==2)ChoosePractice(x);else OpenPuzzle(x);});
                arrow=Txt(middle,"›",29,Theme.Muted,body-25,6,20,60,true,true);
            }
            var action=Btn(row,"",width-143,mid-32,129,64,()=>ChangeAssignment(x));
            action.name="Assign "+x.id;
            refreshRoom+=()=>{
                bool here=x.Room==roomId;
                bool booked=roomId==3 && x.joinNextRecording;
                int energy=a.CurrentEnergy(x);
                state.color=here || booked ? Mint : Theme.Muted;
                state.text=x.rest>0?"휴식 중":x.job switch {1=>"외주 중",2=>"연습 중",3=>"녹음 중",_=>"대기"};
                string stamina="체력 "+energy+" / 120";
                float ratio=energy/120f;
                bool showBar=true, empty=false;
                switch(roomId)
                {
                    case 1:
                        var (filled,cells)=Puzzles.Progress(a,x);
                        empty=filled==0;
                        title.text=empty?stamina:Cash(a.Work(x))+"원 / 분";
                        line.text=empty?"":"퍼즐 "+filled+" / "+cells+"칸";
                        showBar=empty;
                        break;
                    case 2:
                        int s=x.session;
                        title.text=Sessions[s]+"   Lv."+(x.Skill(s)+1);
                        line.text=SessionProgress(x,s,out ratio);
                        break;
                    case 3:
                        title.text=stamina;
                        line.text=booked?"다음 녹음 합류 예약":energy<1?"체력 1 필요":"";
                        break;
                    default:
                        title.text=stamina;
                        line.text=here?RemainingTime(a.RestSecondsLeft(x))+" 후 "+
                            (a.Automated && x.job>0 && x.job<4?Jobs[x.job]+" 복귀":"대기"):"";
                        break;
                }
                if(arrow!=null)arrow.gameObject.SetActive(!empty);
                if(energyLabel!=null)energyLabel.text=empty?"":"체력 "+energy;
                if(compact && !empty)
                {
                    if(here)state.text="체력 "+energy;
                    else state.text=(x.Room==3?"녹음":Jobs[x.Room])+" "+energy+"/120";
                }
                bool single=line.text.Length==0;
                float span=empty?body-10:textWidth;
                Ui.Place(title.rectTransform,5,single?12:3,energyLabel!=null && !empty?span-78:span,32);
                Ui.Place(progress,5,single?52:66,span,4);
                progress.gameObject.SetActive(showBar);
                fill.anchorMax=new Vector2(ratio,1);
                bool on=here||booked;
                action.interactable=roomId!=4 || here || energy<120;
                string verb=roomId==4?(here?"휴식 중지":energy==120?"회복 완료":"휴식 시작"):
                    roomId==1 && !on && a.Work(x)<=0?"퍼즐 배치":
                    booked?"예약 취소":here?"중지":roomId==2?"연습 시작":roomId==1?"외주 시작":"녹음 시작";
                SetOption(action,verb,!on,true);
                if(on) action.image.color=Theme.Hex(0x31394A);
            };
        }

        static string SessionProgress(Artist x,int session,out float ratio)
        {
            int level=x.Skill(session),cap=x.Cap(session);
            int limit=level==3?cap:Math.Min(cap,SessionSteps[level+1]);
            ratio=x.xp[session]>=cap?1:Mathf.InverseLerp(SessionSteps[level],limit,(float)x.xp[session]);
            return x.xp[session]>=cap?"MAX":$"{(int)x.xp[session]:N0} / {limit:N0} EXP";
        }

        void OpenPuzzle(Artist x){artist=x.id;Go(Page.Puzzle);}

        void ChangeAssignment(Artist x)
        {
            if(roomId==3 && x.joinNextRecording)
            {
                x.joinNextRecording=false;
                Save();refreshRoom();return;
            }
            if(roomId==2 && x.Room!=2){ChoosePractice(x);return;}
            if(roomId==1 && x.Room!=1 && a.Work(x)<=0)
            {
                OpenPuzzle(x);Notify("퍼즐에 외주 블록을 먼저 배치하세요.");return;
            }
            int next=x.Room==roomId?0:roomId;
            WithRecordingWarning(x,next,()=>{
                if(!a.Assign(x,next)){Notify("현재 배정할 수 없어요.");return;}
                Save();world.Refresh();refreshRoom();
            });
        }

        // Keep this layer separate from the underlying practice selector so cancel
        // returns to that exact selection, without committing the proposed job.
        bool DismissRecordingWarning()
        {
            if(recordingWarning==null)return false;
            var mask=recordingWarning.gameObject;
            recordingWarning=null;
            mask.SetActive(false);
            if(Application.isPlaying)Destroy(mask);else DestroyImmediate(mask);
            return true;
        }

        void WithRecordingWarning(Artist x,int next,Action perform)
        {
            if(recordingWarning!=null || RewardsOpen)return;
            if(next>0 && next<4 && a.CurrentEnergy(x)<1)
            {
                Notify(x.rest>0?"체력이 1 이상이면 바로 이동할 수 있어요.":"휴게실에서 체력을 회복해 주세요.");
                return;
            }
            if(a.studioTicks<=0 || (x.Room!=3 && next!=3) || (next==4 && (x.rest>0 || x.energy>=120)))
            {
                perform();
                return;
            }
            // People uses a retained sheet which can be a later sibling of the page.
            view.SetAsLastSibling();
            recordingWarning=Plate(view,"Recording warning",0,0,w,h,Theme.Hex(0x050812,.81f),0);
            recordingWarning.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(w-44,640);
            bool canBook=next==3 && x.Room!=3 && x.rest==0 && !x.joinNextRecording;
            float height=canBook?424:302;
            var card=Plate(recordingWarning,"Recording change",(w-width)/2,(h-height)/2,width,height,Theme.Surface,22);
            int ticks=a.studioTicks;
            long completed=a.contracts;
            Txt(card,canBook?x.name+"  ·  언제 합류할까요?":"팀의 정기 녹음이 초기화돼요",28,Theme.Ink,24,17,width-48,46,true);
            Txt(card,$"지금 변경하면 팀 진행률  {100*ticks/a.Cycle}%  →  0%",22,Theme.Amber,24,75,width-48,43,true);
            string action=next==0?"업무 중지":Jobs[next]+" 시작";
            bool booked=a.artists.Any(member=>member.joinNextRecording);
            string reset=booked?"팀의 다음 녹음 예약도 취소돼요.":"";
            if(canBook)
            {
                Txt(card,"예약하면 이번 녹음을 마친 뒤 합류해요.\n업무를 바꾸거나 휴식에 들어가면 예약이 취소돼요.",20,Theme.Ink,24,120,width-48,75);
                Btn(card,"다음 녹음에 합류 예약",24,208,width-48,72,()=>{
                    if(!DismissRecordingWarning())return;
                    if(a.contracts!=completed || !a.BookRecording(x))
                    { Notify("녹음 상태가 바뀌었어요. 다시 선택하세요.");return; }
                    Save();
                    if(page==Page.Room)refreshRoom();
                    else if(page==Page.People)OpenRoom(3);
                },2);
                if(booked)Txt(card,"지금 초기화하면 "+reset,18,Theme.Amber,24,283,width-48,36);
            }
            else Txt(card,x.name+"  ·  "+action+"\n"+reset,20,Theme.Ink,24,120,width-48,74);
            float side=(width-60)/2;
            Btn(card,"취소",24,height-97,side,70,()=>DismissRecordingWarning(),canBook?0:2);
            Btn(card,"초기화하고 변경",36+side,height-97,side,70,()=>{
                if(!DismissRecordingWarning())return;
                // If the simulation advanced, show the new amount at risk.
                if(a.contracts!=completed){ Notify("이번 녹음이 끝났어요. 다시 선택하세요.");return; }
                if(a.studioTicks!=ticks){WithRecordingWarning(x,next,perform);return;}
                perform();
            });
        }

#if UNITY_EDITOR
        static void CheckRecordingBookings()
        {
            void Check(bool ok,string name)
            {
                if(!ok)throw new InvalidOperationException("Recording booking: "+name);
            }
            var old=JsonUtility.FromJson<Artist>("{\"id\":1,\"job\":2}");
            Check(!old.joinNextRecording && old.job==2,"legacy member");
            var test=new Agency{clock=1000};
            Puzzles.Init(test);
            test.StartAgency(0);
            test.AdvanceTour(1000,true);
            var singer=test.artists[0];
            var guest=new Artist{id=1,name=Names[1]};
            test.artists.Add(guest);
            test.Assign(singer,3);
            test.studioTicks=test.Cycle-1;
            test.money=900000;
            Check(test.BookRecording(guest) && !test.BookRecording(guest),"one reservation");
            Check(test.Assign(singer,3) && test.studioTicks==test.Cycle-1 && guest.joinNextRecording,
                "repeat selection keeps team progress");
            var saved=JsonUtility.ToJson(test);
            var copy=JsonUtility.FromJson<Agency>(saved);
            Check(copy.artists[1].joinNextRecording,"serialized booking");
            copy.Advance(copy.clock+60);
            Check(copy.contracts==1 && copy.studioTicks==1 && copy.artists[1].job==3 &&
                copy.artists[1].energy==120 && !copy.artists[1].joinNextRecording,"offline rollover");
            Check(test.Assign(guest,2) && !guest.joinNextRecording && test.studioTicks==test.Cycle-1,"change other job");
            Check(test.BookRecording(guest) && test.Assign(singer,0) && !guest.joinNextRecording && test.studioTicks==0,"reset team");
            test=JsonUtility.FromJson<Agency>(saved);
            Check(test.Release(new[]{0,-1,-1,-1},out _,out _) && !test.artists[1].joinNextRecording,"release resets booking");
            test=JsonUtility.FromJson<Agency>(saved);
            test.money=0;
            test.Advance(test.clock+30);
            Check(test.contracts==0 && !test.artists[1].joinNextRecording && test.artists[1].job==0,"failed recording");
        }

        // Run on the disposable agency used for the page-transition checks.
        void CheckRoomPages()
        {
            void Check(bool ok,string state)
            {
                if(!ok)throw new InvalidOperationException("Room controls: "+state);
            }
            void Click(string key)
            {
                var button=view.GetComponentsInChildren<Button>().First(b=>b.name==key);
                Check(button.interactable,key);
                button.onClick.Invoke();
            }
            var home=view;
            for(int r=0;r<5;r++)
            {
                OnRoomTapped(r);
                Check(page==Page.Room && roomId==r && scene.gameObject.activeSelf &&
                    view.GetComponentsInChildren<RectTransform>().Count(t=>t.name.StartsWith("Room slot "))==(r==0?1:2) &&
                    view.GetComponentsInChildren<Button>().Count(b=>b.name=="영입하기")==(r==0?0:1),
                    "open "+r);
                Click("Close room");
                Check(page==Page.Home && view==home && refreshRoom==null,"close "+r);
            }
            for(int i=1;i<4;i++)a.artists.Add(new Artist{id=i,name=Names[i]});
            OnRoomTapped(2);
            Click("Choose 0");Click("Practice session 5");Click("취소");
            Check(a.artists[0].job==1 && a.artists[0].session==0,"cancel lesson");
            for(int i=0;i<4;i++)
            {
                Click("Assign "+i);
                Click("Practice session "+(i+1));Click("Apply practice");
            }
            a.Advance(a.clock+30);
            refreshRoom();
            Check(a.artists.All(x=>x.job==2 && x.session==x.id+1 && x.xp[x.session]>0),"four independent sessions");
            Click("Choose 1");Click("Practice session 5");Click("Apply practice");
            Check(a.artists[1].session==5 && a.artists[1].ticks==1 && a.artists[0].session==1,"change without resetting progress");
            Click("Assign 2");Click("Close room");OnRoomTapped(3);Click("Assign 2");
            Check(a.artists[2].job==3 && a.artists.Count(x=>x.job==3)==1,"solo recording");
            a.studioTicks=6;
            refreshRoom();
            Click("Assign 1");Click("취소");
            Check(a.artists[1].job==2 && a.studioTicks==6,"cancel joining recording");
            Click("Assign 1");Click("다음 녹음에 합류 예약");
            Check(a.artists[1].joinNextRecording && a.artists[1].job==2 && a.studioTicks==6,"book without interrupting");
            Click("Assign 1");
            Check(!a.artists[1].joinNextRecording && a.artists[1].job==2 && a.studioTicks==6,"cancel booking");
            CheckRecordingBookings();
            Click("Assign 2");
            Check(DismissRecordingWarning() && a.artists[2].job==3 && a.studioTicks==6,"cancel stopping recording");
            Click("Assign 1");Click("초기화하고 변경");
            Check(a.artists[1].job==3 && a.studioTicks==0,"confirmed recording change");
            Click("Assign 1");
            var resting=a.artists[0];
            resting.energy=45;
            Click("Close room");OnRoomTapped(4);Click("Assign 0");
            Check(resting.Room==4 && resting.job==2 && a.CurrentEnergy(resting)==45,"rest keeps previous job");
            Click("Close room");OnRoomTapped(2);Click("Choose 0");Click("Practice session 3");Click("Apply practice");
            Check(resting.Room==2 && resting.rest==0 && resting.session==3 && resting.energy==45,"immediate practice");
            Click("Close room");OnRoomTapped(4);Click("Assign 0");
            a.studioTicks=6;
            Click("Close room");OnRoomTapped(3);Click("Assign 0");
            Check(recordingWarning && !recordingWarning.GetComponentsInChildren<Button>().Any(b=>b.name=="다음 녹음에 합류 예약"),
                "rest cannot create a booking");
            Click("취소");
            Check(resting.Room==4 && resting.job==2 && a.studioTicks==6,"cancel preserves rest and recording");
            Click("Assign 0");Click("초기화하고 변경");
            Check(resting.Room==3 && resting.energy==45 && a.studioTicks==0,"immediate recording");
            Click("Close room");OnRoomTapped(4);Click("Assign 0");
            a.studioTicks=2;
            Click("Assign 0");
            Check(resting.Room==0 && resting.energy==45 && a.studioTicks==2,"stop rest keeps other recording");
            Click("Assign 0");
            Click("Close room");OnRoomTapped(1);Click("Assign 0");
            Check(resting.Room==1 && resting.energy==45 && a.studioTicks==2,"immediate work");
            Click("Close room");
        }
#endif
    }
}
