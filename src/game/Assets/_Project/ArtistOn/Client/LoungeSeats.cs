using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static void LoungePortrait(RectTransform parent,Artist member,float x,float y,float width,float height)
        {
            var art=Portraits.Find(Names[member.id]);
            if(!art)art=Resources.Load<Texture2D>(CardArt[member.id]);
            Ui.Place(Ui.Portrait(parent,art,12),x,y,width,height);
        }

        // 绑定到原有的每秒刷新。体力变化时保留卡片和按钮的触摸区域。
        void LoungeEnergy(RectTransform parent,Artist member,float x,float y,float width,bool large=false)
        {
            var group=Ui.Place(Ui.Node(parent,"Lounge energy"),x,y,width,large?54:38);
            float line=large?34:29;
            int font=large?22:18;
            bool compact=width<124;
            float label=large?56:compact?35:40;
            Txt(group,"체력",font,Theme.Muted,0,0,label,line,true);
            var number=Txt(group,"",font,Theme.Ink,label,0,width-label,line,true);
            number.name="Energy amount";
            number.alignment=TextAnchor.MiddleRight;
            int thick=large?12:8;
            var track=Ui.Place(Ui.Bar(group,0,Mint,thick),0,line+(large?3:1),width,thick);
            var fill=track.GetChild(0).GetComponent<Image>();
            seatPanel.updateValues+=()=>{
                int value=a.CurrentEnergy(member);
                float fraction=value/120f;
                number.text=compact?$"{value}/120":$"{value} / 120";
                number.color=fraction<.25f?Theme.Coral:LoungeGauges.EnergyColor(fraction);
                fill.color=LoungeGauges.EnergyColor(fraction);
                fill.rectTransform.anchorMax=new Vector2(fraction,1);
            };
        }

        void DrawLoungeSeat(RectTransform node,Artist member,float width,float height)
        {
            Plate(node,"Card",0,0,width,height,Theme.Hex(0x39455B));
            Plate(node,"Face",2,2,width-4,height-4,Theme.Hex(0x232E43),14);
            bool compact=height<225;
            float artHeight=height-(compact?82:111);
            LoungePortrait(node,member,3,3,width-6,artHeight-3);
            if(compact)
            {
                Txt(node,member.name,20,Theme.Ink,10,artHeight+2,width-92,32,true);
                Txt(node,Rooms[member.Room],18,JobColors[member.Room],width-80,artHeight+2,70,32,true).alignment=TextAnchor.MiddleRight;
            }
            else
            {
                Txt(node,member.name,22,Theme.Ink,2,artHeight+3,width-4,31,true,true);
                Caption(node,Rooms[member.Room],JobIcons[member.Room],width,artHeight+32,JobColors[member.Room]);
            }
            float pad=width<144?6:10;
            LoungeEnergy(node,member,pad,height-48,width-2*pad);
        }

        void DrawLoungePicker(SeatPanel s,float width,float height)
        {
            var sheet=(RectTransform)s.host.parent;
            float left=sheet.anchoredPosition.x;
            bool side=left>0;
            float gap=side?12:8;
            float column=side?Mathf.Min(564,left-40):Mathf.Floor((width-16)*.49f);
            RectTransform list=s.body;
            float listHeight=height-12;
            if(side)
            {
                // 横屏把列表放在左侧原画上，遮挡原来整块的关闭按钮。窄屏在下方并列显示。
                var shade=Plate(s.body,"Lounge picker backdrop",-left-s.host.anchoredPosition.x,
                    s.host.anchoredPosition.y,left,h,Theme.Hex(0x0D1421,.81f),0);
                shade.GetComponent<Image>().raycastTarget=true;
                listHeight=Mathf.Min(h-48,720);
                list=Ui.Place(Ui.Node(shade,"Lounge roster"),(left-column)/2,(h-listHeight)/2,column,listHeight);
            }
            float heading=side?column:width;
            var back=Btn(list,"",0,0,58,54,()=>CancelSeatSelection());
            back.name="Seat back";
            Ui.Icon(back.transform,"back",24,Theme.Ink,17,15);
            Txt(list,"멤버 선택",25,Theme.Ink,72,0,heading-194,54,true);
            Txt(list,(s.pos+1)+"번 자리",20,Theme.Muted,heading-120,0,120,54,true).alignment=TextAnchor.MiddleRight;

            float top=side?76:64;
            float row=(listHeight-top-gap*(Capacity-1))/Capacity;
            var suggested=RecommendSeat(s.pos);
            int i=0;
            foreach(var member in a.artists)
            {
                bool blocked=member!=s.previous && InRoom(member);
                var card=CardButton(list,"Candidate "+member.id,0,top+i++*(row+gap),column,row,
                    blocked?null:()=>{s.selected=member;RefreshSeats();});
                LoungeCandidate(card,member,column,row,member==s.selected,member==suggested,blocked);
            }
            if(i<Capacity)
            {
                var hire=CardButton(list,"Scout slot",0,top+i*(row+gap),column,row,()=>Go(Page.Scout));
                Plate(hire,"Recruit",0,0,column,row,Theme.Hex(0x213A3D));
                Ui.Icon(hire,"userplus",26,Mint,column/2-66,row/2-13);
                Txt(hire,"영입하기",20,Mint,28,0,column-28,row,true,true);
            }
            float detailWidth=side?width:width-column-16;
            float detailHeight=side?height-22:listHeight-top;
            var info=Ui.Place(Ui.Node(s.body,"Lounge selection"),width-detailWidth,side?0:top,detailWidth,detailHeight);
            DrawLoungeSelection(info,s,detailWidth,detailHeight,suggested);
        }

        void LoungeCandidate(RectTransform card,Artist member,float width,float height,bool selected,bool suggested,bool blocked)
        {
            var bg=selected?Theme.Hex(0x343344):blocked?Theme.Hex(0x1A2334):Theme.Hex(0x232E43);
            Plate(card,"Row",0,0,width,height,bg);
            Ui.Fill(Ui.Shape(card,"Outline",Shapes.Ring(16,selected?3:1),selected?Theme.AmberTop:Theme.Hex(0x3C4860)).rectTransform);
            float pad=height<94?7:12;
            float art=Mathf.Min(height-pad*2,width*.32f);
            LoungePortrait(card,member,pad,pad,art,height-2*pad);
            float x=art+pad+12,inner=width-x-14;
            float mid=height*.5f;
            bool roomy=height>=106;
            float nameY=mid-(roomy?45:32);
            float inset=selected?28:0;
            Txt(card,member.name,roomy?22:20,blocked?Theme.Muted:Theme.Ink,x+inset,nameY,inner-83-inset,roomy?34:30,true);
            int room=member.Room;
            Ui.Icon(card,JobIcons[room],18,JobColors[room],x+inner-78,nameY+6);
            Txt(card,Rooms[room],18,JobColors[room],x+inner-59,nameY,59,29,true).alignment=TextAnchor.MiddleRight;
            LoungeEnergy(card,member,x,mid-(roomy?3:8),inner);
            string tag=blocked?"배정됨":member==seatPanel.previous?"현재":suggested?"추천":"";
            if(tag.Length>0)
            {
                float badgeWidth=tag.Length==3?62:48;
                var badge=Plate(card,suggested?"Seat recommendation":"Seat state",pad,height-pad-28,badgeWidth,28,
                    suggested?Mint:Theme.Hex(0x111827,.94f),8);
                Txt(badge,tag,18,suggested?Theme.TealInk:Theme.Ink,0,0,badgeWidth,28,true,true);
            }
            if(selected)
            {
                var tick=Plate(card,"Selected",x,nameY+4,23,23,Theme.AmberTop,12);
                Ui.Icon(tick,"check",17,Theme.AmberInk,3,3);
            }
        }

        void DrawLoungeSelection(RectTransform panel,SeatPanel s,float width,float height,Artist suggested)
        {
            var chosen=s.selected;
            if(chosen==null)
            {
                Plate(panel,"Empty choice",0,0,width,height,Theme.Hex(0x1B2537));
                Ui.Icon(panel,"pause",34,Lilac,width/2-17,height/2-62);
                Txt(panel,"휴식할 멤버를 선택하세요",21,Theme.Ink,8,height/2-12,width-16,42,true,true);
                Txt(panel,"왼쪽에서 체력을 비교할 수 있어요.",18,Theme.Muted,8,height/2+29,width-16,42,false,true);
                return;
            }
            bool same=chosen==s.previous;
            bool swap=!same && s.previous!=null;
            bool full=!same && a.CurrentEnergy(chosen)>=120;
            float actionHeight=height<400?56:66;
            float actionY=height-actionHeight;
            float cardHeight=actionY-97;
            bool big=cardHeight>=265;
            float pad=big?18:10;
            bool stacked=width<460 && cardHeight>=356;
            float artHeight=cardHeight-(big?134:87)-pad-(stacked?52:0);
            float artWidth=stacked?width-2*pad:Mathf.Min(width*.4f,artHeight*.95f);
            var card=Plate(panel,"Artist card",0,0,width,cardHeight,Theme.Hex(0x232E43));
            LoungePortrait(card,chosen,pad,pad,artWidth,artHeight);
            int room=chosen.Room;
            float tx=stacked?pad:artWidth+pad*2,tw=width-tx-pad;
            float center=pad+artHeight*.5f;
            float nameY=stacked?pad+artHeight+8:center-(big?51:34);
            Txt(card,chosen.name,big?30:24,Theme.Ink,tx,nameY,stacked?tw-178:tw,big?51:35,true);
            float placeX=stacked?width-pad-167:tx;
            float placeY=stacked?nameY+6:center+(big?6:1);
            int icon=big?23:18;
            Ui.Icon(card,JobIcons[room],icon,JobColors[room],placeX,placeY+(big?9:7));
            Txt(card,Rooms[room]+" · "+ShortJobs[room]+" 중",big?21:18,JobColors[room],
                placeX+icon+6,placeY,width-pad-placeX-icon-6,big?40:33,true);
            LoungeEnergy(card,chosen,pad,cardHeight-(big?111:81),width-2*pad,big);
            var reason=Txt(card,"",big?20:18,Theme.Muted,pad,cardHeight-(big?51:42),width-2*pad,big?39:36);
            string note=full?"이미 체력이 가득 찼어요.":PickReason(chosen,chosen==suggested);
            if(!same && !full && s.previous!=null && s.previous.joinNextRecording)note=s.previous.name+"의 녹음 예약도 취소돼요.";
            if(same)
            {
                string target=a.Automated && chosen.job>0?Rooms[chosen.job]+" 복귀":"기획실 대기";
                s.updateValues+=()=>reason.text=RemainingTime(a.RestSecondsLeft(chosen))+" 후 "+target;
            }
            else reason.text=note;
            if(!full)s.updateValues+=IncomeBand(panel,cardHeight+10,width,chosen,same?0:4,s.previous,false);
            else Txt(panel,"체력을 소모하면 쉴 수 있어요.",19,Theme.Muted,0,cardHeight+10,width,77,false,true);
            string caption=full?"회복 완료":same?"배정 해제":swap?s.previous.name+" → "+chosen.name+" 교체":chosen.name+" 휴식 배정";
            Btn(panel,caption,0,actionY,width,actionHeight,full?null:()=>SubmitSeat(s,chosen),same?0:1).name="Apply seat";
        }
    }
}
