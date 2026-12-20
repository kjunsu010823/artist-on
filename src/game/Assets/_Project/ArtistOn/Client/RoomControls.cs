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
            var sheet=Plate(view,"Room controls",w-width,h-height,width,height,Theme.Hex(0x151B2B),0);
            var close=Btn(sheet,"",width-77,10,58,58,Close);
            close.name="Close room";
            Ui.Icon(close.transform,"close",26,Theme.Ink,16,16);
            Txt(sheet,Rooms[roomId],31,Theme.Ink,21,9,120,56,true);
            Txt(sheet,"Lv."+a.rooms[roomId],21,Mint,137,12,72,52,true);
            wallet=Txt(sheet,Cash(a.money)+" 원",21,Theme.Amber,width-309,12,214,52,true);
            wallet.alignment=TextAnchor.MiddleRight;

            float inner=width-40;
            var header=Plate(sheet,"Room activity",20,78,inner,87,Theme.Hex(0x1A343D));
            var summary=Txt(header,"",24,Mint,17,5,inner-183,42,true);
            var detail=Txt(header,"",18,Theme.Ink,17,45,inner-34,34);
            roomTimer=Txt(header,"",20,Mint,inner-166,6,148,41,true);
            roomTimer.alignment=TextAnchor.MiddleRight;
            RectTransform studioFill=null;
            if(roomId==3)
            {
                var bar=Ui.Place(Ui.Bar(header,0,Mint,6),17,76,inner-34,6);
                studioFill=(RectTransform)bar.GetChild(0);
                Ui.Place(detail.rectTransform,17,40,inner-34,32);
            }
            refreshRoom=()=>{
                var active=a.artists.Where(x=>x.Room==roomId).ToArray();
                int n=active.Length;
                summary.text=roomId switch {
                    0=>"관리직  "+a.staff.Count(x=>x>=0)+" / 4명",
                    1=>"외주 진행  "+n+" / 4명",
                    2=>"연습 중  "+n+" / 4명",
                    3=>"정기 녹음  "+n+" / 4명",
                    _=>"회복 중  "+n+" / 4명"
                };
                detail.text=roomId switch {
                    0=>"공용 보관함  "+a.puzzle.blocks.Count(b=>b.owner<0)+" / "+Puzzles.StorageCapacity(a,a.rooms[0])+"개",
                    1=>"분당 보수  "+Cash(active.Sum(a.Work))+"원    ·    퍼즐을 맞춰 수익을 높이세요.",
                    2=>n==0?"세션을 눌러 연습할 파트를 정하세요.": "30초마다  +"+active.Sum(a.LessonXp).ToString("0.##")+" EXP    ·    연습비  "+Cash(active.Sum(a.LessonCost))+"원",
                    3=>n==0?"한 명부터 녹음할 수 있어요.":"팀 진행률  "+(100*a.studioTicks/a.Cycle)+"%    ·    누적 녹음 "+a.contracts+"건",
                    _=>"완전 회복 최대 "+FullRestSeconds(a.rooms[4])/60+"분    ·    "+(a.Automated?"회복 후 업무 자동 복귀":"회복 후 대기")
                };
                if(studioFill!=null)studioFill.anchorMax=new Vector2(n==0?0:a.studioTicks/(float)a.Cycle,1);
                UpdateRoomTimer();
            };

            float pitch=(height-260)/4;
            for(int i=0;i<4;i++)
            {
                if(roomId==0 && i==1 && a.rank==0)
                {
                    StaffUnlock(sheet,20,177+pitch,inner,Math.Min(pitch*2-8,214));
                    break;
                }
                var row=Plate(sheet,"Room slot "+i,20,177+i*pitch,inner,pitch-8,Theme.Raised,14);
                if(roomId==0)StaffSlot(row,i);
                else if(i<a.artists.Count)ArtistSlot(row,a.artists[i]);
                else
                {
                    float mid=row.rect.height/2;
                    Ui.Icon(row,"userplus",27,Theme.Muted,27,mid-14);
                    Txt(row,"남은 자리  "+(4-i)+"명",21,Theme.Muted,89,mid-23,inner-245,46,true);
                    Btn(row,"영입하기",inner-130,mid-27,118,54,()=>Go(Page.Scout),3);
                    break;
                }
            }
            var label=roomId switch {0=>"아티스트 영입",1=>"외주 퍼즐",2=>"트레이너 관리",3=>"정식 발매",_=>"시설 관리"};
            string tip=roomId switch {
                0=>"관리직을 채용하거나 승급하세요.",
                1=>"퍼즐을 배치하고 외주를 시작하면 보수를 받아요.",
                2=>"멤버마다 다른 세션을 연습할 수 있어요.",
                3=>"정식 발매는 1~4명, 곡 해금은 4명이 필요해요.",
                _=>"다른 방에 배정하면 바로 이동해요."
            };
            Txt(sheet,tip,17,Theme.Muted,22,height-79,width-234,62);
            Btn(sheet,label+"   ›",width-205,height-77,185,60,()=>{
                if(roomId==4){Construction(4);return;}
                Go(roomId switch {0=>Page.Scout,1=>Page.PuzzleRoster,2=>Page.Office,_=>Page.Studio});
            },roomId==3?1:2);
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
            foreach(var x in a.artists)
            {
                if(x.Room!=roomId)continue;
                if(roomId==4)
                {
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
            if(seconds==0){roomTimer.text="대기 중";return;}
            roomTimer.text=(roomId==4?"회복 ":roomId==3?"완료 ":"정산 ")+RemainingTime(seconds);
        }

        void StaffUnlock(RectTransform parent,float x,float y,float width,float height)
        {
            var tile=Plate(parent,"Staff requirement",x,y,width,height,Theme.Raised,14);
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
            Txt(row,Staff[i],21,Theme.Ink,17,mid-29,120,33,true);
            Txt(row,grade<0?"미채용":Grades[grade]+" 랭크",17,grade<0?Theme.Muted:Mint,17,mid+1,120,29,true);
            Txt(row,Role[i],19,Theme.Ink,143,mid-29,width-294,32,true);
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
            float side=Mathf.Min(68,row.rect.height-14);
            Ui.Place(Ui.Portrait(row,Portraits.Find(x.name),12),10,mid-side/2,side,side);
            Txt(row,x.name,21,Theme.Ink,87,mid-31,109,34,true);
            var state=Txt(row,"",16,Theme.Muted,87,mid+2,119,29);
            float left=213,body=width-left-144;
            var middle=Plate(row,"Room assignment",left,mid-32,body,64,roomId==2||roomId==1?Theme.Hex(0x313950):Color.clear,10);
            var title=Txt(middle,"",19,Theme.Ink,10,3,body-23,30,true);
            var line=Txt(middle,"",16,Theme.Muted,10,31,body-19,26);
            var progress=Ui.Place(Ui.Bar(middle,0,Mint,4),10,58,body-20,4);
            var fill=(RectTransform)progress.GetChild(0);
            if(roomId==1||roomId==2)
            {
                var hit=Ui.Place(Ui.Node(middle,"Choose "+x.id),0,0,body,64);
                Ui.Touch(hit,()=>{if(roomId==2)ChoosePractice(x);else OpenPuzzle(x);});
                Txt(middle,"›",24,Mint,body-24,5,22,25,true,true);
            }
            var action=Btn(row,"",width-130,mid-28,118,56,()=>ChangeAssignment(x));
            action.name="Assign "+x.id;
            refreshRoom+=()=>{
                bool here=x.Room==roomId;
                bool booked=roomId==3 && x.joinNextRecording;
                int energy=a.CurrentEnergy(x);
                var tint=here?Mint:Theme.Ink;
                row.GetComponent<Image>().color=here?Theme.Hex(0x1D343B):Theme.Raised;
                title.color=tint;
                string job=x.rest>0?"휴식 중":x.job==3?"녹음":Jobs[x.job];
                state.text=roomId>=3?job:job+"  ·  "+energy+"/120";
                float ratio=0;
                switch(roomId)
                {
                    case 1:
                        var (filled,cells)=Puzzles.Progress(a,x);
                        title.text=Cash(a.Work(x))+"원 / 분";
                        line.text="퍼즐  "+filled+" / "+cells+"칸";
                        ratio=cells>0?filled/(float)cells:0;
                        break;
                    case 2:
                        int s=x.session;
                        title.text=Sessions[s]+"   Lv."+(x.Skill(s)+1);
                        line.text=SessionProgress(x,s,out ratio);
                        break;
                    case 3:
                        title.text=here?"녹음 진행 중":booked?"다음 녹음 합류 예정":energy>0?"배정 가능":"체력 1 필요";
                        if(booked)title.color=Mint;
                        line.text="체력 "+energy+" / 120";
                        ratio=energy/120f;
                        break;
                    default:
                        title.text=here?"회복 중  "+RemainingTime(a.RestSecondsLeft(x)):energy==120?"최대 체력":"휴식 가능";
                        if(here)state.text=a.Automated && x.job>0 && x.job<4?Jobs[x.job]+" 복귀":"회복 후 대기";
                        line.text="체력  "+energy+" / 120";
                        ratio=energy/120f;
                        break;
                }
                fill.anchorMax=new Vector2(ratio,1);
                bool on=here||booked;
                action.interactable=roomId!=4 || here || energy<120;
                string verb=roomId==4?(here?"휴식 중지":energy==120?"회복 완료":"휴식 시작"):
                    roomId==1 && !on && a.Work(x)<=0?"퍼즐 배치":
                    booked?"예약 취소":here?"중지":roomId==2?"연습 시작":roomId==1?"외주 시작":"녹음 시작";
                SetOption(action,verb,!on,true);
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
