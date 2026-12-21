using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        enum HallCue { Tick, Double, Extend, Gavel, Won }
        const int HallRate=24000;
        static readonly AudioClip[] HallClips=new AudioClip[5];

        // The review movie mixes the same PCM as the handheld client.
        static float[] HallSamples(HallCue cue)
        {
            var samples=new float[cue==HallCue.Won?HallRate:HallRate/2];
            void Tone(float delay,float hz,float level,float decay,float fall=0)
            {
                int first=Mathf.RoundToInt(delay*HallRate);
                for(int i=first;i<samples.Length;i++)
                {
                    float t=(i-first)/(float)HallRate;
                    float phase=hz*t+fall*(1-Mathf.Exp(-50*t))/50;
                    samples[i]+=level*Mathf.Sin(2*Mathf.PI*phase)*Mathf.Exp(-decay*t)
                        *Mathf.Clamp01(t*1600)*Mathf.Clamp01((samples.Length-1-i)/120f);
                }
            }
            switch(cue)
            {
                case HallCue.Tick:
                case HallCue.Double:
                    Tone(0,220,.21f,26,105);
                    Tone(0,1320,.11f,61);
                    if(cue==HallCue.Double)
                    {
                        Tone(.32f,280,.22f,25,80);
                        Tone(.32f,1760,.105f,66);
                    }
                    break;
                case HallCue.Extend:
                    Tone(0,587,.15f,14);
                    Tone(.09f,880,.16f,12);
                    break;
                default:
                    // The wood contact and lower resonance share a single onset.
                    Tone(0,114,.38f,14,185);
                    Tone(0,272,.28f,22,64);
                    Tone(0,744,.24f,35);
                    Tone(0,2150,.18f,90);
                    Tone(.085f,300,.09f,45);
                    if(cue==HallCue.Won)
                    {
                        Tone(.095f,659,.17f,6);
                        Tone(.17f,988,.13f,6);
                        Tone(.245f,1318,.12f,6);
                    }
                    break;
            }
            return samples;
        }

        void PlayHallCue(HallCue cue)
        {
#if UNITY_EDITOR
            if(reviewMix!=null)
            {
                var pcm=HallSamples(cue);
                int at=reviewFrame*HallRate/16;
                for(int i=0;i<pcm.Length && at+i<reviewMix.Length;i++)reviewMix[at+i]+=pcm[i];
                return;
            }
#endif
            if(!Application.isPlaying)return;
            if(hallAudio==null)
            {
                hallAudio=gameObject.AddComponent<AudioSource>();
                hallAudio.playOnAwake=false;
            }
            int index=(int)cue;
            if(HallClips[index]==null)
            {
                var pcm=HallSamples(cue);
                var clip=AudioClip.Create(cue.ToString(),pcm.Length,1,HallRate,false);
                clip.SetData(pcm,0);
                HallClips[index]=clip;
            }
            hallAudio.PlayOneShot(HallClips[index]);
        }
    }
}
