using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 每个乐位使用同一台相机绘制的空座和演奏图层。人物由游戏派工决定。
    internal sealed partial class RainPractice : IDisposable
    {
        const string Root = AgencyWorld.Art + "RainPractice/";
        static readonly int BandId = Shader.PropertyToID("_Band");
        static readonly int SeatsId = Shader.PropertyToID("_Seats");
        static readonly int ViewId = Shader.PropertyToID("_View");
        readonly Material paint;
        readonly Texture2D vacant;
        Vector4 seats;

        internal RainPractice()
        {
            var shader = Resources.Load<Shader>(Root + "RainRoom");
            vacant = Resources.Load<Texture2D>(Root + "Vacant");
            var band = Resources.Load<Texture2D>(Root + "Ensemble");
            if (!shader || !shader.isSupported || !vacant || !band) return;
            paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            paint.SetTexture(BandId, band);
        }

        // 其它配器由可自由组合的三维舞台处理，不能用错误的乐手代替。
        internal static bool Supports(Agency agency)
        {
            foreach (var p in agency.artists)
                if (p.Room == 2 && p.session != p.Main) return false;
            return true;
        }

        internal bool Draw(RenderTexture target, WorldPerformer[] people, int level, float now)
        {
            if (!paint) return false;
            seats = Vector4.zero;
            foreach (var actor in people)
            {
                if (!actor.OnStage || actor.Room != 2) continue;
                seats[actor.ArtistId] = 1;
            }
            paint.SetVector(SeatsId, seats);
            paint.SetVector(ViewId, new Vector4((float)target.width / target.height, now, level, 0));
            var previous = RenderTexture.active;
            try { Graphics.Blit(vacant, target, paint, 0); }
            finally { RenderTexture.active = previous; }
            return true;
        }

#if UNITY_EDITOR
        internal void Verify(Agency agency)
        {
            if (!paint || !vacant || vacant.width!=1672 || vacant.height!=941 ||
                paint.GetTexture(BandId).width!=vacant.width || paint.GetTexture(BandId).height!=vacant.height)
                throw new InvalidOperationException("Rain practice art registration");
            for (int i=0; i<4; i++)
            {
                Artist artist = agency.Find(i);
                if ((seats[i] > .5f) != (artist != null && artist.Room==2))
                    throw new InvalidOperationException("Rain practice occupant " + i);
            }
            Debug.Log($"RAIN PASS level={agency.rooms[2]} seats={seats} plate={vacant.width}x{vacant.height}");
        }
#endif

        public void Dispose()
        {
            if (!paint) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(paint);
            else UnityEngine.Object.DestroyImmediate(paint);
        }
    }
}
