using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        RectTransform dock, dockContent;
        Action openLibrary;

        Slider dockProgress, libraryProgress;
        Text dockClock, libraryClock;
        static readonly Color Mint = Theme.Hex(0x6CE1B0);
        static readonly Color Night = Theme.Hex(0x111A20);

        static RectTransform Block(Transform p, string title, float x,float y,float w,float h, Color color, int radius=14)
        {
            var image=Ui.Shape(p,title,radius>0?Shapes.Fill(radius):null,color,radius>0?Image.Type.Sliced:Image.Type.Simple);
            return Ui.Place(image,x,y,w,h);
        }

        static Text Word(Transform p,string value,int font,Color color,float x,float y,float w,float h,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
        {
            return Ui.Shrink(Ui.Line(p,value,font,color,x,y,w,h,bold,align),Mathf.Max(11,font-7));
        }

        static Button Hit(RectTransform p, Action action)
        {
            var face=p.GetComponent<Image>();
            if (face==null) {face=p.gameObject.AddComponent<Image>();face.color=Color.clear;}
            face.raycastTarget = true;
            var button = p.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.onClick.AddListener(()=>action());
            return button;
        }

        static Button KeyButton(Transform p,string name, string label,float x,float y,float w,float h, Action action,bool active=false)
        {
            var surface=Block(p,name,x,y,w,h,active?Mint:Theme.Raised);
            Word(surface,label,22,active?Theme.TealInk:Theme.Ink,5,0,w-10,h,true,TextAnchor.MiddleCenter);
            return Hit(surface,action);
        }

        static void Remove(RectTransform r)
        {
            if (r == null) return;
            r.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(r.gameObject);
            else DestroyImmediate(r.gameObject);
        }

        static void Jacket(Transform p,int id,float x,float y,float side,bool locked=false)
        {
            var tone=locked?Theme.LineStrong:Tint(id);
            var box=Block(p,"Cover "+id,x,y,side,side,tone,side<75?10:18);
            var gradient=box.gameObject.AddComponent<VerticalGradient>();
            gradient.Top=Color.Lerp(tone,Color.white,.08f);
            gradient.Bottom=Color.Lerp(tone,Night,.84f);
            box.GetComponent<Image>().color=Color.white;
            var lp=Ui.Record(box,side*.74f,tone);
            Ui.Place(lp,side*.13f,side*.13f,side*.74f,side*.74f);
            if (locked) Ui.Icon(box,"lock",side*.4f,Theme.Ink,side*.30f,side*.30f);
            else
            {
                float dot=side*.065f;
                Ui.Place(Ui.Shape(box,"Hole",Shapes.Circle,Night,Image.Type.Simple),(side-dot)/2,(side-dot)/2,dot,dot);
                if (side>=110)
                {
                    Word(box, "ON  /  "+id.ToString("00"),Mathf.RoundToInt(side*.056f),Night,side*.08f,side*.015f,side*.84f,side*.12f,true);
                    Word(box,Titles[id],Mathf.RoundToInt(side*.068f),Theme.Ink,side*.06f,side*.858f,side*.88f,side*.13f,true,TextAnchor.MiddleRight);
                }
            }
        }

        internal void HideFocusBar()
        {
            // The page owns the hierarchy. Release its references before any
            // track change, reward sheet, or cached-home activation can run.
            if (dock) dock.gameObject.SetActive(false);
            dock=dockContent=null;
            dockProgress=null;
            dockClock=null;
            openLibrary=null;
        }

        internal void ShowFocusBar(RectTransform parent,Action open)
        {
            if (!agency.rewards.focus || agency.rewards.pending) return;
            dock=parent;
            openLibrary=open;
            RefreshBar();
        }

        void RefreshBar()
        {
            if (!dock || !dock.gameObject.activeInHierarchy || !agency.rewards.focus || agency.rewards.pending) return;
            Remove(dockContent);
            dockContent = Ui.Fill(Ui.Node(dock,"Now playing"));
            PlayerRow(dockContent,openLibrary,out dockProgress,out dockClock);
            UpdateProgress();
        }

        static Slider Meter(Transform parent,string name,float x,float y,float width,float value,Action<float> changed)
        {
            var track=Block(parent,name,x,y,width,26,Color.clear,0);
            track.GetComponent<Image>().raycastTarget=true;
            var rail=Block(track,"Track",0,10,width,5,Theme.LineStrong,2);
            var fill=Ui.Shape(rail,"Value",Shapes.Fill(2),Mint);
            Ui.Fill(fill.rectTransform);
            var slider=track.gameObject.AddComponent<Slider>();
            slider.transition=Selectable.Transition.None;
            slider.navigation=new Navigation { mode=Navigation.Mode.None };
            slider.fillRect=fill.rectTransform;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v=>changed(v));
            return slider;
        }

        void PlayerRow(RectTransform host,Action open,out Slider progress,out Text clock)
        {
            float w=host.rect.width, h=host.rect.height;
            if (w<=0) w=720;
            if (h<=0) h=100;
            var strip=Block(host,"Music bar",0,0,w,h,Theme.Hex(0x101A29),0);
            float y=(h-64)*.5f;
            float key=w>=990?80:60;
            float end=w-12, controls=key*5+(open!=null?key:0), left=end-controls;
            float cover=Mathf.Min(68,h-22), pos=cover+28;
            Jacket(strip,m.current,14,(h-cover)*.5f,cover);
            Word(strip,Titles[m.current],24,Theme.Ink,pos,y+1,left-pos-8,32,true);
            bool roomy=left-pos>=320;
            Word(strip,roomy?Subtitle(m.current)+"    ·    방을 탭해 버튼 숨기기":"방 탭 · 버튼 숨기기",17,Theme.Muted,pos,y+33,left-pos-(roomy?134:62),25);
            clock=Word(strip,"",16,Mint,left-(roomy?132:64),y+33,roomy?119:54,25,false,TextAnchor.MiddleRight);
            clock.gameObject.name=roomy?"Long clock":"Short clock";
            if(open!=null) Hit(Ui.Place(Ui.Node(strip,"음악 보관함"),0,0,left,h), open);
            Transport(strip,left,y,key,open);
            progress=Meter(strip,"재생 위치",14,h-23,w-28,0,Seek);
        }

        void Seek(float v)
        {
            if (source.clip==null) return;
            source.timeSamples=Mathf.Clamp((int)(source.clip.samples*v),0,Mathf.Max(0,source.clip.samples-1));
            UpdateProgress();
        }

        void Transport(RectTransform strip,float x,float y,float key,Action open)
        {
            void ButtonAt(string tag, string icon, string label, Action onClick, bool on=false, bool mirror=false, bool large=false)
            {
                var node=Ui.Place(Ui.Node(strip,tag),x,y,key,64);
                Color ink=large?Theme.TealInk:on?Mint:Theme.Ink;
                if (large) Ui.Place(Ui.Shape(node,"Play circle",Shapes.Circle,Mint,Image.Type.Simple),(key-54)/2,5,54,54);
                if (icon!=null)
                {
                    var image=Ui.Icon(node,icon,large?25:26,ink,(key-26)/2,19);
                    if(mirror)
                    {
                        image.rectTransform.pivot=new Vector2(.5f,.5f);
                        image.rectTransform.anchoredPosition=new Vector2(key/2,-32);
                        image.rectTransform.localScale=new Vector3(-1,1,1);
                    }
                }
                else Word(node,label,18,ink,1,0,key-2,64,true,TextAnchor.MiddleCenter);
                if(on) Block(node,"On",key*.5f-3,54,6,6,Mint,3);
                Hit(node,onClick);
                x+=key;
            }
            ButtonAt("셔플",null,"셔플",ToggleShuffle,m.shuffle);
            ButtonAt("이전 곡","skip",null,()=>Advance(-1),false,true);
            ButtonAt(m.paused?"재생":"일시정지",m.paused?"play":"pause",null,Toggle,false,false,true);
            ButtonAt("다음 곡","skip",null,()=>Advance(1));
            ButtonAt("반복",null,m.repeat==0?"전체":m.repeat==1?"한 곡":"반복 끔",Repeat,m.repeat!=2);
            if(open!=null) ButtonAt("목록",null,"목록",open);
        }

        static string Timecode(float s) => ((int)s/60).ToString("00")+":"+((int)s%60).ToString("00");
        void UpdateProgress()
        {
            if (source==null || source.clip==null) return;
            float t=source.time, total=source.clip.length;
            void Set(Slider fill,Text value)
            {
                if (fill==null || value==null) return;
                fill.SetValueWithoutNotify(total>0?Mathf.Clamp01(t/total):0);
                value.text=value.name=="Long clock"?Timecode(t)+" / "+Timecode(total):Timecode(t);
            }
            Set(dockProgress,dockClock); Set(libraryProgress,libraryClock);
        }

        internal Action OpenTrend;
        public void Show(RectTransform parent,bool record,Action back)
        {
            StopPreview();
            CloseMovie();
            Resume();
            Remove(panel);
            this.back=back;
            panel=Ui.Fill(Ui.Node(parent,"Album player"));
            Mode(record);
        }

        void Exit()
        {
            StopPreview();
            CloseMovie();
            Resume();
            Remove(panel);
            panel=null;
            back?.Invoke();
        }

        void Mode(bool studio)
        {
            StopPreview();
            CloseMovie();
            Resume();
            recording=studio;
            cancelling=false;
            ratingInitialized=false;
            releaseResult=null;
            if(Receipt())return;
            pickingDuet=false;duetTier=0;releasedBand=false;
            showRequirements=false;
            confirming=false;
            artworkOpen=ending=false;
            pickSlot=-1;
            feedback="";
            if (recording) Arrange(false);
            Draw();
        }

        bool AlbumAiHeader
        {
            get
            {
#if ARTIST_ON_AI
                return GetComponent<ArtistOnApp>()!=null;
#else
                return false;
#endif
            }
        }

        void Draw()
        {
            if (panel==null) return;
            Remove(body);
            ratingGauge=resultGauge=null;
            panelSize=panel.rect.size;
            body=Ui.Fill(Ui.Node(panel,"Album content"));
            float w=panelSize.x, h=panelSize.y;
            if (w<=0 || h<=0) return;
            var bg=Ui.Shape(body,"Backdrop",null,Theme.Bg,Image.Type.Simple);
            Ui.Fill(bg.rectTransform);
            bg.raycastTarget=true;
            if (artworkOpen) { Reward(w,h); return; }
            var arrow=Ui.Place(Ui.Node(body,"돌아가기"),10,9,68,64);
            Hit(arrow,Exit);
            Ui.Icon(arrow,"back",28,Theme.Ink,20,18);
            bool ai=AlbumAiHeader;
            bool compactHeader=w<995;
            float titleWidth=ai?(compactHeader?120:recording?150:180):(recording?150:w-548);
            Word(body,recording?"앨범 제작":"음악 보관함",ai && compactHeader?25:31,Theme.Ink,82,8,titleWidth,64,true);
#if ARTIST_ON_AI
            if(ai)
            {
                float x=compactHeader?204:recording?240:270;
                KeyButton(body,"AI 상담","AI",x,12,compactHeader?48:60,56,
                    Ai.ArtistOnAiPanel.ToggleFromAlbum);
            }
#endif
            if(!recording && OpenTrend!=null)
                KeyButton(body,"주간 트렌드","주간 트렌드",w-464,12,154,56,OpenTrend);
            KeyButton(body,"앨범 목록","보관함  "+m.Count+"/6",w-297,12,136,56,()=>Mode(false),!recording);
            pendingReceiptShown=agency.receiptTrack>0;
            if(pendingReceiptShown)
                KeyButton(body,"발매 결과 열기","발매 결과",w-150,12,130,56,()=>Receipt(),true);
            else
                KeyButton(body,"정식 제작","편성",w-150,12,130,56,()=>Mode(true),recording);
            if (recording) Studio(w,h);
            else Collection(w,h);
        }

        void Collection(float w,float h)
        {
            bool wide=w>=1030;
            float artWidth=wide?Mathf.Clamp(w*.36f,320,560):w-40;
            float artHeight=wide?h-108:Mathf.Clamp(h-830,0,380);
            if (!wide && artHeight<168) artHeight=0;
            if (artHeight>0)
            {
                var card=Block(body,"Album",20,88,artWidth,artHeight,Theme.Surface,20);
                float size=wide?Mathf.Min(artWidth-64,artHeight-250):artHeight-34;
                if (size>70)
                {
                    Jacket(card,m.current,wide?(artWidth-size)/2:18,wide?22:17,size);
                    bool showVolume=wide || artHeight>=205;
                    float x=wide?20:size+40, y=wide?size+37:(artHeight-(showVolume?186:138))*.5f;
                    float tw=artWidth-x-20;
                    var align=wide?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
                    Word(card,Titles[m.current],31,Theme.Ink,x,y,tw,42,true,align);
                    Word(card,Subtitle(m.current),20,Tint(m.current),x,y+44,tw,34,true,align);
                    bool film=m.current==6;
                    KeyButton(card,"앨범 상세",film?"뮤직비디오":m.Count==6?"엔딩 다시 보기":"녹음실 가기",
                        wide?(artWidth-220)/2:x,y+87,Mathf.Min(220,tw),52,()=>
                        {
                            if (!film && m.Count<6) { Mode(true);return; }
                            releaseId=m.current; fresh=false; ending=!film; artworkOpen=true; feedback="";
                            if (film) Movie();
                            Draw();
                        });
                    if (showVolume)
                    {
                        float volumeWidth=Mathf.Min(260,tw);
                        float left=wide?(artWidth-volumeWidth)*.5f:x;
                        Ui.Icon(card,"volume",20,Theme.Muted,left,y+158);
                        Meter(card,"음악 볼륨",left+30,y+155,volumeWidth-30,m.volume,v=>
                        {
                            m.volume=v;
                            source.volume=v;
                            AudioPrefs.Set(Mathf.RoundToInt(AudioPrefs.Sfx*100),Mathf.RoundToInt(v*100));
                        });
                    }
                }
            }
            float start=wide?artWidth+40:20;
            float top=88+(wide || artHeight==0?0:artHeight+14);
            float ww=w-start-20;
            // Library playback controls sit with the track list. The full dock belongs to focus mode.
            var controls=Ui.Place(Ui.Node(body,"Album controls"),start,top,ww,96);
            float key=Mathf.Min(76,ww/5);
            Transport(controls,(ww-key*5)/2,0,key,null);
            libraryClock=Word(controls,"",16,Mint,0,63,123,28,false,TextAnchor.MiddleCenter);
            libraryClock.gameObject.name="Long clock";
            libraryProgress=Meter(controls,"재생 위치",134,62,ww-142,0,Seek);
            top+=102;
            var listed=new List<int>();
            foreach (int id in Order) if (Shipped(id)) listed.Add(id);
            float rowH=Mathf.Min(108,(h-16-top)/listed.Count);
            for (int i=0;i<listed.Count;i++)
            {
                int id=listed[i];
                bool playing=m.current==id, available=m.Available(id);
                var item=Block(body,"Album "+id,start,top+i*rowH,ww,rowH-6,playing?Theme.Hex(0x1C3433):Theme.Surface,12);
                float side=Mathf.Min(76,rowH-18), mid=(rowH-6)/2;
                Jacket(item,id,12,mid-side/2,side,!available);
                float label=side+28;
                Word(item,Titles[id],23,playing?Mint:available?Theme.Ink:Theme.Muted,label,mid-28,ww-label-118,31,true);
                string desc=Subtitle(id);
                if (!available)
                {
                    int n=(id-1)%3;
                    desc=Genre[(id-1)/3]+"  ·  평점 "+MusicState.RequiredScore[n]+"  ·  지수 "+MusicState.RequiredIndex[n];
                }
                Word(item,desc,17,Theme.Muted,label,mid+2,ww-label-86,26);
                if (available)
                {
                    Ui.Icon(item,playing&&!m.paused?"pause":"play",24,playing?Mint:Theme.Ink,ww-49,mid-12);
                    Hit(item,()=>SelectTrack(id));
                }
                else
                {
                    Word(item,"제작하기",18,Tint(id),ww-113,mid-18,96,36,true,TextAnchor.MiddleRight);
                    Hit(item,()=>{if(!agency.Producing)m.genre=(id-1)/3;Mode(true);});
                }
            }
            UpdateProgress();
        }
    }
}
