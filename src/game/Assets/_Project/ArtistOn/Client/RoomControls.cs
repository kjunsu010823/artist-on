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
            if(roomId==4)UiMotion.Attach(close);
            Ui.Icon(close.transform,"close",28,Theme.Ink,18,18);
            Txt(sheet,Rooms[roomId],32,Theme.Ink,pad,8,110,62,true);
            Txt(sheet,"Lv."+a.rooms[roomId],22,Mint,135,9,80,62,true);
            wallet=Txt(sheet,Cash(a.money)+" 원",22,Theme.AmberTop,width-337,3,234,38,true);
            var rate=Txt(sheet,"",19,Theme.Muted,215,39,width-318,32,true);
            rate.alignment=TextAnchor.MiddleRight;
            rate.name="Net per minute";
            wallet.alignment=TextAnchor.MiddleRight;

            // 진행률, 타이머, 팀 전체 수익은 목록 위에 한 번만 표시한다.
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
                var rates=a.Income();
                var net=rates.Net;
                rate.color=RateColor(net);
                rate.text="예상 순수익  "+SignedRate(net)+"/분";
                Ui.FitAmount(rate,19);
                var active=a.artists.Where(x=>x.Room==roomId).ToArray();
                int n=active.Length;
                summary.text=roomId switch {
                    0=>"관리직  "+a.staff.Count(x=>x>=0)+" / 4명",
                    1=>"외주 중  "+n+" / 4명",
                    2=>"연습 중  "+n+" / 4명",
                    3=>a.Producing?"정식 제작  4 / 4명":"정기 녹음  "+n+" / 4명",
                    _=>"회복 중  "+n+" / 4명"
                };
                detail.text=roomId switch {
                    0=>"공용 보관함  "+a.puzzle.blocks.Count(b=>b.owner<0)+" / "+Puzzles.StorageCapacity(a,a.rooms[0])+"칸",
                    1=>n==0?"외주 퍼즐에 블록을 놓고 일을 시작하세요.":"분당 수입  "+Cash(active.Sum(a.Work))+"원",
                    2=>n==0?"멤버를 선택하고 연습할 파트를 정하세요.": "연습비  "+SignedRate(-rates.tuition)+"/분    ·    30초마다  +"+active.Sum(a.LessonXp).ToString("0.##")+" EXP",
                    3=>a.Producing?("예상 발매 순수익  "+SignedRate(a.QuoteRelease(a.fixedParts,Now).profit)+
                        (a.WaitingForRest?"  ·  회복 후 자동 재개":$"  ·  진행률 {100*a.studioTicks/a.Cycle}%")):
                        n==0?"한 명부터 녹음할 수 있어요.":"팀 진행률  "+(100*a.studioTicks/a.Cycle)+"%    ·    평균 "+SignedRate(rates.Studio)+"/분",
                    _=>"완전 회복 최대 "+FullRestSeconds(a.rooms[4])/60+"분    ·    "+(a.Automated?"회복 후 자동 복귀":"회복 후 대기")
                };
                if(roomId==3)Ui.FitAmount(detail,20);
                if(studioFill!=null)studioFill.anchorMax=new Vector2(n==0?0:a.studioTicks/(float)a.Cycle,1);
                UpdateRoomTimer();
            };

            if(roomId>0)
            {
                ShowSeatPanel(sheet,pad,inner,height);
                refreshRoom();
                return;
            }
            var list=Ui.Place(Ui.Node(sheet,"Roster"),pad,176,inner,height-268);
            StaffCards(list,inner,height-268);
            RoomShortcut(sheet,inner,height);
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
            {
                if(details.member.energy==1)BindMember();
                else BindStamina(details);
            }
            else if(page==Page.Artists)RefreshArtistRoster();
        }

        void UpdateRoomTimer()
        {
            if(!roomTimer)return;
            if(roomId==3 && a.Producing && (a.WaitingForRest || a.studioTicks>=a.Cycle))
            {
                roomTimer.text=a.WaitingForRest?"체력 회복 중":"제작비 대기";
                return;
            }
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
            if(seconds==0){roomTimer.text="";return;}
            roomTimer.text=(roomId==4?"다음 회복까지 ":roomId==3?"완료까지 ":"정산 ")+RemainingTime(seconds);
        }

        static string SessionProgress(Artist x,int session,out float ratio)
        {
            int level=x.Skill(session),cap=x.Cap(session);
            int limit=level==3?cap:Math.Min(cap,SessionSteps[level+1]);
            ratio=x.xp[session]>=cap?1:Mathf.InverseLerp(SessionSteps[level],limit,(float)x.xp[session]);
            return x.xp[session]>=cap?"MAX":$"{(int)x.xp[session]:N0} / {limit:N0} EXP";
        }

        void OpenPuzzle(Artist x){artist=x.id;Go(Page.Puzzle);}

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

        void WithRecordingWarning(Artist x,int next,Action perform,Artist outgoing=null,Action reserved=null)
        {
            if(recordingWarning!=null || RewardsOpen)return;
            if(a.Producing && (next==3 || a.Held(x) || a.Held(outgoing)))
            {
                view.SetAsLastSibling();
                Confirm("제작을 취소하시겠습니까?\n진행률을 초기화하고 네 자리를 다시 편성합니다.",()=>{
                    if(!a.Producing){Notify("이미 발매가 끝났어요.");return;}
                    a.EndProduction();
                    Save();
                    Go(Page.Studio);
                });
                return;
            }
            if(next>0 && next<4 && a.CurrentEnergy(x)<1)
            {
                Notify(x.rest>0?"체력이 1 이상이면 바로 이동할 수 있어요.":"휴게실에서 체력을 회복해 주세요.");
                return;
            }
            bool entering=next==3 && x.Room!=3;
            bool leaving=x.Room==3 && next!=3;
            bool active=a.RegularRecordingActive;
            bool joining=entering && active;
            bool starting=entering && !active;
            bool queued=a.artists.Any(member=>member.joinNextRecording);
            if((!entering && !leaving) || (next==4 && (x.rest>0 || x.energy>=120)))
            {
                perform();
                return;
            }
            // People uses a retained sheet which can be a later sibling of the page.
            view.SetAsLastSibling();
            recordingWarning=Plate(view,"Recording warning",0,0,w,h,Theme.Hex(0x050812,.81f),0);
            recordingWarning.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(w-44,640);
            bool canBook=joining && outgoing==null && x.rest==0 && !x.joinNextRecording;
            bool keepBooking=joining && outgoing==null && x.rest==0 && x.joinNextRecording;
            bool offerReservation=canBook || keepBooking;
            float height=offerReservation?486:344;
            var card=Plate(recordingWarning,"Recording change",(w-width)/2,(h-height)/2,width,height,Theme.Surface,22);
            int ticks=a.studioTicks;
            long completed=a.contracts;
            int source=x.Room;
            bool booked=x.joinNextRecording;
            Txt(card,starting?x.name+"  ·  정기 녹음 시작":joining?x.name+"  ·  언제 합류할까요?":"팀의 정기 녹음이 초기화돼요",
                28,Theme.Ink,24,17,width-48,46,true);
            Txt(card,starting?"녹음 주기 "+RemainingTime(a.Cycle*30)+"  ·  회당 체력 −"+a.Cycle:
                ticks==0?"현재 진행률 0%  ·  변경하면 새 편성으로 시작해요.":
                $"지금 변경하면 팀 진행률  {100*ticks/a.Cycle}%  →  0%",22,Theme.Amber,24,75,width-48,43,true);
            var from=a.Income();
            var to=a.Income(x,next,outgoing);
            var immediate=Txt(card,"예상 순수익  "+SignedRate(from.Net)+" → "+SignedRate(to.Net)+"/분    "+RateChange(from.Net,to.Net),
                20,RateColor(to.Net-from.Net),24,116,width-48,39,true);
            immediate.name="Immediate income";
            Ui.FitAmount(immediate,20);
            bool QuoteChanged()=>a.contracts!=completed || a.studioTicks!=ticks || active!=a.RegularRecordingActive ||
                from.Net!=a.Income().Net || to.Net!=a.Income(x,next,outgoing).Net;
            bool MemberChanged()=>x.Room!=source || x.joinNextRecording!=booked || !a.artists.Contains(x);
            bool RefreshQuote(bool changed)
            {
                if(MemberChanged())
                {
                    Notify("멤버의 배정 상태가 바뀌었어요. 다시 선택하세요.");
                    refreshRoom?.Invoke();
                    return true;
                }
                if(!changed)return false;
                // 정기 발매가 완료되어 새 회차로 넘어가면 현재 팀과 수익으로 안내를 갱신한다.
                WithRecordingWarning(x,next,perform,outgoing,reserved);
                return true;
            }
            string action=next==0?"업무 중지":Jobs[next]+" 시작";
            string reset=queued?"팀의 다음 녹음 예약도 취소돼요.":"";
            if(offerReservation)
            {
                var later=a.AfterBooking(x);
                string forecast=later.HasValue?"합류 후 예상 "+SignedRate(later.Value.Net)+"/분":"제작비나 체력이 부족해 합류가 어려워요.";
                var bookingIncome=Txt(card,(keepBooking?"예약 유지 시":"예약 시")+" 지금은 변동 없음   ·   "+forecast,20,Mint,24,168,width-48,44,true);
                bookingIncome.name="Booking income";
                Ui.FitAmount(bookingIncome,20);
                Txt(card,"업무를 바꾸거나 휴식에 들어가면 예약이 취소돼요.",19,Theme.Muted,24,213,width-48,41);
                Btn(card,keepBooking?"예약 유지":"다음 녹음에 합류 예약",24,265,width-48,72,()=>{
                    if(!DismissRecordingWarning())return;
                    if(RefreshQuote(QuoteChanged() || later?.Net!=a.AfterBooking(x)?.Net))return;
                    if(keepBooking)return;
                    if(!a.BookRecording(x))
                    { Notify("녹음 상태가 바뀌었어요. 다시 선택하세요.");return; }
                    bool saved=TrySave();
                    if(page==Page.Room){reserved?.Invoke();refreshRoom();}
                    else if(page==Page.People)OpenRoom(3);
                    if(saved)TransferNotice(x,a.Income().Net,"다음 녹음 예약");
                },2);
                if(queued)Txt(card,"지금 초기화하면 "+reset,18,Theme.Amber,24,343,width-48,36);
            }
            else
            {
                string note=starting?"다음 녹음 예약은 진행 중인 팀이 있을 때 선택할 수 있어요.":
                    joining?(outgoing!=null?"빈 녹음 슬롯을 선택하면 합류 예약을 할 수 있어요.":
                    "휴식이 끝난 후 다음 녹음에 합류 예약할 수 있어요."):reset;
                Txt(card,starting?note:x.name+"  ·  "+action+"\n"+note,20,Theme.Ink,24,158,width-48,74);
            }
            float side=(width-60)/2;
            Btn(card,"취소",24,height-97,side,70,()=>{DismissRecordingWarning();if(page==Page.Room && !review)refreshRoom();},
                offerReservation || starting?0:2);
            Btn(card,starting?"녹음 시작":"초기화하고 변경",36+side,height-97,side,70,()=>{
                if(!DismissRecordingWarning())return;
                if(RefreshQuote(QuoteChanged()))return;
                perform();
            },starting?1:0);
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
            singer.energy=80;
            Check(test.BookRecording(guest) && test.studioTicks==0,"reserve in the first interval");
            Check(test.Assign(singer,4) && !guest.joinNextRecording,"manual rest resets a queued team at zero progress");
            singer.rest=0;singer.energy=120;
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
            void Assign(int id)
            {
                if(seatPanel.pos>=0)Click("Seat back");
                var x=a.Find(id);
                int seat=SeatOf(InRoom(x)?x:null);
                Click("Room slot "+seat);
                if(!InRoom(x))Click("Candidate "+id);
                Click("Apply seat");
            }
            var home=view;
            for(int r=0;r<5;r++)
            {
                OnRoomTapped(r);
                Check(page==Page.Room && roomId==r && scene.gameObject.activeSelf &&
                    view.GetComponentsInChildren<RectTransform>().Count(t=>t.name.StartsWith("Room slot "))==4 &&
                    view.GetComponentsInChildren<Button>().Count(b=>b.name=="영입하기")==(r==0?0:1),
                    "open "+r);
                Click("Close room");
                Check(page==Page.Home && view==home && refreshRoom==null,"close "+r);
            }
            for(int i=1;i<4;i++)a.artists.Add(new Artist{id=i,name=Names[i]});
            OnRoomTapped(2);
            Assign(0);Click("Practice session 5");Click("취소");
            Check(a.artists[0].job==1 && a.artists[0].session==0,"cancel lesson");
            for(int i=0;i<4;i++)
            {
                Assign(i);
                Click("Practice session "+(i+1));Click("Apply practice");
            }
            a.Advance(a.clock+30);
            refreshRoom();
            Check(a.artists.All(x=>x.job==2 && x.session==x.id+1 && x.xp[x.session]>0),"four independent sessions");
            Click("Room slot "+SeatOf(a.Find(1)));Click("Edit member");Click("Practice session 5");Click("Apply practice");
            Check(a.artists[1].session==5 && a.artists[1].ticks==1 && a.artists[0].session==1,"change without resetting progress");
            Assign(2);Click("Close room");OnRoomTapped(3);Assign(2);
            Check(recordingWarning && a.Find(2).Room!=3,"first recording confirmation");
            Click("녹음 시작");
            Check(a.artists[2].job==3 && a.artists.Count(x=>x.job==3)==1,"solo recording");
            a.studioTicks=6;
            refreshRoom();
            Assign(1);Click("취소");
            Check(a.artists[1].job==2 && a.studioTicks==6,"cancel joining recording");
            Assign(1);Click("다음 녹음에 합류 예약");
            Check(a.artists[1].joinNextRecording && a.artists[1].job==2 && a.studioTicks==6,"book without interrupting");
            Assign(1);
            Check(!a.artists[1].joinNextRecording && a.artists[1].job==2 && a.studioTicks==6,"cancel booking");
            CheckRecordingBookings();
            Assign(2);
            Check(DismissRecordingWarning() && a.artists[2].job==3 && a.studioTicks==6,"cancel stopping recording");
            Assign(1);Click("초기화하고 변경");
            Check(a.artists[1].job==3 && a.studioTicks==0,"confirmed recording change");
            Assign(1);Click("초기화하고 변경");
            var resting=a.artists[0];
            resting.energy=45;
            Click("Close room");OnRoomTapped(4);Assign(0);
            Check(resting.Room==4 && resting.job==2 && a.CurrentEnergy(resting)==45,"rest keeps previous job");
            Click("Close room");OnRoomTapped(2);Assign(0);Click("Practice session 3");Click("Apply practice");
            Check(resting.Room==2 && resting.rest==0 && resting.session==3 && resting.energy==45,"immediate practice");
            Click("Close room");OnRoomTapped(4);Assign(0);
            a.studioTicks=6;
            Click("Close room");OnRoomTapped(3);Assign(0);
            Check(recordingWarning && !recordingWarning.GetComponentsInChildren<Button>().Any(b=>b.name=="다음 녹음에 합류 예약"),
                "rest cannot create a booking");
            Click("취소");
            Check(resting.Room==4 && resting.job==2 && a.studioTicks==6,"cancel preserves rest and recording");
            Assign(0);Click("초기화하고 변경");
            Check(resting.Room==3 && resting.energy==45 && a.studioTicks==0,"immediate recording");
            Click("Close room");OnRoomTapped(4);Assign(0);
            Click("초기화하고 변경");
            a.studioTicks=2;
            Assign(0);
            Check(resting.Room==0 && resting.energy==45 && a.studioTicks==2,"stop rest keeps other recording");
            Assign(0);
            Click("Close room");OnRoomTapped(1);Assign(0);
            Check(resting.Room==1 && resting.energy==45 && a.studioTicks==2,"immediate work");
            Click("Close room");
        }
#endif
    }
}
