using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 기존 체력, 방, 파트너 반응만 참조한다. 각 캐릭터는 같은 동작 곡선으로 머리와 양쪽 어깨를 움직인다.
    internal static class CharacterActing
    {
        static float Arc(float phase, float start, float crest, float end) =>
            SmoothStep(0,1,InverseLerp(start,crest,phase)) * SmoothStep(0,1,InverseLerp(end,crest,phase));

        internal static void Sample(int id, int energy, bool rest, bool music, float clock, float reaction,
            ref float sway, ref float lift, ref float roll, ref float smile, ref float blink)
        {
            float fatigue = SmoothStep(0,1,InverseLerp(52,8,energy));
            float ease = rest ? .44f : music ? 1f : .72f;
            float phase = Repeat(clock,8);
            float slow = Sin(PI*phase*.25f);
            float accent = Arc(phase,.3f,1.65f,3.65f)+Arc(phase,4.35f,5.65f,7.65f);
            float twist, up, tilt, eyes;
            switch (id)
            {
                case 0: // 하람
                    twist=37*slow;
                    up=35*accent;
                    tilt=.115f*slow;
                    eyes=Arc(phase,5.4f,6.3f,7.4f);
                    break;
                case 1: // 세이지
                    float skip=Arc(phase,.5f,1,1.85f)+Arc(phase,1.85f,2.4f,3.25f)
                              +Arc(phase,4.5f,5,5.85f)+Arc(phase,5.85f,6.4f,7.25f);
                    twist=53*Sin(PI*phase*.5f);
                    up=61*skip-10;
                    tilt=-.13f*Sin(PI*phase*.5f);
                    eyes=Arc(phase,2.1f,2.38f,2.72f);
                    break;
                case 2: // 플럼
                    float strike=PerformancePhrase.Hit(phase-.14f,2);
                    twist=-24*slow;
                    up=13*accent-54*strike;
                    tilt=.145f*strike-.044f*slow;
                    eyes=Arc(phase,3.6f,4.15f,4.7f);
                    break;
                default: // 네이비
                    twist=-48*slow;
                    up=14*slow-14*accent;
                    tilt=.122f*Cos(PI*phase*.25f);
                    eyes=Arc(phase,2.1f,3.5f,5);
                    break;
            }
            float pep = (1-.7f*fatigue)*ease;
            float settle = rest ? .68f : fatigue;
            float pulse = .5f+.5f*Cos((clock+id*.63f)*PI*.25f);
            sway = sway*(1-.38f*fatigue)+twist*pep;
            lift = lift*(1-.54f*fatigue)+up*pep-settle*(36+39*pulse)+reaction*19;
            roll = Clamp(roll*(1-.45f*fatigue)+tilt*pep+settle*.085f*(id%2==0?1:-1),-.26f,.26f);
            smile = Clamp01(Max(smile*(1-.77f*fatigue),Joy(id,accent)*pep)+reaction*.34f);
            blink = Max(blink,Max(eyes*ease,SmoothStep(0,1,InverseLerp(.47f,.94f,pulse))*settle));
        }

        static float Joy(int id,float accent) => id switch {
            0=>.32f+.54f*accent, 1=>.58f+.36f*accent, 2=>.14f+.33f*accent, _=>.08f+.39f*accent
        };

#if UNITY_EDITOR
        internal static void Verify()
        {
            float[] travel=new float[4];
            for(int id=0;id<4;id++)
            {
                float fresh=0,tired=0;
                for(int t=0;t<192;t++)
                for(int state=0;state<4;state++)
                {
                    float x=0,y=0,tilt=0,smile=0,blink=0;
                    Sample(id,state==1?12:120,state==2,state!=2,t/24f,state==3?1:0,
                           ref x,ref y,ref tilt,ref smile,ref blink);
                    if (!(Abs(x)<70 && Abs(y)<125 && Abs(tilt)<=.26f && blink>=0 && blink<=1 &&
                          smile>=0 && smile<=1) || state==3 && smile<.33f)
                        throw new System.InvalidOperationException("Gesture range " + id);
                    if (state==0) { fresh+=y; travel[id]+=Abs(x); }
                    if (state==1) tired+=y;
                }
                if (tired >= fresh-192*15) throw new System.InvalidOperationException("No fatigue response");
                for (int prior=0;prior<id;prior++)
                    if (Abs(travel[prior]-travel[id])<100) throw new System.InvalidOperationException("Duplicate gesture");
            }
            Debug.Log("CHARACTER PASS artists=4 states=4 samples=3072");
        }
#endif
    }
}
