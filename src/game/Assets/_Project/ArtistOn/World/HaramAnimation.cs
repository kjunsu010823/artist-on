using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 솔로 아틀라스 재생 데이터다. 방, 악기, 다른 연기자를 소유하지 않는다. 0은 걷기 레이어가 없음을 뜻한다.
    internal static class HaramAnimation
    {
        internal const float Stride=184;
        internal static int Step(float distance, bool leaving)
        {
            // 걸어온 거리에 따라 접지 프레임과 통과 프레임을 번갈아 사용한다. 마지막 걸음은 두 팔을 내린 위치에서 멈춘다.
            int phase=RoundToInt(2*distance/Stride);
            return 1+((1+(leaving?phase:-phase))&3);
        }

        // 솔로 보컬은 항상 원화에서 손을 가슴 앞에 둔 완전한 자세를 사용한다. 네 박 안에서 먼저 숨을 들이쉬고 짧은 음 두 개와 긴 음을 부른다.
        // 원화 픽셀을 기준으로 구간을 나눈다. 눈꺼풀과 입꼬리는 항상 머리와 동일한 그림에 있어 독립적으로 미끄러지지 않는다.
        internal static Vector4 Sing(float beat,float strength,float approach,bool singing,float blink,out Vector4 voice)
        {
            voice=Vector4.zero;
            if (!singing) return new Vector4(3,0,2,0);
            float bar=Repeat(beat,4);
            float entry=SmoothStep(0,1,InverseLerp(.04f,.95f,approach));
            float breath=SmoothStep(0,1,InverseLerp(3.25f,3.85f,bar))+
                         1-SmoothStep(0,1,InverseLerp(0,.64f,bar));
            float sustain=SmoothStep(0,1,InverseLerp(1.35f,2.16f,bar))*
                         (1-SmoothStep(0,1,InverseLerp(2.7f,3.67f,bar)));
            float emphasis=Lerp(.76f,1,Clamp01(strength));
            // 숨을 쉴 때 뒤로 물러나고 긴 음에서는 최대 두 픽셀 앞으로 이동한다. 마이크 그릴과 스탠드 가장자리에 여유를 둔다.
            float lean=(-1+2.6f*sustain-3*breath+1.35f*Sin((bar-.22f)*PI))*emphasis;
            float lift=-3*breath-2*sustain+1.1f*Sin((bar+.05f)*2*PI);
            float rise=Round(entry*lift);
            voice=new Vector4(1,Min(rise<=-3 ? 0 : 2,Round(entry*lean)),rise,0);
            float syllable=Repeat(beat+.08f,.75f);
            float lip=entry<.65f || bar>3.48f || bar<.09f ? 2 :
                      bar>1.95f && bar<3.1f ? (bar<2.61f ? 1 : 0) :
                      syllable<.13f ? 2 : syllable>.5f ? 1 : 0;
            if (bar>2.06f && bar<2.88f) blink=2;
            return new Vector4(3,blink,lip,0);
        }
    }
}
