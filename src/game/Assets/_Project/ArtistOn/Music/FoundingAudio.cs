using System;
using System.Collections;
using MusicTycoon.Features.Playback;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        // Reuse the concert excerpt and beat clock so the four stems start at the same sample.
        readonly AudioSource[] foundingVoices=new AudioSource[4];
        Coroutine foundingPlayback;

        internal void FoundingDemo(int mask)
        {
            if(!Application.isPlaying || m==null || m.paused || mask==0 || source==null)return;
            StopFoundingDemo();
            const int track=1;
            for(int part=0;part<4;part++)
            {
                if((mask&(1<<part))==0)continue;
                var clip=Resources.Load<AudioClip>("Audio/"+RoleKey(track,part));
                if(clip==null || clip.length<Starts[track]+ShowLength ||
                   (clip.loadState!=AudioDataLoadState.Loaded && !clip.LoadAudioData()))
                {
                    StopFoundingDemo();
                    return;
                }
                if(foundingVoices[part]==null)foundingVoices[part]=gameObject.AddComponent<AudioSource>();
                var voice=foundingVoices[part];
                voice.playOnAwake=false;
                voice.clip=clip;
                voice.volume=0;
                voice.timeSamples=Starts[track]*clip.frequency;
            }
            source.Pause();
            liveTrack=track;
            showTime=0;
            downbeat=AudioSettings.dspTime+.1;
            foreach(var voice in foundingVoices)
            {
                if(voice==null || voice.clip==null)continue;
                voice.PlayScheduled(downbeat);
                voice.SetScheduledEndTime(downbeat+ShowLength);
            }
            foundingPlayback=StartCoroutine(FadeFoundingDemo());
        }

        IEnumerator FadeFoundingDemo()
        {
            while(ShowPosition<ShowLength)
            {
                showTime=Math.Max(0,ShowPosition);
                float gain=.44f*AudioPrefs.Bgm*Mathf.Clamp01(Mathf.Min(showTime,ShowLength-showTime)/.08f);
                foreach(var voice in foundingVoices)if(voice!=null)voice.volume=gain;
                yield return null;
            }
            foundingPlayback=null;
            StopFoundingDemo();
        }

        internal void StopFoundingDemo()
        {
            if(foundingPlayback!=null)StopCoroutine(foundingPlayback);
            foundingPlayback=null;
            foreach(var voice in foundingVoices)
                if(voice!=null){voice.Stop();voice.clip=null;}
            if(liveTrack==0)return;
            liveTrack=0;
            Resume();
        }
    }
}
