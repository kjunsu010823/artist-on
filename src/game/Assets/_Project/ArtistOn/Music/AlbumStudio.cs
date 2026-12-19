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
        Text scoreText, indexText, ruleText, statusText, releaseText, previewText, balanceText;
        readonly Text[] slotStatus = new Text[4];
        Button release, preview;
        bool confirming;
        long confirmPrice;
        int confirmTarget;
        int confirmStudioTicks;
        static string Cash(long n) => n>=100000000 ? (n/100000000d).ToString("0.##")+"억" :
            n>=10000 ? (n/10000d).ToString("0.##")+"만" : n.ToString("N0");

        Artist Find(int id)
        {
            if (id<0) return null;
            foreach (var a in agency.artists) if (a!=null && a.id==id) return a;
            return null;
        }

        Artist Assigned(int slot) => Find(m.lineup[Style*4+slot]);
        static bool Ready(Artist a) => a!=null && a.Room!=4 && a.energy>=20;
        static int Tier(Artist a,int session) => Mathf.Clamp(a.Skill(session),0,3);

        // The roster has four fixed identities. Enumerating the assignment also handles
        // incomplete line-ups and avoids assigning a multi-instrumentalist twice.
        void Arrange(bool force)
        {
            int start=Style*4;
            int studio=0;
            foreach(var a in agency.artists)
                if(a!=null && a.Room==3)studio|=1<<a.id;
            if (!force && m.arrangedFor[Style]==agency.artists.Count && m.studioRoster[Style]==studio) return;
            var best=new[] {-1,-1,-1,-1};
            var row=new[] {-1,-1,-1,-1};
            int bestValue=-1;
            void Search(int slot,int value)
            {
                if(slot==4)
                {
                    if(value>bestValue) {bestValue=value;Array.Copy(row,best,4);}
                    return;
                }
                foreach(var a in agency.artists)
                {
                    // On entry use the room's lineup. An explicit recommendation
                    // can also fill open parts from the rest of the agency.
                    if (!Ready(a) || (!force && studio!=0 && a.Room!=3) || Array.IndexOf(row,a.id,0,slot)>=0) continue;
                    row[slot]=a.id;
                    int part=Parts[Style][slot];
                    Search(slot+1,value+1000+10*Points[Tier(a,part)]+(a.Main==part?1:0));
                }
                row[slot]=-1;
                Search(slot+1,value);
            }
            Search(0,0);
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

        struct Assessment
        {
            public int[] ids;
            public int score, index, parts, penalty, wait, studioTicks;
            public long cost, at;
            public string block;
            public bool pass;
        }

        Assessment Assess()
        {
            var r=new Assessment { ids=new int[4],at=Now };
            bool available=true;
            for(int i=0;i<4;i++)
            {
                var a=Assigned(i); r.ids[i]=a?.id??-1;
                if (a==null || Array.IndexOf(r.ids,a.id,0,i)>=0) continue;
                available &= Ready(a);
                if(a.job==3)r.studioTicks=agency.studioTicks;
                r.score+=Points[Tier(a,Parts[Style][i])];
                r.parts++;
            }
            int producer=agency.staff!=null && agency.staff.Length>3 ? agency.staff[3] : -1;
            r.penalty=m.Penalty(Style,r.at,out r.wait);
            r.index=MusicState.Index(r.score,agency.rank,producer,r.penalty);
            r.pass=MusicState.Qualifies(Target,r.parts,r.score,r.index);
            r.cost=agency.RecordCost(r.ids);
            if (agency.rooms==null || agency.rooms.Length<=3 || agency.rooms[3]<=0)
                r.block="기획사에서 녹음실을 먼저 지어 주세요.";
            else if (r.parts==0) r.block="녹음할 멤버를 한 명 이상 선택하세요.";
            else if (r.cost==0) r.block="한 멤버는 한 파트만 맡을 수 있어요.";
            else if (!available) r.block="휴식 중이거나 체력이 20 미만인 멤버가 있어요.";
            else if (agency.money<r.cost) r.block="제작비가 "+Cash(r.cost-agency.money)+" 부족해요.";
            return r;
        }

        void Publish()
        {
            Assessment r=Assess();
            if (r.block!=null) {confirming=false;feedback=r.block;Draw();return;}
            int id=Target;
            if (!confirming || confirmPrice!=r.cost || confirmTarget!=id || confirmStudioTicks!=r.studioTicks)
            {
                confirmPrice=r.cost; confirmTarget=id; confirmStudioTicks=r.studioTicks; confirming=true;
                Draw();
                return;
            }
            confirming=false;
            StopPreview();
            if (!agency.Release(r.ids,out long profit,out string reason))
            {
                feedback=reason;
                Draw();
                return;
            }
            fresh=m.Commit(Style,r.parts,r.score,r.index,r.at);
            releaseId=id;
            ending=false;
            artworkOpen=true;
            feedback=r.parts+"인 발매   ·   평점 "+r.score+"   ·   발매 지수 "+r.index+"   ·   순수익 "+(profit>=0?"+":"")+Cash(profit);
            if (fresh)
            {
                Sfx.Play("unlock");
                previous.Clear(); bag.Clear();
                Load(id);
            }
            else Sfx.Play("coin_gain");
            save?.Invoke();
            RefreshBar();
            if (fresh && id==6) Movie();
            Draw();
        }

        void SwitchStyle(int style)
        {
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
            float x=20,tw=wide?Mathf.Clamp(w*.39f,370,545):w-40;
            float overview=wide?h-118:Mathf.Clamp(h*.225f,138,300);
            var info=Block(body,"Release target",x,86,tw,overview,Theme.Surface,18);
            var color=Tint(Target);
            float sw=(tw-40)/2;
            for(int g=0;g<2;g++)
            {
                int s=g;
                KeyButton(info,"장르 "+Genre[g],Genre[g],16+g*(sw+8),12,sw,49,()=>SwitchStyle(s),Style==g);
            }
            float art=wide?Mathf.Min(overview-330,tw-90):Mathf.Min(overview-84,182);
            if (art<68) art=0;
            float tx=wide?20:art>0?art+32:18;
            float ty=wide?86+art:(overview+62-83)*.5f;
            if (art>0) Jacket(info,Target,wide?(tw-art)/2:16,wide?76:(overview+62-art)/2,art);
            float available=tw-tx-20;
            Word(info,(m.Available(Target)?"다시 발매  ·  ":"해금 목표  ·  ")+Titles[Target],25,color,tx,ty,available,34,true);
            if (wide)
            {
                scoreText=Word(info,"",26,Theme.Ink,tx,ty+48,available,39,true);
                indexText=Word(info,"",26,Theme.Ink,tx,ty+90,available,39,true);
                ruleText=Word(info,"",18,Theme.Muted,tx,ty+134,available,54);
                balanceText=Word(info,"",18,Theme.Muted,tx,overview-53,available,34);
            }
            else
            {
                scoreText=Word(info,"",20,Theme.Ink,tx,ty+33,available*.46f,28,true);
                indexText=Word(info,"",20,Theme.Ink,tx+available*.46f,ty+33,available*.54f,28,true);
                ruleText=Word(info,"",17,Theme.Muted,tx,ty+60,available,29);
                balanceText=null;
            }
            float sx=wide?tw+40:20,sy=wide?86:overview+100,rw=w-sx-20;
            Word(body,"세션 배정   ·   1~4인",24,Theme.Ink,sx+4,sy,rw-300,54,true);
            KeyButton(body,"배정 초기화","모두 비우기",sx+rw-286,sy+1,138,50,()=>
            {
                StopPreview();
                for(int i=0;i<4;i++)m.lineup[Style*4+i]=-1;
                feedback="";save?.Invoke();Draw();
            });
            KeyButton(body,"멤버 자동 배정","추천 배정",sx+rw-138,sy+1,138,50,()=>
            {
                Arrange(true); feedback="";save?.Invoke();Draw();
            });
            float rh=Mathf.Clamp((h-sy-229)/4,54,150);
            for(int i=0;i<4;i++)
            {
                int slot=i, s=Parts[Style][slot];
                var artist=Assigned(i);
                var row=Block(body,"Session "+s,sx,sy+64+i*rh,rw,rh-7,Theme.Surface,15);
                float eh=rh-7, size=Mathf.Min(98,eh-8);
                Portrait(row,artist,10,(eh-size)/2,size);
                float dx=size+23;
                Word(row,Sessions[s],21,color,dx,0,100,eh,true);
                Word(row,artist==null?"+ 멤버 선택":artist.name,23,artist==null?Mint:Theme.Ink,dx+107,0,136,eh,true);
                slotStatus[i]=Word(row,"",19,Theme.Muted,dx+242,0,rw-dx-277,eh,false,TextAnchor.MiddleRight);
                Ui.Icon(row,"back",18,Theme.Disabled,rw-12,eh/2+9).rectTransform.localRotation=Quaternion.Euler(0,0,180);
                Hit(row,()=>{pickSlot=slot;Draw();});
            }
            float bottom=h-94;
            statusText=Word(body,"",20,Theme.Muted,sx+4,bottom-60,rw-8,53,true);
            var pb=KeyButton(body,"미리듣기","미리듣기",sx,bottom,rw*.32f,68,TogglePreview);
            preview=pb;
            previewText=pb.GetComponentInChildren<Text>();
            release=KeyButton(body,"발매 진행","정식 발매",sx+rw*.32f+10,bottom,rw*.68f-10,68,Publish,true);
            releaseText=release.GetComponentInChildren<Text>();
            UpdateStudio();
            if (pickSlot>=0) ChooseMember(w,h);
            else if (confirming) Confirm(w,h);
        }

        static void Portrait(Transform p, Artist artist, float x,float y,float size)
        {
            Texture image=null;
            if (artist!=null && artist.id>=0 && artist.id<Art.Length)
                image=Resources.Load<Texture2D>("Cartoons/"+Art[artist.id]);
            Ui.Place(Ui.Portrait(p,image,10),x,y,size,size);
        }

        void UpdateStudio()
        {
            if (scoreText==null || release==null) return;
            var r=Assess();
            int n=(Target-1)%3;
            scoreText.text="평점   "+r.score+" / "+MusicState.RequiredScore[n];
            scoreText.color=r.score>=MusicState.RequiredScore[n]?Mint:Theme.Ink;
            indexText.text="발매 지수   "+r.index+" / "+MusicState.RequiredIndex[n];
            indexText.color=r.index>=MusicState.RequiredIndex[n]?Mint:Theme.Ink;
            ruleText.text=r.penalty==0?"기획사와 프로듀서가 발매 지수를 높여요.":
                "같은 장르 연속 발매  −"+r.penalty+"%   ·   "+Timecode(r.wait)+" 후 완화";
            if (balanceText!=null) balanceText.text="보유 재화   "+agency.money.ToString("N0");
            for (int i=0;i<4;i++)
            {
                var a=Assigned(i);
                if (a==null) {slotStatus[i].text="선택 사항";continue;}
                int tier=Tier(a,Parts[Style][i]);
                slotStatus[i].text=Ui.RankNames[tier]+" "+Points[tier]+"점  ·  "+(a.Room==4?"휴식 중":"체력 "+a.energy);
                slotStatus[i].color=Ready(a)?Theme.Muted:Theme.Coral;
            }
            statusText.text=r.block ?? (!string.IsNullOrEmpty(feedback)?feedback:ReleaseHint(r));
            statusText.color=r.block!=null?Theme.Coral:r.pass?Mint:Theme.Ink;
            releaseText.text=r.parts>0?r.parts+"인 발매   ·   "+Cash(r.cost)+"원":"정식 발매";
            release.interactable=r.block==null;
            preview.interactable=Previewing || r.parts>0;
            previewText.text=Previewing?"듣기 중지":"미리듣기";
        }

        string ReleaseHint(Assessment r)
        {
            if(m.Available(Target))return "이 장르의 모든 음원을 모았어요. 발매 수익을 받아요.";
            if(r.parts<4)return "수익을 얻을 수 있어요. 새 음원 해금에는 네 파트가 필요해요.";
            return r.pass?"이대로 발매하면 새 음원을 받아요.":"수익을 얻을 수 있어요. 평점과 발매 지수를 더 높여 보세요.";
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
            if(!recording || (pickSlot<0 && !confirming))return false;
            pickSlot=-1;
            confirming=false;
            Draw();
            return true;
        }

        void Confirm(float w,float h)
        {
            var a=Assess();
            confirmStudioTicks=a.studioTicks;
            bool reset=a.studioTicks>0;
            float ww=Mathf.Min(646,w-40),hh=reset?388:308;
            var box=Overlay(w,h,ww,hh,()=>{confirming=false;Draw();});
            Word(box,Titles[Target]+"   ·   "+a.parts+"인 발매",28,Theme.Ink,24,18,ww-48,48,true);
            Word(box,"제작비 "+a.cost.ToString("N0")+"원   ·   참여 멤버 한 명당 체력 20 사용",21,Theme.Muted,24,78,ww-48,39);
            Word(box,ReleaseHint(a),22,a.pass?Mint:Theme.Ink,24,126,ww-48,62,true);
            if(reset)
            {
                var warning=Block(box,"Recording reset",20,198,ww-40,72,Theme.Hex(0x382731),12);
                Word(warning,$"지금 발매하면 팀의 정기 녹음이 초기화돼요.\n진행률  {100*a.studioTicks/agency.Cycle}%  →  0%",20,Theme.Amber,16,4,ww-72,64,true);
            }
            KeyButton(box,"취소","취소",20,hh-89,ww*.35f,68,()=>{confirming=false;Draw();});
            KeyButton(box,"제작 및 발매",reset?"녹음 초기화하고 발매":"제작하고 발매",ww*.35f+32,hh-89,ww*.65f-52,68,Publish,true);
        }

        void Reward(float w,float h)
        {
            float cx=w*.5f;
            string heading=ending?"모든 음원을 모았어요":fresh?"새 음악 해금  ·  "+m.Count+" / 6":video!=null?"뮤직비디오":"발매 기록";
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
            else
            {
                float size=Mathf.Min(area,w-56,540);
                Jacket(body,releaseId,cx-size*.5f,84+(area-size)*.5f,size);
            }
            Word(body,ending?"ARTIST ON   /   06":"「"+Titles[releaseId]+"」",34,Theme.Ink,20,h-224,w-40,54,true,TextAnchor.MiddleCenter);
            Word(body,ending?"두 장르의 여섯 곡을 모두 완성했어요. 이후에도 기획사를 운영할 수 있어요.":feedback,21,Theme.Muted,24,h-164,w-48,58,false,TextAnchor.MiddleCenter);
            bool finish=!ending && fresh && m.Count==6;
            KeyButton(body,"발매 결과 확인",finish?"엔딩 보기":ending?"음악 보관함으로":"계속",cx-160,h-89,320,68,()=>
            {
                CloseMovie();Resume();
                if (finish) {ending=true;Draw();}
                else Mode(false);
            },true);
        }
    }
}
