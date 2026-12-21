using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector2;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        Transform pad,throwRug,cup;
        int armSide;

#if UNITY_EDITOR
        internal float CushionTravel,HighestSip;
        internal bool HasCup=>cup && cup.gameObject.activeSelf;
#endif
        internal float Weight {get;private set;}
        internal float Sip {get;private set;}
        internal int ArmSide=>armSide;
        Vector3 RestingCup=>new(.96f*armSide,1.364f,.25f);
        void BuildSofa()
        {
            armSide=Seat.x< -2.86f?-1:1;
            var f=new Furnishing();
            bool ottoman=Seat.x> -1;
            if(ottoman)
            {
                // Keep the third cushion in front of the tea table and clear of the deck.
                f.Rod(new(0,-.04f,.34f),new(0,.08f,.34f),.49f,0x754432);
                f.Rod(new(0,.08f,.34f),new(0,.31f,.34f),.65f,0xAE5630);
                f.Disc(0,.31f,.34f,.65f,.105f,.65f,0xDC8543);
            }
            else
            {
                float x=-2.86f+armSide*.825f-Seat.x;
                f.Box(x,.143f,.89f,1.61f,.31f,1.13f,0x848858);
                f.Disc(x,.276f,.87f,.805f,.118f,.597f,0xA9A66B);
                f.Disc(x,.180f,.33f,.81f,.166f,.12f,0x90955C);
            }
            pad=Bake(f,"Lounge.SeatPad");
            // 둥근 스툴의 앞 가장자리가 기존 캐릭터 평면보다 0.31m 돌출되어 있어 일어날 때 양다리를 가린다.
            pad.localPosition=new(0,.457f,ottoman ? .39f : 0);
            f=new Furnishing();
            int cloth=armSide<0?0x58778A:0xAF664E;
            int piping=armSide<0?0x9ABEC0:0xEEB37D;
            f.Disc(0,.075f,0,.46f,.149f,.242f,cloth);
            f.Box(0,-.053f,-.15f,.886f,.318f,.157f,cloth);
            f.Box(0,-.186f,-.241f,.88f,.038f,.024f,piping);
            for(int i=-3;i<=3;i++)
            {
                float col=i*.121f;
                f.Box(col,-.232f,-.22f,.027f,.071f,.023f,piping);
                if(Level>=2)f.Box(col,.018f,-.242f,.038f,.06f,.024f,piping);
            }
            throwRug=Bake(f,"Lounge.WovenThrow");
            f=new Furnishing();
            if(ottoman)
            {
                f.Disc(.97f,.027f,.26f,.23f,.03f,.22f,0x583729);
                f.Rod(new(.97f,.03f,.26f),new(.97f,1.22f,.26f),.032f,0x83553D);
            }
            f.Box(.97f*armSide,1.235f,.26f,.407f,.044f,.459f,0x80543F);
            f.Disc(.96f*armSide,1.265f,.25f,.179f,.022f,.163f,0xF2BD7E);
            Bake(f,"Lounge.CupTray");
            f=new Furnishing();
            int glaze=armSide>0?0xFFEDD2:0x8ED6C7;
            f.Disc(-armSide*.173f,.016f,0,.081f,.086f,.043f,glaze);
            f.Disc(-armSide*.173f,.016f,-.035f,.047f,.049f,.016f,0x503545);
            f.Rod(new(0,-.091f,0),new(0,.123f,0),.133f,glaze);
            f.Disc(0,.127f,0,.135f,.028f,.134f,glaze);
            f.Disc(0,.144f,-.002f,.112f,.017f,.111f,0x814333);
            f.Disc(0,-.067f,-.003f,.134f,.022f,.135f,0xDD8A57);
            f.Disc(0,.038f,-.127f,.038f,.044f,.012f,0xBA6540);
            cup=Bake(f,"Lounge.Mug");
            ResetSofa();
        }

        void ResetSofa()
        {
            Weight=Sip=0;
            pad.localScale=Vector3.one;
            throwRug.gameObject.SetActive(false);
            cup.gameObject.SetActive(Owner>=0);
            cup.localPosition=RestingCup;
            cup.localRotation=Quaternion.identity;
        }
        // 일어서기 전 마지막 몇 프레임은 휴식 상태를 유지한다. 돌아와서 앉은 자세가 안정된 뒤 무릎에서 소품을 집는다.
        internal bool ShowProp(float elapsed) => TeaPhase(elapsed)>=6 && (Deck==null || elapsed>=6.48f);
        internal float TeaPhase(float elapsed)=>Repeat(elapsed+(armSide<0?1.35f:0),12);
        static float Blend(float from,float to,float x)=>SmoothStep(0,1,InverseLerp(from,to,x));
        internal void Settle(float elapsed,float weight)
        {
            float t=TeaPhase(elapsed);
            Weight=weight*Blend(0,.46f,elapsed)*(.94f+.06f*Sin(elapsed*3.2f));
            Sip=Blend(1.25f,2.43f,t)*Blend(3.65f,2.86f,t);
            pad.localScale=new(1,1-.31f*Weight,1);
#if UNITY_EDITOR
            CushionTravel=Max(CushionTravel,1-pad.localScale.y);
            HighestSip=Max(HighestSip,Sip);
#endif
            // 담요는 종아리 평면을 통과하지 않고 무릎 쪽으로 접힌다. 일어난 후에는 좌석 쿠션 뒤에 숨긴다.
            float cover=SmoothStep(0,1,InverseLerp(.08f,.96f,weight));
            if(throwRug.gameObject.activeSelf!=(cover>0))throwRug.gameObject.SetActive(cover>0);
            throwRug.localScale=new(.12f+.88f*cover,.04f+.96f*cover,.10f+.9f*cover);
            throwRug.localPosition=Vector3.Lerp(new Vector3(.44f,.615f,-.16f),
                new Vector3(0,.658f-.103f*Weight,-.24f),cover);
        }
        internal Vector3 Serve(float t,Vector3 mouth,out Vector3 support,out float grip,out float hold)
        {
            grip=Blend(.12f,.68f,t)*Blend(5.52f,5.04f,t);
            float carry=Blend(.69f,1.62f,t)*Blend(5.0f,3.94f,t);
            hold=Blend(1.06f,1.89f,t)*Blend(4.44f,3.65f,t);
            Vector3 p=Vector3.Lerp(RestingCup,new(.052f*armSide,1.057f,-.407f),carry);
            p.y+=.253f*Sin(PI*carry);
            var face=root.InverseTransformPoint(mouth);
            cup.localPosition=Vector3.Lerp(p,new Vector3(face.x+.022f*armSide,face.y-.13f,-.36f),Sip);
            cup.localRotation=Quaternion.Euler(-13*Sip,0,-9*armSide*Sip);
            support=cup.TransformPoint(-.12f*armSide,-.043f,-.111f);
            return cup.TransformPoint(.10f*armSide,.012f,-.108f);
        }
    }

    internal sealed partial class PerformanceRig
    {
        void SofaBreak(RoomStation item,float elapsed)
        {
            float t=item.TeaPhase(elapsed);
            V p=OnBody(Lips[who]);
            var lip=renderer.transform.TransformPoint(p.x-512,bottom-p.y,0);
            Vector3 mug=item.Serve(t,lip,out var support,out float grip,out float hold);
            if(item.ShowProp(elapsed))
            {
                float window=item.Deck!=null?elapsed-6.48f:t-6f;
                if(PersonalBreak(SmoothStep(0,1,Min(window,12-t)/.58f)))return;
            }
            int side=item.ArmSide;
            TouchObject(item,side,mug,grip,false);
            TouchObject(item,-side,support,hold,false);
            if(hold<=.1f && grip<1)return;
            V rim=Locate(mug,out float depth);
            for(int i=0;i<2;i++)
            {
                float rise=Repeat(clock*.77f+i*.51f,1);
                V a=rim+new V(-side*51+22*i+12*Sin(clock*4+i),-108-93*rise);
                V b=a+new V(14*Sin(clock*3+i),-31);
                Bar(a,b,Max(2,10*(1-rise)),White);
            }
        }
    }
}
