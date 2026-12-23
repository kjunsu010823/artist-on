using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        sealed class Meter
        {
            internal readonly RectTransform root,fill;
            readonly Image ink;
            readonly Text caption;
            int previousLevel=-1;
            public Meter(Transform parent,int id)
            {
                root=Ui.Node(parent,"Activity bar "+id);
                var pill=Shapes.Fill(4);
                var track=Ui.Shape(root,"Track",pill,Theme.Hex(0x42394F,.94f));
                Ui.Fill(track.rectTransform);
                ink=Ui.Shape(track.transform,"Fill",pill,Theme.AmberTop);
                fill=Ui.Fill(ink.rectTransform);
                caption=Ui.Label(root,"",18,Theme.Hex(0xFFF3DB),true,TextAnchor.MiddleCenter);
                Shade(caption);
            }

            internal void Set(float x,float y,float w,float fraction,Color tint,int level,string message=null)
            {
                float h=Mathf.Clamp(w*.115f,5,8);
                Ui.Place(root,Mathf.Round(x-w*.5f),Mathf.Round(y-h),w,h);
                fraction=Mathf.Clamp01(fraction);
                fill.anchorMax=new Vector2(fraction,1);
                ink.enabled=fraction>.001f;
                ink.color=tint;
                if(previousLevel!=level || message!=null)
                {
                    previousLevel=level;
                    caption.text=message??(level>0?"Lv."+level:"");
                }
                if(level!=0)Ui.Place(caption.rectTransform,w/2-68,-23,136,22);
            }
        }

        static void Shade(Text text)
        {
            var shadow=text.gameObject.AddComponent<Shadow>();
            shadow.effectColor=Theme.Hex(0x371D39,.95f);
            shadow.effectDistance=new Vector2(0,-1.8f);
        }

        sealed class RecordingMeter
        {
            internal readonly RectTransform root;
            readonly Image track, ink, shine;
            readonly Text caption;
            readonly Color activeColor=Theme.Hex(0x6FD5FC);

            internal RecordingMeter(Transform parent)
            {
                root=Ui.Node(parent,"Activity bar 4");
                var pill=Shapes.Fill(4);
                track=Ui.Shape(root,"Track",pill,Theme.Hex(0x42394F,.94f));
                ink=Ui.Shape(track.transform,"Fill",pill,activeColor);
                Ui.Fill(ink.rectTransform);
                shine=Ui.Shape(track.transform,"Completion shine",pill,Color.clear);
                caption=Ui.Label(root,"",18,Theme.Hex(0xE8F7FF),true,TextAnchor.MiddleLeft);
                caption.horizontalOverflow=HorizontalWrapMode.Overflow;
                Shade(caption);
            }

            internal bool Draw(Rect area, Rect room, float top, bool detailed, float progress,
                bool waiting, float completionAge, StaffMarker producer)
            {
                bool complete=completionAge>=0 && completionAge<1.65f;
                float left=Mathf.Max(4,room.xMin*area.width+6);
                float right=Mathf.Min(area.width-4,room.xMax*area.width-6);
                float available=right-left;
                if(available<44 || top+22>Mathf.Min(area.height,(1-room.yMin)*area.height))return false;

                int percent=Mathf.FloorToInt(Mathf.Clamp01(progress)*100);
                string status=complete?"녹음 완료":waiting?
                    (detailed?$"회복 중  {percent}%":"회복 중"):detailed?$"{percent}%":"";
                if(caption.text!=status)caption.text=status;
                float labelWidth=status.Length==0?0:Mathf.Ceil(caption.preferredWidth)+8;
                if(available-labelWidth<44)labelWidth=0;
                float barWidth=Mathf.Min(Mathf.Clamp(room.width*area.width*.32f,68,detailed?220:175),
                    available-labelWidth);
                float width=barWidth+labelWidth;
                float x=Mathf.Clamp(room.center.x*area.width-barWidth*.5f,left,right-width);
                float barHeight=detailed?10:8;
                const float rowHeight=22;
                // On compact portraits the producer's name can reach into the header.
                if(producer!=null)
                {
                    float end=producer.BeforeLabel(new Rect(x,top,width,rowHeight));
                    if(end<x+width)
                    {
                        float space=end-left;
                        if(space<44)return false;
                        if(space-labelWidth<44)labelWidth=0;
                        barWidth=Mathf.Min(barWidth,space-labelWidth);
                        width=barWidth+labelWidth;
                        x=Mathf.Min(x,end-width);
                    }
                }
                caption.gameObject.SetActive(labelWidth>0);
                Ui.Place(root,Mathf.Round(x),Mathf.Round(top),width,rowHeight);
                Ui.Place(track.rectTransform,0,(rowHeight-barHeight)*.5f,barWidth,barHeight);
                Ui.Place(caption.rectTransform,barWidth+6,0,labelWidth,rowHeight);

                float fraction=complete?1:Mathf.Clamp01(progress);
                ink.rectTransform.anchorMax=new Vector2(fraction,1);
                ink.enabled=fraction>.001f;
                float pulse=complete?Mathf.Sin(Mathf.Clamp01(completionAge/.65f)*Mathf.PI):0;
                ink.color=complete?Color.Lerp(activeColor,Theme.Hex(0xFFF6D6),pulse):
                    waiting?Theme.Amber:activeColor;
                caption.color=complete?Theme.Hex(0xFFF2CC):waiting?Theme.Amber:Theme.Hex(0xE8F7FF);
                // Sweep across the full meter once at settlement, then return to the next cycle.
                shine.enabled=complete && completionAge<.75f;
                if(shine.enabled)
                {
                    float sweep=Mathf.Clamp01(completionAge/.75f);
                    float gleam=Mathf.Min(22,barWidth*.25f);
                    Ui.Place(shine.rectTransform,(barWidth-gleam)*sweep,0,gleam,barHeight);
                    shine.color=new Color(1,1,1,.65f*Mathf.Sin(sweep*Mathf.PI));
                }
                return true;
            }
        }

        readonly Meter[] meters=new Meter[4];
        RecordingMeter recordingMeter;
        float recordedAt=-10;
        PaintedRoomFrame PaintedFrame=>focus==2?rain.Frame:facility.Frame;
        internal float FocusHeader { get; set; }

        bool Head(int id,int room,Rect area,out Vector2 point)
        {
            point=default;
            if(focus>=0 && focus!=room)return false;
            if(RainVisible)
            {
                var anchor=room==1?DeskHead[id]:StudyHead[id];
                point=PaintedFrame.Project(anchor,area);
                return point.x>=0 && point.x<=area.width && point.y>=0 && point.y<=area.height;
            }
            foreach(var actor in people)if(actor.OnStage && actor.ArtistId==id && actor.Room==room)
            {
                Vector3 v=lens.WorldToViewportPoint(actor.RecoveryAnchor);
                point=new Vector2(v.x*area.width,(1-v.y)*area.height);
                return v.z>0 && v.x>0 && v.x<1 && v.y>0 && v.y<1;
            }
            return false;
        }

        void DrawMeters(Rect area,float now)
        {
            int shown=0;
            bool recordingShown=false;
            if(agency!=null && !agency.Touring && show==null && !DraggingArtist &&
                (idle || roomView || Interactive && ArtistTapped!=null))
            {
                float tick=Mathf.Clamp01((agency.recoveryClock-agency.clock+agency.recoveryFraction)/30f);
                bool recordingNow=false;
                foreach(var x in agency.artists)
                {
                    int id=x.id,room=x.Room;
                    if(room==3){recordingNow=true;continue;}
                    if(room is not (1 or 2) || (uint)id>=4 || !Head(id,room,area,out var p))continue;
                    float w=RainVisible?Mathf.Clamp(PaintedFrame.Bounds.width*area.width*.105f,28,86):
                        TryRoomRect(room,out var rect)?Mathf.Clamp(rect.width*area.width*.115f,28,86):48;
                    if(room==1 && agency.Work(x)<=0)continue;
                    float value=tick;
                    int level=0;
                    Color color=Theme.Hex(0xFFCA52);
                    var g=gains[id];
                    float age=gaining && g!=null && g.room==room?now-gainStarted-g.delay:5;
                    if(room==2)
                    {
                        int score=x.Score;
                        level=Artist.LevelAt(score);
                        value=Artist.LevelFill(score,level);
                        color=Theme.Hex(0xC897FF);
                        if(age<.85f)
                        {
                            if(!g.up)value=Mathf.SmoothStep(g.before,value,age/.45f);
                            else if(age<.52f)
                            {
                                level=g.oldLevel;
                                value=Mathf.SmoothStep(g.before,1,age/.32f);
                                color=Color.Lerp(color,Theme.Hex(0xFFF09C),Mathf.Clamp01(age*4));
                            }
                            else value=Mathf.SmoothStep(0,value,(age-.52f)/.33f);
                        }
                    }
                    else if(age<.12f){value=1;color=Theme.Hex(0xFFF6C3);}
                    var m=meters[id]??=new Meter(image.rectTransform,id);
                    m.Set(p.x,Mathf.Max(room==2?30:9,p.y-5),w,value,color,age>=0 && age<2?0:level);
                    shown|=1<<id;
                }
                float completionAge=now-recordedAt;
                bool completed=completionAge>=0 && completionAge<1.65f;
                if((recordingNow || agency.Producing || completed) && (focus<0 || focus==3) &&
                    TryRoomRect(3,out var studio))
                {
                    bool waiting=agency.WaitingForRest;
                    // The room header sits on the front slab. Keep the meter out of the booth and NPC nameplate.
                    // If the player pans past the ceiling, keep it within the visible room and below the home HUD.
                    if(RainVisible)studio=PaintedFrame.Bounds;
                    // Centre the row on the slab boundary, over the beam itself.
                    float top=RainVisible?Mathf.Max(FocusHeader,(1-studio.yMax)*area.height+14):
                        Mathf.Max(4,(1-studio.yMax)*area.height-11);
                    if(HomeCamera)top=Mathf.Max(top,homeTop);
                    recordingMeter??=new RecordingMeter(image.rectTransform);
                    recordingShown=recordingMeter.Draw(area,studio,top,IsZoomed || RainVisible,
                        (agency.studioTicks+(waiting?0:tick))/agency.Cycle,waiting,completionAge,
                        RainVisible?null:staffMarkers[3]);
                }
            }
            for(int i=0;i<meters.Length;i++)if(meters[i]!=null)
            {
                bool active=(shown&(1<<i))!=0;
                if(meters[i].root.gameObject.activeSelf!=active)meters[i].root.gameObject.SetActive(active);
            }
            if(recordingMeter!=null && recordingMeter.root.gameObject.activeSelf!=recordingShown)
                recordingMeter.root.gameObject.SetActive(recordingShown);
        }

        sealed class Gain
        {
            internal RectTransform node;
            internal Text label;
            internal CanvasGroup opacity;
            internal int room;
            internal float width;
            internal bool up,swapped;
            internal Vector3? last;
            internal int oldLevel,newLevel;
            internal float before,delay;
            internal string amount;
            internal RectTransform coin,note,star;
            internal Rect bounds;
        }
        readonly Gain[] gains=new Gain[4];
        float gainStarted;
        bool gaining;
        internal void ClearGains()
        {
            recordedAt=-10;
            if(!gaining)return;
            gaining=false;
            foreach(var g in gains)if(g!=null){g.node.gameObject.SetActive(false);g.room=0;}
        }
        internal void ShowGains(TickGains live,float now)
        {
            ClearGains();
            if(!image || !image.gameObject.activeInHierarchy)return;
            gainStarted=now;
            if(live.recorded)recordedAt=now;
            for(int i=0;i<gains.Length;i++)
            {
                bool practice=live.xp[i]>0;
                if(!practice && live.work[i]<=0)continue;
                gaining=true;
                var g=gains[i];
                if(g==null)
                {
                    var root=Ui.Node(image.rectTransform,"Gain "+i);
                    g=gains[i]=new Gain{node=root,opacity=root.gameObject.AddComponent<CanvasGroup>()};
                    g.opacity.blocksRaycasts=false;
                    g.label=Ui.Label(root,"",20,Theme.Ink,true,TextAnchor.MiddleCenter);
                    Ui.Fill(g.label.rectTransform,21,0,0,0);
                    Shade(g.label);
                    g.coin=Ui.Node(root,"Gold");
                    void Disc(float inset,float y,int color)
                    {
                        var disc=Ui.Shape(g.coin,"Coin",Shapes.Circle,Theme.Hex(color),Image.Type.Simple);
                        Ui.Place(disc.rectTransform,inset,y,18-2*inset,18-2*inset);
                    }
                    Disc(0,2,0x995021);
                    Disc(0,0,0xFFF4A6);
                    Disc(2,2,0xE89129);
                    Disc(3,4,0xFFCC45);
                    Ui.Place(Ui.Shape(g.coin,"Glint",Shapes.Fill(2),Theme.Hex(0xFFFAD4)).rectTransform,7,4,4,9);
                    g.note=Ui.Icon(root,"music",18,Theme.Hex(0xE8CFFF)).rectTransform;
                    g.star=Ui.Icon(root,"star",18,Theme.Hex(0xFFF19A)).rectTransform;
                }
                g.room=practice?2:1;
                // A final paid tick may move the member to the lounge on the same frame.
                g.last=null;
                foreach(var actor in people)
                    if(actor.OnStage && actor.ArtistId==i && actor.Room==g.room)g.last=actor.RecoveryAnchor;
                g.delay=i*.065f;
                g.swapped=false;
                g.oldLevel=Artist.LevelAt(live.startScore[i]);
                g.before=Artist.LevelFill(live.startScore[i],g.oldLevel);
                var member=agency.Find(i);
                g.up=practice && member.Level>g.oldLevel;
                g.coin.gameObject.SetActive(!practice);
                g.note.gameObject.SetActive(practice);
                g.star.gameObject.SetActive(false);
                g.amount="+"+(practice?live.xp[i].ToString("0.##"):live.work[i].ToString("N0"));
                g.newLevel=member.Level;
                g.label.color=practice?Theme.Hex(0xEBD9FF):Theme.Hex(0xFFE389);
                g.width=0;
            }
        }

        // 상세 일러스트는 1672×941 원화 좌표, 전경은 카메라의 실제 머리 위치를 따른다.
        static readonly Vector2[] StudyHead={new(600,201),new(364,320),new(960,220),new(1270,324)};
        static readonly Vector2[] DeskHead={new(672,226),new(340,226),new(1001,226),new(1340,226)};
        void DrawGains(Rect area,float now)
        {
            DrawMeters(area,now);
            if(!gaining)return;
            float age=now-gainStarted;
            if(age>=2f || age<0 || show!=null || DraggingArtist){ClearGains();return;}
            int visible=0;
            for(int id=0;id<gains.Length;id++)
            {
                var g=gains[id];
                if(g==null || g.room==0 || focus>=0 && focus!=g.room)continue;
                float t=age-g.delay;
                if(t<0)continue;
                if(g.up && t>=.52f && !g.swapped)
                {
                    g.swapped=true;
                    g.label.color=Theme.Hex(0xFFF194);
                    g.note.gameObject.SetActive(false);
                    g.star.gameObject.SetActive(true);
                }
                float rise=Mathf.SmoothStep(0,18,t*.65f);
                float opacity=Mathf.Clamp01(t*10)*Mathf.Clamp01((2-age)*2.4f);
                // 회전 후에도 현재 렌더링된 인물의 머리 좌표와 화면 너비에서 레이아웃을 다시 계산한다.
                if(!Head(id,g.room,area,out var p))
                {
                    if(RainVisible || !g.last.HasValue)continue;
                    Vector3 v=lens.WorldToViewportPoint(g.last.Value);
                    if(v.z<=0 || v.x<0 || v.x>1 || v.y<0 || v.y>1)continue;
                    p=new Vector2(v.x*area.width,(1-v.y)*area.height);
                }
                bool small=!RainVisible && focus<0 && area.width<1000;
                int fontSize=small?18:20;
                string copy=g.swapped?"Lv."+g.newLevel+(small?"":" UP"):
                    g.amount+(small?"":g.room==1?"원":" EXP");
                if(g.width==0 || g.label.text!=copy || g.label.fontSize!=fontSize)
                {
                    g.label.fontSize=fontSize;
                    g.label.text=copy;
                    g.width=Mathf.Max(g.up?(small?83:110):72,g.label.preferredWidth+25);
                }
                float width=g.width;
                float height=30;
                Rect roomRect=default;
                bool building=!RainVisible && focus<0 && TryRoomRect(g.room,out roomRect);
                float left=building?Mathf.Max(2,roomRect.xMin*area.width+4):2;
                float right=building?Mathf.Min(area.width-2,roomRect.xMax*area.width-4):area.width-2;
                float ceiling=building?Mathf.Max(2,(1-roomRect.yMax)*area.height+6):2;
                if(building)
                {
                    height=24;
                    rise*=.45f;
                }
                p.y-=building?7:11;
                Rect box=new(Mathf.Clamp(p.x-width/2,2,area.width-width-2),Mathf.Max(2,p.y-height-6),width,height);
                if(building && right-left>=width)box.x=Mathf.Clamp(box.x,left,right-width);
                // 떠오를 경로까지 비워 두어 상승 도중 명찰 위로 뛰어오르지 않도록 한다.
                if(!RainVisible && !building)foreach(var tag in staffMarkers)if(tag!=null)
                {
                    Rect path=new(box.x,box.y-22,width,height+22);
                    box.y=tag.Avoid(path)+22;
                }
                box.y=Mathf.Max(ceiling,box.y-rise);
                // Keep neighbours on the same floor. Prefer a horizontal nudge over stacking.
                if(building)
                {
                    staffMarkers[2]?.YieldName(box);
                    for(int shift=0;shift<=220;shift+=4)
                    {
                        Rect trial=box;
                        trial.x+=shift%8==0?shift/2:-(shift+4)/2;
                        if(trial.x<left || trial.xMax>right)continue;
                        bool free=true;
                        foreach(var tag in staffMarkers)if(tag!=null && tag.Avoid(trial)<trial.y)free=false;
                        for(int k=0;k<id;k++)if((visible&(1<<k))!=0 && trial.Overlaps(gains[k].bounds))free=false;
                        if(!free)continue;
                        box.x=trial.x;
                        break;
                    }
                }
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
                var icon=g.swapped?g.star:g.room==1?g.coin:g.note;
                float bounce=Mathf.Sin(Mathf.Clamp01((g.swapped?t-.52f:t)*3)*Mathf.PI);
                float size=18+4*bounce;
                Ui.Place(icon,1,(height-size)*.5f,size,size);
                g.label.rectTransform.localScale=Vector3.one*(1+.065f*bounce);
                g.opacity.alpha=opacity;
            }
            for(int i=0;i<gains.Length;i++)
            {
                var g=gains[i];
                bool active=(visible&(1<<i))!=0;
                if(g!=null && g.node.gameObject.activeSelf!=active)g.node.gameObject.SetActive(active);
            }
        }

#if UNITY_EDITOR
        internal void CheckFocusOverlays(int room)
        {
            Rect area=image.rectTransform.rect;
            if(renderedSize!=area.size || Mathf.Abs(lens.aspect-area.width/area.height)>.001f ||
                RainVisible!=(room>=0))
                throw new System.InvalidOperationException("Focus frame did not update after resize");
            foreach(var member in agency.artists)
            {
                int id=member.id,job=member.Room;
                if((room>=0 && room!=job) || (job!=1 && job!=2) || (job==1 && agency.Work(member)<=0))continue;
                Vector2 head;
                if(RainVisible)
                {
                    // Independently project the crop used by the original artwork.
                    float aspect=(float)surface.width/surface.height;
                    float span=Mathf.Max(room==2?696:847,1672/aspect);
                    float offset=room==2?24*Mathf.Clamp01((804-span)/108):0;
                    Vector2 anchor=room==1?DeskHead[id]:StudyHead[id];
                    head=new Vector2(area.width*(.5f+(anchor.x-836)/(span*aspect)),
                        area.height*(.5f+(anchor.y-470.5f-offset)/span));
                }
                else if(!Head(id,job,area,out head))
                    throw new System.InvalidOperationException("Missing 3D character anchor "+id);
                var meter=meters[id]?.root;
                var gain=gains[id];
                if(!meter || !meter.gameObject.activeInHierarchy ||
                    Mathf.Abs(meter.anchoredPosition.x+meter.rect.width*.5f-head.x)>1 ||
                    !gain.node.gameObject.activeInHierarchy || Mathf.Abs(gain.bounds.center.x-head.x)>gain.width*.5f+2 ||
                    gain.bounds.yMin<0 || gain.bounds.yMax>area.height)
                    throw new System.InvalidOperationException("Focus gain or meter anchor "+id+" room "+room);
            }
            if(room is -1 or 3)
            {
                var meter=recordingMeter?.root;
                if(!meter || !meter.gameObject.activeInHierarchy)
                    throw new System.InvalidOperationException("Missing recording meter on rotation");
                if(RainVisible && Mathf.Abs(-meter.anchoredPosition.y-Mathf.Max(FocusHeader,
                    (1-PaintedFrame.Bounds.yMax)*area.height+14))>1)
                    throw new System.InvalidOperationException("Recording meter outside artwork");
            }
            Debug.Log($"FOCUS ROTATION PASS room={room} frame={area.width:F0}x{area.height:F0} art={RainVisible}");
        }
#endif
    }
}
