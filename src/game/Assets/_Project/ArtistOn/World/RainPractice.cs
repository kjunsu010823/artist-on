using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 각 연주석은 동일한 카메라로 그린 빈 좌석과 연주 레이어를 사용한다. 인물은 게임의 업무 배정으로 정해진다.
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
        internal PaintedRoomFrame Frame { get; private set; }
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

        // 합주 배경, 빈자리, 착석, 박자별 원화는 1672×941 좌표를 공유한다.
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

        // 다른 악기 편성은 자유롭게 구성할 수 있는 3D 무대에서 처리한다. 맞지 않는 연주자로 대체하지 않는다.
        internal static bool Supports(WorldPerformer[] people)
        {
            // 업무 배정이 먼저 바뀌며 기존 연주자는 자신의 퇴장 경로를 끝까지 걸어야 한다.
            foreach (var actor in people)
                if (actor.OnStage && actor.Room==2 && !actor.AtMainPart) return false;
            return true;
        }

        // 발바닥 좌표는 원화의 왼쪽 위가 원점이다. 뒷줄은 돌아가고 앞줄은 피아노 의자 앞에 도착한 후 앉는다.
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
            // fullRoster는 합주 배경 선택에만 사용한다. 빈방과 솔로 연습도 실제 업무 배정에 따라 별도로 표시하거나 숨긴다.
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
            // 합주 멤버가 모두 떠난 뒤에도 기존 악기를 표시하며 다음 솔로 멤버가 입장할 때 배경을 전환한다.
            if (ensembleLoaded && solo && walkers[0].z==0 && seats.x+ready.x==0)
                solo=vacant!=bandRoom;
            for(int i=0;i<4;i++)paint.SetVector(Routes[i],walkers[i]);
            paint.SetVector(ReadyId, ready);
            paint.SetVector(SeatsId, seats);
            bool atStand=solo && seats.x+ready.x>0;
            Perform(now,beat,strength,playing,cue,approach,atStand,playing && !leaving);
            return DrawRoom(target,level,now,solo?1:0);
        }

        // 0은 합주 원화, 1은 솔로 원화 미리보기다.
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
            Frame=new PaintedRoomFrame(target,mode==0?696:804,mode==0);
            Frame.Apply(paint);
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
