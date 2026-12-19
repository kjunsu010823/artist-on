#if ARTIST_ON_STAGE && UNITY_ANDROID
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainPractice
    {
        internal Vector4 GripProbe => paint.GetVector("_Grip");
        internal Vector4 SoloPoseProbe => paint.GetVector("_HaramPose");
    }
}
#endif
