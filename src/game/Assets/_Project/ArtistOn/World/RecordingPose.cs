using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class PerformanceRig
    {
        // 네 헤드폰은 원화의 귀와 정수리에 맞춰 별도로 배치하고 머리와 함께 기울인다. 헤드밴드는 양쪽 곡선으로 옆머리에 붙인다.
        static readonly (V a,V b,float crown,int trim)[] EarPads={
            (new V(308,431),new V(748,415),64,0xF0B15B),
            (new V(337,395),new V(686,395),68,0xE1BE81),
            (new V(321,378),new V(727,372),45,0xED88A1),
            (new V(331,375),new V(714,374),42,0xB49FD2)
        };

        int MonitorPhones()
        {
            int contact=0;
            var fit=EarPads[who];
            V a=OnBody(fit.a),b=OnBody(fit.b);
            float high=fit.crown;
            V crown=OnBody(new V((fit.a.x+fit.b.x)*.5f,high));
            for(int side=-1;side<=1;side+=2)
            {
                V anchor=side<0?fit.a:fit.b;
                V rim=side<0?a:b;
                V start=OnBody(anchor+new V(side*17,-45));
                var outer=new Curve(start,OnBody(new V(anchor.x+side*68,high+109)),
                    crown+new V(side*137,-4),crown);
                var inner=new Curve(start-new V(side*35,0),OnBody(new V(anchor.x+side*24,high+123)),
                    crown+new V(side*121,41),crown+new V(0,41));
                Silk(outer,inner,0x201824,14);
                Silk(outer.Mix(inner,.17f),outer.Mix(inner,.71f),0x55424B,14);
                Silk(outer.Mix(inner,.21f),outer.Mix(inner,.34f),fit.trim,14);
                var yoke=OnBody(anchor+new V(side*15,-97));
                Pill(yoke,start,31,0x261B27);
                Pill(yoke,start,15,fit.trim);
                if(side<0)contact=points.Count;
                Oval(rim,59,81,0x231722);
                Oval(rim,51,71,0x4D3640);
                Oval(rim+new V(7*side,1),45,66,fit.trim);
                Oval(rim+new V(9*side,2),39,59,0x201A25);
                Oval(rim+new V(10*side,-6),33,48,0x3B303B);
                Bar(rim+new V(9*side-6,-13),rim+new V(9*side-6,12),5,fit.trim);
                Bar(rim+new V(9*side+5,-8),rim+new V(9*side+5,7),5,fit.trim);
            }
            return contact;
        }

        // 원화에서 목에 건 헤드폰을 제거할 때 재킷의 라펠, 티셔츠, 지퍼를 함께 복원한다. 양쪽 소매 윗부분이 옷깃 가장자리를 덮는다.
        void RecordingCollar()
        {
            V Q(float x,float y)=>OnBody(new V(x,y));
            for(int s=-1;s<=1;s+=2)
            {
                V side=new(s,0);
                var outer=new Curve(Q(533+47*s,518),Q(533+123*s,521),Q(533+146*s,602),Q(533+108*s,662));
                var inner=new Curve(Q(533+37*s,524),Q(533+28*s,553),Q(533+17*s,593),Q(533+20*s,663));
                Silk(outer,inner,Border[0]);
                Silk(outer.Mix(inner,.09f),inner,Seam[0]);
                var shoulder=new Curve(Q(533+42*s,535),Q(533+107*s,541),Q(533+135*s,570),Q(533+116*s,665));
                Silk(shoulder,inner,Coat[0]);
                var lining=new Curve(Q(533+34*s,524),Q(533+51*s,554),Q(533+38*s,594),Q(533+29*s,621));
                var lapel=new Curve(Q(533+49*s,517),Q(533+119*s,544),Q(533+113*s,552),Q(533+92*s,613));
                Silk(lapel,lining,Border[0]);
                Silk(lapel.Mix(lining,.15f),lapel.Mix(lining,.92f),RibShade[0]);
                for(int k=1;k<=4;k++)
                {
                    float t=.05f+.21f*k;
                    Bar(lining.At(t),lapel.At(t-.14f),4,Trim[0]);
                }
                Dart(lapel.At(.75f),lapel.At(.88f)+side*23,lining.At(1)+side*14,Seam[0]);
                var zip=new Curve(lining.At(.76f),Q(533+37*s,605),Q(533+31*s,645),Q(535+31*s,685));
                Silk(zip.Move(-side*9),zip.Move(side*10),Border[0]);
                for(int k=0;k<10;k++)
                    Bar(zip.At(k*.10f),zip.At(k*.10f+.063f),10,0xF1C69C);
            }
            var neck=new Curve(Q(495,561),Q(502,593),Q(564,593),Q(571,561));
            var baseLine=new Curve(Q(510,668),Q(527,668),Q(538,665),Q(556,668));
            Silk(neck,baseLine,0xF7DDC7);
            Silk(neck,neck.Move(new V(0,6)),Border[0]);
            Silk(neck.Move(new V(2,15)),neck.Move(new V(2,20)),0xBC9384);
        }

        void RecordVocal(SessionGear gear)
        {
            var song=new RehearsalPose(phrase);
            RecordingCollar();
            int ear=MonitorPhones();
            // 오른손 엄지는 주머니 입구에 걸친다. 위팔과 접힌 소매의 공통 윤곽이 호흡에 맞춰 조금씩 움직인다.
            V pocket=OnBody(new V(667,847));
            Arm(true,right+new V(108+5*song.Sway,146+5*song.Bob),pocket);
            V P(float x,float y)=>pocket+new V(x,y);
            var back=new Curve(P(35,-33),P(26,-37),P(-27,-25),P(-26,-8));
            var front=new Curve(P(46,27),P(25,36),P(6,43),P(0,35));
            Silk(back,front,Border[0]);
            Silk(back.Mix(front,.08f),back.Mix(front,.90f),Peach[0]);
            Pill(P(-32,-54),P(19,49),21,Border[0]);
            Pill(P(-32,-54),P(19,49),10,Seam[0]);
            Pill(P(15,-20),P(-29,-27),30,Border[0]);
            Pill(P(14,-21),P(-28,-27),18,Peach[0]);
            Pill(P(22,-15),P(12,0),27,Peach[0]);
            Dart(P(-8,-17),P(5,-9),P(17,-13),Palm);

            // 어깨점에서 바깥 방향으로 팔꿈치를 굽힌다. 손바닥 뿌리는 이어컵 아래쪽에 고정하고 숨을 쉴 때 손끝만 풀어 손이 헤드폰에서 떨어지지 않게 한다.
            V pad=OnBody(EarPads[who].a);
            V palm=pad+new V(-8,36);
            V elbow=left+new V(-153-6*song.Sway,80+6*song.Breath+6*song.Bob);
            Arm(false,elbow,palm);
            int first=points.Count;
            for(int pass=0;pass<2;pass++)
            {
                int color=pass==0?Border[who]:Peach[who];
                int edgeWidth=pass==0?12:0;
                Oval(palm,34+edgeWidth*.5f,32+edgeWidth*.5f,color);
                Pill(palm+(elbow-palm).normalized*28,palm,54+edgeWidth,color);
                for(int i=-1;i<=1;i++)
                {
                    V p=palm+new V(i*18,-8);
                    V end=p+new V(8+i*5+6*song.Breath,-42+Abs(i)*9+song.Breath*4);
                    Pill(p,end,16+edgeWidth,color);
                }
                Pill(palm+new V(18,5),palm+new V(41,-14),20+edgeWidth,color);
            }
            for(int i=-1;i<=0;i++)
            {
                V p=palm+new V(i*18+9,-13);
                Bar(p,p+new V(6+5*song.Breath,-19),4,Palm);
            }
            Vector3 centre=(points[first]+points[first+Sides/2])*.5f;
            Vector3 target=(points[ear]+points[ear+Sides/2])*.5f+new Vector3(-8,-36,0);
            target.z=centre.z; // 평면의 접촉점만 비교한다. 깊이 레이어는 가림 처리에 사용한다.
            gear.MonitorContact(renderer.transform.TransformPoint(centre),renderer.transform.TransformPoint(target));
        }
    }
}
