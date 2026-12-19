using System;
using MusicTycoon.Features.Playback;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        static readonly int[] Starts={0,83,43,3,158,216,3};
        internal const float ShowLength=4f;
        readonly AudioSource[] duetSources=new AudioSource[2];
        int liveTrack;
        double downbeat;
        float showTime;
        internal static string TitleOf(int id)=>Titles[id];
        static string RoleKey(int track,int part)=>"stems/"+Key(track)+"/"+Stem[part]+"_2";
        internal float ShowPosition => (float)(AudioSettings.dspTime-downbeat);

        internal bool StartSong(Encore ticket)
        {
            var left=Resources.Load<AudioClip>("Audio/"+RoleKey(ticket.track,ticket.partA));
            var right=Resources.Load<AudioClip>("Audio/"+RoleKey(ticket.track,ticket.partB));
            if(left==null || right==null)return false;
            if((left.loadState!=AudioDataLoadState.Loaded && !left.LoadAudioData()) ||
               (right.loadState!=AudioDataLoadState.Loaded && !right.LoadAudioData()))return false;
            liveTrack=ticket.track;
            showTime=0;
            source.Pause();
            // Like a manual preview, a concert keeps the library pause flag intact.
            for(int i=0;i<2;i++)
            {
                if(duetSources[i]==null)duetSources[i]=gameObject.AddComponent<AudioSource>();
                var voice=duetSources[i];
                voice.playOnAwake=false;
                voice.clip=i==0?left:right;
                voice.volume=0;
                voice.timeSamples=Starts[liveTrack]*voice.clip.frequency;
            }
            downbeat=AudioSettings.dspTime+.1;
            if(!Application.isPlaying)return true;
            foreach(var voice in duetSources)
            {
                voice.PlayScheduled(downbeat);
                voice.SetScheduledEndTime(downbeat+ShowLength);
            }
            return true;
        }

        internal float SampleShow(float seconds)
        {
            showTime=Mathf.Clamp(seconds,0,ShowLength);
            float gain=.48f*AudioPrefs.Bgm*Mathf.Clamp01(Mathf.Min(showTime,ShowLength-showTime)/.08f);
            foreach(var channel in duetSources)if(channel!=null)channel.volume=gain;
            return (float)((Starts[liveTrack]+showTime-Beat[liveTrack]*.001)*Bpm[liveTrack]/60);
        }

        internal void EndSong()
        {
            if(liveTrack==0)return;
            foreach(var channel in duetSources)if(channel!=null){channel.Stop();channel.clip=null;}
            liveTrack=0;
            Resume();
        }

#if UNITY_EDITOR
        internal bool CheckShowChannels(Encore ticket) =>
            liveTrack==ticket.track && duetSources[0]!=null && duetSources[1]!=null &&
            duetSources[0].clip==Resources.Load<AudioClip>("Audio/"+RoleKey(ticket.track,ticket.partA)) &&
            duetSources[1].clip==Resources.Load<AudioClip>("Audio/"+RoleKey(ticket.track,ticket.partB));

        internal static void CheckParts()
        {
            for(int id=1;id<Starts.Length;id++)
            foreach(int part in Parts[id<4?0:1])
            {
                var clip=Resources.Load<AudioClip>("Audio/"+RoleKey(id,part));
                if(clip==null || clip.length<Starts[id]+ShowLength)throw new InvalidOperationException("Invalid performance excerpt");
            }
            Debug.Log("LIVE AUDIO PASS tracks=6 parts=24 seconds=4");
        }
        internal static string ShowCsv(Encore ticket) =>
            "track,left,right,offset\n"+ticket.track+","+RoleKey(ticket.track,ticket.partA)+","+
                RoleKey(ticket.track,ticket.partB)+","+Starts[ticket.track]+"\n";
#endif
    }
}
