using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 限制长时间无人操作时的渲染工作量，音乐和经营计时仍使用原来的时钟。
    internal static class FocusBudget
    {
        const float Gentle=60f, Deep=180f;
        internal static int Rate(bool stage,float elapsed) =>
            !stage ? 12 : elapsed< Gentle ? 30 : elapsed<Deep ? 20 : 15;
        internal static float Age(float normal)
        {
#if ARTIST_ON_STAGE
            if (StageProbe.Soak) return StageSoak.ForceFull ? 0 : StageSoak.SecondsInPhase;
            if (StageProbe.BudgetTest) return StageProbe.Legacy ? 0 : Deep+5;
#endif
            return normal;
        }

        internal static Vector2Int Size(Vector2Int original,bool deep) => !deep ? original :
            new Vector2Int(Mathf.Max(2,original.x*5/6),Mathf.Max(2,original.y*5/6));

#if UNITY_EDITOR
        internal static void Verify()
        {
            if (Rate(true,0)!=30 || Rate(true,59.99f)!=30 || Rate(true,60)!=20 ||
                Rate(true,179.99f)!=20 || Rate(true,180)!=15 || Rate(false,1)!=12)
                throw new System.InvalidOperationException("Idle tier boundaries");
            int work=0;
            for (int second=0;second<3600;second++)work+=Rate(true,second);
            var full = new Vector2Int(1440,720);
            if (work!=55500 || Size(full,true)!=new Vector2Int(1200,600) || Size(full,false)!=full ||
                Rate(true,3600)!=15 || Rate(true,0)!=30)
                throw new System.InvalidOperationException("Idle reset");
            Debug.Log("BUDGET PASS seconds=3600 plannedFrames=55500 full=108000 restore=30");
        }
#endif
    }
}
