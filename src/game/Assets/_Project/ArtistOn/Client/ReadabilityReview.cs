#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] ReadabilityShots = {
            "Home", "Office", "Work", "Practice", "Recording", "Lounge", "Rookie", "Manage",
            "Choose", "Warning", "Booked", "StartWork", "Release", "People", "PeopleTraining", "PeopleAssign", "Artists", "ScoutStaff", "Build",
            "Staff", "Finance", "Profile", "Alerts", "Options", "Scout", "Offers", "Local",
            "Locked", "Held", "OnlineOpen", "OnlineLeading", "OnlineBid", "OnlineRaise",
            "OnlinePoor", "OnlineLarge", "OnlineRevised", "OnlineClosed", "OnlinePreview",
            "OnlineStart", "OnlineFirst", "OnlineFull", "CoolDown", "StaffFull", "OfficeFull", "LowCash",
            "HallIntro","HallBudget","HallBudgetDeficit","HallBudgetZero","HallBudgetReentry","HallMail","HallPreEntry","HallWait","HallOpen","HallStart","HallBid","HallSecondBid","HallFinal","HallImpact","HallPoor","HallUnsold","HallExtend","HallWon","HallNext","HallSkills"
        };

        static readonly string[] SlotShots={
            "Office","OfficeFull","Work","Practice","Recording","Lounge","Rookie",
            "PickWork","PickPractice","PickRecording","PickLounge","Single","SeatChange","Booked","FullTeam","NoIdle"
        };
        void TapSeat(string key)
        {
            var b=view.GetComponentsInChildren<Button>().SingleOrDefault(t=>t.name==key && t.IsInteractable());
            if(b==null)throw new InvalidOperationException("Missing active control "+key);
            b.onClick.Invoke();
        }
        void ReviewSeatJoin()
        {
            TapSeat("Room slot "+SeatOf(null));
            TapSeat("Candidate 0");
            TapSeat("Apply seat");
        }
        void ReviewMenu(string label)
        {
            if(label.StartsWith("Hall",StringComparison.Ordinal)){ReviewExchange(label);return;}
            if(label.StartsWith("Online",StringComparison.Ordinal))
            {
                view.gameObject.SetActive(false);
                scene.gameObject.SetActive(false);
                MusicTycoon.Features.Auction.AuctionReview.Draw(safe,w,h,label.Substring(6).ToLowerInvariant());
                return;
            }
            switch(label)
            {
                case "PickWork":case "PickPractice":case "PickRecording":case "PickLounge":
                case "Single":case "SeatChange":case "FullTeam":case "NoIdle":
                    int room=label switch {"PickWork"=>1,"PickPractice"=>2,"PickLounge"=>4,_=>3};
                    a.studioTicks=0;
                    foreach(var x in a.artists)
                    {
                        x.rest=0;
                        x.energy=100-x.id*18;
                        x.job=x.id switch {0=>room,1=>2,2=>1,_=>0};
                        if(room==4 && x.id==0){x.job=2;x.rest=10;}
                        if(label=="FullTeam")x.job=3;
                        if(label=="NoIdle" && x.id==3)x.job=2;
                    }
                    OnRoomTapped(room);
                    if(label=="SeatChange")TapSeat("Room slot 0");
                    else if(label!="Single" && label!="FullTeam")TapSeat("Room slot "+SeatOf(null));
                    break;
                case "People": case "PeopleTraining": case "PeopleAssign":
                    OpenMember(a.Find(3),Page.Home);
                    if(label!="People")SelectMemberTab(label=="PeopleTraining"?1:2);
                    break;
                case "Artists": Go(Page.Artists); break;
                case "ScoutStaff":
                    a.staff[1]=1;
                    ShowStaffInfo(1);
                    break;
                case "Build": Construction(); break;
                case "Staff": Go(Page.Office); break;
                case "Finance": Go(Page.Money); break;
                case "Profile": Go(Page.Profile); break;
                case "Alerts": Go(Page.Alerts); break;
                case "Options": Go(Page.Options); break;
                case "Scout": Go(Page.Scout); break;
                case "Offers":
                    a.rank=3; a.rooms[0]=3; a.staff[1]=3;
                    a.money=25000000000L; a.premium=true;
                    a.offers.Clear();
                    for(int i=0;i<5;i++)a.offers.Add(new Resume{id=i%4,grade=i%4,original=i%4});
                    Go(Page.Scout); break;
                case "Locked": Go(Page.Auction); break;
                case "OfficeFull": case "StaffFull":
                    a.rank=2;
                    for(int i=0;i<4;i++)a.staff[i]=i-1;
                    if(label=="OfficeFull")OnRoomTapped(0); else Go(Page.Office);
                    break;
                case "CoolDown": case "LowCash": case "Local": case "Held":
                    a.rank=3; a.money=25000000000L; bidUnits=2;
                    if(label=="CoolDown"){a.nextBid=Now+2980;a.settlement="세이지 잠재 S 계약 완료";}
                    if(label=="LowCash")a.money=100;
                    if(label=="Held" && a.Bid(Agency.Lot(Now,0),Agency.StartingBid+Agency.Increment*bidUnits,Now)!="")
                        throw new InvalidOperationException("Failed to seed local deposit");
                    Go(Page.Auction); break;
            }
        }

        void CheckLoungeCard(Transform card,Artist x)
        {
            var gauge=card.Find("Lounge energy");
            var bar=gauge.Find("Bar/Value").GetComponent<Image>();
            int amount=a.CurrentEnergy(x);
            float fraction=amount/120f;
            var text=card.GetComponentsInChildren<Text>();
            var art=card.GetComponentInChildren<MusicTycoon.Core.UI.Kit.Picture>();
            if(!art || !art.Texture || !text.Any(t=>t.text==x.name) ||
                !text.Any(t=>t.text.StartsWith(Agency.Rooms[x.Room],StringComparison.Ordinal)) ||
                gauge.Find("Energy amount").GetComponent<Text>().text.Replace(" ","")!=amount+"/120" ||
                !Mathf.Approximately(bar.rectTransform.anchorMax.x,fraction) ||
                bar.color!=LoungeGauges.EnergyColor(fraction) || bar.raycastTarget)
                throw new InvalidOperationException("Lounge data mismatch for "+x.name);
        }
        void CheckLiveSeats(string label)
        {
            void Expect(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException("Seat "+label+": "+message);
            }
            bool Allowed(string name)=>view.GetComponentsInChildren<Button>().Any(b=>b.name==name && b.IsInteractable());
            var singer=a.Find(0);
            var navy=a.Find(3);
            if(label=="SeatChange")
            {
                TapSeat("Candidate 3");
                a.studioTicks=4;refreshRoom();
                TapSeat("Apply seat");
                Expect(recordingWarning!=null && !Allowed("다음 녹음에 합류 예약"),"swap cannot queue a duplicate");
                TapSeat("취소");
                Expect(singer.Room==3 && navy.Room==0 && a.studioTicks==4,"cancel swap");
                TapSeat("Apply seat");TapSeat("초기화하고 변경");
                Expect(singer.Room==0 && navy.Room==3 && SeatOf(navy)==0 && a.studioTicks==0,"confirmed swap");
                TapSeat("Room slot 3");
                Expect(seatPanel.selected==singer,"recommendation after swap");
                TapSeat("Apply seat");TapSeat("초기화하고 변경");
                Expect(SeatOf(singer)==3 && SeatOf(navy)==0,"non-contiguous additions");
                TapSeat("Room slot 0");TapSeat("Apply seat");TapSeat("초기화하고 변경");
                Expect(SeatOf(singer)==3 && navy.Room==0,"preserve remaining seat");
            }
            else if(label=="Lounge")
            {
                int slot=SeatOf(navy);
                Expect(slot>=0,"resting member");
                CheckLoungeCard(seatPanel.body.Find("Room slot "+slot),navy);
                TapSeat("Room slot "+slot);
                var target=seatPanel.body;
                navy.energy+=1;refreshRoom();
                Expect(target!=null && target==seatPanel.body && Allowed("Apply seat"),"timer replaced hit target");
                CheckLoungeCard(target.Find("Lounge selection/Artist card"),navy);
                foreach(var x in a.artists)
                    CheckLoungeCard(target.GetComponentsInChildren<Button>().Single(b=>b.name=="Candidate "+x.id).transform,x);
                TapSeat("Apply seat");
                Expect(navy.Room==0 && navy.energy==63,"stop rest");
                navy.energy=120;refreshRoom();
                TapSeat("Room slot "+slot);TapSeat("Candidate 3");
                Expect(!Allowed("Apply seat"),"full stamina");
                CheckLoungeCard(seatPanel.body.Find("Lounge selection/Artist card"),navy);
                navy.energy=0;refreshRoom();
                Expect(Allowed("Apply seat"),"exhausted member can rest");
                CheckLoungeCard(seatPanel.body.Find("Lounge selection/Artist card"),navy);
                TapSeat("Apply seat");
                Expect(navy.Room==4 && SeatOf(navy)==slot,"rest assignment");
                CheckLoungeCard(seatPanel.body.Find("Room slot "+slot),navy);
            }
            else if(label=="Practice")
            {
                TapSeat("Room slot "+SeatOf(singer));TapSeat("Edit member");
                a.Assign(singer,3);
                TapSeat("취소");
                Expect(SeatOf(singer)<0 && seatPanel.pos<0 && singer.Room==3,"dismissal after job changed");
                TapSeat("Room slot "+SeatOf(navy));TapSeat("Candidate 0");
                TapSeat("Apply seat");TapSeat("취소");
                Expect(navy.Room==2 && singer.Room==3,"cancel practice replacement");
            }
            else if(label=="Work")
            {
                TapSeat("Room slot "+SeatOf(singer));TapSeat("Candidate 3");
                TapSeat("Apply seat");
                Expect(page==Page.Puzzle && puzzleSeat!=null && singer.Room==1,"pending puzzle");
                Go(puzzleOrigin);
                Expect(singer.Room==1 && puzzleSeat==null && navy.Room==4,"puzzle exit");
            }
            else if(label=="Single")
            {
                a.music.genre=1;
                Go(Page.Room);
                Expect(RecordingPart(1)==4 && RecordingPart(2)==5 && RecordingPart(3)==3,"genre parts");
                a.Assign(a.Find(1),0);
                a.Find(1).xp[5]=120;
                refreshRoom();
                TapSeat("Room slot 2");
                Expect(seatPanel.selected==a.Find(1),"session proficiency before energy");
                TapSeat("Candidate 3");TapSeat("Apply seat");TapSeat("초기화하고 변경");
                Expect(SeatOf(navy)==2 && navy.Room==3,"suggestions do not lock parts");
            }
            else if(label=="Office")
            {
                a.rank=0;
                for(int i=0;i<4;i++)a.staff[i]=0;
                Go(Page.Room);
                Expect(view.GetComponentsInChildren<RawImage>().Count(t=>t.name=="Staff portrait" && t.texture!=null)==5,
                    "four founding employees plus preview");
            }
            else return;
            Debug.Log("LIVE SEATS PASS "+label+" width="+w);
        }

        void CheckMenuInteraction(string label)
        {
            void Tap(string key)
            {
                var control=view.GetComponentsInChildren<Button>().Single(t=>t.name==key && t.interactable);
                control.onClick.Invoke();
            }
            if(label=="Artists")
            {
                if(roster.cards.Count!=a.artists.Count)throw new InvalidOperationException("Roster members");
                Tap("Artist filter 4");
                if(roster.cards.Count!=1 || rosterArtist!=3)throw new InvalidOperationException("Roster status filter");
                Tap("Roster detail");
                if(page!=Page.People || details.member!=a.Find(3) || memberTab!=0)
                    throw new InvalidOperationException("Roster detail origin");
                details.tabs[1].onClick.Invoke();
                int oldJob=details.member.Room;
                details.lines[0].face.GetComponent<Button>().onClick.Invoke();
                if(details.member.session!=0 || details.member.Room!=oldJob)throw new InvalidOperationException("Training selection");
                details.tabs[2].onClick.Invoke();
                details.jobs[0].onClick.Invoke();
                if(details.member.Room!=oldJob || details.selectedJob!=0)throw new InvalidOperationException("Assignment preview");
                CloseMember();
                if(page!=Page.Artists || rosterFilter!=4 || rosterArtist!=3)throw new InvalidOperationException("Roster return");
                Tap("Roster recruit");
                if(page!=Page.Scout || scoutOrigin!=Page.Artists)throw new InvalidOperationException("Roster recruit entry");
                Tap("돌아가기");
                if(page!=Page.Artists || rosterFilter!=4)throw new InvalidOperationException("Recruit return");
                Tap("Artist filter -1");
                Tap("Roster auction");
                if(page!=Page.Exchange || exchangeOrigin!=Page.Artists)throw new InvalidOperationException("Roster marketplace");
                ExchangeBack();
                if(page!=Page.Artists)throw new InvalidOperationException("Roster marketplace return");
                Debug.Log($"ARTIST ROSTER PASS width={w}");
                return;
            }
            if(label=="ScoutStaff")
            {
                if(!StaffInfoOpen)throw new InvalidOperationException("Scout staff info");
                staffInfo.GetComponentsInChildren<Button>().Single(b=>b.name=="Scout recruitment").onClick.Invoke();
                if(page!=Page.Scout || StaffInfoOpen)throw new InvalidOperationException("Scout NPC recruitment");
                Tap("돌아가기");
                if(page!=Page.Home)throw new InvalidOperationException("Scout NPC return");
                Debug.Log($"SCOUT NPC PASS width={w}");
                return;
            }
            if(label is "Single" or "FullTeam" or "Booked" or "Recording")
            {
                for(int i=0;i<4;i++)
                {
                    var seat=view.GetComponentsInChildren<Button>().Single(b=>b.name=="Room slot "+i);
                    var part=RecordingPart(i);
                    if(!seat.GetComponentsInChildren<Text>().Any(t=>t.text==Agency.Sessions[part]) ||
                        !seat.GetComponentsInChildren<Image>().Any(img=>img.name=="Icon "+SessionIcons[part] && img.sprite!=null))
                        throw new InvalidOperationException("Missing recording session "+i);
                }
                if(label=="Booked" && !view.GetComponentsInChildren<Text>().Any(t=>t.text=="다음 합류"))
                    throw new InvalidOperationException("Missing booking indicator");
                CheckLiveSeats(label);
                Debug.Log("RECORDING SEATS PASS "+label+" width="+w);
                return;
            }
            if(label.StartsWith("Pick",StringComparison.Ordinal) || label=="NoIdle")
            {
                bool idle=label!="NoIdle";
                int count=view.GetComponentsInChildren<RectTransform>().Count(n=>n.name=="Seat recommendation");
                if(count!=(idle?1:0) || seatPanel.selected!=(idle?a.Find(3):null))
                    throw new InvalidOperationException("Unexpected recommendation "+label);
                if(!view.GetComponentsInChildren<Button>().Any(b=>b.name=="Candidate 0" && !b.interactable))
                    throw new InvalidOperationException("Duplicate seat permitted");
                TapSeat("Seat back");
                if(a.Find(0).Room!=roomId || idle && a.Find(3).Room!=0)throw new InvalidOperationException("Suggestion moved an artist");
                Debug.Log("SEAT PICK PASS "+label+" width="+w);
                return;
            }
            if(label is "Office" or "OfficeFull" or "StaffFull")
            {
                var cards=view.GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("Staff card ")).ToArray();
                if(cards.Length!=4 || view.GetComponentsInChildren<RawImage>().Any(i=>i.name=="Staff portrait" && i.texture==null))
                    throw new InvalidOperationException("Staff portraits or cards");
                if(label=="OfficeFull" || label=="StaffFull")
                {
                    if(view.GetComponentsInChildren<RectTransform>().Count(n=>n.name=="Staff recommendation")!=1)
                        throw new InvalidOperationException("Staff suggestion");
                    TapSeat("Staff card 2");
                    if(view.GetComponentsInChildren<Button>().Single(b=>b.name=="Staff action 2").interactable)
                        throw new InvalidOperationException("Promotion without funds");
                    int id=label=="OfficeFull"?0:1;
                    TapSeat("Staff card "+id);
                    TapSeat("Staff action "+id);
                    if(a.staff[id]!=id || a.money!=(id==0?900000:700000))
                        throw new InvalidOperationException("Hire or promotion");
                }
                else
                {
                    TapSeat("Staff card 1");
                    TapSeat("Staff action 1");
                    if(page!=Page.Profile)throw new InvalidOperationException("Staff rank route");
                    CheckLiveSeats(label);
                }
                Debug.Log("STAFF CARDS PASS "+label+" width="+w);
                return;
            }
            CheckLiveSeats(label);
            long balance=a.money;
            if(label=="Manage")
            {
                Tap("경매장");
                if(page!=Page.Exchange || exchangeOrigin!=Page.Home)throw new InvalidOperationException("Auction route");
                Tap("돌아가기");
                if(page!=Page.Home)throw new InvalidOperationException("Auction return");
            }
            else if(label=="Local")
            {
                int bid=bidUnits;
                Tap("Select 1");
                Tap("+ 5만");
                if(lot!=1 || bidUnits!=bid+1)throw new InvalidOperationException("Auction selection");
                Tap("− 5만");
                if(bidUnits!=bid)throw new InvalidOperationException("Auction step");
                Tap(Agency.Names[Agency.Lot(Now,1)]+" 입찰하기");
                if(review==null || a.auctionId>=0)throw new InvalidOperationException("Auction confirmation");
                Tap("취소");
                if(review!=null || a.auctionId>=0)throw new InvalidOperationException("Auction cancellation");
            }
            else if(label=="Options")
            {
                Tap("끔");
                if(a.idleDelay!=0)throw new InvalidOperationException("Automatic focus disabled");
                Tap("1분");
                if(a.idleDelay!=60)throw new InvalidOperationException("Automatic focus one minute");
                Tap("10분");
                if(a.idleDelay!=600)throw new InvalidOperationException("Automatic focus ten minutes");
                Tap("3분");Tap("화면 켜 두기");
                if(a.idleDelay!=180 || !a.noSleep) throw new InvalidOperationException("Focus options");
            }
            else return;
            if(balance!=a.money)throw new InvalidOperationException("Unexpected spend in "+label);
            Debug.Log("MENU ROUTE PASS "+label+" width="+w);
        }

        // Inspect final font sizes after best-fit and wrapping.
        void ReviewType(string file,string screen,RectTransform area=null)
        {
            int minimum=screen.StartsWith("Online",StringComparison.Ordinal) || screen is
                "Local" or "Scout" or "Locked" or "Held" or "Offers" or "LowCash" or "CoolDown" ? 20 :
                screen.StartsWith("HQLounge",StringComparison.Ordinal) || screen.StartsWith("HQGrowth",StringComparison.Ordinal) ||
                SlotShots.Contains(screen) || IncomeShots.Contains(screen) ||
                screen is "Office" or "Work" or "Practice" or "Recording" or "Lounge" or "Rookie" or "OfficeFull" ? 18 : 0;
            using var log=new StreamWriter(Path.Combine(Path.GetDirectoryName(file),"type.tsv"),true);
            if(area!=null)minimum=18;
            foreach(var item in (area!=null?area:safe).GetComponentsInChildren<Text>())
            {
                if(string.IsNullOrWhiteSpace(item.text) || !item.enabled) continue;
                var gen=item.cachedTextGenerator;
                var rect=item.rectTransform.rect;
                var size=item.resizeTextForBestFit && gen.fontSizeUsedForBestFit>0 ? gen.fontSizeUsedForBestFit : item.fontSize;
                if(size<minimum || (minimum>0 && gen.lineCount*size>rect.height+1))
                    throw new InvalidOperationException($"UI text {screen} / {w} / {item.text} / {size}px / {gen.lineCount} lines");
                log.WriteLine($"{Path.GetFileNameWithoutExtension(file)}\t{item.transform.parent.name}\t{item.fontSize}\t{size}\t{gen.lineCount}\t{rect.width:F0}\t{rect.height:F0}\t{item.text.Replace('\n',' ')}");
            }
        }
    }
}
#endif
