using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        int pickSlot=-1;
        static readonly string[] PartIcons={"mic","piano","strings","drum","synth","bass"};
        Text goalText, indexText, scoreRequirementText, ruleText, statusText, releaseText, previewText, balanceText, energyText,
            estimateTime, estimateGate;
        readonly Text[] slotStatus = new Text[4];
        Button release, preview;
        bool confirming, showRequirements;
        long confirmPrice, confirmProfit;
        int confirmTarget, confirmStudioTicks, confirmIndex;
        static string Cash(long n) => n>=100000000 ? (n/100000000d).ToString("0.##")+"억" :
            n>=10000 ? (n/10000d).ToString("0.##")+"만" : n.ToString("N0");

        Artist Find(int id)
        {
            if (id<0) return null;
            foreach (var a in agency.artists) if (a!=null && a.id==id) return a;
            return null;
        }

        Artist Assigned(int slot) => Find(m.lineup[Style*4+slot]);
        static bool Ready(Artist a) => Agency.CanRecord(a);
        static int Tier(Artist a,int session) => Agency.PartTier(a,session);

        // The roster has four fixed identities. Enumerating the assignment also handles
        // incomplete line-ups and avoids assigning a multi-instrumentalist twice.
        void Arrange(bool force,int mask=15)
        {
            if(agency.Producing){agency.SyncParts();return;}
            int start=Style*4;
            int studio=0;
            foreach(var a in agency.artists)
                if(a!=null && a.Room==3)studio|=1<<a.id;
            if (!force && m.arrangedFor[Style]==agency.artists.Count && m.studioRoster[Style]==studio) return;
            // On entry use the room's lineup. An explicit recommendation
            // can also fill open parts from the rest of the agency.
            var best=agency.BestLineup(Style,a=>(mask & (1<<a.id))!=0 && (force || studio==0 || a.Room==3));
            Array.Copy(best,0,m.lineup,start,4);
            m.arrangedFor[Style]=agency.artists.Count;
            m.studioRoster[Style]=studio;
            if (Previewing) SetPreviewParts();
        }

        void Pick(int slot,int id)
        {
            int pos=Style*4+slot;
            if (id>=0)
                for (int i=Style*4;i<Style*4+4;i++)
                    if (i!=pos && m.lineup[i]==id) m.lineup[i]=m.lineup[pos];
            m.lineup[pos]=id;
            pickSlot=-1;
            if (Previewing) SetPreviewParts();
            feedback="";
            save?.Invoke();
            Draw();
        }

        bool releasedBand;

        Agency.ReleaseQuote Assess()
        {
            var ids=new int[4];
            bool available=true;
            for(int i=0;i<ids.Length;i++)
            {
                var member=Assigned(i);
                ids[i]=member?.id??-1;
                if(member!=null)available&=Ready(member);
            }
            var r=agency.QuoteRelease(ids,Now);
            if(agency.receiptTrack>0)r.block="발매 결과를 먼저 확인하세요.";
            else if (agency.rooms==null || agency.rooms.Length<=3 || agency.rooms[3]<=0)
                r.block="기획사에서 녹음실을 먼저 지어 주세요.";
            else if (r.parts==0 && Array.TrueForAll(ids,id=>id<0)) r.block="녹음할 멤버를 한 명 이상 선택하세요.";
            else if (r.cost==0) r.block="한 멤버는 한 파트만 맡을 수 있어요.";
            else if(m.Available(Target))r.block="이 장르의 음원을 모두 모았어요.";
            else if(!r.pass)
            {
                int tier=(Target-1)%3;
                r.block=r.parts<4?$"파트 {4-r.parts}개 부족":r.score<MusicState.RequiredScore[tier]?
                    $"평점 {MusicState.RequiredScore[tier]-r.score}점 부족":
                    $"발매 지수 {MusicState.RequiredIndex[tier]-r.index} 부족";
            }
            else if (!available && (!agency.Automated || agency.rooms[4]<1)) r.block="휴식 중이거나 체력이 20 미만인 멤버가 있어요.";
            else if (agency.money<r.cost) r.block="제작비가 "+Cash(r.cost-agency.money)+" 부족해요.";
            return r;
        }

        void Publish()
        {
            var r=Assess();
            if(agency.Producing){AskCancel();return;}
            if (r.block!=null) {confirming=false;feedback=r.block;Draw();return;}
            int id=Target;
            if (!confirming || confirmPrice!=r.cost || confirmProfit!=r.profit || confirmTarget!=id
                || confirmStudioTicks!=r.studioTicks || confirmIndex!=r.index)
            {
                confirming=true;
                Draw();
                return;
            }
            confirming=false;
            StopPreview();
            feedback=agency.StartProduction(r.ids,r.at);
            save?.Invoke();
            Draw();
        }

        bool Receipt()
        {
            if(agency.receiptTrack<=0)return false;
            StopPreview();
            releaseId=agency.receiptTrack;
            agency.receiptTrack=0;
            releaseResult=agency.lastReleaseResult!=null && agency.lastReleaseResult.track==releaseId &&
                agency.lastReleaseResult.members?.Length==4 && agency.lastReleaseResult.tiers?.Length==4?
                agency.lastReleaseResult:null;
            releaseRevealStarted=Time.unscaledTime;
            releaseRevealSkipped=releaseRevealComplete=false;
            fresh=releasedBand=artworkOpen=true;
            confirming=ending=showRequirements=false;
            duetTier=0;
            feedback=$"순수익 {agency.receiptProfit:N0}원   ·   외주 수익 영구 +{Agency.SongPercent}%  (누적 +{agency.CatalogPercent}%)";
            previous.Clear();bag.Clear();
            Sfx.Play("unlock");
            Load(releaseId);
            save?.Invoke();
            RefreshBar();
            if(releaseId==6 && releaseResult==null)Movie();
            Draw();
            return true;
        }

        bool cancelling;
        void AskCancel()
        {
            if(!agency.Producing)return;
            cancelling=true;
            Draw();
        }
        void CancelDialog(float w,float h)
        {
            void Back(){cancelling=false;Draw();}
            float width=Mathf.Min(w-40,560);
            var box=Overlay(w,h,width,260,Back);
            Word(box,"제작을 취소하시겠습니까?",27,Theme.Ink,24,20,width-48,52,true);
            Word(box,"진행률이 초기화되고 네 자리를 다시 편성할 수 있어요.\n제작비와 체력은 발매할 때만 소모돼요.",19,Theme.Muted,24,76,width-48,74);
            KeyButton(box,"제작 유지","계속 제작",20,168,width/2-26,68,Back);
            KeyButton(box,"제작 취소 확인","예, 편성 변경",width/2+6,168,width/2-26,68,()=>{
                if(!agency.Producing){Back();return;}
                agency.EndProduction();save?.Invoke();Mode(true);
            },true);
        }

        void SwitchStyle(int style)
        {
            if(agency.Producing){AskCancel();return;}
            StopPreview();
            m.genre=style;
            feedback="";
            Arrange(false);
            save?.Invoke();
            Draw();
        }

        void Studio(float w,float h)
        {
            bool wide=w>=995;
            float tw=wide?Mathf.Clamp(w*.39f,370,545):w-40;
            float overview=wide?h-110:Mathf.Min(h-546,Mathf.Clamp(h*.28f,174,410));
            var info=Block(body,"Release target",20,86,tw,overview,Theme.Surface,18);
            var color=Tint(Target);
            float sw=(tw-40)/2;
            for(int g=0;g<2;g++)
            {
                int s=g;
                KeyButton(info,"장르 "+Genre[g],Genre[g],16+g*(sw+8),12,sw,52,()=>SwitchStyle(s),Style==g);
            }
            // The jacket and the long-term unlock goal share one surface. Keep
            // the short-term release economics with the actual publish action.
            float art=wide?Mathf.Min(overview-304,tw-72):Mathf.Min(overview-86,264);
            bool compact=!wide && overview<230;
            float tx=wide?20:art+32;
            float ty=wide?overview-210:compact?72:74+Mathf.Max(0,(overview-248)*.5f);
            float available=tw-tx-18;
            Jacket(info,Target,wide?(tw-art)*.5f:16,wide?80:(overview+70-art)*.5f,art);
            Word(info,Titles[Target],wide?30:26,color,tx,ty,available,compact?32:38,true);
            ratingGauge=new StarRating(info,tx,ty+(compact?32:42),available,compact?30:40,"예상 평점");
            ruleText=compact?null:Word(info,"",18,Theme.Muted,tx,ty+84,available,30);
            if(!compact)Hit(Ui.Place(Ui.Node(info,"조건 상세"),tx,ty+84,available,30),()=>{showRequirements=true;Draw();});
            float conditionHeight=compact?40:64;
            var goal=Block(info,"해금 조건",tx,ty+(compact?64:116),available,conditionHeight,Theme.Raised);
            float col=(available-12)/3;
            Text Metric(string name,int slot)
            {
                float x=6+slot*col;
                Word(goal,name,compact?14:17,Theme.Muted,x,2,col,conditionHeight*.40f,true,TextAnchor.MiddleCenter);
                return Word(goal,"",compact?16:20,Theme.Ink,x,conditionHeight*.40f,col,conditionHeight*.55f,true,TextAnchor.MiddleCenter);
            }
            goalText=Metric("파트",0);
            scoreRequirementText=Metric("평점",1);
            indexText=Metric("발매 지수",2);
            Hit(goal,()=>{showRequirements=true;Draw();});

            float sx=wide?tw+40:20,sy=wide?86:overview+96,rw=w-sx-20;
            if(agency.Producing)
                Word(body,"정식 제작 중   ·   4인 편성 고정",24,Mint,sx+4,sy,rw-8,54,true);
            else
            {
                Word(body,"파트 배정",24,Theme.Ink,sx+4,sy,rw-424,54,true);
                KeyButton(body,"듀오 녹음","듀오 듣기",sx+rw-410,sy+1,114,52,()=>{pickingDuet=true;Draw();});
                KeyButton(body,"배정 초기화","모두 비우기",sx+rw-286,sy+1,138,52,()=>
                {
                    StopPreview();
                    for(int i=0;i<4;i++)m.lineup[Style*4+i]=-1;
                    feedback="";save?.Invoke();Draw();
                });
                KeyButton(body,"멤버 자동 배정","추천 배정",sx+rw-138,sy+1,138,52,()=>
                {
                    Arrange(true);feedback="";save?.Invoke();Draw();
                });
            }

            float bottom=h-92;
            float rh=(bottom-78-sy-64)/4;
            for(int i=0;i<4;i++)
            {
                int slot=i, s=Parts[Style][slot];
                var artist=Assigned(i);
                bool filled=artist!=null;
                float eh=rh-8, size=Mathf.Min(104,eh-12);
                var row=Block(body,"Session "+s,sx,sy+64+i*rh,rw,eh,filled?Theme.Hex(0x1C3538):Theme.Surface,15);
                if(filled)Portrait(row,artist,10,(eh-size)/2,size);
                else
                {
                    float icon=Mathf.Min(38,size);
                    Ui.Icon(row,PartIcons[s],icon,color,10+(size-icon)/2,(eh-icon)/2);
                }
                float dx=size+24;
                Word(row,Sessions[s],21,Theme.Ink,dx,0,104,eh,true);
                Word(row,filled?artist.name:"+ 멤버 선택",22,filled?Mint:Theme.Muted,dx+108,0,142,eh,true);
                slotStatus[i]=Word(row,"",18,Theme.Muted,dx+252,0,rw-dx-299,eh,false,TextAnchor.MiddleRight);
                Word(row,"›",28,Theme.Muted,rw-42,0,38,eh,true,TextAnchor.MiddleCenter);
                Hit(row,()=>{if(agency.Producing){AskCancel();return;}pickSlot=slot;Draw();});
            }
            float balanceLeft=AlbumAiHeader?(w<995?260:306):238;
            balanceText=Word(body,"",19,Theme.Muted,balanceLeft,12,w-314-balanceLeft,56,true,TextAnchor.MiddleRight);
            float split=rw*.54f;
            statusText=Word(body,"",23,Mint,sx+4,bottom-78,split-8,38,true);
            statusText.name="Release expected net";
            energyText=Word(body,"",19,Theme.Muted,sx+split,bottom-78,rw-split-4,38,true,TextAnchor.MiddleRight);
            estimateTime=Word(body,"",18,Theme.Muted,sx+4,bottom-40,split-8,34);
            estimateGate=Word(body,"",18,Theme.Muted,sx+split,bottom-40,rw-split-4,34,true,TextAnchor.MiddleRight);
            float pw=rw*.31f;
            var hear=Block(body,"미리듣기",sx,bottom,pw,68,Theme.Raised);
            preview=Hit(hear,TogglePreview);
            Ui.Icon(hear,"headphones",26,Theme.Amber,(pw-130)*.5f,21);
            previewText=Word(hear,"",22,Theme.Amber,(pw-130)*.5f+35,0,112,68,true);
            release=KeyButton(body,"발매 진행","발매",sx+pw+12,bottom,rw-pw-12,68,()=>{
                if(agency.receiptTrack>0)Receipt();
                else if(agency.Producing)AskCancel();
                else Publish();
            },true);
            releaseText=release.GetComponentInChildren<Text>();
            UpdateStudio();
            if(cancelling)CancelDialog(w,h);
            else if(pickingDuet)SelectPair(w,h);
            else if(pickSlot>=0)ChooseMember(w,h);
            else if(confirming)Confirm(w,h);
            else if(showRequirements)Requirements(w,h);
        }

        static void Portrait(Transform p, Artist artist, float x,float y,float size)
        {
            Texture image=null;
            if (artist!=null && artist.id>=0 && artist.id<Art.Length)
                image=Resources.Load<Texture2D>("Cartoons/"+Art[artist.id]);
            Ui.Place(Ui.Portrait(p,image,10),x,y,size,size);
        }

        static string NetIncome(long profit) => "예상 순수익  "+profit.ToString("+#,0;-#,0;0")+"원";

        void UpdateStudio()
        {
            if(goalText==null || release==null)return;
            var r=Assess();
            bool collected=m.Available(Target);
            int required=(Target-1)%3;
            SetExpectedRating(r.score);
            void Condition(Text text,int actual,int target)
            {
                text.text=(actual>=target?"✓ ":"")+actual+"/"+target;
                text.color=actual>=target?Mint:Theme.Coral;
            }
            Condition(goalText,r.parts,4);
            Condition(scoreRequirementText,r.score,MusicState.RequiredScore[required]);
            Condition(indexText,r.index,MusicState.RequiredIndex[required]);
            if(ruleText!=null)
                ruleText.text=collected?"이미 보관함에 있는 곡이에요.":
                    $"해금 보상 외주 수익 +{Agency.SongPercent}%  ·  조건 보기 ›";
            balanceText.text="잔액  "+(AlbumAiHeader && panelSize.x<995?Cash(agency.money):agency.money.ToString("N0"))+"원";
            for (int i=0;i<4;i++)
            {
                var a=Assigned(i);
                if (a==null) {slotStatus[i].text="";continue;}
                int tier=Tier(a,Parts[Style][i]);
                slotStatus[i].text=Ui.RankNames[tier]+" "+Points[tier]+"점  ·  "+(a.Room==4?"휴식 중":"체력 "+a.energy);
                slotStatus[i].color=Ready(a)?Theme.Muted:Theme.Coral;
            }
            statusText.text=NetIncome(r.profit);
            statusText.color=r.profit<0?Theme.Coral:Mint;
            energyText.text="예상 제작비 "+r.cost.ToString("N0")+"원";
            energyText.color=Theme.Muted;
            estimateTime.text=$"제작 {agency.Cycle*30/60f:0.#}분  ·  1인당 체력 −20";
            estimateGate.text=r.block!=null?"발매 불가 · "+r.block:"편성·해금 보너스 +"+(Agency.BandPercent+r.teamPercent+(r.firstBonus>0?Agency.NewSongPercent:0))+"%";
            estimateGate.color=r.block!=null?Theme.Coral:Theme.Amber;
            releaseText.text="제작 및 발매   ·   "+Cash(r.cost)+"원";
            bool blocked=r.block!=null && !agency.Producing && agency.receiptTrack<=0;
            release.interactable=!blocked || agency.Producing || agency.receiptTrack>0;
            release.image.color=blocked?Theme.Hex(0x49323B):Theme.Amber;
            releaseText.color=blocked?Theme.Coral:Theme.AmberInk;
            if(blocked)releaseText.text=collected?"장르 수집 완료":"발매 불가  ·  "+r.block;
            if(agency.Producing)
            {
                releaseText.text="제작 취소";
                energyText.text=agency.WaitingForRest?"회복 후 자동 재개":agency.money<r.cost?"제작비 충전 대기":"제작 중   "+100*agency.studioTicks/agency.Cycle+"%";
                energyText.color=Mint;
                estimateTime.text="예상 제작비 "+Cash(r.cost)+"원";
                estimateGate.text="남은 제작 "+Timecode(Math.Max(0,agency.Cycle-agency.studioTicks)*30);
                estimateGate.color=Mint;
            }
            Ui.FitAmount(statusText,23);
            Ui.FitAmount(energyText,19);
            if(agency.receiptTrack>0)
            {
                statusText.text="신곡 발매 완료";
                statusText.color=Mint;
                energyText.text="순수익 "+SignedWon(agency.receiptProfit);
                estimateTime.text="정산 및 영구 보상 지급 완료";
                estimateGate.text="발매 결과 확인 후 편성 가능";
                estimateGate.color=Mint;
                releaseText.text="발매 결과 확인";
                release.interactable=true;
            }
            preview.interactable=Previewing || r.parts>0;
            preview.image.color=Previewing?Theme.Hex(0x483522):Theme.Raised;
            previewText.text=Previewing?"듣기 중지":"미리듣기";
        }

        void Requirements(float w,float h)
        {
            var r=Assess();
            int n=(Target-1)%3;
            float ww=Mathf.Min(w-44,646);
            const float hh=488;
            void Close(){showRequirements=false;Draw();}
            var box=Overlay(w,h,ww,hh,Close);
            Word(box,Titles[Target]+"  ·  음원 해금 조건",27,Tint(Target),24,14,ww-48,54,true);
            Word(box,m.Available(Target)?"장르 수집 완료":r.block!=null?"발매 불가  ·  "+r.block:"발매 가능  ·  모든 조건 충족",20,r.block!=null?Theme.Coral:Mint,24,70,ww-48,40,true);
            void Requirement(int i,string title,int actual,int target)
            {
                bool pass=actual>=target;
                var row=Block(box,title,22,124+i*64,ww-44,56,Theme.Raised,12);
                Word(row,title,20,Theme.Ink,16,0,174,56,true);
                Word(row,(pass?"달성  ":"부족  ")+actual+" / "+target,21,pass?Mint:Theme.Coral,192,0,ww-254,56,true,TextAnchor.MiddleRight);
            }
            Requirement(0,"서로 다른 멤버",r.parts,4);
            Requirement(1,"평점",r.score,MusicState.RequiredScore[n]);
            Requirement(2,"발매 지수",r.index,MusicState.RequiredIndex[n]);
            Word(box,"세션 숙련도는 평점에, 기획사와 프로듀서 등급은 발매 지수에 반영돼요.",19,Theme.Muted,24,324,ww-48,58);
            KeyButton(box,"조건 닫기","편성으로 돌아가기",22,396,ww-44,68,Close,true);
        }

        RectTransform Overlay(float w,float h,float width,float height,Action close)
        {
            var dim=Block(body,"Dismiss",0,0,w,h,Theme.Alpha(Theme.Bg,.88f),0);
            Hit(dim,close);
            var box=Block(body,"Release dialog",(w-width)/2,(h-height)/2,width,height,Theme.Surface,20);
            box.GetComponent<Image>().raycastTarget=true;
            return box;
        }

        void ChooseMember(float w,float h)
        {
            float ww=Mathf.Min(630,w-48), hh=Mathf.Min(h-36,564);
            var box=Overlay(w,h,ww,hh,()=>{pickSlot=-1;Draw();});
            int s=Parts[Style][pickSlot];
            Word(box,Sessions[s]+" 담당 선택",28,Tint(Target),22,12,ww-44,54,true);
            Word(box,"다른 파트를 맡은 멤버를 고르면 자리를 맞바꿔요.",18,Theme.Muted,22,63,ww-44,36);
            float rh=(hh-194)/4;
            for(int j=0;j<4;j++)
            {
                var a=Find(j);
                var row=Block(box,"Artist "+j,18,104+j*rh,ww-36,rh-8,Theme.Raised);
                if (a==null) { Word(row,"영입 전",20,Theme.Muted,22,0,ww-80,rh-8);continue; }
                float size=Mathf.Min(70,rh-18);
                Portrait(row,a,10,5,size);
                int tier=Tier(a,s);
                Word(row,a.name+"   ·   "+Ui.RankNames[tier]+" "+Points[tier]+"점",22,Theme.Ink,size+24,0,ww-size-244,rh-8,true);
                string who="배정";
                for(int i=0;i<4;i++)if (Assigned(i)==a)who=i==pickSlot?"선택 중":Sessions[Parts[Style][i]]+" 교환";
                Word(row,who,18,Ready(a)?Mint:Theme.Coral,ww-222,0,162,rh-8,true,TextAnchor.MiddleRight);
                Hit(row,()=>Pick(pickSlot,a.id));
            }
            KeyButton(box,"슬롯 비우기","비우기",18,hh-82,(ww-46)/2,62,()=>Pick(pickSlot,-1));
            KeyButton(box,"닫기","닫기",28+(ww-46)/2,hh-82,(ww-46)/2,62,()=>{pickSlot=-1;Draw();},true);
        }

        internal bool CloseStudioDialog()
        {
            if(cancelling){cancelling=false;Draw();return true;}
            if(!recording || (pickSlot<0 && !confirming && !showRequirements && !pickingDuet))return false;
            pickingDuet=false;
            showRequirements=false;
            pickSlot=-1;
            confirming=false;
            Draw();
            return true;
        }

        void Confirm(float w,float h)
        {
            var a=Assess();
            confirmPrice=a.cost;
            confirmProfit=a.profit;
            confirmTarget=Target;
            confirmIndex=a.index;
            confirmStudioTicks=a.studioTicks;
            bool reset=a.studioTicks>0;
            float ww=Mathf.Min(646,w-40),hh=reset?438:358;
            var box=Overlay(w,h,ww,hh,()=>{confirming=false;Draw();});
            Word(box,Titles[Target]+"   ·   "+(a.duet>0?"듀오 발매":a.parts+"인 발매"),28,Theme.Ink,24,18,ww-48,48,true);
            Word(box,NetIncome(a.profit),25,a.profit<0?Theme.Coral:Mint,24,76,ww-48,44,true);
            Word(box,"제작비 "+a.cost.ToString("N0")+"원   ·   참여자 1인당 체력 −20",20,Theme.Muted,24,122,ww-48,39);
            Word(box,$"편성 고정   ·   제작 {agency.Cycle*30/60f:0.#}분   ·   외주 수익 영구 +{Agency.SongPercent}%\n"+(agency.artists.Exists(x=>!Ready(x))?"회복 후 같은 멤버로 자동 시작해요.":"제작 중에는 편성 변경 시 취소 확인이 필요해요."),20,a.pass?Mint:Theme.Ink,24,172,ww-48,62,true);
            if(reset)
            {
                var warning=Block(box,"Recording reset",20,248,ww-40,72,Theme.Hex(0x382731),12);
                string notice=agency.artists.Exists(member=>member.joinNextRecording)?
                    "정기 녹음이 초기화되고 합류 예약이 취소돼요.":"제작을 시작하면 팀의 정기 녹음이 초기화돼요.";
                Word(warning,$"{notice}\n진행률  {100*a.studioTicks/agency.Cycle}%  →  0%",20,Theme.Amber,16,4,ww-72,64,true);
            }
            KeyButton(box,"취소","취소",20,hh-89,ww*.35f,68,()=>{confirming=false;Draw();});
            KeyButton(box,"제작 및 발매",reset?"녹음 초기화 후 제작":"제작 시작",ww*.35f+32,hh-89,ww*.65f-52,68,Publish,true);
        }

        void Reward(float w,float h)
        {
            if(fresh && !ending && video==null && releaseResult!=null)
            {
                DrawReleaseResult(w,h);
                return;
            }
            float cx=w*.5f;
            string heading=ending?"모든 음원을 모았어요":fresh?"새 음악 해금  ·  "+m.Count+" / 6":video!=null?"뮤직비디오":duetTier>0?"듀오 발매 완료":releasedBand?"풀 세션 발매 완료":"발매 기록";
            Word(body,heading,29,Mint,20,18,w-40,58,true,TextAnchor.MiddleCenter);
            float area=h-322;
            if (videoImage!=null)
            {
                float scale=Mathf.Min((w-40)/videoImage.width,area/videoImage.height);
                float vw=videoImage.width*scale,vh=videoImage.height*scale;
                var picture=Ui.Place(Ui.Node(body,"Music video"),cx-vw/2,84+(area-vh)/2,vw,vh).gameObject.AddComponent<RawImage>();
                picture.texture=videoImage;
            }
            else if (ending)
            {
                float size=Mathf.Min((w-86)/3,(area-12)/2,300);
                for(int id=1;id<=6;id++)
                    Jacket(body,id,cx-(3*size+24)/2+(id-1)%3*(size+12),84+(area-2*size-12)/2+(id-1)/3*(size+12),size);
            }
            else if(duetTier>0)DuetArt(cx,area,w);
            else
            {
                float size=Mathf.Min(area,w-56,540);
                Jacket(body,releaseId,cx-size*.5f,84+(area-size)*.5f,size);
            }
            Word(body,ending?"ARTIST ON   /   06":"「"+Titles[releaseId]+"」",34,Theme.Ink,20,h-224,w-40,54,true,TextAnchor.MiddleCenter);
            Word(body,ending?"두 장르의 여섯 곡을 모두 완성했어요. 이후에도 기획사를 운영할 수 있어요.":feedback,21,Theme.Muted,24,h-164,w-48,58,false,TextAnchor.MiddleCenter);
            bool finish=!ending && fresh && m.Count==6;
            if((duetTier>0 || releasedBand) && !finish && !ending && video==null && agency.NextShow!=null)
            {
                float span=Mathf.Min(624,w-48);
                KeyButton(body,"발매 결과 확인","나중에",cx-span/2,h-89,span*.31f,68,()=>Mode(false));
                KeyButton(body,"공연 시작",agency.invitations.Count>1?"첫 예약 공연 보기":releasedBand?"풀 세션 공연 열기  ›":"듀오 공연 열기  ›",cx-span/2+span*.31f+12,h-89,span*.69f-12,68,
                    ()=>GetComponent<ArtistOnApp>().BeginShow(),true);
                return;
            }
            KeyButton(body,"발매 결과 확인",finish?"엔딩 보기":ending?"음악 보관함으로":"계속",cx-160,h-89,320,68,()=>
            {
                CloseMovie();Resume();
                if (finish) {ending=true;Draw();}
                else Mode(false);
            },true);
        }
    }
}
