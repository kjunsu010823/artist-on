using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace MusicTycoon.ArtistOn
{
    internal enum StageGenre { Default, Ballad, Rnb }

    // Keep this component on the app host, not on a temporary panel.
    public sealed partial class AlbumPlayer : MonoBehaviour
    {
        // 7..9는 기본 로파이 곡이다 (Audio/mix/lofi/1..3). 제목은 서버 default_track과 같아야 한다.
        // 로파이의 박자·첫 박과 LofiDynamics.cs는 tools/artist-on-harness/music/generate_lofi_dynamics.py로 만든다.
        static readonly string[] Titles = { "작업실의 오후", "첫눈에", "안녕 그대 안녕", "그대 눈에 눈이 와요", "얼어 죽어도 아이스", "Just Right", "불 꺼진 방",
            "새벽 연습실", "비 오는 창가", "아침 햇살 카페" };
        static readonly double[] Bpm = { 0,74.85,67.54,72,98,85.66,90, 0,0,0 };
        static readonly int[] Beat = { 0,160,720,0,1065,308,0, 0,0,0 };
        // 정식 믹스와 짧은 미리듣기는 서로 다른 녹음이다. 대표곡 두 곡은 각각의 미리듣기 박자를 유지한다.
        static readonly double[] MixTempo = { 95,74.85,67.54,65.73,98,85.66,103.01, 75,77.75,67.955 };
        static readonly int[] MixOriginMs = { 0,160,720,725,1065,308,455, 380,2683,3104 };
        // 보관함과 재생 목록의 순서: 기본 음악 넷을 먼저, 그다음 해금곡 여섯.
        static readonly int[] Order = { 0,7,8,9,1,2,3,4,5,6 };
        static readonly Dictionary<int,bool> shipped = new();
        // 로파이 곡은 빌드에 음원이 있을 때만 보인다. 파일을 넣기 전에 배포해도 빈 곡이 나오지 않는다.
        internal static bool Shipped(int id)
        {
            if (!MusicState.Lofi(id)) return true;
            if (!shipped.TryGetValue(id, out bool ok)) shipped[id] = ok = Resources.Load<AudioClip>(ClipKey(id)) != null;
            return ok;
        }
        static readonly string[] Genre = { "발라드", "R&B" };
        static readonly string[] Sessions = { "보컬", "피아노", "스트링", "드럼", "신스 패드", "베이스" };
        static readonly string[] Stem = { "vocal","piano","strings","drum","synth_pad","bass" };
        static int[][] Parts => Agency.Parts;
        static int[] Points => Agency.PartPoints;
        static readonly string[] Art = { "Haram","Sage","Plum","Navy" };
        static string Key(int id) => (id<4?"ballad/":"rnb/") + ((id-1)%3+1);
        static string ClipKey(int id) => id==0 ? "Audio/bgm_default_theme"
            : MusicState.Lofi(id) ? "Audio/mix/lofi/" + (id-MusicState.FirstLofi+1) : "Audio/mix/" + Key(id);
        static string Subtitle(int id) => id==0 ? "ARTIST ON  ·  기본 음악" : MusicState.Lofi(id) ? "기본 음악  ·  로파이"
            : Genre[(id-1)/3] + (id%3==0 ? "  ·  대표곡" : "  ·  Track 0"+((id-1)%3+1));
        static Color Tint(int id) => id==0 || MusicState.Lofi(id) ? Theme.Teal : id<4 ? Theme.Ballad : Theme.Rnb;
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Agency agency;
        MusicState m;
        Action save, back;
        AudioSource source;
        StemPlayer stems;
        int previewId;
        readonly List<int> previous = new();
        readonly List<int> bag = new();
        readonly System.Random rng = new();
        RectTransform panel, body;
        Vector2 panelSize;
        float refreshAt;
        bool artworkOpen, ending, recording, appPaused, ducked, played;
        bool pendingReceiptShown;
        int releaseId;
        string feedback;
        bool fresh;
        VideoPlayer video;
        RenderTexture videoImage;
        AudioSource movieSound;
        float videoStart;
        bool videoError;
        bool Previewing => stems != null && stems.IsPlaying;
        bool weeklyPlaying;
        internal void WeeklyPlayback(bool playing)
        {
            weeklyPlaying=playing;
            if(playing)source.Pause();
            else Resume();
        }
        bool Listening => !weeklyPlaying && !m.paused && !Previewing && video == null;
        int Style => m.genre;
        int Target => m.Target(Style);

        static float MixBeat(int track, int sample, int rate) =>
            (float)(((double)sample/rate - MixOriginMs[track]*.001) * (MixTempo[track]/60));

        // 녹음 화면의 분류는 플레이어의 현재 곡과 독립적이다. 미리듣기와 완성곡은 실제 재생 곡의 장르를 사용한다.
        static StageGenre StyleOf(int track) => track switch {
            >=1 and <=3 => StageGenre.Ballad, >=4 and <=6 => StageGenre.Rnb, _ => StageGenre.Default
        };
        internal StageGenre NowPlaying => StyleOf(liveTrack>0 ? liveTrack : Previewing ? previewId : m?.current ?? 0);

        internal bool Performing
        {
            get
            {
#if UNITY_EDITOR
                if (reviewCursor >= 0) return true;
#endif
                return !appPaused && !AudioListener.pause && (liveTrack>0 || Previewing ||
                    (source != null && Listening && source.isPlaying));
            }
        }

        // 같은 샘플 위치를 한 번에 읽어 DSP 버퍼 경계에서 박자와 강도가 어긋나지 않게 한다. 스템 미리듣기는 중립 강도를 사용한다.
        internal float? ReadPerformance(out float strength)
        {
            strength=.5f;
            if(liveTrack>0)return SampleShow(showTime);
            if (Previewing) return (float)stems.PlaybackBeat;
            if (m == null || source == null || source.clip == null) return null;
            int sample = source.timeSamples;
#if UNITY_EDITOR
            if (reviewCursor >= 0) sample = reviewCursor;
#endif
            int rate=source.clip.frequency;
            if (AgencyWorld.Enhanced) strength=MusicState.Lofi(m.current) ? LofiDynamics.Sample(m.current,sample/(float)rate)
                : SongDynamics.Sample(m.current,sample/(float)rate);
            return MixBeat(m.current,sample,rate);
        }

#if UNITY_EDITOR
        int reviewCursor = -1;
        internal void ReviewPlayback(double seconds,int expectedTrack)
        {
            if (!Application.isBatchMode || source == null || source.clip == null || m.current != expectedTrack)
                throw new InvalidOperationException("Unexpected review track");
            reviewCursor = (int)Math.Round(seconds * source.clip.frequency) % source.clip.samples;
            if(liveTrack>0)return;
            if (Math.Abs(ReadPerformance(out _).Value - (seconds-MixOriginMs[m.current]*.001)*MixTempo[m.current]/60) > .001)
                throw new InvalidOperationException("Song cursor drift");
        }

        internal static void CheckMusicGrid()
        {
            if (Titles.Length != MixTempo.Length || Titles.Length != MixOriginMs.Length)
                throw new InvalidOperationException("Missing track grid");
            CheckLofi();
            for (int i=0; i<MusicState.FirstLofi; ++i)
            {
                var song = Resources.Load<AudioClip>(ClipKey(i));
                if (song == null || song.frequency<=0 || MixTempo[i]<=0)
                    throw new InvalidOperationException("Invalid mix " + i);
                int rate = song.frequency;
                int start = (int)Math.Round(rate * MixOriginMs[i] * .001);
                int bar = start + (int)Math.Round(rate*240/MixTempo[i]);
                if (bar >= song.samples || Mathf.Abs(MixBeat(i,start,rate)) > .001f ||
                    Mathf.Abs(MixBeat(i,bar,rate)-4) > .001f)
                    throw new InvalidOperationException("Invalid bar " + i);
                float low=1, high=0;
                for (int k=0;k<song.length*10;k++)
                {
                    float value=SongDynamics.Sample(i,k*.1f);
                    if (!(value>=0 && value<=1)) throw new InvalidOperationException("Bad dynamics");
                    low=Mathf.Min(low,value);
                    high=Mathf.Max(high,value);
                }
                if (high-low<.35f) throw new InvalidOperationException("Missing dynamics " + i);
            }
            if (SongDynamics.Sample(0,60)-SongDynamics.Sample(0,58)<.2f ||
                SongDynamics.Sample(0,62)-SongDynamics.Sample(0,110)<.35f)
                throw new InvalidOperationException("Default song phrasing");
            for(int track=0;track<7;track++)
                if ((int)StyleOf(track)!=(track==0 ? 0 : 1+(track-1)/3))
                    throw new InvalidOperationException("Wrong stage palette");
            Debug.Log("GENRE PASS default=1 ballad=3 rnb=3");
            Debug.Log("SECTION PASS mixes=7 intro=0 rise=57 end=105");
            Debug.Log("MUSIC_GRID PASS mixes=7 reviewSeconds=60..66");
        }
#endif

        public void Init(Agency a, Action save)
        {
            if (a == null) throw new ArgumentNullException(nameof(a));
            agency = a;
            this.save = save;
            if (a.music == null) a.music = new MusicState();
            m = a.music;
            m.Validate();
            AudioPrefs.Set(Mathf.RoundToInt(AudioPrefs.Sfx*100),Mathf.RoundToInt(m.volume*100));
            previous.Clear();
            bag.Clear();
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
            }
            if (!ducked) { BgmPlayer.Duck(true); ducked = true; }
            Load(m.current, false);
        }

        void OnApplicationPause(bool paused) { appPaused = paused; }
        void OnDestroy()
        {
            CloseMovie();
            if (stems != null) stems.Stop();
            if (source != null) source.Stop();
            if (ducked) BgmPlayer.Duck(false);
        }

        void Update()
        {
            if (m == null || source == null || appPaused || liveTrack>0) return;
            if (panel == null || !panel.gameObject.activeInHierarchy)
            {
                if (Previewing) StopPreview();
                if (video != null || videoImage != null) { CloseMovie(); Resume(); }
            }
            else
            {
                if (panel.rect.size != panelSize) Draw();
                TickAlbumRating();
            }
            if (video != null && (videoError || (!video.isPrepared && Time.unscaledTime-videoStart > 6)))
            {
                CloseMovie();
                Resume();
                feedback = "영상을 불러오지 못해 음원으로 재생해요.";
                Draw();
            }
            if (Listening && source.clip != null && !AudioListener.pause)
            {
                if (source.isPlaying) played = true;
                else if (played) { played = false; Advance(1,true); }
            }
            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime+.2f;
                UpdateProgress();
                // Settlement runs independently of the album panel. Only a
                // deliberate album entry or result button can start the reveal.
                if(panel!=null && panel.gameObject.activeInHierarchy && !artworkOpen)
                {
                    if(pendingReceiptShown!=(agency.receiptTrack>0))Draw();
                    if(recording && pickSlot<0)UpdateStudio();
                }
            }
        }

        void Load(int id, bool play = true)
        {
            if (!m.Available(id)) return;
            source.Stop();
            source.clip = Resources.Load<AudioClip>(ClipKey(id));
            if (source.clip == null)
            {
                Debug.LogWarning("Missing music " + ClipKey(id));
                id = 0;
                source.clip = Resources.Load<AudioClip>(ClipKey(0));
            }
            m.current = id;
            if (play) m.paused = false;
            source.volume = m.volume;
            source.loop = m.repeat==1 || (m.repeat==0 && Rotation().Count==0);
            played = false;
            if (source.clip != null && Listening) source.Play();
        }

        void Resume()
        {
            if (source == null || source.clip == null || !Listening) return;
            if (source.timeSamples > 0) source.UnPause();
            else if (!source.isPlaying) source.Play();
        }

        void Toggle()
        {
            StopPreview();
            m.paused = !m.paused;
            if (m.paused) source.Pause(); else Resume();
            Changed();
        }

        void Changed(bool redraw = true)
        {
            save?.Invoke();
            RefreshBar();
            if (redraw && panel != null && !recording && !artworkOpen) Draw();
        }

        void SelectTrack(int id)
        {
            if (!m.Available(id)) return;
            if (id == m.current) { Toggle(); return; }
            StopPreview();
            if (m.shuffle) Remember();
            bag.Remove(id);
            Load(id);
            Changed();
        }

        void Remember()
        {
            if (previous.Count >= 64) previous.RemoveAt(0);
            previous.Add(m.current);
        }

        // Explicit skips override one-track repeat. The default theme remains selectable, but once the rotation has
        // songs (unlocked tracks and the default lo-fi tracks in this build) only those auto-advance, in library order.
        List<int> Rotation() => RotationOf(m, Shipped);

        internal static List<int> RotationOf(MusicState state, Func<int,bool> shipped)
        {
            var list = new List<int>();
            foreach (int id in Order) if (id != 0 && state.Available(id) && shipped(id)) list.Add(id);
            return list;
        }

        /// <summary>Index of the next track in the rotation; from outside it (the default theme) it enters at either end.</summary>
        internal static int StepIndex(List<int> rotation, int id, int dir)
        {
            int at = rotation.IndexOf(id);
            if (at < 0) return dir > 0 ? 0 : rotation.Count-1;
            return ((at + dir) % rotation.Count + rotation.Count) % rotation.Count;
        }

        void Advance(int dir, bool automatic = false)
        {
            if (!automatic) StopPreview();
            int id = m.current;
            var rotation = Rotation();
            if (m.shuffle && rotation.Count > 0)
            {
                if (dir < 0 && previous.Count > 0)
                {
                    bag.Remove(id);
                    if (id>0) bag.Add(id);
                    id = previous[previous.Count-1];
                    previous.RemoveAt(previous.Count-1);
                }
                else
                {
                    if (bag.Count == 0)
                    {
                        if (automatic && m.repeat==2 && previous.Count>0) { FinishQueue(); return; }
                        foreach (int i in rotation) if (i!=id || rotation.Count==1) bag.Add(i);
                        for (int i=bag.Count-1;i>0;i--)
                        {
                            int j = rng.Next(i+1);
                            (bag[i],bag[j]) = (bag[j],bag[i]);
                        }
                    }
                    Remember();
                    id = bag[bag.Count-1];
                    bag.RemoveAt(bag.Count-1);
                }
            }
            else if (rotation.Count > 0)
            {
                int at = rotation.IndexOf(id), next = StepIndex(rotation, id, dir);
                if (automatic && m.repeat==2 && at >= 0 && next <= at) { FinishQueue(); return; }
                id = rotation[next];
            }
            else if (automatic && m.repeat==2) { FinishQueue(); return; }
            Load(id);
            Changed();
        }

        void FinishQueue()
        {
            source.Stop();
            played = false;
            previous.Clear();
            m.paused = true;
            Changed();
        }

        void ToggleShuffle()
        {
            m.shuffle = !m.shuffle;
            previous.Clear(); bag.Clear();
            Changed();
        }

        void Repeat()
        {
            m.repeat = (m.repeat+1)%3;
            source.loop = m.repeat==1 || (m.repeat==0 && Rotation().Count==0);
            Changed();
        }

        internal void PreviewLineup()
        {
            if(!recording || Previewing || preview==null)return;
            if(!preview.interactable)
            {
                Arrange(true);
                Draw();
                if(!preview.interactable)
                {
                    statusText.text="휴식을 마치거나 체력 20 이상인 멤버를 선택하세요.";
                    return;
                }
            }
            TogglePreview();
        }

        void TogglePreview()
        {
            if (Previewing) StopPreview();
            else
            {
                if (stems==null) stems = StemPlayer.Create(transform);
                if (previewId != Target)
                {
                    var keys = new List<(long,int,string)>();
                    foreach (int s in Parts[Style])
                        keys.Add((s+1,StemPlayer.Skilled,"stems/"+Key(Target)+"/"+Stem[s]+"_2"));
                    stems.Load(keys,Bpm[Target],Beat[Target]);
                    previewId = Target;
                }
                source.Pause();
                SetPreviewParts();
                stems.Play();
                if (!Previewing) Resume();
            }
            UpdateStudio();
        }

        void SetPreviewParts()
        {
            bool audible=false;
            for (int i=0;i<4;i++)
            {
                int s = Parts[Style][i];
                var artist = Assigned(i);
                audible|=artist!=null;
                stems.SetPart(s+1,artist==null ? 0 : StemPlayer.Skilled);
            }
            if (!audible) StopPreview();
        }

        void StopPreview()
        {
            if (!Previewing) return;
            stems.Stop();
            Resume();
        }

        void Movie()
        {
            var clip = Resources.Load<VideoClip>("Video/video/rnb/3");
            if (clip == null || !m.Available(6) || video != null) return;
            source.Pause();
            videoImage = new RenderTexture((int)clip.width,(int)clip.height,0);
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.clip = clip;
            video.isLooping = true;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = videoImage;
            movieSound = gameObject.AddComponent<AudioSource>();
            movieSound.playOnAwake = false;
            movieSound.volume = m.volume;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            video.SetTargetAudioSource(0,movieSound);
            video.errorReceived += MovieError;
            videoStart = Time.unscaledTime;
            video.Play();
        }

        void MovieError(VideoPlayer sender, string error) { videoError = true; }

        void CloseMovie()
        {
            if (video != null)
            {
                video.errorReceived -= MovieError;
                video.Stop();
                video.targetTexture = null;
                Destroy(video);
            }
            if (movieSound != null) { movieSound.Stop(); Destroy(movieSound); }
            if (videoImage != null) { videoImage.Release(); Destroy(videoImage); }
            video = null;
            movieSound = null;
            videoImage = null;
            videoError = false;
        }

        // 로파이 곡은 음원이 들어온 뒤에만 박자 격자와 세기 곡선(LofiDynamics)을 확인한다.
        internal static int CheckLofi()
        {
            if (Titles.Length != MusicState.FirstLofi + MusicState.LofiCount || Bpm.Length != Titles.Length || Beat.Length != Titles.Length)
                throw new InvalidOperationException("Missing lofi slots");
            int shippedCount = 0;
            for (int i=MusicState.FirstLofi; i<Titles.Length; ++i)
            {
                var lofi = Resources.Load<AudioClip>(ClipKey(i));
                // 허브 진열장은 서버의 fullMixKey(mix/lofi/N)로 같은 파일을 찾는다. 두 화면이 같은 곡을 보여야 한다.
                if (BgmPlayer.Has("mix/lofi/" + (i-MusicState.FirstLofi+1)) != (lofi != null))
                    throw new InvalidOperationException("Hub and album disagree on lofi " + i);
                if (lofi == null) continue;
                shippedCount++;
                int start = (int)Math.Round(lofi.frequency * MixOriginMs[i] * .001);
                if (lofi.frequency<=0 || MixTempo[i]<=0 || start + (int)Math.Round(lofi.frequency*240/MixTempo[i]) >= lofi.samples)
                    throw new InvalidOperationException("Invalid lofi bar " + i);
                if (!Shipped(i)) throw new InvalidOperationException("Lofi shipped cache " + i);
                // 음원을 바꾸고 세기 곡선을 다시 만들지 않으면 길이가 어긋난다.
                if (Mathf.Abs(LofiDynamics.Length(i) - lofi.length) > .05f)
                    throw new InvalidOperationException("Regenerate LofiDynamics for lofi " + i);
                float low=1, high=0;
                for (int k=0; k<lofi.length*10; k++)
                {
                    float value=LofiDynamics.Sample(i,k*.1f);
                    if (!(value>=0 && value<=1)) throw new InvalidOperationException("Bad lofi dynamics " + i);
                    low=Mathf.Min(low,value);
                    high=Mathf.Max(high,value);
                }
                if (high-low<.35f) throw new InvalidOperationException("Missing lofi dynamics " + i);
            }
            return shippedCount;
        }

        public static void Smoke()
        {
#if UNITY_EDITOR
            ArtistOnApp.CheckPlaybackPages();
#endif
            var test = new MusicState();
            test.Validate();
            if (test.Count != 0 || !test.Available(0) || !test.Available(MusicState.FirstLofi+MusicState.LofiCount-1)
                || test.Available(MusicState.FirstLofi+MusicState.LofiCount) || MusicState.Qualifies(1,3,90,1100)
                || MusicState.Qualifies(1,4,65,900) || MusicState.Qualifies(2,4,78,899))
                throw new InvalidOperationException("Album conditions");
            long t = 1800000000L;
            for (int i=1;i<=6;i++)
            {
                int g=(i-1)/3;
                if (test.Target(g)!=i || !test.Commit(g,4,92,MusicState.Index(92,3,3),t)
                    || (i<6 && test.endingAt!=0))
                    throw new InvalidOperationException("Album completion " + i);
                t+=1200;
            }
            var misses = new MusicState();
            for(int i=0; i<4; i++)
                if (misses.Commit(1,4,65,900,t+i)) throw new InvalidOperationException("Award on low score");
            if (misses.Target(1)!=4)
                throw new InvalidOperationException("Failed releases must not unlock a track");
            var stored = JsonUtility.FromJson<MusicState>(JsonUtility.ToJson(test));
            if (stored.Count!=6 || stored.endingAt==0 || stored.Commit(0,4,100,1200,t))
                throw new InvalidOperationException("Album serialization");
            for (int i=0;i<=6;i++)
                if (Resources.Load<AudioClip>(ClipKey(i))==null)
                    throw new InvalidOperationException("Missing audio " + ClipKey(i));
            LofiSmoke();
        }

        // 기본 로파이 곡: 해금 없이 재생 목록·셔플·다음 곡에 들어가고, 앨범 수와 엔딩에는 들어가지 않는다.
        static void LofiSmoke()
        {
            var fresh = new MusicState();
            fresh.Validate();
            Func<int,bool> all = _ => true, none = id => !MusicState.Lofi(id);
            string Join(List<int> list) => string.Join(",", list);
            if (Join(RotationOf(fresh, all)) != "7,8,9" || RotationOf(fresh, none).Count != 0)
                throw new InvalidOperationException("Lofi rotation on a fresh save");
            var rotation = RotationOf(fresh, all);
            if (rotation[StepIndex(rotation, 0, 1)] != 7 || rotation[StepIndex(rotation, 0, -1)] != 9
                || rotation[StepIndex(rotation, 9, 1)] != 7 || rotation[StepIndex(rotation, 7, -1)] != 9
                || rotation[StepIndex(rotation, 8, 1)] != 9)
                throw new InvalidOperationException("Lofi next/previous");
            var one = new MusicState();
            one.Validate();
            one.Commit(0, 4, 92, MusicState.Index(92,3,3), 1800000000L);
            if (Join(RotationOf(one, all)) != "7,8,9,1" || Join(RotationOf(one, none)) != "1")
                throw new InvalidOperationException("Lofi rotation with an unlocked song");
            if (one.Count != 1 || one.endingAt != 0) throw new InvalidOperationException("Lofi must stay outside the album count");
            var saved = new MusicState { current = MusicState.FirstLofi + 1 };
            saved.Validate();
            var restored = JsonUtility.FromJson<MusicState>(JsonUtility.ToJson(saved));
            restored.Validate();
            if (restored.current != MusicState.FirstLofi + 1) throw new InvalidOperationException("Lofi choice survives a save");
            int shipped = CheckLofi();
            Debug.Log("LOFI PASS shipped=" + shipped + " rotation=" + Join(RotationOf(fresh, Shipped)));
        }
    }
}
