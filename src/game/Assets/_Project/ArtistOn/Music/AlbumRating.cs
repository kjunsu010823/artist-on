using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        sealed class StarRating
        {
            readonly Image[] fills=new Image[5];
            readonly Text value;
            float lastScore=-1;

            internal StarRating(Transform parent,float x,float y,float width,float height,string title)
            {
                var root=Ui.Place(Ui.Node(parent,"Release rating"),x,y,width,height);
                const float titleWidth=88, valueWidth=108, gap=4;
                float size=Mathf.Clamp((width-titleWidth-valueWidth-4*gap)/5,16,28);
                size=Mathf.Min(size,height-2);
                Word(root,title,18,Theme.Muted,0,0,titleWidth,height,true);
                for(int i=0;i<fills.Length;i++)
                {
                    float sx=titleWidth+i*(size+gap);
                    float sy=(height-size)*.5f;
                    Ui.Place(Ui.Shape(root,"Empty star",Shapes.RatingStar,Theme.Hex(0x554E60),Image.Type.Simple).rectTransform,sx,sy,size,size);
                    var star=Ui.Shape(root,"Filled star",Shapes.RatingStar,Theme.AmberTop,Image.Type.Filled);
                    Ui.Place(star.rectTransform,sx,sy,size,size);
                    star.fillMethod=Image.FillMethod.Horizontal;
                    star.fillOrigin=(int)Image.OriginHorizontal.Left;
                    fills[i]=star;
                }
                float valueX=titleWidth+5*(size+gap)+6;
                value=Word(root,"",22,Theme.Ink,valueX,0,width-valueX,height,true);
            }

            internal void Set(float score)
            {
                score=Mathf.Clamp(score,0,100);
                if(Mathf.Approximately(score,lastScore))return;
                for(int i=0;i<fills.Length;i++)fills[i].fillAmount=Mathf.Clamp01(score/20-i);
                if(lastScore<0 || Mathf.RoundToInt(score)!=Mathf.RoundToInt(lastScore))
                    value.text=Mathf.RoundToInt(score)+" / 100";
                lastScore=score;
            }
        }

        StarRating ratingGauge, resultGauge;
        float ratingFrom,ratingTarget,ratingStarted;
        bool ratingInitialized;

        float ExpectedRatingAt(float now)=>Mathf.SmoothStep(ratingFrom,ratingTarget,
            Mathf.Clamp01((now-ratingStarted)/.38f));

        void SetExpectedRating(int score)
        {
            float now=Time.unscaledTime;
            if(!ratingInitialized)
            {
                ratingInitialized=true;
                ratingFrom=ratingTarget=score;
                ratingStarted=now;
            }
            else if(score!=ratingTarget)
            {
                ratingFrom=ExpectedRatingAt(now);
                ratingTarget=score;
                ratingStarted=now;
            }
            ratingGauge?.Set(ExpectedRatingAt(now));
        }

        void TickAlbumRating()
        {
            ratingGauge?.Set(ExpectedRatingAt(Time.unscaledTime));
            if(resultGauge!=null && !releaseRevealComplete)RenderReleaseReveal(Time.unscaledTime-releaseRevealStarted);
        }

        ReleaseResult releaseResult;
        float releaseRevealStarted;
        bool releaseRevealSkipped,releaseRevealComplete;
        const float RevealDuration=1.65f;
        CanvasGroup resultRatingGroup, resultEconomyGroup;
        readonly CanvasGroup[] resultSessions=new CanvasGroup[4];
        Text resultProfit;
        Button skipResult;

        static CanvasGroup RevealGroup(RectTransform node)
        {
            var group=node.gameObject.AddComponent<CanvasGroup>();
            group.interactable=false;
            group.blocksRaycasts=false;
            return group;
        }

        void RenderReleaseReveal(float age)
        {
            if(resultGauge==null || releaseResult==null)return;
            if(releaseRevealSkipped)age=RevealDuration;
            for(int i=0;i<resultSessions.Length;i++)
                resultSessions[i].alpha=Mathf.Lerp(.22f,1,Mathf.SmoothStep(0,1,Mathf.Clamp01((age-i*.16f)/.3f)));
            float scoreT=Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.56f)/.52f));
            resultRatingGroup.alpha=Mathf.Lerp(.55f,1,scoreT);
            resultGauge.Set(releaseResult.score*scoreT);
            float cashT=Mathf.SmoothStep(0,1,Mathf.Clamp01((age-1.08f)/.5f));
            resultEconomyGroup.alpha=Mathf.Lerp(.25f,1,cashT);
            long amount=cashT>=1?releaseResult.profit:(long)System.Math.Round(releaseResult.profit*(double)cashT);
            resultProfit.text=SignedWon(amount);
            if(skipResult!=null)skipResult.gameObject.SetActive(age<RevealDuration);
            releaseRevealComplete=age>=RevealDuration;
        }

        static string SignedWon(long amount)=>amount.ToString("+#,0;-#,0;0")+"원";

        void SkipReleaseReveal()
        {
            releaseRevealSkipped=true;
            RenderReleaseReveal(RevealDuration);
        }

#if UNITY_EDITOR
        internal void ReviewRatingChange(int previous,int expected)
        {
            if(ratingGauge==null || ratingTarget!=expected || Mathf.Abs(ratingFrom-previous)>.01f)
                throw new System.InvalidOperationException("Rating did not animate from the preceding lineup");
            float middle=ExpectedRatingAt(ratingStarted+.19f);
            if(previous!=expected && (middle<=Mathf.Min(previous,expected) || middle>=Mathf.Max(previous,expected)))
                throw new System.InvalidOperationException("Rating transition");
            ratingFrom=ratingTarget;
            ratingGauge.Set(ratingTarget);
        }

        internal void ReviewUnattendedReceipt()
        {
            int track=agency.receiptTrack;
            long balance=agency.money;
            panel.gameObject.SetActive(false);
            refreshAt=0;
            Update();
            panel.gameObject.SetActive(true);
            refreshAt=0;
            Update();
            if(track<=0 || agency.receiptTrack!=track || agency.money!=balance || artworkOpen ||
                !pendingReceiptShown || !body.Find("발매 결과 열기"))
                throw new System.InvalidOperationException("Unattended release opened its result");
        }

        internal void ReviewReleaseReveal(float age)
        {
            if(resultGauge==null || releaseResult==null || !artworkOpen)
                throw new System.InvalidOperationException("Release result not opened");
            RenderReleaseReveal(age);
            if(age>=RevealDuration && resultProfit.text!=SignedWon(releaseResult.profit))
                throw new System.InvalidOperationException("Incorrect revealed profit");
        }
#endif

        void DrawReleaseResult(float w,float h)
        {
            var r=releaseResult;
            Word(body,"신규 음원 발매 완료",29,Mint,22,12,w-220,52,true);
            skipResult=KeyButton(body,"결과 바로 보기","결과 바로 보기",w-188,12,168,52,SkipReleaseReveal);
            const float top=76;
            float bottom=h-98;
            bool sideBySide=w>=870 || h<=800;
            bool tall=!sideBySide && h>=1180;
            float artW=sideBySide?Mathf.Clamp(w*.34f,210,440):w-40;
            float artH=sideBySide?bottom-top-12:tall?Mathf.Min(440,h*.30f):Mathf.Clamp(h*.23f,174,342);
            var cover=Block(body,"Released album",20,top,artW,artH,Theme.Surface,18);
            float size=sideBySide?Mathf.Min(artW-36,artH-144):Mathf.Min(artH-24,artW*(tall?.54f:.44f));
            Jacket(cover,releaseId,sideBySide?(artW-size)*.5f:12,sideBySide?18:(artH-size)*.5f,size);
            float titleX=sideBySide?16:size+28;
            float titleY=sideBySide?size+25:(artH-118)*.5f;
            float titleW=artW-titleX-16;
            Word(cover,Titles[releaseId],29,Tint(releaseId),titleX,titleY,titleW,46,true);
            Word(cover,Subtitle(releaseId),18,Theme.Muted,titleX,titleY+48,titleW,31);
            Word(cover,"음악 보관함 "+m.Count+" / 6",19,Mint,titleX,titleY+81,titleW,30,true);

            float x=sideBySide?artW+40:20;
            float y=sideBySide?top:top+artH+12;
            float width=w-x-20;
            float height=bottom-y-12;
            float ratingHeight=tall?84:68;
            var rating=Block(body,"Final rating",x,y,width,ratingHeight,Theme.Surface,14);
            resultRatingGroup=RevealGroup(rating);
            resultGauge=new StarRating(rating,12,2,width-24,tall?44:36,"최종 평점");
            Word(rating,$"발매 지수  {r.index}  /  기준 {MusicState.RequiredIndex[(r.track-1)%3]}",
                19,Mint,12,tall?49:39,width-24,27,true);

            float rowY=y+ratingHeight+10;
            float cardHeight=tall?Mathf.Clamp((height-400)/2,100,158):Mathf.Clamp((height-300)/2,58,100);
            float cell=(width-8)/2;
            int style=(r.track-1)/3;
            for(int i=0;i<4;i++)
            {
                var member=Find(r.members[i]);
                int part=Parts[style][i], tier=r.tiers[i];
                var card=Block(body,"Released session "+i,x+i%2*(cell+8),rowY+i/2*(cardHeight+8),
                    cell,cardHeight,Theme.Surface,12);
                resultSessions[i]=RevealGroup(card);
                float portrait=Mathf.Min(tall?96:66,cardHeight-12);
                Portrait(card,member,6,(cardHeight-portrait)*.5f,portrait);
                float tx=portrait+15, tw=cell-tx-8;
                Word(card,member!=null?member.name:Agency.Names[r.members[i]],tall?24:21,Theme.Ink,tx,3,tw,cardHeight*.48f,true);
                Word(card,Sessions[part]+" · "+Ui.RankNames[tier]+" "+Points[tier]+"점",tall?20:18,Mint,
                    tx,cardHeight*.48f,tw,cardHeight*.48f,true);
            }
            float moneyY=rowY+2*cardHeight+16;
            float moneyH=bottom-moneyY-12;
            var summary=Block(body,"Release settlement",x,moneyY,width,moneyH,Theme.Surface,16);
            resultEconomyGroup=RevealGroup(summary);
            float headingH=tall?60:44;
            float step=Mathf.Min(tall?70:36,(moneyH-headingH-2)/5);
            Word(summary,"발매 순수익",tall?27:23,Theme.Ink,14,3,width*.42f,headingH-2,true);
            resultProfit=Word(summary,"",tall?34:29,r.profit<0?Theme.Coral:Mint,width*.42f,3,width*.58f-14,headingH-2,true,TextAnchor.MiddleRight);
            void Amount(int row,string title,long value)
            {
                Word(summary,title,tall?21:18,Theme.Muted,14,headingH+row*step,width*.61f-18,step);
                Word(summary,SignedWon(value),tall?23:19,Theme.Ink,width*.61f,headingH+row*step,width*.39f-14,step,true,TextAnchor.MiddleRight);
            }
            Amount(0,"기본 매출",r.baseNet+r.cost);
            Amount(1,"제작비",-r.cost);
            Amount(2,$"풀 세션 · 친밀도 +{Agency.BandPercent+r.teamPercent}%",r.bandBonus);
            Amount(3,"첫 음원 해금 +"+Agency.NewSongPercent+"%",r.firstBonus);
            Word(summary,"외주 수익 영구 +"+Agency.SongPercent+"%   ·   누적 +"+agency.CatalogPercent+"%",
                tall?23:19,Theme.AmberTop,14,headingH+4*step,width-28,step,true);

            bool finish=m.Count==6;
            if(!finish && agency.NextShow!=null)
            {
                float span=Mathf.Min(624,w-48);
                KeyButton(body,"발매 결과 확인","나중에",(w-span)*.5f,h-89,span*.31f,68,()=>Mode(false));
                KeyButton(body,"공연 시작",agency.invitations.Count>1?"첫 예약 공연 보기":"풀 세션 공연 열기  ›",
                    (w-span)*.5f+span*.31f+12,h-89,span*.69f-12,68,()=>GetComponent<ArtistOnApp>().BeginShow(),true);
            }
            else
                KeyButton(body,"발매 결과 확인",finish?"엔딩 보기":"음악 보관함으로",(w-320)*.5f,h-89,320,68,()=>
                {
                    if(!finish){Mode(false);return;}
                    releaseResult=null;
                    if(releaseId==6)Movie();
                    if(video==null)ending=true;
                    Draw();
                },true);
            RenderReleaseReveal(Time.unscaledTime-releaseRevealStarted);
        }
    }
}
