using System;

namespace MusicTycoon.ArtistOn
{
    // 실제 지급액과 상한 적용 후 EXP만 담는다. 저장하거나 잔액에 다시 더하지 않는다.
    internal sealed class TickGains
    {
        internal readonly long[] work=new long[4];
        internal readonly double[] xp=new double[4];
        internal void Clear()
        {
            Array.Clear(work,0,work.Length);
            Array.Clear(xp,0,xp.Length);
        }
    }
}
