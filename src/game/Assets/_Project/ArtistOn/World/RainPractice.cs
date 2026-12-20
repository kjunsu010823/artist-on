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
        static readonly int SettleId = Shader.PropertyToID("_Settle");
        static readonly int StepsId = Shader.PropertyToID("_Steps");
        static readonly int ReadyId = Shader.PropertyToID("_Ready");
        static readonly int[] Routes = {Shader.PropertyToID("_Vocal"), Shader.PropertyToID("_Keys"),
                                        Shader.PropertyToID("_Drums"), Shader.PropertyToID("_Strings")};
        static readonly int ViewId = Shader.PropertyToID("_View");
        readonly Material paint;
        readonly Texture2D studio;
        Texture2D vacant,bandRoom,decor;
        static readonly int DecorId=Shader.PropertyToID("_VocalDecor");
        static readonly int HaramId = Shader.PropertyToID("_Haram");
        static readonly int VoiceId = Shader.PropertyToID("_Voice");
        static readonly int PoseId = Shader.PropertyToID("_HaramPose");
        bool ensembleLoaded;
        Vector4 seats, ready;
        readonly Vector4[] walkers = new Vector4[4];

        internal RainPractice()
        {
            var shader = Resources.Load<Shader>(Root + "RainRoom");
            studio = Resources.Load<Texture2D>(Root + "VocalRoom");
            var mic = Resources.Load<Texture2D>(Root + "Microphones");
            vacant = studio;
            var singer = Resources.Load<Texture2D>(Root + "Haram");
            if (!shader || !shader.isSupported || !studio || !singer || !mic) return;
            paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            paint.SetTexture(HaramId, singer);
            paint.SetTexture("_Microphones",mic);
        }

        // 合奏底图、空座、入座及分拍原画共享 1672×941 坐标。
        bool LoadEnsemble()
        {
            if (ensembleLoaded) return true;
            var steps = Resources.Load<Texture2D>(Root + "Steps");
            var band = Resources.Load<Texture2D>(Root + "Ensemble");
            var settle = Resources.Load<Texture2D>(Root + "Settle");
            var lift = Resources.Load<Texture2D>(Root + "Lift");
            var strike = Resources.Load<Texture2D>(Root + "Strike");
            bandRoom = Resources.Load<Texture2D>(Root+"Vacant");
            var finish = Resources.Load<Texture2D>(Root+"Finish");
            if (!steps || !band || !settle || !lift || !strike || !bandRoom || !finish) return false;
            paint.SetTexture("_Finish",finish);
            paint.SetTexture(StepsId, steps);
            paint.SetTexture(BandId, band);
            paint.SetTexture(SettleId, settle);
            paint.SetTexture("_Lift", lift);
            paint.SetTexture("_Strike", strike);
            ensembleLoaded = true;
            return true;
        }

        // 其它配器由可自由组合的三维舞台处理，不能用错误的乐手代替。
        internal static bool Supports(WorldPerformer[] people)
        {
            // 派工先变更，旧乐手仍需走完自己的退场路线。
            foreach (var actor in people)
                if (actor.OnStage && actor.Room==2 && !actor.AtMainPart) return false;
            return true;
        }

        // 脚底坐标以原画左上角为原点。后排绕行，前排先到琴凳前再坐下。
        static readonly Vector2[] End = {new(619,689),new(343,800),new(955,595),new(1256,800)};
        static readonly Vector2[] Door = {new(-165,657),new(-162,783),new(1830,715),new(1830,849)};
        const float AtSeat=.79f, HandsOn=.958f;
        static Vector4 Walk(int id,float progress,bool leaving)
        {
            float t=Mathf.Clamp01(progress/AtSeat);
            float u=t<.8f ? t/.9f : 1-((1-t)*(1-t)/.36f);
            var foot = Vector2.Lerp(Door[id],End[id],u);
            if(id==0)foot.y-=Mathf.Sin(u*Mathf.PI)*34;
            if(id==2)foot.y-=51*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1470,1240,foot.x));
            if(id==3)foot.y+=Mathf.Sin(u*Mathf.PI)*18;
            float distance = Mathf.Abs(End[id].x-foot.x);
            float stride = distance/(id==0?HaramAnimation.Stride:id==2?142:162);
            float step=Mathf.Sin(Mathf.PI*stride);
            foot.y-=(1-step*step)*5;
            float facing=(id<2 ? 1 : -1)*(leaving ? -1 : 1);
            float scale=Mathf.Lerp(.86f,1.075f,Mathf.InverseLerp(514,820,foot.y));
            float frame=id==0?HaramAnimation.Step(distance,leaving):Mathf.Abs(step)>.68f?0:1;
            if (id==0) scale*=1.036f;
            return new Vector4(foot.x,foot.y,scale*facing,frame);
        }

        internal bool Draw(RenderTexture target, WorldPerformer[] people, int level, float now,
                           float beat, float strength, bool playing, MemberCue cue, bool fullRoster=false)
        {
            if (!paint) return false;
            // fullRoster 只选择合奏场景，空房和独人排练也按实际派工分别显隐。
            if (fullRoster && !LoadEnsemble()) return false;
            bool solo=!fullRoster, leaving=false;
            float approach=0;
            seats = ready = Vector4.zero;
            Array.Clear(walkers,0,walkers.Length);
            foreach (var actor in people)
            {
                if (!actor.OnStage || actor.Room != 2) continue;
                int id=actor.ArtistId;
                if (id!=0 && solo)
                {
                    if (!LoadEnsemble()) return false;
                    solo=false;
                }
                float t=actor.VisitProgress(now);
                if (id==0)
                {
                    approach=Mathf.InverseLerp(AtSeat,1,t);
                    leaving=actor.Departing;
                }
                if(t<AtSeat)walkers[id]=Walk(id,t,actor.Departing);
                else if(t<HandsOn)ready[id]=1;
                else seats[id]=1;
            }
            // 合奏全员离场后仍显示原来的乐器，下一次独唱入场再切换布景。
            if (ensembleLoaded && solo && walkers[0].z==0 && seats.x+ready.x==0)
                solo=vacant!=bandRoom;
            for(int i=0;i<4;i++)paint.SetVector(Routes[i],walkers[i]);
            paint.SetVector(ReadyId, ready);
            paint.SetVector(SeatsId, seats);
            bool atStand=solo && seats.x+ready.x>0;
            Perform(now,beat,strength,playing,cue,approach,atStand,playing && !leaving);
            return DrawRoom(target,level,now,solo?1:0);
        }

        // 0 为合奏原画，1 为独唱原画预览。
        bool DrawRoom(RenderTexture target,int level,float now,int mode)
        {
            vacant=mode!=0 ? studio:bandRoom;
            if (mode!=0 && level>=2 && !decor)
            {
                decor=Resources.Load<Texture2D>(Root+"VocalDecor");
                if (!decor) return false;
                paint.SetTexture(DecorId,decor);
            }
            paint.SetVector(ViewId, new Vector4((float)target.width / target.height, now, level, mode));
            var previous = RenderTexture.active;
            try { Graphics.Blit(vacant, target, paint, 0); }
            finally { RenderTexture.active = previous; }
            return true;
        }

#if UNITY_EDITOR
        internal void CheckBandRoom()
        {
            if (!ensembleLoaded || vacant!=bandRoom || paint.GetVector(ViewId).w!=0 ||
                paint.GetTexture(BandId)?.name!="Ensemble" || paint.GetVector(SeatsId)!=seats)
                throw new InvalidOperationException("Ensemble room changed during staggered arrival");
        }

        internal void CheckVisit(int id, int state)
        {
            int shown=(walkers[id].z!=0?1:0)+(ready[id]>0?2:0)+(seats[id]>0?4:0);
            if (shown!=state) throw new InvalidOperationException($"Rain visit {id} expected {state} actual {shown}");
            Debug.Log($"WALK PASS id={id} state={shown} foot={walkers[id]}");
        }

        internal void Verify(Agency agency)
        {
            if (!paint || !vacant || vacant.width!=1672 || vacant.height!=(vacant==studio?944:941) ||
                !paint.GetTexture(HaramId) || (ensembleLoaded &&
                (paint.GetTexture(BandId).width!=bandRoom.width || paint.GetTexture(BandId).height!=bandRoom.height)))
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
