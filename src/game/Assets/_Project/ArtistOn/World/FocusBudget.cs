using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 오래 조작하지 않았을 때 렌더링 작업량을 제한한다. 음악과 경영 타이머는 기존 시계를 사용한다.
    internal static class FocusBudget
    {
        const float Gentle=60f, Deep=180f;
        internal static int Rate(bool stage,float elapsed) =>
            !stage ? 12 : elapsed< Gentle ? 30 : elapsed<Deep ? 20 : 15;
        internal static float RenderDelay(bool focused,bool stagePlaying,bool activeInstrument) =>
            !focused ? 0 : activeInstrument ? .032f : stagePlaying ? 0 : .125f;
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
            if(RenderDelay(false,false,false)!=0 || RenderDelay(false,true,true)!=0 ||
               RenderDelay(true,false,false)!=.125f || RenderDelay(true,true,false)!=0 ||
               RenderDelay(true,true,true)!=.032f)
                throw new System.InvalidOperationException("Render throttling must be limited to focus mode");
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
