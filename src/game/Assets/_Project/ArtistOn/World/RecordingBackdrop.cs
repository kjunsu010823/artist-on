using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainFacility
    {
        static Vector4 VocalPose(float now,float beat,float strength)
        {
            var phrasing=new RehearsalPose(new PerformancePhrase(beat,0,strength));
            float blink=1-SmoothStep(0,1,InverseLerp(.035f,.126f,Abs(Repeat(now+.46f,3.74f)-1.87f)));
            float lift=Sin(beat*PI*.25f-.63f)+.52f*phrasing.Breath;
            float dip=Sin(beat*PI+.48f)*(.6f+.4f*strength)+.55f*lift+.5f*phrasing.Dip;
            return new Vector4(phrasing.Vowel,Max(blink,phrasing.Belt),lift,dip);
        }

        static readonly int Engineer=Shader.PropertyToID("_Engineer");
        static readonly int Vocal=Shader.PropertyToID("_Vocal");
        static readonly int Bow=Shader.PropertyToID("_StudioBow");
        static readonly int StudioPlayers=Shader.PropertyToID("_StudioPlayers");
        static readonly int StudioViolin=Shader.PropertyToID("_StudioViolin");
        static readonly int TakeAmount=Shader.PropertyToID("_TakeAmount");
        Texture2D booth,players,violin;
        int boothLevel,boothPass;

        // 두 카메라 구도는 8박의 동일 페이더 궤적을 사용한다. 밀기, 멈춤, 미세 조정, 중앙 복귀 순이며 모니터링 시 머리는 박자보다 약간 늦게 움직인다.
        internal static Vector4 EngineerPose(float now,float beat,float strength,bool playing)
        {
            float clock=playing?beat:now*1.23f;
            float bar=Repeat(clock,8);
            float Slide(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,bar));
            float fader=-7.5f*Slide(.32f,1.34f)+3.25f*Slide(1.8f,2.32f)
                       +9.5f*Slide(3.15f,4.21f)-2.75f*Slide(4.62f,5.21f)-2.5f*Slide(6.1f,7.26f);
            float nod=Sin((clock-.16f)*PI)*(.63f+.37f*strength);
            float lean=Sin(bar*PI*.25f)+.21f*nod;
            return new Vector4(fader,nod,lean,bar*.125f);
        }

        // 악구와 교대 순서를 공유한다. 클로즈업은 콘솔실 원화와 개별 연주자 그림을 사용한다.
        internal bool DrawTake(RenderTexture target,int level,float now,RecordingTakes takes,float strength)
        {
            if(room!=3 && !Open(3))return false;
            last=now;
            Walking=false;
            int artistId=takes.Active;
            bool occupied=artistId>=0;
            float beat=takes.Beat;
            cast=Vector4.zero;
            if(occupied)cast[artistId]=1;
            level=Clamp(level,1,3);
            if(boothLevel!=level || booth==null)
            {
                boothPass=material.FindPass("VocalBooth");
                if(boothPass<0)return false;
                booth=Resources.Load<Texture2D>(Root+"Recording/Booth"+level);
                if(booth==null)return false;
                boothLevel=level;
            }
            // 교대하기 전에 이번 차례에 필요한 원화를 미리 로드하여 교체 순간에 로딩하지 않도록 한다.
            if((takes.Roster&6)!=0 && !players)
            {
                players=Resources.Load<Texture2D>(Root+"Recording/Players");
                if(!players)return false;
                material.SetTexture(StudioPlayers,players);
            }
            if((takes.Roster&8)!=0 && !violin)
            {
                violin=Resources.Load<Texture2D>(Root+"Recording/NavyViolin");
                if(!violin)return false;
                material.SetTexture(StudioViolin,violin);
            }
            var pose=EngineerPose(now,beat,strength,true);
            if(artistId==0)material.SetVector(Vocal,VocalPose(now,beat,strength));
            if(artistId==3)
            {
                var bow=new RehearsalPose(new PerformancePhrase(beat,artistId,strength));
                material.SetVector(Bow,new Vector4(bow.Draw,bow.Note,bow.Sway,bow.Bob));
            }
            if(!occupied)
            {
                pose*=.15f;
                pose.w=0;
            }
            float pitch=Max(1672f/target.width,941f/target.height);
            material.SetVector(View,new Vector4((float)target.width/target.height,now,level,pitch));
            Frame=new PaintedRoomFrame(target,941);
            Frame.Apply(material);
            material.SetVector(Engineer,pose);
            material.SetFloat(TakeAmount,takes.Light);
            material.SetVector(Clock,new Vector4(beat,strength,occupied?1:0,artistId));
            var previous=RenderTexture.active;
            try { Graphics.Blit(booth,target,material,boothPass); }
            finally { RenderTexture.active=previous; }
            return true;
        }
#if UNITY_EDITOR || (ARTIST_ON_STAGE && UNITY_ANDROID)
        internal void CheckTake(RecordingTakes takes,int level,int roster)
        {
            // 멤버 목록이 정산을 결정하며 화면은 현재 연주자 한 명만 표시한다. 녹음 채널의 View.w는 픽셀 간격이고 Clock.w가 멤버 번호다.
            int id=takes.Active;
            if(room!=3 || !material || !material.shader.isSupported || !booth || boothLevel!=level ||
               material.GetVector(View).z!=level || Walking || takes.Roster!=roster ||
               (roster==0 ? id!=-1 : id<0 || id>=4 || (roster&(1<<id))==0))
                throw new System.InvalidOperationException($"Recording booth {boothLevel}/{level}, roster={takes.Roster}/{roster}, take={id}");
            for(int i=0;i<4;i++)
                if(cast[i]!=(i==id?1:0))
                    throw new System.InvalidOperationException($"Incorrect recording cast {cast} for {id}");
            var clock=material.GetVector(Clock);
            if(clock.w!=id || clock.x!=takes.Beat || (clock.z>0)!=(id>=0) ||
               material.GetFloat(TakeAmount)!=takes.Light ||
               (id==0 && material.GetVector(Vocal)!=VocalPose(last,clock.x,clock.y)) ||
               ((id==1 || id==2) && (!players || material.GetTexture(StudioPlayers)!=players)) ||
               (id==3 && (!violin || material.GetTexture(StudioViolin)!=violin ||
                          material.GetVector(Bow).x!=new RehearsalPose(new PerformancePhrase(clock.x,id,clock.y)).Draw)))
                throw new System.InvalidOperationException($"Recording art mismatch {clock} for {id}");
        }
#endif
    }
}
