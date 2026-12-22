using UnityEngine;
using V = UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 상의 전체를 원화 경계에 따라 움직이는 어깨 소매와 연결한다. 팔꿈치 안쪽 천과 바깥 실루엣은 별도로 샘플링한다.
    internal sealed partial class PerformanceRig
    {
        static readonly V[] CollarL = {new(412,577),new(415,525),new(406,521),new(410,516)};
        static readonly V[] CollarR = {new(644,577),new(609,525),new(623,521),new(629,516)};
        static readonly int[] Border = {0x381C1C,0x392027,0x330E20,0x221423};
        static readonly int[] Gleam = {0xD56640,0xC7A465,0xA03459,0x80627C};
        static readonly int[] RibShade = {0x291C26,0xC2987D,0x4C122C,0x706076};
        static readonly int[] Peach = {0xFFC6A6,0xFEC7AD,0xFDC3A7,0xFDC9AC};
        Vector3[] outline;
        WorldPerformer.HeadPose headPose;
        float strideSwing;
        WorkshopPose deskPose;

        internal void TrackPose(Vector3[] edge,WorldPerformer.HeadPose head,float step,WorkshopPose desk)
        {
            deskPose=desk;
            outline=edge;
            headPose=head;
            strideSwing=step;
        }

        V OnBody(V q) => body+headPose.Map(q);

        V SideEdge(int side,int row)
        {
            Vector3 v=outline[row*2+(side>0?1:0)]/renderer.transform.localScale.x;
            return new V(512+v.x,bottom-v.y);
        }

        // 소매를 들어 올렸을 때 드러나는 옆면은 허리선과 함께 움직이며 어깨점 아래에 매달리지 않는다.
        void DrawJacketSides()
        {
            for(int s=-1;s<=1;s+=2)
            {
                V outwards=new(s,0);
                int start=who==0 ? 6 : 5;
                int end=who==2 ? 9 : 10;
                V a=SideEdge(s,start);
                V b=SideEdge(s,end);
                V m=SideEdge(s,7);
                V n=SideEdge(s,8);
                V outer=m+outwards*(who==1?26:17);
                V flare=n+outwards*(who==1?26:13);
                var edge=new Curve(a-outwards*14,outer,flare,b-outwards*5);
                V previous=a;
                for(int i=start+1;i<=end;i++)
                {
                    V next=SideEdge(s,i);
                    Quad(previous-outwards*20,previous+outwards*4,next+outwards*4,next-outwards*20,Seam[who]);
                    previous=next;
                }
                var inner=new Curve(a-outwards*25,m-outwards*26,n-outwards*17,b-outwards*16);
                Silk(edge,inner,Seam[who]);
                Silk(edge,edge.Move(-outwards*10),Border[who]);
            }
        }

        readonly struct Curve
        {
            readonly V a,b,c,d;
            public Curve(V a,V b,V c,V d){this.a=a; this.b=b; this.c=c; this.d=d;}
            public V At(float t)
            {
                float u=1-t;
                return a*(u*u*u)+b*(3*u*u*t)+c*(3*u*t*t)+d*(t*t*t);
            }
            public Curve Move(V by) => new(a+by,b+by,c+by,d+by);
            public Curve Mix(Curve to,float t) => new(V.Lerp(a,to.a,t),V.Lerp(b,to.b,t),V.Lerp(c,to.c,t),V.Lerp(d,to.d,t));
        }

        // 모든 곡면을 동일한 정점 색상 메시로 기록한다. 각 색 영역은 하나의 깊이 레이어만 점유하며 뒤집힌 소매 주름도 카메라를 향한다.
        void Silk(Curve outer,Curve inner,int colour,int divisions=8)
        {
            z-=.00058f;
            V a=outer.At(0),b=inner.At(0);
            Vertex(a,colour);
            Vertex(b,colour);
            for(int k=1;k<=divisions;k++)
            {
                float t=(float)k/divisions;
                V c=outer.At(t),d=inner.At(t);
                int i=points.Count-2;
                Vertex(c,colour);
                Vertex(d,colour);
                if((b.x-a.x)*(c.y-a.y)>(b.y-a.y)*(c.x-a.x))Face(i,i+1,i+2);
                else Face(i,i+2,i+1);
                if((d.x-b.x)*(c.y-b.y)>(d.y-b.y)*(c.x-b.x))Face(i+1,i+3,i+2);
                else Face(i+1,i+2,i+3);
                a=c; b=d;
            }
        }

        void Dart(V root,V bulge,V point,int color)
        {
            Silk(new(root,bulge,bulge,point),new(root,V.Lerp(root,point,.33f),V.Lerp(root,point,.67f),point),color,5);
        }

        // 내려뜨림, 수평으로 뻗기, 팔꿈치 굽히기의 세 소매 실루엣은 동일한 기준점으로 전환한다. 옷깃에는 닫힌 원형 윤곽이 없다.
        void Arm(bool far,V elbow,V contact,bool typing=false,bool keys=false)
        {
            int side=far?1:-1;
            bool rolled=who==1 || who==3;
            V shoulder=far?right:left;
            V outside=new(side,0);
            V start=OnBody(far?CollarR[who]:CollarL[who]);
            V seam=SideEdge(side,6)-outside*17+new V(0,who==0?58:28);
            // 손바닥이 팔꿈치에 가까워질 때 팔꿈치를 바깥으로 이동해 아래팔 길이가 0을 지나며 방향이 반전되는 것을 방지한다.
            float clearance=rolled ? (keys?48:typing?72:120) : 103;
            V fold=elbow-contact;
            // 법선은 항상 실제 아래팔 연장 방향을 따른다. 건반 위 가로 이동 중 팔꿈치가 손 반대쪽으로 갑자기 뒤집히지 않는다.
            float length=fold.magnitude;
            if(length<clearance)
            {
                V bend=V.Lerp(outside*.75f+new V(0,.66f),fold.normalized,SmoothStep(0,1,length/48));
                elbow=contact+bend*clearance;
            }
            float raise=SmoothStep(0,1,InverseLerp(295,48,elbow.y-shoulder.y));
            float flex=SmoothStep(0,1,InverseLerp(210,-122,contact.y-elbow.y));
            V dir=(contact-elbow).normalized;
            if(dir.sqrMagnitude<.1f)dir=V.up;
            V along=(elbow-shoulder).normalized;
            V normal=side*new V(along.y,-along.x);
            float breadth=who==2 ? 78 : who==0 ? 76 : who==1 ? 65 : 70;
            float width=breadth-10*raise;
            int line=Border[who],cloth=Coat[who],shade=Seam[who];
            V outerEnd=elbow+normal*width+along*6;
            V innerEnd=elbow-normal*(width-8)+along*7;
            V under=seam+new V(0,25-raise*17);
            var top=new Curve(start,
                start+outside*(73+raise*18)+new V(0,21-42*raise),
                outerEnd-along*(96-raise*25)+normal*(6+14*raise),outerEnd);
            if(typing)
            {
                // 어깨선은 옷깃에서 소매 윗부분으로 자연스럽게 이어진다. 호흡은 천의 제어점 두 곳만 바꾸고 팔꿈치와 손목은 고정한다.
                float rise=5.4f*deskPose.Breath+side*2.1f*(deskPose.Gesture-.5f);
                float cap=who switch {1=>86,3=>95,2=>89,_=>81};
                top=new Curve(start,start+outside*cap+new V(0,11-rise),
                    outerEnd+new V(-side*(rolled?22:33),(rolled?-107:-91)-.58f*rise),outerEnd);
                if(keys && rolled)
                {
                    // 연주 중 팔꿈치는 어깨 아래에 있으며 소매 윗부분은 위팔을 따라 내려오고 접어 올린 끝단은 손등 위쪽에 보인다.
                    outerEnd=elbow+outside*(width-4)+new V(0,2);
                    innerEnd=elbow-outside*(width-10)+new V(0,6);
                    top=new Curve(start,start+outside*72+new V(0,24),
                        outerEnd-outside*8+new V(0,-87),outerEnd);
                }
            }
            var low=new Curve(seam,
                under+outside*4,innerEnd-along*65+normal*(9*flex),innerEnd);
            // 안쪽 솔기는 겨드랑이부터 시작한다. 어깨 부분은 열려 있고 뒷면은 바깥 곡선에 가려진다.
            bool tucked=typing && !rolled;
            if(!tucked)
            {
                Oval(elbow,width,width,line);
                Oval(elbow,width-9,width-9,shade);
            }
#if UNITY_EDITOR
            shoulderVertex[far?1:0]=points.Count+6;
            sampleElbow[far?1:0]=elbow;
            samplePalm[far?1:0]=contact;
#endif
            Silk(top,low,line);
            var rim=top.Mix(low,.07f);
            var back=top.Mix(low,.935f);
            Silk(rim,back,shade);
            Silk(rim,top.Mix(low,tucked?.92f:.81f-.18f*flex),cloth);
            V inside=low.At(.70f);
            Dart(inside+normal*3,inside+normal*52-along*39,inside-along*91+normal*34,shade);
            if(who==2)
                Silk(top.Mix(low,.09f),top.Mix(low,.245f),Trim[2]);
            else
                Silk(top.Mix(low,.076f),top.Mix(low,who==0?.115f:.142f),Gleam[who]);
            if(rolled)
            {
                // 접은 소매 주름은 겨드랑이 아래로 모인다. 옷깃부터 소맷단까지의 외곽선과 하이라이트는 끊지 않는다.
                var foldLine=top.Mix(low,.64f);
                Dart(low.At(.67f),foldLine.At(.56f)+along*11,top.Mix(low,.47f).At(.51f),shade);
            }
            // 앞뒤 천은 같은 곳에서 구부러지고 바깥 윤곽은 여기서 닫힌다. 안쪽에는 관절선을 그리지 않는다.
            if(tucked)
            {
                DeskSleeve(elbow,contact,dir,side,outerEnd,innerEnd,width);
                return;
            }
            Oval(elbow+normal*6,width-15,width-16,cloth);
            if(typing)DeskCuff(elbow,contact,dir,side);
            else FoldedSleeve(elbow,contact,dir,side,rolled,width,flex);
        }

        // 긴 소매는 화면 뒤쪽으로 좁아지며 어깨 소매의 두 곡선이 팔꿈치를 감싼다. 줄무늬는 소매 회전을 따르고 안쪽에는 가로 절단선이 남지 않는다.
        void DeskSleeve(V elbow,V palm,V axis,int side,V outer,V inner,float width)
        {
            V across=new(side,0),down=new(0,1);
            V wrist=palm-axis*42;
            var outside=new Curve(outer,outer+across*34+down*95,
                elbow+across*14+down*78,wrist+down*51);
            var inside=new Curve(inner,inner-across*32,wrist-down*25,wrist-down*51);
            Silk(outside,inside,Border[who]);
            Silk(outside.Mix(inside,.07f),outside.Mix(inside,.96f),Seam[who]);
            Silk(outside.Mix(inside,.13f),outside.Mix(inside,.93f),Coat[who]);
            if(who==2)
                Silk(outside.Mix(inside,.09f),outside.Mix(inside,.245f),Trim[2]);
            // 손끝을 교대로 움직일 때는 팔꿈치 안쪽 주름만 변화한다. 손목과 책상 접촉선은 고정한다.
            float fold=side*(deskPose.Gesture-.5f)*5;
            V end=elbow+across*(width*.39f)-down*(23-fold);
            Dart(wrist-down*50,elbow-down*(width*.82f-fold),end,Seam[who]);
            Dart(wrist-down*29,elbow-across*12-down*(20-fold),elbow+across*7-down*5,Seam[who]);
            SleeveRib(wrist,axis,side*new V(axis.y,-axis.x),side,51,false);
        }

        // 타이핑 중 아래팔은 카메라를 향한다. 말아 올린 소매가 어깨 아래 천을 감싸므로 짧은 원근에서는 팔꿈치를 몸 바깥으로 밀 필요가 없다.
        void DeskCuff(V elbow,V palm,V axis,int side)
        {
            V n=side*new V(axis.y,-axis.x);
            V fold=elbow+axis*7;
            int line=Border[who];
            var a=new Curve(fold+n*38,fold+n*37+axis*19,palm+n*31-axis*9,palm+n*31);
            var b=new Curve(fold-n*38,fold-n*36+axis*19,palm-n*28-axis*9,palm-n*26);
            Silk(a,b,line);
            Silk(a.Move(-n*7),b.Move(n*7),Peach[who]);
            // 접은 소매는 손등 방향으로 약간 기울인다. 안팎의 두 호는 끝에서 닫히고 소맷단의 직사각형 절단면은 노출하지 않는다.
            V top=fold+n*46+axis*5,baseEdge=fold-n*47-axis*5;
            var inner=new Curve(top+axis*16,top+axis*23-n*20,baseEdge+axis*22+n*18,baseEdge+axis*13);
            var outer=new Curve(top-axis*11,top-axis*34-n*18,baseEdge-axis*32+n*17,baseEdge-axis*9);
#if UNITY_EDITOR
            cuffVertex[side>0?1:0]=points.Count+6;
#endif
            int firstEdge=points.Count;
            Silk(outer,inner,line,6);
            var o=new Curve(top-axis*8-n*7,top-axis*24-n*19,baseEdge-axis*23+n*18,baseEdge-axis*6+n*7);
            var i=new Curve(top+axis*10-n*7,top+axis*14-n*18,baseEdge+axis*14+n*18,baseEdge+axis*9+n*7);
            Silk(o,i,Trim[who],6);
            Dart(o.At(.63f),i.At(.62f)-axis*8,i.At(.24f),RibShade[who]);
            // 소맷단은 손목 앞에 있으며 색 영역 전체를 동일 평면에 두어 손바닥과 아래팔의 이음매를 가린다.
            for(int k=firstEdge;k<points.Count;k++)
                points[k]+=Vector3.back*.074f;
            V crease=baseEdge+axis*9;
            float pressure=side*(deskPose.Gesture-.5f)*5;
            Dart(crease+axis*4,crease-axis*26-n*(16+pressure),crease-axis*47+n*5,Seam[who]);
        }

        void FoldedSleeve(V e,V palm,V axis,int side,bool rolled,float width,float flex)
        {
            V n=side*new V(axis.y,-axis.x);
            float length=Max(1,(palm-e).magnitude);
            float reach=Max(22,length-32);
            V wrist=e+axis*reach;
            float span=rolled ? Min(56,reach*.26f) : Max(14,reach-28);
            V end=e+axis*span;
            float cuffWidth=rolled?54:who==2?49:51;
            int line=Border[who],cloth=Coat[who],shade=Seam[who];
            // 작은 손목 굽힘, 접힌 선, 뒷면 너비는 아래팔의 회전 방향에 따라 결정한다. 반소매는 아래팔이 드러난다.
            V h=e-axis*Min(28,length*.18f);
            float wide=width-5;
            var a=new Curve(h+n*(wide-7),e+n*(wide+12)+axis*span*.39f,
                end+n*(cuffWidth+22)-axis*span*.21f,end+n*cuffWidth+axis*10);
            var b=new Curve(h-n*(wide-7),e-n*(wide+6)+axis*span*.30f,
                end-n*(cuffWidth+14)-axis*span*.35f,end-n*cuffWidth+axis*10);
            Silk(a,b,line);
            var outer=a.Move(-n*9);
            var inner=b.Move(n*9);
            Silk(outer,inner,shade);
            Silk(outer,outer.Mix(inner,.84f-.13f*flex),cloth);
            // 팔꿈치 안쪽에는 짧고 뾰족한 주름만 남긴다. 손을 올리면 분홍색 줄무늬가 반대쪽으로 돌아간다.
            Dart(inner.At(.83f),inner.At(.67f)+n*32,inner.At(.23f)+n*53,shade);
            if(who==2)
            {
                float turn=SmoothStep(0,1,InverseLerp(.5f,-.63f,axis.y));
                float near=.2f*(1-turn),other=.21f*turn;
                if(near>.008f)Silk(outer,outer.Mix(inner,near),Trim[who]);
                if(other>.008f)Silk(inner,inner.Mix(outer,other),Trim[who]);
            }
            if(rolled)
            {
                V start=end-axis*9;
                Curve up=new(start+n*40,V.Lerp(start,palm,.32f)+n*39,
                    V.Lerp(start,palm,.68f)+n*28,palm+n*31);
                Curve down=new(start-n*40,V.Lerp(start,palm,.32f)-n*37,
                    V.Lerp(start,palm,.68f)-n*30,palm-n*31);
                Silk(up,down,line);
                Silk(up.Move(-n*8),down.Move(n*8),Palm);
                Silk(up.Move(-n*9).Move(axis*9),down.Move(n*11).Move(axis*9),Peach[who]);
            }
            // 소맷단은 동일한 손목을 기준으로 배치한다. 바깥 가장자리는 휘어 손바닥 뿌리와 아래팔 절단면을 가린다.
            SleeveRib(rolled?end:wrist-axis*16,axis,n,side,cuffWidth,rolled);
        }

        void SleeveRib(V basePoint,V axis,V n,int side,float w,bool rolled)
        {
            int line=Border[who];
            float half=rolled?24:22;
            var top=new Curve(basePoint-n*w-axis*half,basePoint-n*28-axis*(half+13),
                basePoint+n*28-axis*(half+13),basePoint+n*w-axis*half);
            var bottomEdge=new Curve(basePoint-n*w+axis*half,basePoint-n*23+axis*(half-10),
                basePoint+n*23+axis*(half-10),basePoint+n*w+axis*half);
#if UNITY_EDITOR
            cuffVertex[side>0?1:0]=points.Count+6;
#endif
            Silk(top,bottomEdge,line,6);
            var c1=top.Move(axis*9);
            var c2=bottomEdge.Move(-axis*8);
            var l=c1.At(.055f);var r=c1.At(.945f);
            c1=new Curve(l,c1.At(.29f)-axis*4,c1.At(.71f)-axis*4,r);
            c2=new Curve(c2.At(.055f),c2.At(.29f)-axis*4,c2.At(.71f)-axis*4,c2.At(.945f));
            Silk(c1,c2,who==2?Coat[2]:Trim[who],6);
            if(rolled)
                Dart(c1.At(.65f),c2.At(.38f),c2.At(.10f),RibShade[who]);
            else
                for(int i=1;i<6;i++)Bar(c1.At(i/6f),c2.At(i/6f),5,RibShade[who]);
        }

        // 파지 시 중심 대칭 접촉점을 유지한다. 손가락 색상이 악기 손잡이 앞에 겹치도록 그린다.
        void Fist(V p,int side)
        {
            V inwards=new(-side,0);
            int skin=Peach[who];
            Oval(p,49,45,Border[who]);
            Oval(p,41,37,Palm);
            Oval(p+new V(-side*2,-5),39,32,skin);
            for(int k=0;k<2;k++)
            {
                V tip=p-inwards*31+new V(0,-6+14*k);
                Dart(tip,tip+inwards*12+new V(0,6),tip+inwards*21,Palm);
            }
            V thumb=p+inwards*29+new V(0,6);
            Pill(thumb,thumb-inwards*19+new V(0,-22),29,Palm);
            Pill(thumb+new V(0,-5),thumb-inwards*19+new V(0,-26),24,skin);
        }

        static V FingerOffset(int side)=>new(-side*12,43);

        // 파지점은 첫 번째 정점 고리의 중심에 고정한다. 엄지는 손잡이를 누르고 손가락 마디는 손잡이 방향에 따라 회전한다.
        void WrapHandle(V p,V axis,int side,bool vocal)
        {
            int line=Border[who],skin=Peach[who];
            V normal=new(-axis.y,axis.x);
            if(vocal ? normal.x<0 : side>0)normal=-normal;
            float radius=vocal?43:38;
            Oval(p,radius,radius-2,line);
            Pill(p-axis*16,p+axis*15,radius*1.68f,line);
            Oval(p,radius-7,radius-9,skin);
            Pill(p-axis*15,p+axis*13,radius*1.39f,skin);
            float span=vocal?20:15;
            for(int i=-1;i<=1;i++)
            {
                V finger=p+axis*(17*i);
                V tip=finger+normal*span;
                Pill(finger,tip,22,Palm);
                Pill(finger-normal*5,tip-normal*3,16,skin);
            }
            V knuckle=p+axis*19-normal*(vocal?26:21);
            V thumb=p+axis*30+normal*5;
            Pill(knuckle,thumb,28,line);
            Pill(knuckle-axis*3,thumb-axis*4,23,skin);
        }

        void LooseFingers(V p,V down,float belt)
        {
            V outwards=new(down.y,-down.x);
            for(int layer=0;layer<2;layer++)
            {
                int c=layer==0?Border[who]:Peach[who];
                float edge=layer==0?12:0;
                Pill(p-down*30,p+down*9,55+edge,c);
                for(int i=-1;i<=1;i++)
                {
                    V root=p+outwards*(16*i);
                    V tip=root+down*(49-9*Abs(i))-outwards*(7-4*belt-i*4*belt);
                    Pill(root,tip,16+edge,c);
                }
                Pill(p-down*11-outwards*21,p+down*16-outwards*35,21+edge,c);
            }
            Bar(p+down*23+outwards*7,p+down*42+outwards*4,4,Palm);
        }

        void ViolinGrip(V p,int side)
        {
            var pose=new RehearsalPose(phrase);
            int line=Border[who],skin=Peach[who];
            // 손바닥은 실제 활 또는 지판 좌표에 고정하며 손끝은 현의 표면에서 번갈아 힘을 가한다.
            Oval(p,43,39,line);
            // 활 밑부분은 엄지와 검지 사이를 통과하며 관객 쪽의 손가락 마디가 이를 가린다. 손바닥 접촉점은 움직이지 않는다.
            if(side<0)z-=.069f;
            Oval(p,36,32,skin);
            if(side>0)
            {
                for(int k=-1;k<=1;k++)
                {
                    V basePoint=p+new V(19*k,8);
                    float lift=9*Max(0,k*pose.Note);
                    V tip=p+new V(18*k-3,-25+lift);
                    Pill(basePoint,tip,21,line);
                    Pill(basePoint+V.down*3,tip,15,skin);
                }
                Oval(p+new V(0,16),30,12,skin);
            }
            else
            {
                Pill(p+new V(22,-16),p+new V(6,-26),19,Palm);
                Pill(p+new V(23,-19),p+new V(8,-30),15,skin);
                for(int i=0;i<2;i++)
                    Bar(p+new V(-27,i*11-4),p+new V(-11,i*11+2),4,Palm);
            }
        }
        // 손등은 아래팔과 연결되고 손끝은 건반 쪽으로 내려간다. 가운데 손가락의 아래 윤곽이 건반 접촉점이다.
        void PianoFingers(V palm,V tip,int side)
        {
            int skin=Peach[who],line=Border[who];
            V basePoint=palm+new V(0,-8);
            float dx=tip.x-palm.x;
            V arch=new(palm.x+dx*.45f,palm.y+9);
            for(int pass=0;pass<2;pass++)
            {
                int c=pass==0?line:skin;
                int border=pass==0?12:0;
                Oval(arch,37+border*.5f,26+border*.5f,c);
                for(int i=-1;i<=1;i++)
                {
                    V a=basePoint+new V(i*20,5);
                    V b=tip+new V(i*23,-14-Abs(i)*(9+side*i*3)-pass*5);
                    Pill(a,b,16+border,c);
                }
                V thumb=arch+new V(-side*43,13);
                Pill(arch-new V(side*15,3),thumb,17+border,c);
            }
            Pill(basePoint-new V(dx*.04f,7),arch,46,skin);
            for(int i=-1;i<=1;i+=2)
            {
                V from=tip+new V(12*i,-9);
                Bar(from,from-new V(dx*.24f,11),4,Palm);
            }
        }

        void Fingers(V p,int side,V? key=null)
        {
            // 검지 끝 메시의 정점을 대상 건반 표면에 두어 접촉 검사에서 직접 읽을 수 있게 한다.
            V tip=key??p+FingerOffset(side);
            int skin=Peach[who],line=Border[who];
            Oval(p+new V(0,-9),47,32,line);
            for(int i=-1;i<=1;i++)
            {
                V a=p+new V(i*24,-5);
                V b=tip+new V(i*24,-13-Abs(i)*6);
                Pill(a,b,26,line);
            }
            Oval(p+new V(0,-8),40,25,skin);
            if(key.HasValue && (who==1 || who==3))
            {
                // 손바닥 뿌리와 드러난 아래팔을 연결한다. 손바닥 바깥쪽 윤곽선만 유지한다.
                Oval(p+new V(side*36,-6),14,18,skin);
            }
            for(int i=-1;i<=1;i++)
            {
                V a=p+new V(i*24,-7);
                V b=tip+new V(i*24,-19-Abs(i)*6);
                Pill(a,b,18,skin);
            }
        }

        // 노래할 때 다른 손은 아래로 늘어뜨린 자세에서 위로 펼쳐지며 손바닥과 엄지는 손목 회전을 따른다.
        void OpenPalm(V p, int side, float lift)
        {
            float angle=side*Lerp(.18f,3.25f,SmoothStep(0,1,lift));
            V axis=new(Sin(angle),Cos(angle));
            V cross=side*new V(axis.y,-axis.x);
            int skin=Peach[who],line=Border[who];
            V start =p-axis*16;
            for(int pass=0;pass<2;pass++)
            {
                int c=pass==0 ? line:skin;
                float edge=pass==0 ? 8:0;
                Pill(start,p+axis*11,59+2*edge,c);
                for(int i=-1;i<=1;i++)
                {
                    V root=p+cross*(i*17);
                    V end=p+cross*(i*(18+7*lift))+axis*(51-10*Abs(i));
                    Pill(root,end,18+2*edge,c);
                }
                Pill(p-cross*20-axis*5,p-cross*(39+9*lift)+axis*15,20+2*edge,c);
            }
            Dart(p-cross*24,p-cross*15+axis*18,p+axis*17,Palm);
        }

        void RelaxedHand(V p,V axis,int side)
        {
            int skin=Peach[who],line=Border[who];
            V outward=side*new V(axis.y,-axis.x);
            V wrist=p-axis*35,tip=p+axis*59-outward*5;
            var outer=new Curve(wrist+outward*28,p-axis*9+outward*33,
                p+axis*43+outward*42,tip);
            var inner=new Curve(wrist-outward*28,p-axis*6-outward*39,
                p+axis*40-outward*37,tip);
            Silk(outer,inner,line);
            var fleshOuter=new Curve(wrist+outward*21-axis*6,p-axis*8+outward*25,
                p+axis*38+outward*34,tip-axis*7);
            var fleshInner=new Curve(wrist-outward*21-axis*6,p-axis*5-outward*31,
                p+axis*33-outward*29,tip-axis*7);
            Silk(fleshOuter,fleshInner,skin);
            // 엄지와 접힌 손가락은 긴 손등을 따라 내려오고 손목에는 가로 관절선을 남기지 않는다.
            Dart(p-outward*11-axis*7,p-outward*9+axis*23,p-outward*23+axis*37,line);
            Dart(p+outward*26+axis*13,p+outward*21+axis*37,tip-axis*9,Palm);
        }

        // 정면 원화의 팔꿈치와 손등 위치. 대기할 때는 양팔의 무게가 아래로 향하도록 한다.
        static readonly (V leftElbow,V rightElbow,V leftHand,V rightHand)[] StandingArms =
        {
            (new(303,853),new(738,858),new(298,1045),new(745,1048)),
            (new(327,777),new(696,784),new(309,1009),new(707,1015)),
            (new(319,810),new(705,817),new(306,1001),new(718,1006)),
            (new(309,776),new(716,783),new(302,1008),new(722,1015))
        };

        void StandAtEase()
        {
            var pose=StandingArms[who];
            for(int side=-1;side<=1;side+=2)
            {
                bool far=side>0;
                float swing=side*strideSwing;
                float breath=Sin(clock*1.86f+who*.7f+side*.6f);
                V elbow=OnBody(far?pose.rightElbow:pose.leftElbow);
                V hand=OnBody(far?pose.rightHand:pose.leftHand);
                elbow+=new V(side*(2*breath+4*swing),-8*swing);
                hand+=new V(side*(3*breath+6*swing),-19*swing);
                Arm(far,elbow,hand);
                RelaxedHand(hand,(hand-elbow).normalized,side);
            }
        }
    }
}
