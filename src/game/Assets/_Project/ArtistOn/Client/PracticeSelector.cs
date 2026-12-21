using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        Action refreshPracticeQuote;
        void ChoosePractice(Artist x,SeatChange change=null)
        {
            if(review || page!=Page.Room || roomId!=2 || RewardsOpen)return;
            int part=x.session;
            bool follow=x.follow;
            var mask=review=Plate(view,"Practice selector",0,0,w,h,Theme.Hex(0x050812,.76f),0);
            mask.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(676,w-36);
            float height=change!=null?686:648;
            var p=Plate(mask,"Practice settings",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x171F30),22);
            var title=Txt(p,"",26,Theme.Ink,24,9,width-234,46,true);
            var energy=Txt(p,"",21,Theme.Ink,width-205,12,181,43,true);
            energy.alignment=TextAnchor.MiddleRight;
            var cost=Txt(p,"",19,Mint,24,52,width-48,34,true);
            var buttons=new Button[6];
            var faces=new Text[6];
            var ticks=new Image[6];
            var levels=new Text[6];
            var numbers=new Text[6];
            var bars=new RectTransform[6];
            float cell=(width-60)/2;
            void Close()
            {
                mask.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(mask.gameObject);
                else DestroyImmediate(mask.gameObject);
                review=null;
                refreshPracticeQuote=null;
                refreshRoom();
            }
            var plan=Plate(p,"Practice forecast",24,412,width-48,138,Theme.Hex(0x0E1626),15);
            float inner=width-86;
            var goal=Txt(plan,"",22,Theme.AmberTop,19,8,inner-230,36,true);
            goal.name="Practice goal";
            var level=Txt(plan,"",18,Theme.Muted,inner-211,8,230,36,true);
            level.alignment=TextAnchor.MiddleRight;
            var estimate=Txt(plan,"",26,Theme.Ink,19,43,inner*.5f,45,true);
            estimate.name="Practice ETA";
            var tuition=Txt(plan,"",24,Mint,19+inner*.5f,43,inner*.5f,45,true);
            tuition.name="Practice tuition";
            tuition.alignment=TextAnchor.MiddleRight;
            var summary=Txt(plan,"",19,Theme.Muted,19,91,inner,36);
            summary.name="Practice stamina";
            Text quote=null;
            if(change!=null)
            {
                quote=Txt(p,"",20,Mint,24,551,width-48,39,true,true);
                quote.name="Practice income";
            }
            Btn(p,"취소",24,height-88,147,66,Close);
            string apply=x.Room==2?"설정 적용":"연습 시작";
            var start=Btn(p,apply,183,height-88,width-207,66,()=>WithRecordingWarning(x,2,()=>{
                if(x.xp[part]>=x.Cap(part)){Notify("이 세션의 숙련도가 최대예요.");return;}
                if(a.money<a.LessonCost(x)){Notify("연습비가 부족해요.");return;}
                if(change==null && x.Room!=2)
                {Close();Notify("업무가 바뀌었어요. 다시 선택하세요.");return;}
                double previousRate=a.Income().Net;
                int old=x.session;
                x.session=part;
                if(change!=null && !ApplySeat(change))
                { x.session=old;Close();return; }
                x.follow=follow;
                Close();
                bool saved=TrySave();
                world.Refresh();
                if(saved && change!=null)TransferNotice(x,previousRate);
            },outgoing:change?.previous),1);
            start.name="Apply practice";
            Button toggle=null;
            toggle=Btn(p,"",24,349,width-48,52,()=>{follow=!follow;Refresh();});
            for(int i=0;i<6;i++)
            {
                int s=i;
                var b=buttons[i]=Btn(p,"",24+(i%2)*(cell+12),93+i/2*85,cell,77,()=>{part=s;Refresh();});
                b.name="Practice session "+i;
                Ui.Icon(b.transform,SessionIcons[i],23,Theme.Muted,14,9);
                ticks[i]=Ui.Icon(b.transform,"check",23,Mint,cell-95,9);
                faces[i]=Txt(b.transform,(i==x.Main?"★ ":"")+Sessions[i],20,Theme.Ink,46,3,cell-146,34,true);
                levels[i]=Txt(b.transform,"",18,Theme.Ink,cell-70,3,62,34,true,true);
                numbers[i]=Txt(b.transform,"",18,Theme.Muted,16,31,cell-32,29);
                var progress=Ui.Place(Ui.Bar(b.transform,0,Mint,5),16,62,cell-32,5);
                bars[i]=(RectTransform)progress.GetChild(0);
            }
            void Refresh()
            {
                for(int i=0;i<6;i++)
                {
                    buttons[i].image.color=i==part?Theme.Hex(0x1F4846):Theme.Raised;
                    faces[i].color=i==part?Mint:Theme.Ink;
                    ticks[i].gameObject.SetActive(i==part);
                    levels[i].text=$"Lv.{x.SessionLevel(i)}";
                    numbers[i].text=SessionProgress(x,i,out float fraction);
                    bars[i].anchorMax=new Vector2(fraction,1);
                }
                int stamina=a.CurrentEnergy(x);
                energy.text=$"체력  {stamina} / 120";
                energy.color=stamina<30?Theme.Coral:Theme.Ink;
                long fee=a.LessonCost(x);
                cost.text=$"30초마다  +{a.LessonXp(x,part):0.##} EXP    ·    연습비 {fee:N0}원";
                if(quote!=null)
                {
                    var before=a.Income();
                    var after=a.Income(x,2,change.previous);
                    quote.text="분당 순수익  "+SignedRate(before.Net)+" → "+SignedRate(after.Net)+"     "+RateChange(before.Net,after.Net);
                    quote.color=RateColor(after.Net-before.Net);
                }
                var forecast=a.PlanPractice(x,part,follow,Now);
                title.text=$"{x.name}  Lv.{x.Level}  ·  세션 선택";
                SetPracticePlan(x,part,forecast,goal,level,estimate,tuition,summary);
                SetOption(toggle,follow?"만렙 시 다음 파트로 전환   ·   켜짐":"만렙 시 다음 파트로 전환   ·   꺼짐",follow,true);
                string blocked=x.xp[part]>=x.Cap(part)?"숙련도 최대":stamina<1?"체력 부족":a.money<fee?"잔액 부족":null;
                start.interactable=blocked==null;
                SetOption(start,blocked??Sessions[part]+"  ·  "+apply,true);
            }
            refreshPracticeQuote=Refresh;
            Refresh();
        }

        void SetPracticePlan(Artist x,int part,PracticePlan plan,Text goal,Text level,Text eta,Text fee,Text detail)
        {
            int rank=x.Rank;
            goal.text=plan.goal switch {
                PracticeGoal.Rank=>$"종합 {Grades[rank]} → {Grades[rank+1]}   ·   {x.Score:N0} / {Milestones[rank+1]:N0}점",
                PracticeGoal.PartLimit=>"파트 최대치까지  ·  승급 전 연습 종료",
                PracticeGoal.ManualStop=>"수동 연습 종료까지  ·  재배정 필요",
                PracticeGoal.MaxRank=>"종합 S  ·  다음 숙련도 목표까지",
                _=>x.energy<1?"체력 회복 필요":"이 파트의 숙련도 최대"
            };
            bool shortfall=plan.cost>a.money;
            level.color=shortfall?Theme.Coral:Theme.Muted;
            level.text=shortfall?$"잔액 대비 {Cash(plan.cost-a.money)}원 부족":
                plan.levelSeconds>0?$"{Sessions[part]} {Skills[x.Skill(part)+1]}  ·  {TimeUntil(plan.levelSeconds)}":"";
            bool valid=plan.goal!=PracticeGoal.Unavailable;
            eta.text=valid?"약 "+TimeUntil(plan.seconds):"";
            fee.text=valid?$"연습비 {plan.cost:N0}원":"";
            string rest=plan.breaks>0?$"휴식 {plan.breaks}회 ({TimeUntil(plan.restSeconds)})":"휴식 없음";
            detail.text=valid?$"연습 {plan.lessons:N0}회  ·  체력 {plan.stamina:N0} 소모  ·  {rest}"+
                (plan.switches>0?$"  ·  전환 {plan.switches}회":""):
                x.energy<1?"체력이 1 이상일 때 시작할 수 있어요.":"다른 파트를 선택해 주세요.";
        }
    }
}
