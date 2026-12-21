using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 연출만 담당한다. 녹음 명단과 수익은 시뮬레이션 계층에서 관리하며 카메라 전환이나 UI 갱신으로 현재 악구 순서를 바꾸지 않는다.
    internal sealed class RecordingTakes
    {
        internal const float Length=8f;
        const float FadeBeats=.40f, SilentTempo=80f/60f;
        readonly SessionGear[] instruments=new SessionGear[4];
        float lastTime=-1,previousBeat;
        bool haveAudio,fadeIn;
        internal float Beat {get; private set;}
        internal int Active {get; private set;}=-1;
        internal int Roster {get; private set;}
#if UNITY_EDITOR
        internal SessionGear CheckInstruments()
        {
            for(int i=0;i<instruments.Length;i++)
                if((instruments[i]?.VisibleInBooth==true)!=(Active==i))
                    throw new System.InvalidOperationException("Unexpected live instrument "+i);
            return Active<0?null:instruments[Active];
        }
#endif
        internal float Light
        {
            get
            {
                if(Active<0)return 0;
                float edge=(Roster&(Roster-1))==0 ? Length : Length-Beat;
                if(fadeIn)edge=Mathf.Min(edge,Beat);
                return Mathf.SmoothStep(0,1,edge/FadeBeats);
            }
        }

        internal SessionGear Equip(Transform stage,Artist artist,Vector3 seat,int level)
        {
            // 녹음 연출에는 멤버의 주 악기를 표시하고 훈련 또는 정산에서 사용하는 session은 바꾸지 않는다.
            var gear=instruments[artist.id]??=new SessionGear(stage){Recording=true};
            gear.Place(artist.Main,seat,level);
            return gear;
        }

        int Next(int current)
        {
            for(int n=1;n<=4;n++)
            {
                int id=(current+n)&3;
                if((Roster&(1<<id))!=0)return id;
            }
            return -1;
        }

        internal void SetRoster(int mask)
        {
            if(Roster==mask)return;
            Roster=mask;
            if(Active>=0 && (mask&(1<<Active))!=0)return;
            Active=Next(Active);
            Beat=0;
            fadeIn=haveAudio=false;
            lastTime=-1;
        }

        // 멤버가 교대하거나 좌석을 갱신한 뒤에만 표시 상태를 바꾼다. 사용하지 않는 악기와 캐릭터는 샘플링하거나 메시를 반복 생성하지 않는다.
        internal void Show(WorldPerformer[] people)
        {
            foreach(var p in people)p.SelectTake(Active);
            for(int i=0;i<instruments.Length;i++) instruments[i]?.ShowTake(i==Active);
        }

        internal void Direct(WorldPerformer[] people,float now,float? audio)
        {
            if(Active<0)return;
            if(lastTime>=0 && now>lastTime)
            {
                float dt=now-lastTime;
                float delta=dt*SilentTempo;
                if(haveAudio && audio.HasValue)
                {
                    float advance=audio.Value-previousBeat;
                    // 곡 반복, 곡 전환, 진행바 드래그 시에도 대기열의 멤버를 건너뛰면 안 된다.
                    if(advance>=0 && advance<=dt*2.5f+.16f)delta=advance;
                }
                Beat+=delta;
                if(Beat>=Length)
                {
                    int turns=Mathf.FloorToInt(Beat/Length);
                    Beat=Mathf.Repeat(Beat,Length);
                    int count=0;
                    for(int m=Roster;m!=0;m&=m-1)count++;
                    fadeIn=count>1;
                    for(int n=turns%count;n>0;n--)Active=Next(Active);
                    Show(people);
                }
            }
            lastTime=now;
            previousBeat=audio??0;
            haveAudio=audio.HasValue;
        }

        internal void Dispose()
        {
            foreach(var item in instruments)item?.Dispose();
        }
    }

    internal sealed partial class SessionGear
    {
#if UNITY_EDITOR
        internal bool VisibleInBooth=>root!=null && root.gameObject.activeSelf;
#endif
        internal void ShowTake(bool visible)
        {
            if(root!=null && root.gameObject.activeSelf!=visible)root.gameObject.SetActive(visible);
        }
    }

    public sealed partial class AgencyWorld
    {
        internal const int RecordingLayer=28;
        readonly RecordingTakes recording=new();
#if UNITY_EDITOR
        int CheckRecording()
        {
            recording.CheckInstruments();
            int mask=0,shown=0,sample=0;
            foreach(var artist in agency.artists)
                if(artist!=null && artist.Room==3)mask|=1<<artist.id;
            foreach(var actor in people)
            {
                if(!actor.OnStage || actor.Room!=3)continue;
                if(shown!=0 || actor.ArtistId!=recording.Active || !actor.AtMainPart)
                    throw new System.InvalidOperationException("Wrong recording artist");
                shown|=1<<actor.ArtistId;
                actor.CheckPortrait();
                sample=actor.RehearsalSample();
            }
            if(mask!=recording.Roster || (mask==0?shown!=0:(mask&shown)==0))
                throw new System.InvalidOperationException($"Booth roster {mask}, displayed {shown}");
            return sample;
        }
#endif
        bool DrawTake(float now,float strength) =>
            facility.DrawTake(surface,agency.rooms[3],now,recording,strength);
    }
}
