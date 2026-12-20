using UnityEngine;
using V = UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 整件上衣沿原画边界接到动态袖山。肘内侧的布料和外侧轮廓分开采样。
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

        // 衣袖抬起后露出的侧片跟着腰围移动，不会悬挂在肩点下面。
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

        // 所有弧面写入同一张顶点色网格；每个色块只占一个深度层。翻转的袖褶仍正对相机。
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

        // 低垂、平伸、屈肘三种袖山轮廓在同一组锚点间过渡，衣领处没有闭合圆环。
        void Arm(bool far,V elbow,V contact,bool typing=false,bool keys=false)
        {
            int side=far?1:-1;
            bool rolled=who==1 || who==3;
            V shoulder=far?right:left;
            V outside=new(side,0);
            V start=OnBody(far?CollarR[who]:CollarL[who]);
            V seam=SideEdge(side,6)-outside*17+new V(0,who==0?58:28);
            // 手掌靠近肘部时向外让肘，避免前臂方向在经过零长度时反转。
            float clearance=rolled ? (keys?48:typing?72:120) : 103;
            V fold=elbow-contact;
            // 法线方向始终沿实际前臂延长，琴键横移时不会突然把肘部翻到手的另一边。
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
                // 肩线从衣领自然过渡到袖山。呼吸只改变布料的两处控制点，不挪动肘和手腕。
                float rise=5.4f*deskPose.Breath+side*2.1f*(deskPose.Gesture-.5f);
                float cap=who switch {1=>86,3=>95,2=>89,_=>81};
                top=new Curve(start,start+outside*cap+new V(0,11-rise),
                    outerEnd+new V(-side*(rolled?22:33),(rolled?-107:-91)-.58f*rise),outerEnd);
                if(keys && rolled)
                {
                    // 演奏时肘部在肩下，袖山沿上臂落下，卷边露在手背上方。
                    outerEnd=elbow+outside*(width-4)+new V(0,2);
                    innerEnd=elbow-outside*(width-10)+new V(0,6);
                    top=new Curve(start,start+outside*72+new V(0,24),
                        outerEnd-outside*8+new V(0,-87),outerEnd);
                }
            }
            var low=new Curve(seam,
                under+outside*4,innerEnd-along*65+normal*(9*flex),innerEnd);
            // 内缝从腋下才开始。肩口敞开，后片被外层曲线覆盖。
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
                // 卷袖的褶皱收在腋下，不切断从领口到袖口的外轮廓和高光。
                var foldLine=top.Mix(low,.64f);
                Dart(low.At(.67f),foldLine.At(.56f)+along*11,top.Mix(low,.47f).At(.51f),shade);
            }
            // 前后两块布在同一处弯折，外轮廓在这里封口，内侧不画关节线。
            if(tucked)
            {
                DeskSleeve(elbow,contact,dir,side,outerEnd,innerEnd,width);
                return;
            }
            Oval(elbow+normal*6,width-15,width-16,cloth);
            if(typing)DeskCuff(elbow,contact,dir,side);
            else FoldedSleeve(elbow,contact,dir,side,rolled,width,flex);
        }

        // 长袖向屏幕后收拢，袖山的两条曲线接着绕过肘部。条纹随袖子转面，内侧不留横切线。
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
            // 指尖交替时只有肘内侧折痕起伏，手腕和桌面接触线保持稳定。
            float fold=side*(deskPose.Gesture-.5f)*5;
            V end=elbow+across*(width*.39f)-down*(23-fold);
            Dart(wrist-down*50,elbow-down*(width*.82f-fold),end,Seam[who]);
            Dart(wrist-down*29,elbow-across*12-down*(20-fold),elbow+across*7-down*5,Seam[who]);
            SleeveRib(wrist,axis,side*new V(axis.y,-axis.x),side,51,false);
        }

        // 打字时前臂朝向镜头。卷边包住袖山下方的布料，短透视不需要把肘推到身体两侧。
        void DeskCuff(V elbow,V palm,V axis,int side)
        {
            V n=side*new V(axis.y,-axis.x);
            V fold=elbow+axis*7;
            int line=Border[who];
            var a=new Curve(fold+n*38,fold+n*37+axis*19,palm+n*31-axis*9,palm+n*31);
            var b=new Curve(fold-n*38,fold-n*36+axis*19,palm-n*28-axis*9,palm-n*26);
            Silk(a,b,line);
            Silk(a.Move(-n*7),b.Move(n*7),Peach[who]);
            // 卷边向手背微微倾斜。内外两条弧在两端闭合，袖口不露出矩形切边。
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
            // 卷边在手腕前面，整个色块共面，盖住手掌和前臂的接缝。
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
            // 轻微收腕、折线和背面宽度取决于前臂的转向，短袖露出前臂。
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
            // 只有肘内侧留短的锥形折痕。抬手时粉色条纹绕到另一面。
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
            // 袖口按同一手腕定位。外沿弯曲，挡住手掌根部和小臂切口。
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

        // 握持时保留中心对称的接触点；手指的颜色叠在乐器把手前面。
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

        // 握点保持在第一圈顶点的中心。拇指压在柄上，指节依照柄的方向转动。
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
            // 掌心留在实际琴弓或指板坐标，指尖在弦面上轮换发力。
            Oval(p,43,39,line);
            // 弓根穿过虎口，指节在朝向观众的一侧覆盖弓根，掌心接触点不动。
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
        // 手背接住前臂，指尖朝琴面下落。中间一指的轮廓下缘就是按键接触点。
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
            // 食指尖的网格顶点落在目标键面，供接触检测直接读取。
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
                // 连接掌根与露出的小臂，只保留手掌外侧的线。
                Oval(p+new V(side*36,-6),14,18,skin);
            }
            for(int i=-1;i<=1;i++)
            {
                V a=p+new V(i*24,-7);
                V b=tip+new V(i*24,-19-Abs(i)*6);
                Pill(a,b,18,skin);
            }
        }

        // 唱歌时另一只手从下垂的手势向上打开，手心和拇指随手腕转向。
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

        void RelaxedHand(V p,int side)
        {
            int skin=Peach[who],line=Border[who];
            V baseHand=p+new V(0,-23);
            V tip=p+new V(-side*5,27);
            Pill(baseHand,tip,72,line);
            Pill(baseHand,tip,56,skin);
            V thumb=baseHand+new V(-side*30,4);
            Pill(thumb,thumb+new V(-side*7,33),30,line);
            Pill(thumb+new V(side*6,0),thumb+new V(-side*2,28),23,skin);
            Dart(tip+new V(side*10,20),tip+new V(side*16,11),tip+new V(side*16,-10),Palm);
        }
    }
}
