using System;
using System.Collections;
using MusicTycoon.Core.Net;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        internal AudioSource AlbumAudio(out int genre)
        {
            genre=0;
            if(m==null || appPaused || !Listening || liveTrack>0 || !m.Available(m.current))return null;
            genre=m.current switch { >=1 and <=3=>1, >=4 and <=6=>2, _=>0 };
            return source;
        }
    }

    public sealed partial class Agency
    {
        public string listeningKey;
        public double balladSeconds,rnbSeconds;
        public long sentBallad,sentRnb;
        internal long UnsentSeconds => (long)balladSeconds-sentBallad+(long)rnbSeconds-sentRnb;
    }

    public sealed partial class ArtistOnApp
    {
        [Serializable] sealed class ListeningTotals
        {
            public string sourceKey;
            public long ballad,rnb;
        }

        // Count advancing audio samples, never wall time spent in menus, loading or suspended.
        struct ListenCursor
        {
            int clip,last,style;
            double dsp;
            internal void Read(Agency agency,int genre,int id,int sample,int rate,double now)
            {
                double duration=(sample-last)/(double)rate;
                if(genre>0 && genre==style && id==clip && duration>0 && now>=dsp &&
                   duration<=now-dsp+.12 && now-dsp<2)
                {
                    if(genre==1)agency.balladSeconds+=duration;
                    if(genre==2)agency.rnbSeconds+=duration;
                }
                clip=id;
                style=genre;
                last=sample;
                dsp=now;
            }
        }
        ListenCursor cursor;
        bool listeningPaused;
        float sendListeningAt;
        bool PendingActivity => a.PendingPlays || a.UnsentSeconds>0;

        void CountListening()
        {
            if(!Bound || player==null || listeningPaused || AudioListener.pause || AudioListener.volume<=0 ||
               (GameSession.IsLoggedIn && !CanSync))
            {cursor=default;return;}
            int genre;
            AudioSource audio;
            if(playing!=null)
            {
                audio=stream;
                genre=playing.genreCode switch { "BALLAD"=>1,"RNB"=>2,_=>0 };
            }
            else audio=player.AlbumAudio(out genre);
            if(genre==0 || !audio || !audio.isPlaying || audio.mute || audio.volume<=0 || !audio.clip)
            {cursor=default;return;}
            cursor.Read(a,genre,audio.clip.GetHashCode(),audio.timeSamples,audio.clip.frequency,AudioSettings.dspTime);
        }

        IEnumerator SendListening(int version)
        {
            var agency=a;
            if(string.IsNullOrEmpty(agency.listeningKey))agency.listeningKey=Guid.NewGuid().ToString("N");
            if(!TrySave()){syncIssue="저장 대기";yield break;}
            var data=new ListeningTotals{sourceKey=agency.listeningKey,
                ballad=(long)agency.balladSeconds,rnb=(long)agency.rnbSeconds};
            ListeningTotals reply=null;
            ApiError error=null;
            yield return ApiClient.Post<ListeningTotals>(Market+"studio/listening",data,x=>reply=x,e=>error=e,8);
            if(version!=GameSession.Version || a!=agency || !CanSync)yield break;
            if(error!=null){SyncFailure(error);yield break;}
            if(reply==null || reply.sourceKey!=data.sourceKey || reply.ballad<data.ballad || reply.rnb<data.rnb)
            {syncIssue="응답 확인 필요";yield break;}
            // A previous save generation can be behind the server. Preserve playback during the request.
            agency.balladSeconds+=reply.ballad-data.ballad;
            agency.rnbSeconds+=reply.rnb-data.rnb;
            agency.sentBallad=reply.ballad;
            agency.sentRnb=reply.rnb;
            sendListeningAt=Time.unscaledTime+60;
            if(!TrySave())syncIssue="저장 대기";
        }

#if UNITY_EDITOR
        internal static void VerifyListening()
        {
            var state=new Agency();
            var meter=new ListenCursor();
            meter.Read(state,1,17,0,48000,0);
            meter.Read(state,1,17,48000,48000,1);
            meter.Read(state,1,17,48000,48000,2);
            meter.Read(state,1,17,480000,48000,2.1);
            meter.Read(state,1,17,0,48000,2.2);
            meter.Read(state,2,18,10000,48000,3);
            meter.Read(state,2,18,58000,48000,4);
            meter.Read(state,2,18,106000,48000,60);
            meter.Read(state,0,19,5000,48000,61);
            meter.Read(state,0,19,53000,48000,62);
            state.sentRnb=1;
            var saved=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(state));
            if(saved.balladSeconds!=1 || saved.rnbSeconds!=1 || saved.UnsentSeconds!=1)
                throw new InvalidOperationException("Listening samples");
            Debug.Log("STUDIO LISTENING PASS pause seek rewind track-change suspend default save");
        }
#endif
    }
}
