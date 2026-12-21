using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class PerformanceRig
    {
        // 시작할 때 무대 난수 시드를 한 번만 얻어 경영 저장 데이터의 난수열에 영향을 주지 않는다. 일괄 캡처는 고정 시드를 사용한다.
        static readonly uint Session=Application.isBatchMode ? 0u : unchecked((uint)System.Guid.NewGuid().GetHashCode());
        const float Window=18f;
        static int Choice(int id,int slot,uint salt)
        {
            if (((slot+(salt>>id))&1)==0) return id;
            uint n=unchecked(salt+((uint)slot+1)*0x9e3779b9u+(uint)id*0x85ebca6bu);
            n^=n>>16;
            n=unchecked(n*0x7feb352du);
            n^=n>>15;
            return (n%5)<2 ? 4 : (id+1+(int)((n>>8)%3))%4;
        }

        static float Moment(int id,float time) => time+(Session==0?0:(Session%37)*.19f+id*3.17f);
        internal static int Prop(int id,float time) => Choice(id,FloorToInt(Moment(id,time)/Window),Session);

        // 소품과 파지점은 로컬 좌표를 공유한다. 소품을 바꾸기 전 손을 담요 가장자리로 가져온다.
        bool PersonalBreak(float reveal=1)
        {
            int prop=Prop(who,clock);
            float phase=Repeat(Moment(who,clock),Window);
            float hold=reveal*SmoothStep(0,1,Min(phase,Window-phase)/.85f);
            float wave=Sin(clock*2.65f+who);
            V centre=body+new V(509+wave*12,780+wave*14+210*(1-hold));
            if (prop==4) { gesture*=hold; return false; }
            float act=gesture*hold;
            V down=body+new V(512,990);
            V a,b;
            switch(prop)
            {
                case 0: // 가사 수첩
                    centre.y-=55*act;
                    a=centre+new V(-207,48);
                    b=centre+new V(130+42*Sin(clock*5),-64+22*Sin(clock*8));
                    Hands(a,b,down,hold);
                    Box(centre.x-231,centre.y-112,462,234,Ink);
                    Box(centre.x-217,centre.y-100,434,208,0xBD6E4C);
                    for(int side=-1;side<=1;side+=2)
                    {
                        V edge=centre+new V(side*198,-115);
                        Quad(centre-new V(0,79),edge,edge+new V(0,184),centre+new V(0,103),White);
                        for(int j=0;j<3;j++)
                        {
                            V start=centre+new V(side*35,-39+j*39);
                            Bar(start,start+new V(side*(j==2?86:135),-22),10,0xA87563);
                        }
                    }
                    Bar(centre+new V(0,-78),centre+new V(0,96),11,0xE1BF96);
                    Pill(b+new V(-45,55),b+new V(88,-115),31,Ink);
                    Pill(b+new V(-36,42),b+new V(82,-108),19,Gold);
                    break;
                case 1: // 즉석 카메라
                    centre+=new V(-49*act,-233*act);
                    a=centre+new V(-157,22);
                    b=centre+new V(157,13);
                    Hands(a,b,down,hold);
                    float outPhoto=SmoothStep(0,1,1-act);
                    Box(centre.x-92,centre.y+64,184,171*outPhoto,White);
                    Box(centre.x-75,centre.y+83,150,117*outPhoto,0x47828B);
                    Box(centre.x-100,centre.y-134,131,59,Ink);
                    Box(centre.x-195,centre.y-101,390,214,Ink);
                    Box(centre.x-179,centre.y-84,358,183,0x58CBC8);
                    Box(centre.x-172,centre.y-72,344,49,0xC3FFF0);
                    Oval(centre,98,98,Ink); Oval(centre,80,80,White);Oval(centre,62,62,Base);
                    Oval(centre+new V(-22,-24),17,17,Mint);
                    V sparkle=centre+new V(120,-65);
                    Oval(sparkle,26,26,White);
                    if(act>.84f)
                    {
                        float size=92*Sin(PI*InverseLerp(.84f,1,act));
                        Bar(sparkle-V.up*size,sparkle+V.up*size,21,White);
                        Bar(sparkle-V.right*size,sparkle+V.right*size,21,Gold);
                    }
                    break;
                case 2: // 두 손에 든 마라카스
                    float rock=Sin(clock*7.3f);
                    a=centre+new V(-228-38*rock,64*rock-90*act);
                    b=centre+new V(217+38*rock,-64*rock-90*act);
                    Hands(a,b,down,hold);
                    Maraca(a,-1,rock,Plum); Maraca(b,1,-rock,Gold);
                    break;
                default: // 휴대용 게임기
                    centre+=new V(19*Sin(clock*3.6f),-90*act);
                    a=centre+new V(-188,39+18*Sin(clock*5));
                    b=centre+new V(188,39-23*Sin(clock*8));
                    Hands(a,b,down,hold);
                    Box(centre.x-206,centre.y-115,412,228,Ink);
                    Box(centre.x-191,centre.y-100,382,198,Base);
                    Box(centre.x-180,centre.y-90,68,170,Mint);
                    Box(centre.x+112,centre.y-90,68,170,0xFF785A);
                    Box(centre.x-91,centre.y-72,182,144,0x171E2D);
                    for(int j=-2;j<=2;j++)
                    {
                        float h=15+28*(1+Sin(clock*3+j));
                        Box(centre.x+j*31-8,centre.y-h*.5f,16,h,0x7388A9);
                    }
                    Oval(centre+new V(-145,-43),18,18,Ink);
                    Oval(centre+new V(147,-44),18,18,Ink);
                    break;
            }
            Fist(V.Lerp(down+V.left*150,a,hold),-1);
            Fist(V.Lerp(down+V.right*150,b,hold),1);
            return true;
        }

        void Hands(V a,V b,V down,float hold)
        {
            Arm(false,left+new V(-115,206),V.Lerp(down+V.left*150,a,hold));
            Arm(true,right+new V(121,235),V.Lerp(down+V.right*150,b,hold));
        }

        void Maraca(V grip,int sign,float swing,int tint)
        {
            V top=grip+new V(sign*(55+49*swing),-192);
            Pill(grip,top,47,Ink);Pill(grip,top,31,0xD8994A);
            Oval(top,87,110,Ink);Oval(top,73,96,tint);
            Bar(top+V.left*70,top+V.right*70,31,White);
            Oval(top+new V(-23,-51),18,21,White);
        }

#if UNITY_EDITOR
        internal static void VerifyLife()
        {
            for(int id=0;id<4;id++)
            {
                int seen=0,last=-1;
                for(int window=0;window<128;window++)
                {
                    int prop=Choice(id,window,0);
                    if(prop<0 || prop>4 || prop==last || prop!=Choice(id,window,0))
                        throw new System.InvalidOperationException("Invalid daily prop");
                    last=prop;
                    seen|=1<<prop;
                }
                if (seen!=31 || Prop(id,10)!=id || Prop(id,15.99f)!=id)
                    throw new System.InvalidOperationException("Missing prop");
            }
            Debug.Log("LIFE PASS characters=4 slots=512 props=5");
        }
#endif
    }
}
