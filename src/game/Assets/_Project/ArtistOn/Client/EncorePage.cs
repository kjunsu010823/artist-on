using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        Encore currentShow;
        RectTransform showProgress;
        readonly RectTransform[] wands=new RectTransform[22];
        Text cheer, crowd;
        float stageBottom;
        int lastLine, shownFans;
        const string EncoreQuote="“이 조합으로 한 곡 더 부탁해요!”";
        readonly RectTransform[] comments=new RectTransform[3];
        static string Line(Encore s,int line) => line==0 ? "“"+s.PairName+", 기다렸어요!”" :
            line==1 ? (s.IsBand?"“네 파트가 하나로 모일 때 소름 돋았어요!”":s.track<=3?"“둘이 눈 맞추는 순간, 소름 돋았어요.”":"“이 리듬에 가만히 있을 수가 없어요!”") :
            EncoreQuote;

        internal void BeginShow()
        {
            if(page==Page.Live || a.NextShow==null)return;
            currentShow=a.NextShow;
            if(!player.StartSong(currentShow)){Notify("공연 음원을 열지 못했어요. 알림함에서 다시 시도해 주세요.");return;}
            Go(Page.Live);
        }

        void StageScreen()
        {
            var s=currentShow;
            lastLine=shownFans=-1;
            float bar=Wide?82:96;
            float baseHeight=Wide?122:Mathf.Clamp(h*.23f,176,300);
            bool feed=h>w*1.52f;
            if(feed)baseHeight=h-bar-w*.87f;
            if(s.IsBand && !Wide)
            {
                // Hide neighboring floors and use the extra portrait space for the audience.
                baseHeight=Mathf.Max(baseHeight,h-bar-w*.46f);
                feed=baseHeight>=450;
            }
            stageBottom=h-baseHeight;
            Ui.Place(scene,0,bar,w,stageBottom-bar);
            world.Concert(s);
            var head=Plate(view,"Live header",0,0,w,bar,Theme.Hex(0x101827),0);
            var onAir=Plate(head,"On air",20,(bar-44)/2,96,44,Theme.Hex(0x9D2856),12);
            Txt(onAir,"LIVE",21,Theme.Ink,0,0,96,44,true,true);
            Txt(head,AlbumPlayer.TitleOf(s.track)+"   /   "+s.PairName,26,Theme.Ink,138,0,w-320,bar,true);
            Btn(head,"다음에 보기",w-162,(bar-55)/2,144,55,()=>Go(Page.Home));
            var navy=Theme.Hex(0x0C111E);
            var strip=Plate(view,"Fan area",0,stageBottom,w,baseHeight,navy,0);
            int n=wands.Length;
            for(int i=0;i<n;i++)
            {
                float gap=w/n;
                float size=gap*1.08f;
                float x=(i+.5f)*gap;
                Plate(view,"Audience",x-size*.5f,stageBottom-size*.57f,size,size,navy,Mathf.RoundToInt(size*.5f));
                var wand=wands[i]=Plate(view,"Light stick",x-5,stageBottom-52,10,97,navy,5);
                Plate(wand,"Glow",0,0,10,31,i%3==0?Mint:i%3==1?Lilac:Theme.Amber,5);
            }
            strip.SetAsLastSibling(); // Keep the swinging handles behind the audience text.
            Plate(view,"Track",0,stageBottom-4,w,4,Theme.Track,0);
            showProgress=Plate(view,"Music progress",0,stageBottom-4,w,4,Mint,0);
            if(feed)
            {
                Txt(strip,"실시간 응원",25,Lilac,30,26,w-310,55,true);
                crowd=Txt(strip,"",23,Mint,w-258,26,230,55,true,true);
                float step=Mathf.Min(142,(baseHeight-195)/3);
                for(int i=0;i<comments.Length;i++)
                {
                    var bubble=comments[i]=Plate(strip,"Fan "+i,24,105+i*step,w-48,step-12,Theme.Surface,18);
                    Color accent=i==0?Mint:i==1?Theme.Amber:Lilac;
                    Ui.Icon(bubble,"star",31,accent,21,(step-43)/2);
                    Txt(bubble,i==0?"별사탕":i==1?"오후네시":"파도",19,accent,72,6,w-156,(step-22)*.42f,true);
                    Txt(bubble,Line(s,i),23,Theme.Ink,72,(step-22)*.42f,w-154,(step-22)*.58f,true);
                    bubble.gameObject.SetActive(false);
                }
                Txt(strip,"공연이 끝나면 팬과 수익이 정산돼요.",20,Theme.Muted,24,109+step*3,w-48,60,false,true);
                cheer=null;
                ShowFrame(0);
                return;
            }
            float y=(baseHeight-(Wide?78:136))*.5f;
            Txt(strip,"실시간 응원",19,Lilac,32,y,w-64,32,true);
            cheer=Txt(strip,"",26,Theme.Ink,30,y+34,Wide?w-378:w-60,48,true);
            crowd=Txt(strip,"",26,Mint,Wide?w-339:32,Wide?y:y+86,Wide?310:w-64,Wide?80:46,true,Wide);
            ShowFrame(0);
        }

        void ShowFrame(float elapsed)
        {
            var s=currentShow;
            float p=Mathf.Clamp01(elapsed/AlbumPlayer.ShowLength);
            float beat=player.SampleShow(elapsed);
            for(int i=0;i<wands.Length;i++)
            {
                float bounce=Mathf.Sin(beat*Mathf.PI*2+i*.8f);
                var stick=wands[i];
                float x=(i+.83f)*w/wands.Length;
                float raised=44+Mathf.Min(22,w/72)+bounce*7;
                stick.anchoredPosition=new Vector2(x,-stageBottom+raised);
                stick.localRotation=Quaternion.Euler(0,0,Mathf.Sin(beat*Mathf.PI+i*.4f)*20);
            }
            showProgress.sizeDelta=new Vector2(p*w,4);
            int line=p<.32f?0:p<.7f?1:2;
            if(lastLine!=line)
            {
                lastLine=line;
                if(cheer!=null)cheer.text=Line(s,line);
                else for(int i=0;i<comments.Length;i++)comments[i].gameObject.SetActive(i<=line);
            }
            int count=Mathf.CeilToInt(s.newFans*p);
            if(count!=shownFans){shownFans=count;crowd.text="응원   "+count+" / "+s.newFans+"명";}
            if(p<1 || !a.CompleteShow(s.number))return;
            Save();
            Go(Page.Receipt);
        }

        void ShowReceipt()
        {
            var s=currentShow;
            float width=Mathf.Min(w-44,742),height=Mathf.Min(h-56,675);
            var box=Plate(view,"Encore receipt",(w-width)/2,(h-height)/2,width,height,Theme.Surface,24);
            Txt(box,"공연 정산   /   "+AlbumPlayer.TitleOf(s.track),25,Mint,24,15,width-48,48,true,true);
            float art=height-431;
            var photo=Plate(box,"Artists",24,75,width-48,art,Theme.Hex(0x2A2843),16);
            float cx=(width-48)/2;
            float size=Mathf.Min(art,(width-48)/s.Count);
            for(int i=0;i<s.Count;i++)
                Portraits.Draw(Ui.Place(Ui.Node(photo,"Cast"),cx+(i-s.Count*.5f)*size,(art-size)*.5f+2,size,size-2),Agency.Names[s.MemberAt(i)]);
            float y=art+86;
            Txt(box,s.PairName,25,Theme.Ink,24,y,width-48,45,true,true);
            Txt(box,EncoreQuote,21,Lilac,20,y+47,width-40,43,false,true);
            float cell=(width-62)/2;
            void Stat(int index,string title,string gain,string total,Color accent)
            {
                var pane=Plate(box,title,24+index*(cell+14),y+102,cell,132,Theme.Raised,16);
                Txt(pane,title,19,Theme.Muted,10,4,cell-20,34,true,true);
                Txt(pane,gain,32,accent,8,37,cell-16,48,true,true);
                Txt(pane,total,18,Theme.Ink,10,88,cell-20,35,false,true);
            }
            Stat(0,"새 팬",$"+{s.newFans:N0}명",$"누적 팬 {a.fans:N0}명",Mint);
            Stat(1,"공연 수익",$"+{s.income:N0}원",$"현재 잔액 {a.money:N0}원",Theme.Amber);
            Btn(box,"사옥으로",24,height-89,width-48,65,()=>Go(Page.Home),1);
        }
    }
}
