using System;
using System.Collections.Generic;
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
        static readonly string[] RosterFilters={"전체","대기","외주","연습","녹음","휴식"};
        static readonly string[] RosterSorts={"기본순","레벨순","체력 낮은 순","잠재순"};
        int rosterFilter=-1,rosterSort,rosterArtist=-1;
        float rosterScrollPosition=1;
        RosterScreen roster;

        sealed class RosterCard
        {
            internal Artist member;
            internal Image face;
            internal Text level,status,energy;
            internal RectTransform stamina;
        }

        sealed class RosterScreen
        {
            internal readonly List<RosterCard> cards=new();
            internal ScrollRect scroll;
            internal Picture portrait;
            internal Image portraitFrame;
            internal Text name,grade,status,skill,energy;
            internal RectTransform stamina;
            internal Button detail,locate;
        }

        void LeaveArtistRoster()
        {
            if(roster?.scroll!=null)rosterScrollPosition=Mathf.Clamp01(roster.scroll.verticalNormalizedPosition);
            roster=null;
        }

        List<Artist> RosterMembers()
        {
            var members=a.artists.Where(x=>x!=null && (rosterFilter<0 || x.Room==rosterFilter));
            return (rosterSort switch {
                1=>members.OrderByDescending(x=>x.Level).ThenBy(x=>x.id),
                2=>members.OrderBy(x=>a.CurrentEnergy(x)).ThenBy(x=>x.id),
                3=>members.OrderByDescending(x=>x.potential).ThenBy(x=>x.id),
                _=>members.OrderBy(x=>x.id)
            }).ToList();
        }

        void ResetRosterList()
        {
            rosterScrollPosition=1;
            roster=null;
            Go(Page.Artists);
        }

        void Artists()
        {
            Header("아티스트   ·   "+a.artists.Count+"명");
            var data=roster=new RosterScreen();
            const float gap=10,top=207;
            float width=w-2*Pad;
            Btn(view,"정렬 · "+RosterSorts[rosterSort],Pad,96,Mathf.Min(204,width*.32f),54,()=>{
                rosterSort=(rosterSort+1)%RosterSorts.Length;
                ResetRosterList();
            }).name="Artist sort";
            var auction=Btn(view,"경매장",w-Pad-302,96,126,54,()=>Go(Page.Exchange));
            auction.name="Roster auction";
            var recruit=Btn(view,"＋ 영입하기",w-Pad-166,96,166,54,()=>Go(Page.Scout),1);
            recruit.name="Roster recruit";
            float filterWidth=(width-5*gap)/RosterFilters.Length;
            for(int i=0;i<RosterFilters.Length;i++)
            {
                int room=i-1;
                string caption=RosterFilters[i]+" "+(room<0?a.artists.Count:a.artists.Count(x=>x!=null && x.Room==room));
                var button=Btn(view,caption,Pad+i*(filterWidth+gap),158,filterWidth,42,()=>{
                    rosterFilter=room;ResetRosterList();
                });
                button.name="Artist filter "+room;
                SetOption(button,caption,rosterFilter==room,true);
                var label=button.GetComponentInChildren<Text>();
                label.fontSize=label.resizeTextMaxSize=20;
                label.resizeTextMinSize=16;
            }

            bool side=w>=980;
            float bodyHeight=h-top-Pad;
            float detailWidth=side?Mathf.Clamp(width*.31f,305,420):width;
            float detailHeight=side?bodyHeight:250;
            float listWidth=side?width-detailWidth-gap:width;
            float listHeight=side?bodyHeight:bodyHeight-detailHeight-gap;
            listHeight=Mathf.Max(145,listHeight);
            var list=Ui.Place(Ui.Node(view,"Artist roster list"),Pad,top,listWidth,listHeight);
            var members=RosterMembers();
            if(members.All(x=>x.id!=rosterArtist))rosterArtist=members.Count>0?members[0].id:-1;
            int columns=side?Mathf.Clamp(Mathf.FloorToInt((listWidth+gap)/214),2,4):2;
            float cardWidth=(listWidth-(columns-1)*gap-8)/columns;
            float artHeight=Mathf.Clamp(Mathf.Min(cardWidth*1.05f,listHeight-113),125,300);
            float cardHeight=artHeight+113;
            int rows=(members.Count+columns-1)/columns;
            float full=Mathf.Max(listHeight,rows*(cardHeight+gap)-gap);
            var content=MemberScroll(null,list,0,listWidth,listHeight,full);
            data.scroll=content.parent.GetComponent<ScrollRect>();
            if(members.Count==0)
                Txt(content,"해당 업무에 배치된 아티스트가 없어요.",23,Theme.Muted,8,20,listWidth-24,80,true,true);
            for(int i=0;i<members.Count;i++)
            {
                var member=members[i];
                var button=Btn(content,"",(i%columns)*(cardWidth+gap),i/columns*(cardHeight+gap),
                    cardWidth,cardHeight,()=>{rosterArtist=member.id;RefreshArtistRoster();});
                button.name="Artist roster "+member.id;
                var tile=(RectTransform)button.transform;
                var art=Ui.Place(Ui.Portrait(tile,Portraits.Find(member.name),10),7,7,cardWidth-14,artHeight-7);
                PotentialRim(art,member.potential);
                var badge=Plate(art,"Potential",8,8,76,30,Theme.Hex(0x121A2B,.94f),8);
                Txt(badge,"잠재 "+Grades[member.potential],18,Puzzles.BoardColor(member.potential),0,0,76,30,true,true);
                var card=new RosterCard{member=member,face=tile.GetComponent<Image>()};
                Txt(tile,member.name,22,Theme.Ink,10,artHeight+5,cardWidth*.5f-12,35,true);
                card.level=Txt(tile,"",18,Lilac,cardWidth*.5f,artHeight+5,cardWidth*.5f-10,35,true);
                card.level.alignment=TextAnchor.MiddleRight;
                card.status=Txt(tile,"",18,Theme.Muted,10,artHeight+39,cardWidth-20,30);
                card.energy=Txt(tile,"",17,Mint,10,artHeight+68,cardWidth-20,27);
                card.stamina=(RectTransform)Ui.Place(Ui.Bar(tile,0,Mint,6),10,artHeight+99,cardWidth-20,6).GetChild(0);
                data.cards.Add(card);
            }
            DrawRosterSummary(data,side?Pad+listWidth+gap:Pad,side?top:top+listHeight+gap,detailWidth,detailHeight,side);
            RefreshArtistRoster();
            if(data.scroll)
            {
                Canvas.ForceUpdateCanvases();
                data.scroll.verticalNormalizedPosition=rosterScrollPosition;
            }
        }

        void DrawRosterSummary(RosterScreen data,float x,float y,float width,float height,bool side)
        {
            var panel=Plate(view,"Selected artist",x,y,width,height,Theme.Surface,16);
            float imageWidth=side?width-24:Mathf.Min(162,width*.27f);
            float imageHeight=side?Mathf.Max(86,height-260):height-24;
            var frame=Plate(panel,"Potential frame",12,12,imageWidth,imageHeight,Theme.LineStrong,12);
            data.portraitFrame=frame.GetComponent<Image>();
            data.portrait=Ui.Place(Ui.Portrait(frame,Portraits.Find(Names[0]),9),3,3,imageWidth-6,imageHeight-6).GetComponentInChildren<Picture>();
            float left=side?14:24+imageWidth, top=side?imageHeight+19:10, span=width-left-14;
            data.name=Txt(panel,"",28,Theme.Ink,left,top,span,38,true);
            data.grade=Txt(panel,"",20,Lilac,left,top+38,span,32,true);
            data.status=Txt(panel,"",20,Theme.Ink,left,top+72,span,32,true);
            data.skill=Txt(panel,"",19,Theme.Muted,left,top+104,span,29);
            data.energy=Txt(panel,"",18,Mint,left,top+135,span,28,true);
            data.stamina=(RectTransform)Ui.Place(Ui.Bar(panel,0,Mint,7),left,top+165,span,7).GetChild(0);
            float half=(span-8)/2;
            data.detail=Btn(panel,"상세 정보 ›",left,height-62,half,50,()=>{
                var member=a.Find(rosterArtist);
                if(member!=null)OpenMember(member,Page.Artists);
            },2);
            data.detail.name="Roster detail";
            data.locate=Btn(panel,"사옥에서 찾기",left+half+8,height-62,half,50,()=>{
                var member=a.Find(rosterArtist);
                if(member==null)return;
                focus=lastRoom=member.Room;
                Go(Page.Home);
            });
            data.locate.name="Roster locate";
        }

        void RefreshArtistRoster()
        {
            var data=roster;
            if(data==null)return;
            foreach(var card in data.cards)
            {
                var member=card.member;
                int energy=a.CurrentEnergy(member);
                bool selected=member.id==rosterArtist;
                card.face.color=selected?Theme.Hex(0x244A49):Theme.Raised;
                card.level.text=$"Lv.{member.Level} {Grades[member.Rank]}";
                card.status.text=Rooms[member.Room]+" · "+Jobs[member.Room];
                card.energy.text=$"체력 {energy}/120";
                card.stamina.anchorMax=new Vector2(energy/120f,1);
            }
            var chosen=a.Find(rosterArtist);
            bool present=chosen!=null;
            data.detail.interactable=data.locate.interactable=present;
            data.name.text=present?chosen.name:"아티스트 선택";
            data.grade.text=present?$"Lv.{chosen.Level}  ·  종합 {Grades[chosen.Rank]}  ·  잠재 {Grades[chosen.potential]}":"";
            data.status.text=present?Rooms[chosen.Room]+"  ·  "+Jobs[chosen.Room]:"목록에 멤버가 없어요.";
            data.skill.text=present?"주력 "+Sessions[chosen.Main]+"  Lv."+chosen.SessionLevel(chosen.Main):"";
            int stamina=present?a.CurrentEnergy(chosen):0;
            data.energy.text=present?$"체력 {stamina}/120":"";
            data.stamina.anchorMax=new Vector2(stamina/120f,1);
            data.portraitFrame.color=present?Puzzles.BoardColor(chosen.potential):Theme.LineStrong;
            var art=present?Portraits.Find(chosen.name):null;
            if(data.portrait.Texture!=art){data.portrait.Texture=art;data.portrait.SetAllDirty();}
            data.portrait.gameObject.SetActive(art!=null);
        }
    }
}
