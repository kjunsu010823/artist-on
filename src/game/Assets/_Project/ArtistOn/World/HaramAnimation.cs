using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 单人图集的播放数据，不持有房间、乐器或其他演员。零表示没有行走层。
    internal static class HaramAnimation
    {
        internal const float Stride=184;
        internal static int Step(float distance, bool leaving)
        {
            // 根据走过的距离交替接触帧和经过帧，最后一步停在双臂放下的位置。
            int phase=RoundToInt(2*distance/Stride);
            return 1+((1+(leaving?phase:-phase))&3);
        }

        // 独唱始终使用原画中手放在胸前的完整姿势。四拍内先吸气，再唱出两个短音和长音。
        // 按原画像素分档。眼睑和嘴角始终和头部在同一张画上，不独立滑动。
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
            // 换气时向后收，长音向前最多两像素，给麦克风网罩和支架的边缘留出空隙。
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

        internal static Vector4 Sample(float beat,float strength,bool playing,float approach,
                                       bool atMic,float eyes,float lip,float step)
        {
            if (step>0) return new Vector4(0,0,2,step);
            if (!playing || approach<=0) return new Vector4(0,0,2,0);
            // 八拍内把手从胸前抬到耳机，尾音时放下。进入乐位时先收步再抬手。
            float phrase=Repeat(beat,8);
            float rise=InverseLerp(3.72f,4.54f,phrase);
            float release=InverseLerp(7.75f,6.73f,phrase);
            float accent=Min(rise,release)*InverseLerp(.25f,.58f,strength);
            float arm=Min(3+2*accent,5*InverseLerp(.18f,1,approach));
            return new Vector4(RoundToInt(arm),atMic?eyes:0,atMic?lip:2,0);
        }
    }
}
