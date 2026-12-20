using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        sealed class Gain
        {
            internal RectTransform node;
            internal Text label;
            internal CanvasGroup opacity;
            internal int room;
            internal float width;
            internal Vector3 last;
            internal bool anchored,side;
            internal Rect bounds;
        }
        readonly Gain[] gains=new Gain[4];
        float gainStarted;
        bool gaining;
        internal void ClearGains()
        {
            if(!gaining)return;
            gaining=false;
            foreach(var g in gains)if(g!=null){g.node.gameObject.SetActive(false);g.room=0;}
        }
        internal void ShowGains(TickGains live,float now)
        {
            ClearGains();
            if(!image || !image.gameObject.activeInHierarchy)return;
            gainStarted=now;
            for(int i=0;i<gains.Length;i++)
            {
                bool practice=live.xp[i]>0;
                if(!practice && live.work[i]<=0)continue;
                gaining=true;
                var g=gains[i];
                if(g==null)
                {
                    var bg=Ui.Shape(image.rectTransform,"Gain "+i,Shapes.Fill(13),Theme.Hex(0x0A1120,.96f));
                    g=gains[i]=new Gain{node=bg.rectTransform,opacity=bg.gameObject.AddComponent<CanvasGroup>()};
                    g.opacity.blocksRaycasts=false;
                    g.label=Ui.Label(g.node,"",19,Theme.Ink,true,TextAnchor.MiddleCenter);
                    Ui.Fill(g.label.rectTransform,4,0,4,0);
                    g.label.resizeTextForBestFit=true;
                    g.label.resizeTextMinSize=18;
                    g.label.resizeTextMaxSize=19;
                }
                g.room=practice?2:1;
                g.anchored=false;
                foreach(var actor in people)if(actor.OnStage && actor.ArtistId==i && actor.Room==g.room)
                {
                    g.last=actor.RecoveryAnchor;
                    g.anchored=true;
                    break;
                }
                // 높이가 작은 상세 화면은 남는 양쪽 여백에 이름을 붙여 보여준다.
                var area=image.rectTransform.rect;
                g.side=RainVisible && area.width-area.height*(1672f/941f)>=300;
                g.label.text=practice?"+"+live.xp[i].ToString("0.##")+" EXP":"+"+live.work[i].ToString("N0")+"원";
                if(g.side)g.label.text=agency.Find(i).name+"\n"+g.label.text;
                g.label.color=practice?Theme.Hex(0xD6BAFF):Theme.AmberTop;
                g.width=Mathf.Clamp(g.label.preferredWidth+16,76,160);
            }
        }

        // 상세 일러스트는 1672×941 원화 좌표, 전경은 카메라의 실제 머리 위치를 따른다.
        static readonly Vector2[] StudyHead={new(600,201),new(364,320),new(960,220),new(1270,324)};
        static readonly Vector2[] DeskHead={new(672,226),new(340,226),new(1001,226),new(1340,226)};
        void DrawGains(Rect area,float now)
        {
            if(!gaining)return;
            float age=now-gainStarted;
            if(age>=2f || age<0 || show!=null || DraggingArtist){ClearGains();return;}
            float rise=Mathf.SmoothStep(0,22,age*.5f);
            float opacity=Mathf.Clamp01(age*9)*Mathf.Clamp01((2-age)*2.2f);
            int visible=0;
            for(int id=0;id<gains.Length;id++)
            {
                var g=gains[id];
                if(g==null || g.room==0 || focus>=0 && focus!=g.room)continue;
                Vector2 p;
                float width=g.width;
                float height=g.side?56:30;
                if(RainVisible)
                {
                    var anchor=g.room==1?DeskHead[id]:StudyHead[id];
                    float scale=Mathf.Min(area.width/1672f,area.height/941f);
                    p=area.size*.5f+(anchor-new Vector2(836,470.5f))*scale;
                    if(g.side)
                    {
                        float margin=(area.width-1672*scale)*.5f;
                        p.x=id<2?margin*.5f:area.width-margin*.5f;
                        p.y=area.height*.5f+(id is 0 or 2?3:64);
                    }
                    else if(scale<.39f)
                    {
                        int order=id<2?1-id:id;
                        float step=Mathf.Min(151,(area.width-8)*.25f);
                        p.x=area.width/2+(order-1.5f)*step;
                    }
                }
                else
                {
                    foreach(var actor in people)if(actor.OnStage && actor.ArtistId==id && actor.Room==g.room)
                    {
                        g.last=actor.RecoveryAnchor;
                        g.anchored=true;
                        break;
                    }
                    if(!g.anchored)continue;
                    Vector3 v=lens.WorldToViewportPoint(g.last);
                    if(v.z<=0 || v.x<0 || v.x>1 || v.y<0 || v.y>1)continue;
                    p=new Vector2(v.x*area.width,(1-v.y)*area.height);
                }
                Rect box=new(Mathf.Clamp(p.x-width/2,2,area.width-width-2),Mathf.Max(2,p.y-height-6),width,height);
                // 떠오를 경로까지 비워 두어 상승 도중 명찰 위로 뛰어오르지 않도록 한다.
                if(!RainVisible)foreach(var tag in staffMarkers)if(tag!=null)
                {
                    Rect path=new(box.x,box.y-22,width,height+22);
                    box.y=tag.Avoid(path)+22;
                }
                box.y=Mathf.Max(2,box.y-(g.side?rise*.3f:rise));
                // 좁은 화면에서 인접한 숫자가 부딪히면 한 줄씩 올린다.
                for(int pass=0;pass<4;pass++)
                {
                    bool clear=true;
                    if(!RainVisible)foreach(var tag in staffMarkers)if(tag!=null)
                    {
                        float y=tag.Avoid(box);
                        if(y<box.y){box.y=y;clear=false;}
                    }
                    for(int k=0;k<gains.Length;k++)if((visible&(1<<k))!=0 && box.Overlaps(gains[k].bounds))
                    {
                        box.y=gains[k].bounds.y-height-2;
                        clear=false;
                    }
                    if(clear)break;
                }
                box.y=Mathf.Max(1,box.y);
                g.bounds=box;
                visible|=1<<id;
                Ui.Place(g.node,box.x,box.y,width,height);
                g.opacity.alpha=opacity;
            }
            for(int i=0;i<gains.Length;i++)
            {
                var g=gains[i];
                bool active=(visible&(1<<i))!=0;
                if(g!=null && g.node.gameObject.activeSelf!=active)g.node.gameObject.SetActive(active);
            }
        }
    }
}
