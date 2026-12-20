using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static long RoundRate(double rate)=>(long)Math.Round(rate,MidpointRounding.AwayFromZero);
        static string SignedRate(double rate)
        {
            long amount=RoundRate(rate);
            return (amount>0?"+":amount<0?"−":"")+Cash(Math.Abs(amount))+"원";
        }
        static Color RateColor(double rate)=>RoundRate(rate)>0?Mint:RoundRate(rate)<0?Theme.Coral:Theme.Muted;
    }
}
