#if ARTIST_ON_STAGE && UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool TryStudioSmoke()
        {
            if(Application.identifier!="com.musictycoon.game.artistonstudio" ||
               !StageProbe.Active || StageProbe.Legacy || StageProbe.Soak || StageProbe.Mix || StageProbe.BudgetTest)return false;
            using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent=activity.Call<AndroidJavaObject>("getIntent");
            // Studio 전용 임시 기획사. 사용자의 저장 파일을 열거나 쓰지 않는다.
            if(intent.Call<bool>("getBooleanExtra","studioScout",false))
            {
                a.title="영입 테스트";
                a.rank=3;
                for(int i=0;i<a.rooms.Length;i++)a.rooms[i]=3;
                a.staff=new[]{3,3,3,3};
                a.money=2_500_000_000;
                a.seed=1;
                a.misses=99;
                a.idleDelay=0;
                foreach(var member in a.artists)member.potential=member.id==0?1:2;
                // 네이비 신규 계약과 기존 멤버의 잠재 승급을 한 세션에서 확인한다.
                if(intent.Call<bool>("getBooleanExtra","studioSigning",false))
                {
                    a.artists.Remove(a.Find(3));
                    world.Refresh();
                }
                a.clock=a.recoveryClock=Now;
                Go(Page.Scout);
                Notify("임시 영입 테스트 · 실제 저장에는 반영되지 않아요.",5);
                Debug.Log("STUDIO SCOUT READY");
                return true;
            }
            string growth=intent.Call<string>("getStringExtra","studioGrowth");
            if(intent.Call<bool>("getBooleanExtra","studioLuck",false))
            {
                int stock=Mathf.Clamp(intent.Call<int>("getIntExtra","studioStock",4),4,1000);
                a.title="S 퍼즐 운 테스트";
                a.rank=3;
                a.rooms[0]=3;
                a.staff=new[]{stock>4?3:-1,3,3,3};
                a.money=2_500_000_000;
                a.idleDelay=0;
                a.clock=a.recoveryClock=Now;
                var member=a.Find(0);
                Puzzles.SeedLuckTrial(a,member,stock);
                artist=member.id;
                Go(Page.Puzzle);
                view.GetComponentsInChildren<Button>().Single(b=>b.name=="S 판").onClick.Invoke();
                Notify(stock>4?$"임시 테스트 · 보관함 {stock}/1,000개":"임시 테스트 · 마지막 2칸을 원하는 성급으로 채워 보세요.",5);
                Debug.Log("STUDIO PUZZLE LUCK READY");
                return true;
            }
            if(intent.Call<bool>("getBooleanExtra","studioSynergy",false))
            {
                a.title="퍼즐 시너지 테스트";
                a.rank=3;
                a.staff=new[]{-1,3,3,3};
                a.idleDelay=0;
                a.clock=a.recoveryClock=Now;
                int grade=Mathf.Clamp(intent.Call<int>("getIntExtra","synergyGrade",3),0,3);
                Puzzles.SeedSynergy(a,grade,false);
                artist=0;
                Go(Page.Puzzle);
                Notify("임시 테스트 · 두 번째 줄을 채우면 완성",5);
                Debug.Log("STUDIO PUZZLE SYNERGY READY");
                return true;
            }
            if(growth is "boards" or "live")
            {
                a.idleDelay=0;
                a.staff=new[]{0,0,0,0};
                for(int i=0;i<a.rooms.Length;i++)a.rooms[i]=2;
                a.studioTicks=0;
                a.clock=a.recoveryClock=Now;
                if(growth=="boards")
                {
                    Puzzles.SeedBoardGrades(a);
                    Go(Page.PuzzleRoster);
                }
                else
                {
                    foreach(var member in a.artists)member.energy=72;
                    a.Assign(a.Find(0),1);
                    a.Find(3).energy=10;
                    a.Assign(a.Find(3),4);
                    a.clock=a.recoveryClock=Now-22;
                    Go(Page.Home);
                }
                Debug.Log("STUDIO GROWTH READY "+growth);
                return true;
            }
            // Manual drag checks run in StageProbe's temporary agency. Normal saves stay detached.
            if(intent.Call<bool>("getBooleanExtra","studioDrag",false))
            {
                a.idleDelay=0;
                a.staff=new[]{0,0,0,0};
                for(int i=0;i<a.rooms.Length;i++)a.rooms[i]=2;
                a.studioTicks=0;
                foreach(var member in a.artists)member.energy=72;
                Go(Page.Home);
                Debug.Log("STUDIO DRAG READY");
                return true;
            }
            string run=intent.Call<string>("getStringExtra","studioSmoke");
            if(string.IsNullOrEmpty(run) || run.Length!=13 || !run.All(c=>c>='0' && c<='9'))return false;
            bool rooms=intent.Call<bool>("getBooleanExtra","studioRooms",false);
            gameObject.AddComponent<StudioSmoke>().Arm(this,run,rooms || intent.Call<bool>("getBooleanExtra","studioImages",false),rooms);
            return true;
        }

        internal IEnumerator StudioSequence(StudioSmoke guard)
        {
            // Stay on StageProbe's transient instance. Neither load nor write a normal save.
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new Agency{clock=Now}),a);
            a.puzzle.cache=null;
            Puzzles.Init(a);
            a.music.paused=true;
            player.Init(a,Save);
            draftName=a.title;
            Go(Page.Title);
            yield return new WaitForSecondsRealtime(.85f);
            guard.Begin();
            void Click(string caption)
            {
                var target=view.GetComponentsInChildren<Button>().Single(b=>b.name==caption && b.IsInteractable());
                target.onClick.Invoke();
            }
            if(page!=Page.Title || nameField==null)throw new InvalidOperationException("title");
            guard.Note("TITLE");
            Click("첫 사옥으로   ›");
            for(int i=0;i<Agency.FounderScenes;i++)
            {
                yield return new WaitForSecondsRealtime(.5f);
                yield return new WaitForEndOfFrame();
                if(!a.Founding || page!=Page.Home || a.founderStep!=i || !scene.gameObject.activeInHierarchy)
                    throw new InvalidOperationException("step");
                int open=a.rooms.Count(r=>r>0),staff=a.staff.Count(g=>g>=0);
                if(i==0 && (a.artists.Count!=0 || staff!=0 || open!=1 || a.rooms[0]!=1))
                    throw new InvalidOperationException("first");
                if(i==14 && (a.artists.Count!=4 || staff!=4 || open!=5 || a.published!=1 ||
                    !a.music.Available(1) || a.music.releases!=1 || a.money!=192500))
                    throw new InvalidOperationException("debut");
                guard.Note($"SCENE step={i} members={a.artists.Count} staff={staff} rooms={open} published={a.published} cash={a.money}");
                if(i==0 || i==1 || i==9 || i==14)guard.Capture("scene"+i);
                Click(DebutScenes[i].action);
            }
            if(a.Touring || a.founderPayTicks<=0 || a.DailyBill!=100000)throw new InvalidOperationException("handoff");
            // The focus shot is an explicit fixture; it is not an unattended side effect of debut.
            foreach(var member in a.artists)
            {
                member.session=member.Main;
                if(!a.Assign(member,2) || member.Room!=2)throw new InvalidOperationException("roster");
            }
            a.music.current=0;
            a.music.paused=true;
            player.Init(a,Save);
            Go(Page.Idle);
            SetFocusRoom(2,true);
            var song=player.StageSource;
            if(song==null || song.clip==null)throw new InvalidOperationException("audio");
            if(song.clip.loadState==AudioDataLoadState.Unloaded)song.clip.LoadAudioData();
            while(song.clip.loadState==AudioDataLoadState.Loading)yield return null;
            if(song.clip.loadState!=AudioDataLoadState.Loaded)throw new InvalidOperationException("loading");
            yield return new WaitForSecondsRealtime(.8f);
            song.mute=true;
            song.timeSamples=60*song.clip.frequency;
            a.music.paused=false;
            song.Play();
            StageProbe.Start(song);
            int first=song.timeSamples;
            yield return new WaitForSecondsRealtime(7f);
            yield return new WaitForEndOfFrame();
            if(page!=Page.Idle || !focusPinned || focusRoom!=2 || !world.RainVisible || !song.isPlaying || !song.mute ||
               song.timeSamples-first<song.clip.frequency*5 || !a.artists.TrueForAll(m=>m.Room==2) ||
               a.artists.Count!=4 || guard.Windows<5)throw new InvalidOperationException("ensemble");
            guard.Note("BAND members=4 room=2 pinned=1 playing=1 muted=1");
            guard.Capture("band");
            if(guard.BeginReel())
            {
                // Performance sampling ends before capturing in-app frames.
                double start=Time.realtimeSinceStartupAsDouble;
                for(int i=0;i<48;i++)
                {
                    while(Time.realtimeSinceStartupAsDouble<start+i/8d)yield return null;
                    if(i%16==0){a.rooms[2]=1+i/16;world.Refresh();}
                    yield return new WaitForEndOfFrame();
                    guard.WriteFrame();
                }
            }
            guard.Finish();
        }
    }

    [DefaultExecutionOrder(-250)]
    internal sealed class StudioSmoke : MonoBehaviour
    {
        string prefix,log;
        bool active,watchSize,images;
        double expires;
        int width,height;
        internal int Windows {get;private set;}

        internal void Arm(ArtistOnApp app,string id,bool capture,bool rooms)
        {
            prefix=Path.Combine(Application.persistentDataPath,"studio-"+id);
            log=prefix+".txt";
            if(File.Exists(log))return;
            images=capture;
            AudioListener.volume=0;
            active=true;
            expires=Time.realtimeSinceStartupAsDouble+75;
            Application.logMessageReceived+=OnLog;
            Note("START run="+id+" package="+Application.identifier);
            StartCoroutine(Guarded(rooms?app.StudioRooms(this):app.StudioSequence(this)));
        }

        IEnumerator Guarded(IEnumerator sequence)
        {
            while(active)
            {
                bool moved=false;
                try{Check();moved=sequence.MoveNext();}
                catch(Exception e)
                {
                    if(active && e is InvalidOperationException)Note("STATE "+e.Message.Replace('\n',' '));
                    Abort(e is InvalidOperationException ? "state" : "runtime");
                }
                if(!moved || !active)yield break;
                yield return sequence.Current;
            }
        }

        internal void Begin()
        {
            width=Screen.width;height=Screen.height;watchSize=true;
            Note($"DISPLAY width={width} height={height}");
        }
        internal void Note(string text){if(active)File.AppendAllText(log,text+"\n");}
        internal void Capture(string label)
        {
            if(!images)return;
            Check();
            var frame=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                frame.ReadPixels(new Rect(0,0,width,height),0,0,false);
                frame.Apply(false);
                Check();
                File.WriteAllBytes(prefix+"-"+label+".png",frame.EncodeToPNG());
            }
            finally{Destroy(frame);}
        }
        Texture2D snapshot;
        internal bool BeginReel()
        {
            if(!images)return false;
            snapshot=new Texture2D(width,height,TextureFormat.RGB24,false);
            return true;
        }
        internal void WriteFrame()
        {
            Check();
            snapshot.ReadPixels(new Rect(0,0,width,height),0,0,false);
            snapshot.Apply(false);
            var jpg=snapshot.EncodeToJPG(88);
            Check();
            using var stream=new FileStream(prefix+".mjpg",FileMode.Append,FileAccess.Write);
            stream.Write(jpg,0,jpg.Length);
        }
        void OnLog(string message,string stack,LogType type)
        {
            if(!active)return;
            if(type==LogType.Exception || type==LogType.Assert){Abort("exception");return;}
            if(snapshot!=null || !message.StartsWith("ON_STAGE RUN variant=after ",StringComparison.Ordinal))return;
            if(!message.Contains("playing=1")){Abort("playback");return;}
            Windows++;
            Note(message);
        }
        void Check()
        {
            Update();
            if(!active)throw new InvalidOperationException("aborted");
        }
        void Update()
        {
            if(!active)return;
            if(!Application.isFocused || AudioListener.pause)Abort("focus");
            else if(Input.touchCount>0 || Input.GetMouseButton(0) || Input.GetKeyDown(KeyCode.Escape))Abort("touch");
            else if(watchSize && (width!=Screen.width || height!=Screen.height))Abort("resize");
            else if(Time.realtimeSinceStartupAsDouble>=expires)Abort("timeout");
        }
        void OnApplicationPause(bool paused){if(paused)Abort("pause");}
        void OnApplicationFocus(bool focus){if(!focus)Abort("focus");}
        void OnDestroy(){Abort("destroy");}
        void Abort(string reason){if(active){End("ABORT "+reason);Application.Quit();}}
        internal void Finish(){Check();End("PASS");Application.Quit();}
        void End(string state)
        {
            Application.logMessageReceived-=OnLog;
            if(snapshot!=null)Destroy(snapshot);
            active=false;
            File.AppendAllText(log,state+"\n");
        }
    }
}
#endif
