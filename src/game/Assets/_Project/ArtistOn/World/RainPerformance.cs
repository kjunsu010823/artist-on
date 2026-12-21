using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainPractice
    {
        static readonly int HandsId=Shader.PropertyToID("_Hands");
        static readonly int EyesId=Shader.PropertyToID("_Eyes");
        static readonly int GrooveId=Shader.PropertyToID("_Groove");

        // 원화 3장을 박자에 따라 전환한다. 각 부위의 0/1/2는 기본 자세, 전환, 강박이며 서로 다른 자세끼리 섞지 않는다.
        static float Lid(float time, float period, float duration)
        {
            float phase=Repeat(time,period);
            if (phase>=duration) return 0;
            return phase<.058f || phase>duration-.058f ? 1 : 2;
        }

        static Vector4 Gestures(float beat,float strength,bool playing,out Vector4 groove)
        {
            groove=Vector4.zero;
            if (!playing) return new Vector4(2,0,0,0);
            float cycle=Repeat(beat,4), phase=Repeat(beat,1);
            float chord=Repeat(beat+.10f,4);
            float syllable=Repeat(beat+.1f,.75f);
            float lip=cycle>3.5f || syllable<.11f ? 2 : syllable>.54f ? 1 : 0;
            float piano=Repeat(beat,strength>.46f?.5f:1);
            float fingers=piano<.22f ? 0 : piano<.34f ? 1 : 2;
            float accent=Repeat(beat+.5f,2);
            float tom=accent<.19f ? 2 : accent<.44f || accent>1.84f ? 1 : 0;
            float strum=phase<.16f ? 2 : phase<.34f || phase>.9f ? 1 : 0;
            float snare=phase<.26f || phase>.94f ? 0 : 1;
            if (cycle>3.34f && cycle<3.67f && strength>.38f) snare=2;
            groove=new Vector4(snare,chord>=2 ? 1 : 0,Clamp01(strength),1);
            return new Vector4(lip,fingers,tom,strum);
        }

        void Perform(float now,float beat,float strength,bool playing,MemberCue cue,float approach,bool atStand,bool singing)
        {
            var hands=Gestures(beat,strength,playing,out Vector4 groove);
            var eyes=new Vector4(Lid(now+.25f,4.65f,.24f),Lid(now+1.4f,3.79f,.23f),
                                 Lid(now+2.7f,4.31f,.20f),Lid(now+.8f,3.84f,.24f));
            if (playing)
            {
                if(!atStand && Repeat(beat,8)>5.9f)eyes.x=2;
                if(Repeat(beat+3,12)>10.35f)eyes.y=2;
                if(Repeat(beat+1,8)>6.7f)eyes.w=2;
                // 동료가 응답하는 박자에 눈을 뜨고 친숙한 두 명은 함께 다음 악구를 듣는다.
                if(cue.Lead!=null && cue.Partner!=null && cue.Prompt+cue.Reply>.2f)
                {
                    float shared=cue.Bond>0 && cue.Chorus>.67f ? 2 : 0;
                    eyes[cue.Lead.ArtistId]=shared;
                    eyes[cue.Partner.ArtistId]=shared;
                }
            }
            Vector4 pose, voice=Vector4.zero;
            if (atStand)
                pose=HaramAnimation.Sing(beat,strength,approach,singing,eyes.x,out voice);
            else
                // 합주에 자리 잡은 뒤에는 전체 원화를 사용하며 솔로 팔 레이어를 겹치지 않는다.
                pose=walkers[0].w>0 ? new Vector4(0,0,2,walkers[0].w) :
                     seats.x>0 ? new Vector4(3,eyes.x,hands.x,0) : new Vector4(0,0,2,0);
            paint.SetVector(VoiceId,voice);
            paint.SetVector(PoseId,pose);
            paint.SetVector(HandsId,hands);
            paint.SetVector(EyesId,eyes);
            paint.SetVector(GrooveId,groove);
#if UNITY_EDITOR
            for(int i=0;i<4;i++) if(seats[i]>0)
            {
                handsSeen[i]|=1<<(int)hands[i];
                eyesSeen[i]|=1<<(int)eyes[i];
            }
#endif
        }

#if UNITY_EDITOR
        readonly int[] handsSeen=new int[4],eyesSeen=new int[4];
        internal void CheckMusic()
        {
            for(int i=0;i<4;i++)
            {
                if (handsSeen[i]!=7 || (eyesSeen[i]&5)!=5)
                    throw new InvalidOperationException($"Missing rehearsal cel id={i}, hands={handsSeen[i]}, eyes={eyesSeen[i]}");
            }
            var held=Gestures(0,1,false,out var silent);
            if(held!=Gestures(7.4f,.2f,false,out _) || silent!=Vector4.zero ||
               Gestures(0,1,true,out _).w!=2 || Gestures(1.5f,1,true,out _).z!=2)
                throw new InvalidOperationException("Rain music clock / hold");
            Debug.Log($"RAIN MUSIC PASS players=4 hands={string.Join(",",handsSeen)} eyes={string.Join(",",eyesSeen)} pause=held");
        }
#endif
    }
}
