using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            // 이번에 실제로 지급된 결과만 보존한다. 자동 공급, 다시 그리기, 화면 회전으로 재추첨되지 않는다.
            List<PuzzleBlock> awards;
            int[] ingredients;
            ScrollRect resultScroll;
            CanvasGroup reveal;
            float resultStarted;
            const float RevealDuration=.24f;

            void ShowMixResult(int[] inputs,List<PuzzleBlock> output)
            {
                ingredients=inputs;
                awards=output;
                awards.Sort((a,b)=>a.grade==b.grade?a.uid.CompareTo(b.uid):b.grade.CompareTo(a.grade));
                picked.Clear();
                inspected=output.Count==1?output[0]:null;
                resultScroll=bagScroll=null;
                bagFilter.Reset();
                dialog=Dialog.MixResult;
                resultStarted=Time.unscaledTime;
                Sfx.Play("unlock");
                Message(null,true);
            }

            void CloseMixResult()
            {
                if(dialog!=Dialog.MixResult)return;
                awards=null;
                ingredients=null;
                resultScroll=null;
                reveal=null;
                dialog=Dialog.Bag;
                Message();
            }

            void AnimateMixResult()
            {
                if(!reveal)return;
                float t=Application.isPlaying?Mathf.Clamp01((Time.unscaledTime-resultStarted)/RevealDuration):1;
                reveal.alpha=1-(1-t)*(1-t);
                if(t>=1)reveal=null;
            }

            void MixResultView(RectTransform shade,float w,float h)
            {
                // 클릭 영역은 화면 좌표계에 유지하며 뒤의 퍼즐판과 함께 축소하지 않는다.
                float scale=page.localScale.x;
                var frame=Ui.Place(Ui.Node(shade,"Mix result"),0,0,w*scale,h*scale);
                frame.localScale=Vector3.one/scale;
                w=frame.rect.width; h=frame.rect.height;
                void Accept()
                {
                    if(!Application.isPlaying || Time.unscaledTime-resultStarted>=RevealDuration)CloseMixResult();
                }
                var outside=Box(frame,"Dismiss result",0,0,w,h,Color.clear);
                BagClick(outside,Accept);
                var counts=new int[4];
                int groups=0,largest=0;
                foreach(var b in awards)
                {
                    if(++counts[b.grade]==1)groups++;
                    largest=Mathf.Max(largest,counts[b.grade]);
                }
                bool single=awards.Count==1;
                bool paired=groups==2 && largest<=Mathf.Min(3,Mathf.FloorToInt((w-116)/264));
                bool compact=paired || groups==1 && awards.Count<=Mathf.Min(6,Mathf.FloorToInt((w-78)/132));
                float width=Mathf.Min(w-40,single?408:compact?Mathf.Max(564,(paired?2*largest:largest)*157+80):1020);
                const float header=118,footer=110;
                int columns=Mathf.Max(1,Mathf.FloorToInt((width-24)/136));
                const float rowHeight=174,summary=62;
                float body=compact?(single?262:226):summary+Mathf.CeilToInt((float)awards.Count/columns)*rowHeight;
                float space=Mathf.Min(body,h-header-footer-80,summary+4*rowHeight);
                float height=header+space+footer;
                var band=Box(frame,"Result band",0,(h-height)/2,w,height,Color.white,1);
                band.GetComponent<Image>().raycastTarget=true;
                var shadeColor=band.gameObject.AddComponent<VerticalGradient>();
                shadeColor.Top=Theme.Hex(0x102C40,.98f);
                shadeColor.Bottom=Theme.Hex(0x0B192E,.98f);
                reveal=band.gameObject.AddComponent<CanvasGroup>();
                AnimateMixResult();
                Trim(band,w,0,true);
                Trim(band,w,height,false);
                Glints(band,w,height,width);
                Label(band,"퍼즐 조합 완료",0,18,w,52,35,Theme.Hex(0xFFF1CA),true,TextAnchor.MiddleCenter);
                int used=awards.Count*3;
                int sourceGrade=System.Array.IndexOf(ingredients,used);
                string source=(sourceGrade<0?"":(sourceGrade+1)+"성 ")+"블록 "+used+"개";
                Label(band,source+" 사용    ·    "+awards.Count+"회 조합",12,69,w-24,36,21,Theme.Ink,false,TextAnchor.MiddleCenter);

                float left=(w-width)/2;
                float gw=compact?(paired?(width-14)/2:width):Mathf.Min(216,(width-(groups-1)*10)/groups);
                float gap=compact?14:10;
                float x=(w-(gw+gap)*groups+gap)/2;
                int first=0;
                for(int grade=3;grade>=0;grade--)
                {
                    int count=counts[grade];
                    if(count==0)continue;
                    var plate=Box(band,"Award grade "+grade,x,header,gw,compact?body:50,Theme.Hex(0x18364A),16);
                    var tint=Radiance[grade];
                    Edge(plate,Theme.Alpha(tint,.34f),16,1.5f);
                    string status=single?(ingredients[3]>0?"재추첨":ingredients[grade]>0?"성급 유지":"승급"):
                        count+(compact?"개 획득":"개");
                    Label(plate,Stars(grade)+"   "+status,3,compact?3:0,gw-6,50,compact?23:20,Gold,true,TextAnchor.MiddleCenter);
                    if(compact)
                    {
                        float step=Mathf.Min((gw-24)/count,single?264:176);
                        for(int i=0;i<count;i++)
                            AwardCard(plate,awards[first++],(gw-count*step)/2+i*step+5,53,step-10,body-70,false);
                    }
                    x+=gw+gap;
                }
                if(!compact)
                {
                    var list=ScrollList(band,"Award list",left,header+summary,width,space-summary,body-summary,ref resultScroll);
                    float step=(width-20)/columns;
                    for(int i=0;i<awards.Count;i++)
                    {
                        int row=i/columns,n=Mathf.Min(awards.Count-row*columns,columns);
                        float tx=(width-n*step)/2+(i%columns)*step+2;
                        AwardCard(list,awards[i],tx,5+row*rowHeight,step-10,rowHeight-10,true);
                    }
                }
                float button=Mathf.Min(356,w-72);
                Btn(band,"확인",(w-button)/2,height-88,button,66,Accept,false,true,true);
            }

            static void AwardCard(RectTransform parent,PuzzleBlock b,float x,float y,float w,float h,bool showStars)
            {
                var panel=Box(parent,"Award "+b.uid,x,y,w,h,showStars?Card:Theme.Hex(0x0D2338),12);
                var ink=Ink[b.trait];
                float inset=showStars?30:0;
                if(showStars)Label(panel,Stars(b.grade),0,1,w,inset,18,Gold,true,TextAnchor.MiddleCenter);
                int start=FrameStart(b,0),left=FrameSide,top=FrameSide,right=0,bottom=0;
                var offsets=Shape(b,0);
                foreach(int offset in offsets)
                {
                    int col=(start+offset)%Step,row=(start+offset)/Step;
                    left=Mathf.Min(left,col); right=Mathf.Max(right,col);
                    top=Mathf.Min(top,row); bottom=Mathf.Max(bottom,row);
                }
                float side=Mathf.Floor(Mathf.Min((h-70-inset)/3,(w-20)/(right-left+1),(h-70-inset)/(bottom-top+1)));
                float px=(w-(left+right+1)*side)/2,py=(h-58+inset-(top+bottom+1)*side)/2;
                foreach(int offset in offsets)
                {
                    int k=start+offset;
                    Box(panel,"Square",px+(k%Step)*side+1,py+(k/Step)*side+1,side-2,side-2,ink,4);
                }
                Label(panel,Sessions[b.session],2,h-62,w-4,32,20,Theme.Ink,true,TextAnchor.MiddleCenter);
                Label(panel,Effects[b.trait],2,h-33,w-4,30,18,ink,false,TextAnchor.MiddleCenter);
            }

            static Sprite glint;
            static void Glints(RectTransform p,float w,float h,float contentWidth)
            {
                // 고정 장식은 게임 난수열을 소비하지 않으며 파티클 시스템을 계속 갱신할 필요가 없다.
                if(glint==null)
                {
                    const int size=64;
                    var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                    for(int j=0;j<size;j++)
                    for(int i=0;i<size;i++)
                    {
                        float dx=Mathf.Abs((i+.5f)*2/size-1),dy=Mathf.Abs((j+.5f)*2/size-1);
                        float fall=Mathf.Clamp01(1-Mathf.Sqrt(dx*dx+dy*dy));
                        float ray=Mathf.Clamp01(1-22*Mathf.Min(dx,dy));
                        tex.SetPixel(i,j,new Color(1,1,1,Mathf.Clamp01(fall*fall*(ray*1.8f+fall*.54f))));
                    }
                    tex.Apply(false,true);
                    glint=Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                }
                void Star(float x,float y,float side,Color tint)
                {
                    var mark=Ui.Shape(p,"Spark",glint,tint,Image.Type.Simple);
                    Ui.Place(mark.rectTransform,x-side/2,y-side/2,side,side);
                }
                float margin=(w-contentWidth)/2;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Star(w/2+sign*132,47,54,Gold);
                    Star(w/2+sign*154,31,22,Theme.Ink);
                    if(margin<88)continue;
                    for(int i=0;i<9;i++)
                    {
                        float inset=Mathf.Repeat(i*.382f+sign*.12f,1);
                        float x=w/2+sign*(contentWidth/2+margin*(.16f+.65f*inset));
                        Star(x,h*(.14f+i*.087f),i%3==0?52:22,Theme.Alpha(i%2==0?Mint:Gold,.76f-inset*.54f));
                    }
                }
            }

            static void Trim(RectTransform p,float w,float y,bool top)
            {
                float cx=w/2;
                var light=Theme.Hex(0xFFE7A0);
                var dim=Theme.Alpha(light,.1f);
                for(int i=0;i<2;i++)
                {
                    var line=Box(p,"Gold rule",cx*i,y-1,cx,2,Color.white,1);
                    var fade=line.gameObject.AddComponent<VerticalGradient>();
                    fade.Sideways=true; fade.Top=i==0?dim:light; fade.Bottom=i==0?light:dim;
                }
                for(int i=-2;i<=2;i++)
                {
                    float side=i==0?(top?15:10):Mathf.Abs(i)==1?7:4;
                    var mark=Box(p,"Glimmer",cx+i*24,y,side,side,light,1);
                    mark.pivot=Vector2.one*.5f;
                    mark.localRotation=Quaternion.Euler(0,0,45);
                }
            }
        }
    }
}
