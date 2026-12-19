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
