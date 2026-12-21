using Coffee.UIEffects;
using LitMotion;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static void LoungeGold(Graphic surface, bool accent)
        {
            surface.color=Color.white;
            var fx=surface.gameObject.AddComponent<UIEffect>();
            fx.gradationMode=GradationMode.Vertical;
            fx.gradationColor1=accent?Theme.Hex(0xFFF0B1):Theme.AmberTop;
            fx.gradationColor2=accent?Theme.AmberBottom:Theme.Hex(0xF5A632);
        }

        static Texture2D loungeRamp;

        static void LoungeGleam(Picture portrait)
        {
            var fx=portrait.gameObject.AddComponent<UIEffect>();
            // Shiny는 텍스처 투명도에 따라 빛 띠를 이동시킨다. 순백색 텍스처에서는 카드 전체가 동시에 반짝인다.
            if(!loungeRamp)
            {
                loungeRamp=new Texture2D(128,1,TextureFormat.RGBA32,false){
                    name="Lounge shine ramp",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,
                    hideFlags=HideFlags.HideAndDontSave
                };
                for(int i=0;i<128;i++)loungeRamp.SetPixel(i,0,new Color(1,1,1,i/127f));
                loungeRamp.Apply(false,true);
            }
            fx.transitionTexture=loungeRamp;
            fx.transitionFilter=TransitionFilter.Shiny;
            fx.transitionColorFilter=ColorFilter.Additive;
            fx.transitionColor=Theme.Hex(0xFFE4AA,.24f);
            fx.transitionRotation=24;
            fx.transitionWidth=.26f;
            fx.transitionSoftness=1;
            fx.transitionKeepAspectRatio=false;
            if(!Application.isPlaying)
            {
                fx.transitionRate=.36f;
                return;
            }
            // 선택 시 광택 효과를 한 번 적용하고 끝나면 효과 머티리얼을 해제해 일반 초상 렌더링으로 복원한다.
            LMotion.Create(0f,1f,.62f).WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .Bind(fx,(v,e)=>{
                    e.transitionRate=v;
                    if(v>=1)e.enabled=false;
                }).AddTo(portrait.gameObject,LinkBehavior.CancelOnDisable);
        }

        static void LoungePortrait(RectTransform parent,Artist member,float x,float y,float width,float height)
        {
            var art=Portraits.Find((uint)member.id<Names.Length?Names[member.id]:member.name);
            if(!art && (uint)member.id<CardArt.Length)art=Resources.Load<Texture2D>(CardArt[member.id]);
            PotentialRim(Ui.Place(Ui.Portrait(parent,art,12),x,y,width,height),member.potential);
        }

        static void PotentialRim(RectTransform portrait,int grade)
        {
            var tint=Puzzles.BoardColor(Mathf.Clamp(grade,0,3));
            var rim=Ui.Shape(portrait,"Potential rim",Shapes.Ring(12,grade==3?4:3),tint);
            Ui.Fill(rim.rectTransform);
            if(grade!=3)return;
            LoungeGold(rim,true);
            var inner=Ui.Fill(Ui.Shape(portrait,"S filigree",Shapes.Ring(7,1.5f),Theme.Hex(0xFFF2B9)).rectTransform);
            inner.offsetMin=new Vector2(6,6);
            inner.offsetMax=-inner.offsetMin;
            Ui.Icon(portrait,"star",22,Theme.AmberTop,9,9);
        }

        // 기존 매초 갱신 루프에 연결한다. 체력이 변해도 카드와 버튼의 터치 영역을 유지한다.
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
            int last=-1;
            MotionHandle tween=default;
            seatPanel.updateValues+=()=>{
                int value=a.CurrentEnergy(member);
                if(value==last)return;
                float fraction=value/120f;
                number.text=compact?$"{value}/120":$"{value} / 120";
                number.color=fraction<.25f?Theme.Coral:LoungeGauges.EnergyColor(fraction);
                fill.color=LoungeGauges.EnergyColor(fraction);
                if(last<0 && (!large || !seatPanel.revealChoice))fill.rectTransform.anchorMax=new Vector2(fraction,1);
                else
                {
                    tween.TryCancel();
                    tween=UiMotion.Fill(fill.rectTransform,fraction);
                }
                last=value;
            };
        }

        void DrawLoungeSeat(RectTransform node,Artist member,float width,float height)
        {
            Plate(node,"Card",0,0,width,height,Theme.CardEdge);
            Plate(node,"Face",2,2,width-4,height-4,Theme.Card,14);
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
                Txt(node,member.name,Theme.CardTitle,Theme.Ink,2,artHeight+3,width-4,31,true,true);
                Caption(node,Rooms[member.Room],JobIcons[member.Room],width,artHeight+32,JobColors[member.Room]);
            }
            float pad=width<144?6:10;
            if(artHeight>=54)
            {
                var badge=Plate(node,"Rest timer",9,artHeight-36,77,29,Theme.Hex(0x101928,.94f),10);
                var time=Txt(badge,"",Theme.Label,Mint,0,0,77,29,true,true);
                seatPanel.updateValues+=()=>time.text=RemainingTime(a.RestSecondsLeft(member));
            }
            LoungeEnergy(node,member,pad,height-48,width-2*pad);
        }

        void DrawLoungePicker(SeatPanel s,float width,float height)
        {
            var sheet=(RectTransform)s.host.parent;
            float left=sheet.anchoredPosition.x;
            bool side=left>0;
            float gap=side?Theme.Gap:Theme.CompactGap;
            float column=side?Mathf.Min(a.artists.Count>4?908:410,left-40):Mathf.Floor((width-16)*.49f);
            RectTransform list=s.body;
            float listHeight=height-12;
            if(side)
            {
                // 가로 화면에서는 왼쪽 원화 위에 목록을 배치하고 기존 전체 닫기 버튼을 가린다. 좁은 화면에서는 아래에 나란히 표시한다.
                var shade=Plate(s.body,"Lounge picker backdrop",-left-s.host.anchoredPosition.x,
                    s.host.anchoredPosition.y,left,h,Theme.Backdrop,0);
                shade.GetComponent<Image>().raycastTarget=true;
                listHeight=Mathf.Min(h-48,720);
                list=Ui.Place(Ui.Node(shade,"Lounge roster"),(left-column)/2,(h-listHeight)/2,column,listHeight);
            }
            float heading=side?column:width;
            var back=Btn(list,"",0,0,58,54,()=>CancelSeatSelection());
            back.name="Seat back";
            UiMotion.Attach(back);
            Ui.Icon(back.transform,"back",24,Theme.Ink,17,15);
            Txt(list,"멤버 선택",Theme.Title,Theme.Ink,72,0,heading-194,54,true);
            var seat=Plate(list,"Seat number",heading-100,8,100,38,Theme.CardTop,19);
            Txt(seat,(s.pos+1)+"번 자리",Theme.Caption,Mint,0,0,100,38,true,true);

            float top=side?76:64;
            int count=a.artists.Count+(a.artists.Count<Capacity?1:0);
            int cols=Mathf.Min(count>4?5:2,Mathf.Max(2,Mathf.FloorToInt((column+gap)/(164+gap))));
            int rows=(count+cols-1)/cols;
            float space=listHeight-top;
            float row=Mathf.Clamp((space-gap)/2,224,310);
            float full=rows*(row+gap)-gap;
            float cw=(column-(cols-1)*gap-(full>space?12:0))/cols;
            if(s.selected!=null && full>space)
            {
                float y=(a.artists.IndexOf(s.selected)/cols)*(row+gap);
                s.scrollY=Mathf.Clamp(s.scrollY,y+row-space,y);
            }
            var roster=MemberScroll(s,list,top,column,space,full);
            var suggested=RecommendSeat(s.pos);
            int i=0;
            foreach(var member in a.artists)
            {
                bool blocked=member!=s.previous && InRoom(member);
                var card=CardButton(roster,"Candidate "+member.id,(i%cols)*(cw+gap),(i/cols)*(row+gap),cw,row,
                    blocked?null:()=>{if(s.selected==member)return;s.revealChoice=true;s.selected=member;RefreshSeats();});
                UiMotion.Attach(card.GetComponent<Button>());
                LoungeCandidate(card,member,cw,row,member==s.selected,member==suggested,blocked);
                i++;
            }
            if(i<Capacity)
            {
                var hire=CardButton(roster,"Scout slot",(i%cols)*(cw+gap),(i/cols)*(row+gap),cw,row,()=>Go(Page.Scout));
                Plate(hire,"Recruit",0,0,cw,row,Theme.Hex(0x213A3D));
                Ui.Icon(hire,"userplus",30,Mint,cw/2-15,row/2-34);
                Txt(hire,"영입하기",20,Mint,0,row/2+2,cw,35,true,true);
            }
            float detailWidth=side?width:width-column-16;
            float detailHeight=side?height-22:listHeight-top;
            var info=Ui.Place(Ui.Node(s.body,"Lounge selection"),width-detailWidth,side?0:top,detailWidth,detailHeight);
            DrawLoungeSelection(info,s,detailWidth,detailHeight,suggested);
            if(s.openPicker)UiMotion.Reveal(roster);
            if(s.revealChoice)UiMotion.Reveal(info);
            s.openPicker=false;
        }

        RectTransform MemberScroll(SeatPanel state,RectTransform parent,float top,float width,float height,float full)
        {
            var area=Plate(parent,"Member list",0,top,width,height,Color.clear,0);
            area.GetComponent<Image>().raycastTarget=true;
            area.gameObject.AddComponent<RectMask2D>();
            float range=Mathf.Max(0,full-height);
            float offset=Mathf.Clamp(state?.scrollY??0,0,range);
            var content=Ui.Place(Ui.Node(area,"Members"),0,-offset,width,Mathf.Max(full,height));
            if(state!=null)state.scrollContent=content;
            if(range<=0)return content;
            var scroll=area.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=area;
            scroll.content=content;
            scroll.horizontal=false;
            scroll.vertical=true;
            scroll.decelerationRate=.075f;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=70;
            var track=Plate(area,"Member scroll track",width-5,0,5,height,Theme.Track,2);
            float length=Mathf.Max(32,height*height/full);
            var thumb=Plate(track,"Position",0,0,5,length,Mint,2);
            void Place(float p)=>thumb.anchoredPosition=new Vector2(0,-Mathf.Clamp01(p)*(height-length));
            Place(offset/range);
            scroll.onValueChanged.AddListener(p=>Place(1-p.y));
            return content;
        }

        void LoungeCandidate(RectTransform card,Artist member,float width,float height,bool selected,bool suggested,bool blocked)
        {
            var rim=Plate(card,"Outline",0,0,width,height,selected?Theme.AmberTop:Theme.CardEdge);
            if(selected)LoungeGold(rim.GetComponent<Image>(),true);
            float edge=selected?4:2;
            Plate(card,"Row",edge,edge,width-2*edge,height-2*edge,selected?Theme.CardActive:Theme.Card,13);
            float foot=height-113;
            LoungePortrait(card,member,edge,edge,width-2*edge,foot-edge);
            if(blocked)
            {
                var portrait=card.GetComponentInChildren<Picture>();
                portrait.color=new Color(.76f,.8f,.88f);
                var fx=portrait.gameObject.AddComponent<UIEffect>();
                fx.toneFilter=ToneFilter.Grayscale;
                fx.toneIntensity=.84f;
            }
            Txt(card,member.name,22,Theme.Ink,6,foot+2,width-12,34,true,true);
            Caption(card,Rooms[member.Room],JobIcons[member.Room],width,foot+34,JobColors[member.Room]);
            LoungeEnergy(card,member,11,height-49,width-22);
            string tag=blocked?"배정됨":member==seatPanel.previous?"현재":suggested?"추천":"";
            if(tag.Length>0)
            {
                float bw=tag.Length==3?70:55;
                var badge=Plate(card,suggested?"Seat recommendation":"Seat state",8,foot-36,bw,30,
                    suggested?Mint:Theme.Hex(0x111827,.92f),8);
                Txt(badge,tag,18,suggested?Theme.TealInk:Theme.Ink,0,0,bw,30,true,true);
            }
            if(selected)
            {
                var tick=Plate(card,"Selected",width-40,10,30,30,Theme.AmberTop,15);
                Ui.Icon(tick,"check",20,Theme.AmberInk,5,5);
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
            var card=Plate(panel,"Artist card",0,0,width,cardHeight,Theme.Card);
            var gradient=card.gameObject.AddComponent<VerticalGradient>();
            card.GetComponent<Image>().color=Color.white;
            gradient.Top=Theme.CardTop;
            gradient.Bottom=Theme.Card;
            LoungePortrait(card,chosen,pad,pad,artWidth,artHeight);
            if(s.revealChoice && !full)LoungeGleam(card.GetComponentInChildren<Picture>());
            int room=chosen.Room;
            float tx=stacked?pad:artWidth+pad*2,tw=width-tx-pad;
            float center=pad+artHeight*.5f;
            bool showTime=stacked || (artHeight>=139 && tw>=190);
            float nameY=stacked?pad+artHeight+8:center-(big?51:34)-(showTime?22:0);
            Txt(card,chosen.name,big?30:24,Theme.Ink,tx,nameY,stacked?tw-178:tw,big?51:35,true);
            float placeX=stacked?width-pad-167:tx;
            float placeY=stacked?nameY+6:center+(big?6:1)-(showTime?22:0);
            int icon=big?23:18;
            Ui.Icon(card,JobIcons[room],icon,JobColors[room],placeX,placeY+(big?9:7));
            Txt(card,Rooms[room]+" · "+ShortJobs[room]+" 중",big?21:18,JobColors[room],
                placeX+icon+6,placeY,width-pad-placeX-icon-6,big?40:33,true);
            if(showTime)
            {
                float y=stacked?pad+artHeight-45:placeY+(big?49:36);
                var pill=Plate(card,"Recovery estimate",stacked?tx+9:tx,y,Mathf.Min(tw,218),36,Theme.Hex(0x152438),12);
                Ui.Icon(pill,"clock",18,Mint,11,9);
                var eta=Txt(pill,"",Theme.Label,Mint,37,0,pill.rect.width-42,36,true);
                s.updateValues+=()=>eta.text=a.CurrentEnergy(chosen)>=120?"회복 완료":
                    (same?"남은 시간 ":"완전 회복까지 ")+RemainingTime(a.RestDuration(chosen));
            }
            LoungeEnergy(card,chosen,pad,cardHeight-(big?111:81),width-2*pad,big);
            var reason=Txt(card,"",big?20:18,Theme.Muted,pad,cardHeight-(big?51:42),width-2*pad,big?39:36);
            string note=full?"이미 체력이 가득 찼어요.":PickReason(chosen,chosen==suggested);
            if(!same && !full && s.previous!=null && s.previous.joinNextRecording)note=s.previous.name+"의 녹음 예약도 취소돼요.";
            if(same)
            {
                string target=a.Automated && chosen.job>0?Rooms[chosen.job]+" 복귀":"기획실 대기";
                s.updateValues+=()=>reason.text=showTime?"회복 후 "+target:RemainingTime(a.RestSecondsLeft(chosen))+" 후 "+target;
            }
            else s.updateValues+=()=>reason.text=showTime || full ? note :
                "회복 "+RemainingTime(a.RestDuration(chosen))+"  ·  "+note;
            if(!full)s.updateValues+=IncomeBand(panel,cardHeight+10,width,chosen,same?0:4,s.previous,false);
            else Txt(panel,"체력을 소모하면 쉴 수 있어요.",19,Theme.Muted,0,cardHeight+10,width,77,false,true);
            string caption=full?"회복 완료":same?"배정 해제":swap?s.previous.name+" → "+chosen.name+" 교체":chosen.name+" 휴식 배정";
            var apply=Btn(panel,caption,0,actionY,width,actionHeight,full?null:()=>SubmitSeat(s,chosen),same?0:1);
            apply.name="Apply seat";
            if(!full && !same)LoungeGold(apply.targetGraphic,false);
            UiMotion.Attach(apply);
        }
    }
}
