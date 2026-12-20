using System;
using MusicTycoon.Features.Playback;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        static readonly int[] Starts={0,83,43,3,158,216,3};
        internal const float ShowLength=4f;
        readonly AudioSource[] liveSources=new AudioSource[4];
        readonly AudioClip[] liveClips=new AudioClip[4];
        int liveChannels;
        int liveTrack;
        double downbeat;
        float showTime;
        internal static string TitleOf(int id)=>Titles[id];
        static string RoleKey(int track,int part)=>"stems/"+Key(track)+"/"+Stem[part]+"_2";
        internal float ShowPosition => (float)(AudioSettings.dspTime-downbeat);

        internal bool StartSong(Encore ticket)
        {
            for(int i=0;i<ticket.Count;i++)
            {
                var clip=Resources.Load<AudioClip>("Audio/"+RoleKey(ticket.track,ticket.PartAt(i)));
                if(clip==null || (clip.loadState!=AudioDataLoadState.Loaded && !clip.LoadAudioData()))return false;
                liveClips[i]=clip;
            }
            liveChannels=ticket.Count;
            liveTrack=ticket.track;
            showTime=0;
            source.Pause();
            // Like a manual preview, a concert keeps the library pause flag intact.
            for(int i=0;i<liveChannels;i++)
            {
                if(liveSources[i]==null)liveSources[i]=gameObject.AddComponent<AudioSource>();
                var voice=liveSources[i];
                voice.playOnAwake=false;
                voice.clip=liveClips[i];
                voice.volume=0;
                voice.timeSamples=Starts[liveTrack]*voice.clip.frequency;
            }
            downbeat=AudioSettings.dspTime+.1;
            if(!Application.isPlaying)return true;
            for(int i=0;i<liveChannels;i++)
            {
                var voice=liveSources[i];
                voice.PlayScheduled(downbeat);
                voice.SetScheduledEndTime(downbeat+ShowLength);
            }
            return true;
        }

        internal float SampleShow(float seconds)
        {
            showTime=Mathf.Clamp(seconds,0,ShowLength);
            float gain=(.96f/liveChannels)*AudioPrefs.Bgm*Mathf.Clamp01(Mathf.Min(showTime,ShowLength-showTime)/.08f);
            for(int i=0;i<liveChannels;i++)liveSources[i].volume=gain;
            return (float)((Starts[liveTrack]+showTime-Beat[liveTrack]*.001)*Bpm[liveTrack]/60);
        }

        internal void EndSong()
        {
            if(liveTrack==0)return;
            foreach(var channel in liveSources)if(channel!=null){channel.Stop();channel.clip=null;}
            Array.Clear(liveClips,0,liveClips.Length);
            liveChannels=0;
            liveTrack=0;
            Resume();
        }

#if UNITY_EDITOR
        internal bool CheckShowChannels(Encore ticket)
        {
            if(liveTrack!=ticket.track || liveChannels!=ticket.Count)return false;
            for(int i=0;i<ticket.Count;i++)
                if(liveSources[i]==null || liveSources[i].clip!=Resources.Load<AudioClip>("Audio/"+RoleKey(ticket.track,ticket.PartAt(i))))return false;
            return true;
        }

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
