using System;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        const int Capacity=4;
        static readonly string[] CardArt={"Cartoons/Haram","Cartoons/Sage","Cartoons/Plum","Cartoons/Navy"};
        static readonly int[] CardTints={0x684639,0x494B39,0x603A51,0x364564};
        static readonly string[] ShortJobs={"대기","외주","연습","녹음","휴식"};
        static readonly string[] JobIcons={"clock","briefcase","music","mic","pause"};
        static readonly Color[] JobColors={Theme.Muted,Theme.Hex(0x91CDFF),Theme.Hex(0x7BE2C3),Theme.AmberTop,Theme.Hex(0xC8B6FF)};

        // 메뉴 순서만 기억한다. 방 배정은 시뮬레이션 상태에 따라 정해지며 저장 데이터나 씬 내 위치를 바꾸지 않는다.
        readonly Artist[,] roomSeats=new Artist[5,Capacity];
        sealed class SeatPanel
        {
            public RectTransform host,body;
            public int pos=-1;
            public Artist previous,selected;
            public bool booked;
            public string key;
            public Action updateValues;
            public float noticeY;
            public bool noticeOutside;
            public RectTransform scrollContent;
            public float scrollY;
            public bool openPicker, revealChoice;
        }
        sealed class SeatChange
        {
            public int room,pos,source;
            public Artist previous,member;
            public bool booked,wasReserved;
        }
        SeatPanel seatPanel;
        SeatChange puzzleSeat;

        bool InRoom(Artist x)=>x.Room==roomId || (roomId==3 && x.joinNextRecording);
        int SeatOf(Artist x)
        {
            for(int i=0;i<Capacity;i++)if(roomSeats[roomId,i]==x)return i;
            return -1;
        }
        void SyncSeats()
        {
            if(roomId==3 && a.Producing)
            {
                for(int i=0;i<Capacity;i++)roomSeats[3,i]=a.Find(a.fixedParts[i]);
                return;
            }
            for(int i=0;i<Capacity;i++)
            {
                var x=roomSeats[roomId,i];
                if(x!=null && (!a.artists.Contains(x) || !InRoom(x)))roomSeats[roomId,i]=null;
            }
            foreach(var x in a.artists)
            {
                if(!InRoom(x) || SeatOf(x)>=0)continue;
                int pos=SeatOf(null);
                if(pos>=0)roomSeats[roomId,pos]=x;
            }
        }
        void ShowSeatPanel(RectTransform parent,float pad,float width,float height)
        {
            seatPanel=new SeatPanel{host=Ui.Place(Ui.Node(parent,"Roster"),pad,176,width,height-176)};
            refreshRoom+=RefreshSeats;
        }
        void RefreshSeats()
        {
            var s=seatPanel;
            if(s==null || s.host==null)return;
            SyncSeats();
            if(s.pos>=0 && (s.previous!=roomSeats[roomId,s.pos] ||
                s.booked!=(roomId==3 && s.previous!=null && s.previous.joinNextRecording)))
                s.pos=-1;
            if(s.pos>=0 && s.selected!=null && s.selected!=s.previous && InRoom(s.selected))s.selected=null;
            // 타이머는 매초 갱신한다. 카드 데이터가 달라질 때만 버튼을 다시 만들며 손가락 아래의 클릭 대상은 유지한다.
            string key=a.Producing+"/"+s.pos+"/"+s.selected?.id+"/"+(s.pos<0?null:RecommendSeat(s.pos)?.id);
            for(int i=0;i<Capacity;i++)key+=":"+roomSeats[roomId,i]?.id;
            foreach(var x in a.artists)
            {
                if(s.pos<0 && !InRoom(x))continue;
                key+=$"|{x.id}/{x.Room}/{x.joinNextRecording}/{x.session}/{x.job}";
                if(roomId==3 && !a.Producing)
                {
                    int part=RegularRecordingPart(x);
                    key+=$"/{part}/{x.Skill(part)}";
                }
                if(s.pos>=0 && x==s.selected)key+=$"/{x.energy>0}/{x.energy==120}";
                if(s.pos>=0 && roomId==2)key+=$"/{a.money>=a.LessonCost(x)}/{x.xp.Sum()}";
            }
            if(s.key==key){s.updateValues?.Invoke();return;}
            s.updateValues=null;
            s.key=key;
            if(s.body!=null)
            {
                s.scrollY=s.pos>=0 && s.scrollContent ? s.scrollContent.anchoredPosition.y : 0;
                var go=s.body.gameObject;
                go.SetActive(false);
                if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);
            }
            float width=s.host.rect.width,hgt=s.host.rect.height;
            s.body=Ui.Place(Ui.Node(s.host,"Seat content"),0,0,width,hgt);
            if(s.pos<0)DrawSeats(s.body,width,hgt);
            else DrawPicker(s,width,hgt);
            s.updateValues?.Invoke();
            s.revealChoice=false;
        }
        bool HasLesson(Artist x)
        {
            for(int i=0;i<Sessions.Length;i++)if(x.xp[i]<x.Cap(i))return true;
            return false;
        }
        // 정식 발매는 네 파트 고정이다. 정기 녹음에서는 솔로가 가능하며 빈자리는 현재 장르에 부족한 파트만 알려 준다.
        int RecordingPart(int pos)
        {
            if(a.Producing)return Parts[a.music.genre][pos];
            var member=roomSeats[3,pos];
            if(member!=null)return RegularRecordingPart(member);
            var parts=Parts[a.music.genre];
            int used=0,empty=0;
            for(int i=0;i<Capacity;i++)
            {
                var x=roomSeats[3,i];
                if(x!=null)used|=1<<RegularRecordingPart(x);
                else if(i<pos)empty++;
            }
            foreach(int part in parts)
                if((used & (1<<part))==0 && empty--==0)return part;
            return parts[pos];
        }
        Artist RecommendSeat(int pos)
        {
            // 다른 업무를 중단하지 않아도 되는 멤버만 추천한다. 외주용 퍼즐이 없으면 먼저 퍼즐 편집 화면을 열 수 있다.
            Artist best=null;
            double bestFit=double.NegativeInfinity;
            foreach(var x in a.artists)
            {
                if(x.Room!=0 || x.joinNextRecording || (roomId==4?x.energy>=120:x.energy<1))continue;
                if(roomId==2 && (a.money<a.LessonCost(x) || !HasLesson(x)))continue;
                double fit=roomId switch {
                    1=>a.Work(x),
                    2=>a.LessonXp(x)/Math.Max(1,a.LessonCost(x)),
                    3=>100*x.Skill(RegularRecordingPart(x))+x.Skill(RecordingPart(pos))*2+(x.Main==RecordingPart(pos)?1:0),
                    _=>120-x.energy
                };
                if(best==null || fit>bestFit || fit==bestFit && x.energy>best.energy)
                {
                    best=x;bestFit=fit;
                }
            }
            return best;
        }
        string PickReason(Artist x,bool recommended)
        {
            if(x.joinNextRecording)return "이동하면 다음 녹음 예약이 취소돼요.";
            if(roomId==1 && a.Work(x)<=0)return "외주 블록을 먼저 배치하세요.";
            if(x.Room!=0)return ShortJobs[x.Room]+" 중단 후 이동해요.";
            if(!recommended)return "다른 일을 멈추지 않고 합류해요.";
            return roomId switch {
                1=>"바로 시작 가능  ·  분당 "+Cash(a.Work(x))+"원",
                2=>"30초마다 +"+a.LessonXp(x).ToString("0.##")+" EXP  ·  "+Cash(a.LessonCost(x))+"원",
                3=>Sessions[RegularRecordingPart(x)]+" "+Skills[x.Skill(RegularRecordingPart(x))]+"  ·  바로 합류 가능",
                _=>"체력이 가장 낮은 대기 멤버예요."
            };
        }
        void SelectSeat(int pos)
        {
            if(roomId==3 && a.Producing)
            {
                WithRecordingWarning(roomSeats[3,pos],3,()=>Go(Page.Studio));
                return;
            }
            if(toast!=null && toast.name=="Transfer notice")ClearToast();
            var s=seatPanel;
            s.pos=pos;
            s.openPicker=s.revealChoice=roomId==4;
            s.previous=roomSeats[roomId,pos];
            s.booked=roomId==3 && s.previous!=null && s.previous.joinNextRecording;
            s.selected=s.previous??RecommendSeat(pos);
            RefreshSeats();
        }
        bool CancelSeatSelection()
        {
            if(seatPanel==null || seatPanel.pos<0)return false;
            seatPanel.pos=-1;
            seatPanel.selected=null;
            RefreshSeats();
            return true;
        }
        void RoomShortcut(RectTransform sheet,float width,float height,float pad=22)
        {
            var label=roomId switch {0=>"아티스트 영입",1=>"외주 퍼즐",2=>"트레이너 관리",3=>a.Producing?"제작 현황":"정식 발매",_=>"시설 관리"};
            string tip=roomId switch {
                0=>"새 멤버를 찾아보세요.",
                1=>"멤버를 누르면 퍼즐을 편집할 수 있어요.",
                2=>"멤버를 눌러 연습할 파트를 바꿔 보세요.",
                3=>a.Producing?"편성이 고정됐어요. 제작 현황에서 취소할 수 있어요.":"수익은 멤버별 최고 숙련도 세션 기준이에요.",
                _=>"휴식 중에도 다른 방으로 옮길 수 있어요."
            };
            Txt(sheet,tip,19,Theme.Muted,pad,height-82,width-204,72);
            Btn(sheet,label+"   ›",pad+width-192,height-79,192,66,()=>{
                if(roomId==4){Construction(4);return;}
                Go(roomId switch {0=>Page.Scout,1=>Page.PuzzleRoster,2=>Page.Office,_=>Page.Studio});
            },roomId==3?1:0);
        }
        void DrawSeats(RectTransform parent,float width,float height)
        {
            bool regular=roomId==3 && !a.Producing;
            float cw=(width-36)/4, ch=Math.Min(cw+(roomId==4?122:60),height-220);
            float y=Math.Max(52,(height-92-ch)*.40f);
            seatPanel.noticeY=h-height+y+ch+(height-92-y-ch-60)*.5f;
            seatPanel.noticeOutside=false;
            Txt(parent,roomId==4?"휴식 멤버":"참여 멤버",22,Theme.Ink,0,y-48,width-155,40,true);
            if(a.artists.Count<Capacity)
                Btn(parent,"영입하기",width-138,Math.Max(0,y-62),138,54,()=>Go(Page.Scout),2);
            for(int i=0;i<Capacity;i++)
            {
                int pos=i;
                var x=roomSeats[roomId,i];
                var node=CardButton(parent,"Room slot "+i,i*(cw+12),y,cw,ch,()=>SelectSeat(pos));
                if(roomId==4)UiMotion.Attach(node.GetComponent<Button>());
                if(x==null)
                {
                    EmptySeat(node,i,cw,ch);
                    continue;
                }
                if(roomId==4)
                {
                    DrawLoungeSeat(node,x,cw,ch);
                    continue;
                }
                bool booked=roomId==3 && x.joinNextRecording;
                float foot=regular?100:roomId==1?49:78;
                DrawMember(node,x,cw,ch,foot,false,false,regular);
                if(foot>49)
                {
                    if(booked || (roomId==3 && a.Producing && x.rest>0))
                    {
                        var badge=Plate(node,"Reserved",7,regular?7:ch-110,87,28,Theme.AmberTop,8);
                        Txt(badge,booked?"다음 합류":"회복 중",18,Theme.AmberInk,0,0,87,28,true,true);
                    }
                    int part=roomId==3?RecordingPart(pos):x.session;
                    Caption(node,Sessions[part],SessionIcons[part],cw,regular?ch-60:ch-36,roomId==3?Theme.AmberTop:Mint);
                    if(regular)
                    {
                        int tier=x.Skill(part);
                        Txt(node,Skills[tier]+" "+PartPoints[tier]+"점",18,Mint,2,ch-32,cw-4,29,true,true).name="Session score";
                    }
                }
            }
            if(regular)
            {
                float top=y+ch+8;
                var panel=Plate(parent,"Recording quality summary",0,top,width,70,Theme.Hex(0x0E1421),12);
                var rating=new StarRating(panel,12,0,width-24,36,"팀 평균","Team quality");
                var revenue=Txt(panel,"",19,Theme.Muted,12,36,width-24,32,true);
                revenue.name="Recording return";
                seatPanel.updateValues+=()=>{
                    var quote=a.Income();
                    rating.Set(quote.recordingQuality,quote.members==0?"—":quote.recordingQuality.ToString("0.#")+" / 100");
                    revenue.text="녹음 순수익  회당 "+SignedRate(quote.recording)+"  ·  분당 "+SignedRate(quote.Studio);
                    Ui.FitAmount(revenue,19);
                };
                if(height-82-(top+70)>=60)
                    seatPanel.noticeY=h-height+top+70+(height-82-top-70-60)*.5f;
                else seatPanel.noticeOutside=true;
            }
            RoomShortcut(parent,width,height,0);
            if(roomId==4)UiMotion.Reveal(parent);
        }
        void EmptySeat(RectTransform node,int pos,float width,float height)
        {
            Plate(node,"Edge",0,0,width,height,Theme.Hex(0x46516A));
            Plate(node,"Empty",2,2,width-4,height-4,Theme.Hex(0x1C2435),14);
            if(roomId==4)
            {
                float mid=height*.5f;
                var add=Plate(node,"Add",width/2-24,mid-41,48,48,Theme.Hex(0x293D4A),24);
                Ui.Icon(add,"plus",26,Mint,11,11);
                Txt(node,(pos+1)+"번 자리",Theme.Label,Theme.Muted,1,mid+13,width-2,32,true,true);
                return;
            }
            if(roomId==3)
            {
                int part=RecordingPart(pos);
                float mid=height*.5f;
                Ui.Icon(node,SessionIcons[part],40,Theme.Muted,(width-40)/2,mid-57);
                Txt(node,Sessions[part],21,Theme.Ink,0,mid-11,width,35,true,true);
                Ui.Icon(node,"plus",26,Mint,(width-26)/2,mid+35);
                return;
            }
            Ui.Icon(node,"plus",38,Theme.Muted,(width-38)/2,(height-38)/2);
        }
        RectTransform CardButton(RectTransform parent,string name,float x,float y,float width,float height,Action tap)
        {
            var node=Ui.Place(Ui.Node(parent,name),x,y,width,height);
            var b=Ui.Touch(node,()=>{if(node!=null && node.gameObject.activeInHierarchy && !RewardsOpen)tap?.Invoke();});
            b.interactable=tap!=null;
            return node;
        }
        void DrawMember(RectTransform node,Artist x,float width,float height,float foot,bool selected,bool dim,
            bool compactRecording=false)
        {
            Plate(node,"Card",0,0,width,height,selected?Theme.AmberTop:Theme.Hex(0x39455B));
            float inset=selected?4:2, artHeight=height-foot;
            Plate(node,"Face",inset,inset,width-2*inset,height-2*inset,Theme.Hex(0x273044),14);
            Plate(node,"Tint",inset,inset,width-2*inset,artHeight-inset,Theme.Hex((uint)x.id<CardTints.Length?CardTints[x.id]:0x283448),14);
            float portraitWidth=width-2*inset;
            if(compactRecording && artHeight-inset<portraitWidth*.6f)
                portraitWidth=Mathf.Min(portraitWidth,(artHeight-inset)*1.25f);
            var portrait=Ui.Place(Ui.Portrait(node,(uint)x.id<CardArt.Length?Resources.Load<Texture2D>(CardArt[x.id]):MusicTycoon.Core.UI.Portraits.Find(x.name),12),
                (width-portraitWidth)*.5f,inset,portraitWidth,artHeight-inset);
            PotentialRim(portrait,x.potential);
            var picture=portrait.GetComponentInChildren<Picture>();
            picture.FocusY=1;
            if(dim)picture.color=new Color(1,1,1,.46f);
            if(selected)Ui.Icon(node,"check",22,Theme.AmberTop,width/2-47,artHeight+10);
            float pad=selected?21:0;
            Txt(node,width>=140?$"{x.name}  Lv.{x.Level}":x.name,width>=140?18:22,dim?Theme.Muted:Theme.Ink,pad,artHeight+2,width-pad,40,true,true);
        }
        void Caption(RectTransform node,string text,string icon,float width,float top,Color color)
        {
            float pad=icon.Length>0?23:0;
            if(pad>0)Ui.Icon(node,icon,19,color,Mathf.Max(4,(width-pad-19*text.Length)/2),top+5);
            Txt(node,text,19,color,pad,top,width-pad,29,true,true);
        }
        void DrawPicker(SeatPanel s,float width,float height)
        {
            if(roomId==4){DrawLoungePicker(s,width,height);return;}
            var parent=s.body;
            bool regular=roomId==3 && !a.Producing;
            var back=Btn(parent,"",0,0,60,56,()=>CancelSeatSelection());
            back.name="Seat back";
            Ui.Icon(back.transform,"back",24,Theme.Ink,18,16);
            Txt(parent,"멤버 선택",24,Theme.Ink,76,0,regular?110:width-207,56,true);
            if(regular)
            {
                var rating=new StarRating(parent,194,0,width-194,56,"팀 평균","Team quality preview");
                s.updateValues+=()=>{
                    var before=a.Income();
                    var selected=s.selected;
                    bool removing=selected!=null && selected==s.previous;
                    var after=selected==null || removing && s.booked || !removing && selected.energy<1?
                        before:a.Income(selected,removing?0:3,s.previous);
                    string score=after.members==0?"—":after.recordingQuality.ToString("0.#");
                    string previous=before.members==0?"—":before.recordingQuality.ToString("0.#");
                    rating.Set(after.recordingQuality,previous==score?score+"/100":previous+"→"+score+"점");
                };
            }
            else
            {
                string target=roomId==3?Sessions[RecordingPart(s.pos)]+(s.previous==null?" 추천":" 담당"):(s.pos+1)+"번 자리";
                Txt(parent,target,20,Theme.Muted,width-156,0,156,56,true).alignment=TextAnchor.MiddleRight;
            }
            float y=height<455?61:70;
            bool more=a.artists.Count>Capacity;
            float cw=(width-36-(more?12:0))/4;
            float ch=Math.Min(cw+76,height-y-184);
            var roster=more?MemberScroll(s,parent,y,width,height-y-184,((a.artists.Count+3)/4)*(ch+12)-12):parent;
            var suggested=RecommendSeat(s.pos);
            int i=0;
            foreach(var x in a.artists)
            {
                bool current=x==s.previous,blocked=InRoom(x) && !current;
                var node=CardButton(roster,"Candidate "+x.id,(i%4)*(cw+12),more?(i/4)*(ch+12):y,cw,ch,blocked?null:()=>{s.selected=x;RefreshSeats();});
                i++;
                DrawMember(node,x,cw,ch,regular?100:78,x==s.selected,blocked,regular);
                if(x==suggested)
                {
                    var badge=Plate(node,"Seat recommendation",8,regular?7:ch-111,54,28,Mint,8);
                    Txt(badge,"추천",18,Theme.TealInk,0,0,54,28,true,true);
                }
                string status=current?"현재 자리":blocked?(x.joinNextRecording && roomId==3?"예약됨":"배정됨"):ShortJobs[x.Room];
                if(regular)
                {
                    int part=RegularRecordingPart(x), tier=x.Skill(part);
                    Txt(node,Sessions[part]+" "+PartPoints[tier]+"점",18,blocked?Theme.Muted:Mint,2,ch-60,cw-4,27,true,true).name="Session score";
                }
                Caption(node,status,blocked?"check":current?"":JobIcons[x.Room],cw,regular?ch-33:ch-37,blocked?Theme.Muted:current?Mint:JobColors[x.Room]);
            }
            if(i<Capacity)
            {
                var hire=CardButton(parent,"Scout slot",i*(cw+12),y,cw,ch,()=>Go(Page.Scout));
                Plate(hire,"Recruit",0,0,cw,ch,Theme.Hex(0x213A3D));
                Ui.Icon(hire,"userplus",34,Mint,(cw-34)/2,ch/2-34);
                Txt(hire,"영입하기",20,Mint,0,ch/2+5,cw,38,true,true);
            }
            float top=y+ch+9;
            var chosen=s.selected;
            if(chosen==null)
            {
                string hint=a.artists.All(InRoom)?"영입하면 이 자리에 배정할 수 있어요.":
                    a.artists.All(x=>x.Room!=0)?"다른 일을 하는 멤버는 직접 선택해 주세요.":"함께할 멤버를 선택하세요.";
                Txt(parent,hint,21,Theme.Muted,0,top,width,68,true,true);
                return;
            }
            bool same=chosen==s.previous, swapping=!same && s.previous!=null;
            bool puzzle=roomId==1 && a.Work(chosen)<=0;
            string name=(swapping?s.previous.name+" → ":"")+chosen.name;
            string reason=same ? s.booked?"취소해도 원래 업무는 유지돼요.":roomId switch {
                1=>"분당 수입  "+Cash(a.Work(chosen))+"원",
                2=>Sessions[chosen.session]+"   "+Skills[chosen.Skill(chosen.session)]+"   ·   "+SessionProgress(chosen,chosen.session,out _),
                _=>"해제하면 대기 상태가 돼요."
            } : PickReason(chosen,chosen==suggested);
            string caption=same?(s.booked?"예약 취소":"배정 해제"):puzzle?"퍼즐 배치":roomId==2?"세션 선택":swapping?"멤버 교체":chosen.name+" 배정";
            bool enabled=true;
            if(!same && chosen.energy<1)
            {
                enabled=false;
                caption="체력 부족";
                reason="체력이 1 이상이어야 해요.";
            }
            if(!same && roomId==2 && !HasLesson(chosen))
            {
                enabled=false;
                caption="숙련도 최대";
                reason="모든 파트의 숙련도가 최대예요.";
            }
            if(enabled && (!puzzle || same))
            {
                s.updateValues+=IncomeBand(parent,top,width,chosen,same?0:roomId,s.previous,same && s.booked,regular);
                top+=86;
            }
            bool edit=same && (roomId==1 || roomId==2);
            float right=edit?280:180;
            if(enabled && s.previous!=null && s.previous.joinNextRecording && (!same || !s.booked))
                reason=s.previous.name+" 녹음 예약도 취소돼요.";
            var title=Txt(parent,"",21,Theme.Ink,0,top,width-right-8,35,true);
            Txt(parent,reason,19,Theme.Muted,0,top+34,width-right-8,40);
            s.updateValues+=()=>title.text=name+"   ·   체력 "+chosen.energy;
            if(edit)Btn(parent,roomId==2?"세션 변경":"퍼즐 편집",width-139,top+5,139,65,()=>{if(roomId==2)ChoosePractice(chosen);else OpenPuzzle(chosen);},2).name="Edit member";
            Btn(parent,caption,width-right,top+5,edit?130:180,65,enabled?()=>SubmitSeat(s,chosen):null,same?0:1).name="Apply seat";
        }

        void SubmitSeat(SeatPanel s,Artist x)
        {
            var c=new SeatChange{
                room=roomId,pos=s.pos,previous=s.previous,member=x,source=x.Room,
                booked=x.joinNextRecording,wasReserved=s.booked
            };
            bool remove=x==s.previous;
            if(remove!=InRoom(x))
            {refreshRoom();return;}
            if(!remove && roomId==2){ChoosePractice(x,c);return;}
            if(!remove && roomId==1 && a.Work(x)<=0){puzzleSeat=c;OpenPuzzle(x);return;}
            void Confirm()
            {
                double before=a.Income().Net;
                if(!ApplySeat(c))return;
                bool saved=TrySave();
                world.Refresh();refreshRoom();
                if(saved)TransferNotice(x,before,c.wasReserved && remove?"예약 취소":null);
            }
            if(roomId==3 && x.joinNextRecording && remove){Confirm();return;}
            WithRecordingWarning(x,remove?0:roomId,Confirm,s.previous,()=>{
                roomSeats[roomId,c.pos]=x;
                CancelSeatSelection();
            });
        }
        bool ApplySeat(SeatChange c)
        {
            var x=c.member;
            var old=c.previous;
            SyncSeats();
            if(c.room!=roomId || x.Room!=c.source || x.joinNextRecording!=c.booked ||
               roomSeats[roomId,c.pos]!=old || (roomId==3 && old!=null && old.joinNextRecording!=c.wasReserved) || !a.artists.Contains(x))
            { Notify("배정 상태가 바뀌었어요. 다시 선택하세요.");return false; }
            bool remove=x==old;
            if(roomId==3 && remove && c.booked)x.joinNextRecording=false;
            else
            {
                if(!remove && (InRoom(x) || roomId<4 && x.energy<=0 || roomId==1 && a.Work(x)<=0))
                {Notify("현재 배정할 수 없어요.");return false;}
                if(!a.Assign(x,remove?0:roomId)){Notify("현재 배정할 수 없어요.");return false;}
                // 새 멤버의 입장이 성공했을 때만 기존 멤버를 해제한다. 선택 취소 또는 조건 미충족 시 기존 업무를 유지한다.
                if(!remove && old!=null && old.Room==roomId)a.Assign(old,0);
            }
            roomSeats[roomId,c.pos]=remove?null:x;
            if(seatPanel!=null)seatPanel.pos=-1;
            return true;
        }
    }
}
