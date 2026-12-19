using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] MomentTitles={"새벽에 적어 둔 한 줄","흔들린 단체 사진","책상 위의 리듬","게임 속 숨은 멜로디"};
        static readonly string[] MomentLines={
            "“후렴 마지막 줄을 바꿔 봤어.\n혼자 불러 볼까, 같이 화음을 넣을까?”",
            "“셔터를 누른 순간 다 같이 웃었어.\n이 장면을 피아노로 남기고 싶어.”",
            "“컵이랑 연필로 두드리다 재미있는\n리듬을 찾았어. 한 번 들어 볼래?”",
            "“보스전이 끝난 뒤에 나온 짧은 선율,\n현악기로 켜 보면 어떨까?”"
        };
        static readonly string[] SoloActions={"후렴을 녹음한다","사진에 어울리는 곡을 친다","드럼으로 비트를 옮긴다","현악기로 선율을 딴다"};
        static readonly string[] SharedActions={"화음을 맞춘다","사진을 다시 찍는다","리듬을 주고받는다","함께 게임을 한다"};
        static readonly int[] MoodPanels={0x422C39,0x1D4145,0x482C43,0x253659};

        void MomentPage()
        {
            var lead=a.MomentLead;
            if(lead==null){Go(Page.Alerts);return;}
            int id=lead.id,token=a.momentNumber;
            var guest=a.MomentGuest;
            Header("멤버의 이야기",Page.Alerts);
            float width=Mathf.Min(1030,w-44),height=Mathf.Min(h-132,Wide?556:800);
            var pane=Plate(view,"Moment", (w-width)*.5f,90+(h-98-height)*.5f,width,height,Theme.Surface,26);
            float art=Wide?width*.35f:width-40,ah=Wide?height-40:height*.355f;
            var stage=Plate(pane,"Portrait",20,20,art,ah,Theme.Hex(MoodPanels[id]),18);
            Portraits.Draw(Ui.Place(Ui.Node(stage,"Member"),0,6,art,ah-6),lead.name);
            float x=Wide?art+50:30,y=Wide?32:ah+32,span=width-x-30;
            Txt(pane,lead.name+"   /   "+Agency.Sessions[lead.Main],21,Mint,x,y,span,36,true);
            Txt(pane,MomentTitles[id],33,Theme.Ink,x,y+39,span,49,true);
            Txt(pane,MomentLines[id],24,Theme.Ink,x,y+94,span,86);
            float top=y+195,step=(height-top-93)*.5f;
            void Choice(bool practice,float py)
            {
                int add=a.MomentBenefit(practice);
                string title=practice?SoloActions[id]:guest==null?"잠시 쉬어 간다":guest.name+"  ·  "+SharedActions[id];
                string gain=(practice?Agency.Sessions[lead.Main]+" 경험치":guest==null?"체력":"친밀도")+" +"+add;
                if(add==0){title="인터뷰를 남긴다";gain="출연료 +300원";}
                var b=Btn(pane,"",x,py,span,step-10,()=>{
                    if(a.MomentBenefit(practice)!=add){Go(Page.Moment);Notify("상태가 바뀌었어요. 보상을 다시 확인해 주세요.");return;}
                    if(a.DecideMoment(token,practice,out string result))Done(result,Page.Alerts);
                },practice?2:3);
                b.name=practice?"개인 활동":"함께하기";
                Txt(b.transform,title,21,Theme.Ink,17,0,span-224,step-10,true);
                Txt(b.transform,gain+"  ›",19,practice?Mint:Lilac,span-202,0,194,step-10,true,true);
            }
            Choice(true,top);
            if(a.MomentBenefit(true)>0 || a.MomentBenefit(false)>0)Choice(false,top+step);
            Btn(pane,"나중에 결정",x,height-82,span,58,()=>Go(Page.Alerts));
        }
    }
}
