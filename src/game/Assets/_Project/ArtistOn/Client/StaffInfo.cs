using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        RectTransform staffInfo;
        bool StaffInfoOpen=>staffInfo!=null;

        // StudioStaff와 동일한 4열 아틀라스를 사용해 상반신을 잘라 내며 임시 스프라이트를 생성하지 않는다.
        static Rect StaffCrop(int index)=>new((index+.1f)/Staff.Length,.4f,.8f/Staff.Length,.6f);
        internal static RawImage StaffPortrait(Transform parent,Texture2D atlas,int index,float x,float y,float size)
        {
            var portrait=Ui.Node(parent,"Staff portrait").gameObject.AddComponent<RawImage>();
            Ui.Place(portrait,x,y,size,size);
            portrait.texture=atlas;
            portrait.uvRect=StaffCrop(index);
            portrait.raycastTarget=false;
            return portrait;
        }

        bool CloseStaffInfo()
        {
            if(!StaffInfoOpen)return false;
            var layer=staffInfo.gameObject;
            staffInfo=null;
            layer.SetActive(false);
            if(Application.isPlaying)Destroy(layer);else DestroyImmediate(layer);
            touched=Time.unscaledTime;
            return true;
        }

        string SupplyRateText(int grade) => $"시간당 {Puzzles.HourlySupply(grade,a.rooms[1])}개";

        string StaffBenefit(int id,int grade)
        {
            return id switch
            {
                0 when grade==0=>$"기본 외주 보수   ·   {SupplyRateText(grade)} · 1성",
                0=>$"외주 보수 +{ManagerBonus(grade)*100:0}%   ·   {SupplyRateText(grade)} · 1~2성",
                1=>$"잠재 등급 상승 기본 확률  {ScoutBasePercent(grade):0.#}%",
                2=>grade==0?"기본 연습 경험치":$"연습 경험치 +{TrainerBonus(grade)*100:0}%",
                _ when grade==0=>"기본 파트 매출과 발매 지수",
                _=>$"파트 매출 +{ProducerPercent(grade)}%   ·   발매 지수 +{ProducerPercent(grade)}%"
            };
        }

        string CurrentStaffBenefit(int id,int grade)
        {
            if(grade<0)return "채용하면 C 랭크 효과가 적용돼요.";
            return id switch
            {
                0 when grade==0=>$"업무 자동 복귀   ·   {SupplyRateText(grade)} · 1성",
                0=>$"업무 자동 복귀   ·   {SupplyRateText(grade)} · 1~2성",
                1=>$"실제 상승 확률 {a.ScoutPromotionChance*100:0.#####}%   ·   기획실 Lv.{a.rooms[0]}   ·   운 {a.Luck} (×{a.LuckMultiplier:0.####})",
                2=>StaffBenefit(id,grade)+"   ·   "+(a.Intensive?$"집중 훈련 {a.artists.FindAll(x=>x.intensive).Count}명":"일반 훈련"),
                _=>StaffBenefit(id,grade)
            };
        }

        string StaffCondition(int id)
        {
            return id switch
            {
                0=>a.staff[0]==3?"3성 → 4성 조합 50% · 3회 연속 실패 후 확정 · 최고 시설에서 전문 세션 우선":
                    "B부터 1성 80% · 2성 20% 공급. 3~4성은 조합으로 획득해요.",
                1=>a.Advanced?"S 특전 적용 중   ·   다음 고급 탐색의 S 후보 확률 "+(a.SChance*100).ToString("0.####")+"%":
                    "스카우터 S, 기획사 S, 기획실 Lv.3이면 고급 탐색이 열려요.",
                2=>a.Intensive?"S 특전 적용 중   ·   집중 훈련을 켜면 연습 경험치와 연습비가 모두 2배예요.":
                    "트레이너 S, 기획사 S, 모든 방 Lv.3이면 집중 훈련이 열려요.",
                _=>"파트 매출 보너스는 정기 녹음과 정식 발매에 모두 적용돼요."
            };
        }

        void ShowStaffInfo(int id)
        {
            if((uint)id>=Staff.Length || RewardsOpen || Guiding)return;
            CloseStaffInfo();
            touched=Time.unscaledTime;
            int grade=a.staff[id];
            bool hired=grade>=0,full=grade==Grades.Length-1;
            const float pad=24;
            float height=id==1?708:644;
            float width=Mathf.Min(w-40,752),inner=width-2*pad;
            staffInfo=Ui.Fill(Ui.Node(safe,"Staff info"));
            Plate(staffInfo,"Dim",0,0,w,h,Theme.Hex(0x050812,.76f),0);
            var outside=Ui.Fill(Ui.Node(staffInfo,"Dismiss staff info"));
            Ui.Touch(outside,()=>CloseStaffInfo());
            var panel=Plate(staffInfo,"Staff profile",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x151B2A),24);
            panel.GetComponent<Image>().raycastTarget=true;
            var frame=Ui.Shape(panel,"Frame",Shapes.Ring(24,1.5f),Theme.LineStrong);
            Ui.Fill(frame.rectTransform);

            var portrait=Plate(panel,"Portrait",pad,20,92,92,Theme.Hex(0x30374B),16);
            StaffPortrait(portrait,Resources.Load<Texture2D>(AgencyWorld.Art+"Staff"),id,0,0,92);
            var title=Txt(panel,Staff[id],32,Theme.Ink,132,19,168,50,true);
            float badgeX=148+Mathf.Ceil(title.preferredWidth);
            var rank=Plate(panel,"Current rank",badgeX,27,104,36,hired?Mint:Theme.Raised,12);
            Txt(rank,hired?Grades[grade]+" 랭크":"미채용",20,hired?Theme.TealInk:Theme.Muted,0,0,104,36,true,true);
            Txt(panel,CurrentStaffBenefit(id,grade),21,hired?Mint:Theme.Muted,132,68,width-224,36,true).name="Current staff effect";
            var close=Btn(panel,"",width-82,24,62,62,()=>CloseStaffInfo());
            close.name="Close staff info";
            Ui.Icon(close.transform,"close",26,Theme.Ink,18,18);

            Plate(panel,"Divider",pad,132,inner,1,Theme.LineStrong,0);
            Txt(panel,"랭크별 효과",24,Theme.Ink,pad,144,170,38,true);
            string note=id==1 && hired?(a.rank<grade?$"기획사 {Grades[a.rank]} 랭크 기준으로 보정돼요":"기획실 레벨과 운에 따라 달라져요"):
                "현재 랭크의 수치만 적용돼요";
            Txt(panel,note,18,Theme.Muted,width-pad-360,144,360,38).alignment=TextAnchor.MiddleRight;
            for(int step=0;step<Grades.Length;step++)
            {
                bool current=step==grade,done=step<grade,next=step==grade+1;
                Color accent=current?Mint:next?Theme.AmberTop:Theme.Muted;
                var row=Plate(panel,"Staff tier "+Grades[step],pad,194+step*72,inner,64,
                    current?Theme.Hex(0x1B3D3E):Theme.Hex(0x20283A),14);
                if(current)Ui.Fill(Ui.Shape(row,"Active",Shapes.Ring(14,2),Mint).rectTransform);
                var stamp=Plate(row,"Grade",12,10,44,44,current?Mint:Theme.Hex(0x303B52),10);
                Txt(stamp,Grades[step].ToString(),25,current?Theme.TealInk:accent,0,0,44,44,true,true);
                Txt(row,StaffBenefit(id,step),21,done?Theme.Muted:Theme.Ink,
                    74,0,inner-196,64,current);
                string status=current?"적용 중":done?"달성":next?hired?"다음 랭크":"채용 시":"잠김";
                Txt(row,status,19,accent,inner-114,0,98,64,true,true);
            }
            Txt(panel,StaffCondition(id),19,Theme.Muted,pad,482,inner,42);
            Plate(panel,"Divider",pad,536,inner,1,Theme.LineStrong,0);

            string goal=full?"최고 랭크 달성":hired?Grades[grade+1]+" 랭크 승급":"C 랭크 채용";
            long cost=a.StaffPrice(id);
            int required=a.StaffRankNeeded(id);
            string price=full?"":cost==0?"   ·   무료":"   ·   "+Cash(cost)+"원";
            string requirement=full?"모든 랭크를 달성했어요.":a.artists.Count==0?"첫 아티스트를 먼저 영입해 주세요.":
                required>a.rank?$"기획사 {Grades[required]} 랭크부터 가능해요.":cost>a.money?"잔액이 부족해요.":
                hired?"지금 승급할 수 있어요.":"지금 채용할 수 있어요.";
            Txt(panel,goal+price,23,Theme.AmberTop,pad,549,inner-200,40,true);
            Txt(panel,requirement,19,Theme.Muted,pad,590,inner-200,31);
            bool ready=!full && a.artists.Count>0 && required<=a.rank && cost<=a.money;
            var action=Btn(panel,full?"최고 랭크":hired?Grades[grade+1]+" 승급":"채용하기",width-pad-172,555,172,66,ready?()=>{
                if(!panel || !panel.gameObject.activeInHierarchy || a.staff[id]!=grade || RewardsOpen)return;
                var error=a.Hire(id);
                if(error!=""){ShowStaffInfo(id);Notify(error);return;}
                Save();
                world.Refresh();
                if(page==Page.Home){RefreshHud();SyncHomeZoom();}
                else refreshRoom?.Invoke();
                if(wallet)wallet.text=Cash(a.money)+" 원";
                ShowStaffInfo(id);
            }:null,1);
            action.name="Upgrade staff "+id;
            UiMotion.Attach(action);
            if(id==1)
            {
                var recruit=Btn(panel,"아티스트 영입   ›",pad,635,inner,54,()=>Go(Page.Scout),2);
                recruit.name="Scout recruitment";
                UiMotion.Attach(recruit);
            }
        }
    }
}
