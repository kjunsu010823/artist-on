#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace MusicTycoon.ArtistOn
{
    // 게임에서 사용하는 박자 그리드와 강도 엔벌로프를 사용한다. 플레이어를 시작하거나 사용자 음량 또는 저장 데이터를 바꾸지 않는다.
    public sealed partial class AlbumPlayer
    {
        internal void SampleOverviewTrack(float seconds)
        {
            if (source == null)
            {
                enabled = false;
                m = new MusicState { paused = true };
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.mute = true;
                source.clip = Resources.Load<AudioClip>(ClipKey(0));
                if (source.clip == null) throw new InvalidOperationException("Missing ARTIST ON theme");
            }
            reviewCursor = Mathf.RoundToInt(seconds * source.clip.frequency) % source.clip.samples;
        }
    }

    // 실제로 그려진 소매 윗부분의 가장자리와 소맷단 중점을 샘플링한다. 천의 깊이 변화를 포함한 투영 화면 픽셀을 사용한다.
    internal sealed partial class PerformanceRig
    {
        readonly int[] shoulderVertex=new int[2],cuffVertex=new int[2];
        readonly Vector2[] sampleElbow=new Vector2[2],samplePalm=new Vector2[2];
        internal WorkshopPose SampledDesk=>deskPose;

        internal void CheckArmReach(int part)
        {
            // 원화 좌표를 사용하므로 뷰포트 확대·축소의 영향을 받지 않는다. 소매 여유 공간을 반영해 조정된 최종 팔꿈치점을 사용한다.
            if(part==2)
            {
                float reach=Vector2.Distance(left,sampleElbow[0])+Vector2.Distance(sampleElbow[0],samplePalm[0]);
                if(!float.IsFinite(reach) || Mathf.Abs(reach-360)>.15f)
                    throw new InvalidOperationException($"Bow arm length {reach}");
            }
            if(part!=1)return;
            for(int i=0;i<2;i++)
            {
                var upper=sampleElbow[i]-(i==0?left:right);
                if(upper.y<=0 || Mathf.Abs(upper.x)>.60f*upper.y ||
                   Mathf.Abs(samplePalm[i].x-sampleElbow[i].x)>34)
                    throw new InvalidOperationException($"Piano elbow {i} upper={upper}, forearm={samplePalm[i]-sampleElbow[i]}");
            }
        }

        internal void SampleSleeves(ref HashCode hash)
        {
            foreach(var vertex in points)hash.Add(vertex);
        }

        internal Vector2 SleevePixel(Camera camera,int hand,bool wrist)
        {
            int i=wrist?cuffVertex[hand]:shoulderVertex[hand];
            var local=wrist?(points[i]+points[i+1])*.5f:points[i];
            Vector3 p=camera.WorldToViewportPoint(renderer.transform.TransformPoint(local));
            return new Vector2(p.x*1440,(1-p.y)*600);
        }
    }

    internal sealed partial class WorldPerformer
    {
        internal Vector2 SleevePixel(Camera camera,int hand,bool wrist)=>rig.SleevePixel(camera,hand,wrist);

        // 게임에서 실제 제출한 몸통, 얼굴, 소매, 악기를 프레임별로 검증한다. 카메라 위치와 상태 배지는 제외한다.
        internal int RehearsalSample()
        {
            if(!OnStage || Moving || gear==null || part!=gear.Part || !AtMainPart ||
               artist.gameObject.layer!=(gear.Recording?AgencyWorld.RecordingLayer:AgencyWorld.RehearsalLayer) || !float.IsFinite(gear.ContactError) ||
               gear.ContactError>.0002f)
                throw new InvalidOperationException($"Rehearsal actor {ArtistId}, part={part}, contact={gear?.ContactError}");
            var hash=new HashCode();
            hash.Add(root.localPosition);
            hash.Add(portrait.GetVector(Expression));
            if(part!=0)hash.Add(portrait.GetFloat(ScreenFocus));
            foreach(var vertex in c2Body)hash.Add(vertex);
            rig.CheckArmReach(part);
            rig.SampleSleeves(ref hash);
            hash.Add(gear.MotionSample());
            return hash.ToHashCode();
        }

        internal WorkshopPose CheckDeskFace()
        {
            var pose=rig.SampledDesk;
            var face=portrait.GetVector(Expression);
            if(!OnStage || Station?.Action!=RoomAction.Laptop || face.x!=pose.Blink ||
               face.y!=pose.Scan || portrait.GetFloat(ScreenFocus)!=pose.Focus)
                throw new InvalidOperationException($"Workshop face lost sync, artist {ArtistId}");
            return pose;
        }
        internal void CheckOverviewArt()
        {
            if (Singing) return;
            if (gear!=null && gear.Part is 1 or 4)gear.CheckKeyboard();
            if (Station?.Action==RoomAction.Laptop)Station.CheckLaptop();
            var art = Resources.Load<Texture2D>(walkCell>=0 ? WalkPath+Cast[identity] : AgencyWorld.Art + "Band/" + Cast[identity]);
            var block = new MaterialPropertyBlock();
            artist.GetPropertyBlock(block);
            if (!OnStage || !artist.enabled || !art || block.GetTexture(MainTex) != art)
                throw new InvalidOperationException("Unexpected overview artwork for " + Cast[identity]);
        }

        // 실제 메시로 눈썹선 아래 변형을 검증한다. 숙이기, 고개 돌리기, 박자 타기에서도 얼굴 전체는 이동과 회전만 허용한다.
        internal void CheckPortrait()
        {
            if(!OnStage || Singing) return;
            if(walkCell>=0)
            {
                if(walkFilter.sharedMesh!=walkMesh || walkCast!=identity || !(Moving || Crossing))
                    throw new InvalidOperationException("Incorrect C2 walk layer "+Cast[identity]);
                return;
            }
            int first=BrowRow*2;
            Vector3 right=(points[first+1]-points[first]).normalized;
            Vector3 down=new(right.y,-right.x,0);
            for(int i=first;i<=JawRow*2+1;i++)
            {
                Vector2 uv=source[i]-source[first];
                Vector3 expected=right*(uv.x*1024*PortraitFit[identity].width)-down*(uv.y*1536);
                float error=((points[i]-points[first])/Unit-expected).magnitude;
                if(!float.IsFinite(error) || error>.01f)
                    throw new InvalidOperationException($"Face deformation {Cast[identity]} vertex={i} error={error}px");
            }
        }
    }

    internal sealed partial class RainFacility
    {
        internal void CheckDeskMotion(WorldPerformer[] artists)
        {
            // 원화 셰이더에 전달된 매개변수로 전체 화면을 프레임별 검증한다. 멤버 목록의 정렬 순서에 의존하지 않는다.
            foreach(var actor in artists)
            {
                int i=actor.ArtistId;
                var pose=actor.CheckDeskFace();
                if(material.GetVector(Cast)[i]!=1 || material.GetVector(DeskFocus)[i]!=pose.Focus ||
                   material.GetVector(DeskScan)[i]!=pose.Scan || material.GetVector(Blink)[i]!=pose.Blink ||
                   material.GetVector(DeskBreath)[i]!=pose.Breath || material.GetVector(Gesture)[i]!=pose.Gesture)
                    throw new InvalidOperationException($"Detail motion lost sync, artist {i}");
            }
        }
    }

    internal sealed partial class SessionGear
    {
        internal void CheckKeyboard()=>CheckDeck(deck,keys,keys[3].TransformPoint(tips[3]));

        internal int MotionSample()
        {
            var hash=new HashCode();
            Add(root);
            return hash.ToHashCode();
            void Add(Transform t)
            {
                hash.Add(t.localPosition);
                hash.Add(t.localRotation);
                hash.Add(t.localScale);
                for(int i=0;i<t.childCount;i++)Add(t.GetChild(i));
            }
        }

        internal static void CheckDeck(Transform board,Transform[] keys,Vector3 playingEnd)
        {
            // 설정된 회전 각도만 읽지 않고 실제 건반 방향, 양손의 영역, 접촉 위치를 확인한다.
            if (board.forward.z>=0 || board.up.y<=0 || playingEnd.z<=board.position.z ||
                keys[KeyboardLayout.NoteBank(0)].position.x>=keys[KeyboardLayout.NoteBank(1)].position.x)
                throw new InvalidOperationException("Reversed keyboard "+board.name);
        }
    }

    internal sealed partial class RoomStation
    {
        internal void CheckPlanningFront()
        {
            if(Owner<0)return;
            if(Owner==2)
            {
                // 펜 끝은 종이 중앙선 양쪽을 오가며 들어 올릴 때도 종이 범위 안에 있다.
                var tip=root.parent.InverseTransformPoint(readingProp.position);
                if(Mathf.Abs(tip.x-Seat.x)>PlanningDesk.PageWidth*.5f ||
                    Mathf.Abs(tip.z-PlanningDesk.PageZ)>PlanningDesk.PageDepth*.5f ||
                    tip.y<PlanningDesk.Top(tip.z)+.031f)
                    throw new InvalidOperationException("Pencil outside the writing surface");
                return;
            }
            var item=Owner==1 ? root.parent.Find("Office.ContractLaptop") : readingProp;
            if(item==null || Mathf.Abs(item.position.x-root.position.x)>.0001f ||
                Vector3.Dot(item.right,root.right)<.99999f)
                throw new InvalidOperationException("Planning prop off centre "+Owner);
            if(Owner==1)
            {
                var keys=root.parent.Find("Office.ContractKeyboard").GetComponent<MeshRenderer>();
                if(Mathf.Abs(keys.bounds.center.x-root.position.x)>.0001f)
                    throw new InvalidOperationException("Keyboard and screen do not line up");
            }
        }

        internal bool HasPlanningProp=>readingProp!=null && readingProp.gameObject.activeInHierarchy;
    }

    // 에디터에서만 임시 인원과 씬을 구성한다. 실제 렌더링 경로로 작업실 상세와 전체 화면을 비교한다.
    public sealed partial class AgencyWorld
    {
        public static void C2Stills() => CaptureC2(false);
        public static void C2Reel() => CaptureC2(true, "", 30);

        public static void CaptureC2(bool motion, string only = "", int fps = 24)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || fps < 1 || fps > 60)
                throw new InvalidOperationException("Use edit mode at 1–60 frames per second");
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../.aibridge/tmp/c2-overview"));
            Directory.CreateDirectory(dir);
            var old = RenderTexture.active;
            var host = new GameObject("C2 overview review", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
            var world = host.AddComponent<AgencyWorld>();
            try
            {
                var area = (RectTransform)host.transform;
                area.sizeDelta = new Vector2(1440, 600);
                var a = new Agency { rooms = new[] { 2, 2, 2, 2, 2 }, guided = false };
                for (int id = 0; id < 4; ++id)
                    a.artists.Add(new Artist { id = id, name = Agency.Names[id] });
                a.Together(15, 12);
                world.Init(area, a);
                // 기존 전체 화면 씬과 임시 카메라가 서로 덮어쓰지 않도록 한다.
                world.stage.gameObject.hideFlags = HideFlags.HideAndDontSave;
                world.stage.position = new Vector3(1024, 0, 0);
                world.Playback = host.AddComponent<AlbumPlayer>();
                world.ReviewSky = new AgencySky(17.5f);
                world.RecordOverview(dir, motion, only, fps);
            }
            finally
            {
                RenderTexture.active = old;
                world.ReleaseOverview();
                DestroyImmediate(host);
            }
        }

        void ReleaseOverview()
        {
            Application.lowMemory -= DropCache;
            rain?.Dispose();
            rain=null;
            facility?.Dispose();
            facility=null;
            if (lens != null) lens.targetTexture = null;
            if (image != null) image.texture = null;
            FreeTarget(ref spare);
            FreeTarget(ref surface);
            if (stage == null) return;
            // 동적 메시는 씬 에셋이 아니다. 이번에 생성한 비영속 메시만 해제한다.
            foreach (var f in stage.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null && !EditorUtility.IsPersistent(f.sharedMesh))
                    DestroyImmediate(f.sharedMesh);
            foreach (var r in stage.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial != null && !EditorUtility.IsPersistent(r.sharedMaterial))
                    DestroyImmediate(r.sharedMaterial);
            DestroyImmediate(stage.gameObject);
        }

        void RecordOverview(string folder, bool motion, string only, int fps)
        {
            const int width = 1440, pixelsHigh = 600;
            var clips = new HashSet<string>((only ?? "").Split(','), StringComparer.OrdinalIgnoreCase);
            var frame = new Texture2D(width, pixelsHigh, TextureFormat.RGB24, false);
            var target = RenderTexture.GetTemporary(width, pixelsHigh, 0, RenderTextureFormat.ARGB32);
            int count = 0;
            int musicStart = 4;
            var actors = agency.artists.ToArray();
            int[,] samples=null;
            string log = Path.Combine(folder, motion ? "reel.txt" : "stills.txt");
            using var notes = new StreamWriter(log) { AutoFlush = true };
            notes.WriteLine($"ARTIST ON / Unity {Application.unityVersion} / {EditorUserBuildSettings.activeBuildTarget}");
            notes.WriteLine($"{width}x{pixelsHigh} RGB24, bottom row first, {fps} fps; continuous theme starting at 4s");
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    var src = Resources.Load<Texture2D>(Art + "Band/" + new[] { "Haram", "Sage", "Plum", "Navy" }[i]);
                    if (!src) throw new InvalidOperationException("Missing overview texture " + i);
                    notes.WriteLine($"{i} {AssetDatabase.GetAssetPath(src)} {src.width}x{src.height} {src.imageContentsHash}");
                }

                // 타임라인과 내보낸 영상은 같은 테마곡을 공유한다. 특정 구간을 재촬영해도 기존 박자를 유지한다.
                Shot("home", -1, 3, 1.2f);
                Shot("office", 0, 4, 1.35f);
                Shot("tired", 0, 4, 1.2f);
                Shot("workshop", 1, 4, 1.65f);
                for (int i = 1; i < 4; ++i) Shot("workshop" + i, 1, 3, 1.1f, variation: i, mask: (1<<i)-1);
                Shot("arrival", 2, 4, 1.1f);
                Shot("practice0", 2, 5, 1.1f);
                if(clips.Contains("bandRoom") || clips.Contains("bandDetail") || clips.Contains("bandBuilding"))
                {
                    int savedMusic=musicStart;
                    musicStart=32;
                    Shot("bandRoom",2,10,1.1f);
                    musicStart=32;
                    Shot("bandDetail",2,10,1.1f,sheet:true);
                    musicStart=32;
                    Shot("bandBuilding",-1,5,1.1f);
                    musicStart=savedMusic;
                }
                Shot("left", 2, 4, .8f, zoom: -1, mask: 3);
                Shot("right", 2, 4, 1.2f, zoom: 1, mask: 12);
                for (int i = 1; i < 6; ++i) Shot("practice" + i, 2, 3, .8f, variation: i);
                Shot("exit", 2, 3, .8f);
                Shot("recording", 3, 4, 2.25f);
                Shot("closeMic", 3, 4, 1.6f, zoom: -1, mask: 3);
                for (int i = 1; i < 4; ++i) Shot("recording" + i, 3, 3, 1.1f, variation: i);
                Shot("lounge", 4, 5, 2.4f);
                Shot("closeMug", 4, 4, 2.5f, zoom: -1, mask: 7);
                Shot("props", 4, 4, 1.7f, offset: 6.1f);
                Shot("game", 4, 3, 1.2f, offset: 17.1f, mask: 8);
                Shot("visit", 4, 13, 2.3f, offset: 5, mask: 4);
                if (!motion || !string.IsNullOrEmpty(only))
                {
                    musicStart=4;
                    Shot("typingRoom",1,6,1.47f);
                    Shot("typingSage",1,4,1.25f,zoom:-1);
                    Shot("typingNavy",1,4,1.53f,zoom:1);
                    Shot("typingDetail",1,6,1.47f,sheet:true);
                    Shot("typingBuilding",-1,6,1.47f);
                    musicStart=4;
                    Shot("rowDetail",1,4,1.47f,sheet:true);
                    Shot("rowFull",1,5,1.47f);
                    Shot("rowLeft",1,4,1.25f,zoom:-1);
                    Shot("rowRight",1,4,1.53f,zoom:1);
                    Shot("rowSolo",1,2,1.4f,variation:1,mask:2);
                    Shot("rowPair",1,2,1.35f,variation:2,mask:9);
                    Shot("rowTrio",1,2,1.32f,variation:3,mask:7);
                    Shot("rowAll",1,4,1.57f,variation:2);
                    if(!motion)
                    {
                        Shot("rowBuilding",-1,1,1.36f);
                        Shot("rowEmpty",1,1,.74f,mask:0);
                        Shot("rowDetailEmpty",1,1,.74f,mask:0,sheet:true);
                        Shot("rowDetailSage",1,1,.74f,mask:2,sheet:true);
                        Shot("rowDetailNavy",1,1,.74f,mask:8,sheet:true);
                        Shot("rowDetailPair",1,1,.74f,mask:9,sheet:true);
                        Shot("rowDetailLeft",1,1,.74f,mask:3,sheet:true);
                    }
                    // 회의 테이블과 건반을 개별 재생할 때 전체 화면 3초 이후부터 이어 재생해 음악 시간을 연속적으로 유지한다.
                    musicStart=7;
                    Shot("meeting", 0, 5, 1.35f);
                    Shot("planningLeft", 0, 4, .98f, zoom:-1);
                    Shot("planningRight", 0, 4, 1.21f, zoom:1);
                    Shot("planningSolo", 0, 3, 1.35f, mask:4);
                    Shot("keysPiano", 2, 4, .74f, zoom:-1, mask:2);
                    Shot("keysSynth", 2, 3, 1.1f, variation:1, zoom:-1, mask:5);
                    Shot("laptop", 1, 4, 1.6f, variation:1, zoom:-1, mask:2);
                    Shot("planningEarly", 0, 3, 1.35f, mask:3);
                    Shot("planningLate", 0, 3, 1.35f);
                    Shot("camera", 4, 4, 1.7f, offset: 6.1f, variation: 1);
                    Shot("maracas", 4, 4, 1.7f, offset: 6.1f, variation: 2);
                    for (int i = 0; i < 4; i++)
                        if (i != 2) Shot("visit" + i, 4, 13, 2.3f, offset: 5, mask: 1 << i);
                }
                if(!motion && string.IsNullOrEmpty(only))
                {
                    // 각 업그레이드 단계에서 모든 배정 조합을 순회한다. 빈자리에는 손에 든 소품이 남지 않는지 별도로 검사한다.
                    VerifyFurnishings();
                    notes.WriteLine("INTERIOR PASS 4 rooms x 3 levels");
                    Focus(0,false);
                    for(int level=1;level<=3;level++)
                    for(int mask=0;mask<16;mask++)
                    {
                        agency.rooms[0]=agency.rooms[1]=level;
                        agency.staff[0]=mask%2==0 ? -1 : 0;
                        agency.staff[1]=(mask&2)==0 ? -1 : 0;
                        foreach(var a in actors)
                        {
                            a.rest=0;
                            a.job=(mask&(1<<a.id))!=0 ? 0 : 1;
                        }
                        Refresh();
                        RenderFrame(100+level*16+mask);
                        for(int i=0;i<4;i++)
                        {
                            var seat=stations[0,i];
                            bool present=(mask&(1<<i))!=0;
                            if(seat==null || seat.Level!=level || seat.Owner!=(present?i:-1) ||
                               seat.HasPlanningProp!=(present && i!=1) ||
                               seat.Seat!=WorldPerformer.Seat(0,i))
                                throw new InvalidOperationException($"Office seat level={level} mask={mask} id={i}");
                            seat.CheckPlanningFront();
                            var desk=stations[1,i];
                            desk?.CheckLaptop();
                            if(desk==null || desk.Level!=level || desk.Owner!=(present?-1:i) ||
                               desk.Seat!=WorldPerformer.Seat(1,i) || desk.Action!=RoomAction.Laptop ||
                               desk.Seat.z!=0 || desk.Sit<150)
                                throw new InvalidOperationException($"Workshop seat level={level} mask={mask} id={i}");
                        }
                        if(mask==0)VerifyRoomActions(1);
                    }
                    // 동일한 업무 배정에서 전체 화면과 상세 화면의 멤버는 각자 자신의 좌석만 차지해야 한다.
                    Focus(1,false,true);
                    for(int level=1;level<=3;level++)
                    for(int mask=0;mask<16;mask++)
                    {
                        agency.rooms[1]=level;
                        foreach(var a in actors)a.job=(mask&(1<<a.id))!=0?1:0;
                        Refresh();
                        RenderFrame(500+level*80+mask*4);
                        VerifyFacility(1,level,mask,false);
                    }
                    // 연속 재배정 또는 이동 중 돌아설 때 이동 중인 멤버가 책상 뒤에 동시에 나타나면 안 된다.
                    for(int step=0;step<=35;step++)
                    {
                        if(step is 0 or 7 or 11)
                        {
                            foreach(var a in actors)a.job=step==7?1:0;
                            Refresh();
                        }
                        RenderFrame(802+step*.1f);
                        if(step is 5 or 9 or 14)VerifyFacility(1,3,0,true);
                        if(step==35)VerifyFacility(1,3,0,false);
                    }
                    notes.WriteLine("DETAIL PASS 3 levels x 16 attendance masks, release and return");

                    notes.WriteLine("WORKSHOP PASS 3 levels x 16 attendance masks, seated row, front laptop, owner and mug");
                    notes.WriteLine("FRONT PASS book, laptop, keyboard and tablet centred. Pencil on page.");
                    notes.WriteLine("SEATS PASS 3 levels x 16 attendance masks");
                }
                if (count == 0) throw new ArgumentException("Unknown C2 scene selection " + only);
                notes.WriteLine($"PASS {count} clips");
                Debug.Log($"C2 OVERVIEW PASS clips={count} movie={motion} output={folder}");
            }
            finally
            {
                RenderTexture.ReleaseTemporary(target);
                DestroyImmediate(frame);
            }

            void Shot(string label, int room, int seconds, float still, int variation = 0, float offset = 0, int mask = 15, int zoom = 0, bool sheet = false)
            {
                int music=musicStart;
                musicStart+=seconds;
                if (!string.IsNullOrEmpty(only) && !clips.Contains(label)) return;
                agency.rooms[1]=label=="rowSolo" ? 1 : label=="rowAll" ? 3 : 2;
                agency.rooms[0]=label=="planningEarly" ? 1 : label=="planningLate" ? 3 : 2;
                agency.staff[0]=agency.staff[1]=label is "meeting" or "planningLate" ? 0 : -1;
                bool arrival = label == "arrival", exit = label == "exit";
                // 상세 화면과 전체 화면은 동일한 동작 시계를 사용해 시선, 눈 깜박임, 호흡을 프레임별 비교한다.
                float start = sheet && label!="typingDetail" && label!="bandDetail" ? 36+count*8 : 36;
                // 실제 개인 소품 조작 시간대를 선택한다. 네 번째 멤버는 소파 왕복을 끝낸 뒤에 게임기를 조작한다.
                if (label is "props" or "game" or "camera" or "maracas")
                {
                    int id = label == "game" ? 3 : variation;
                    for (int i = 0; i < 288; i++)
                    {
                        start = 36 + .25f * i;
                        if (PerformanceRig.Prop(id, start + offset - .9f) == id &&
                            PerformanceRig.Prop(id, start + offset + seconds + .9f) == id &&
                            PerformanceRig.Pause(start + offset + still, id, 7) > .85f) break;
                    }
                    if (PerformanceRig.Prop(id, start + offset + still) != id)
                        throw new InvalidOperationException("No personal prop window for " + id);
                }
                foreach (var person in people) person.Hide();
                agency.artists.Clear();
                for (int i = 0; i < 4; i++)
                {
                    int id = room == 1 || room == 3 ? (i + variation) % 4 : i;
                    var artist = actors[id];
                    artist.rest = 0;
                    artist.job = exit ? 2 : 0;
                    artist.session = (artist.Main + (room == 2 ? variation : 0)) % 6;
                    artist.energy = label == "tired" ? 10 : room == 4 ? 42 : 102;
                    agency.artists.Add(artist);
                }
                Focus(room, false);
                // 손 클로즈업도 전체 화면 렌더링 경로를 사용하며 화면 가장자리의 잘린 상태 배지는 가린다.
                idle=label is "keysPiano" or "laptop" or "rowLeft" or "rowRight" or "typingSage" or "typingNavy";
                manual = false;
                height = 0;
                Refresh();
                Playback.SampleOverviewTrack(music);
                RenderFrame(start - .25f);

                // 입퇴장 장면 외에는 시작 시 멤버가 이미 자리에 있어야 하며 문에서 악기까지 이동을 실행하지 않는다.
                if (!arrival && !exit) foreach (var person in people) person.Hide();
                foreach (var a in actors)
                {
                    a.job = label=="bandBuilding" ? 2 : label is "rowBuilding" or "typingBuilding" ? 1 : room < 0 ? new[] { 0, 1, 3, 4 }[a.id] :
                            arrival ? 0 : exit ? 2 : ((1 << a.id) & mask) != 0 ? room : room==0 ? 1 : 0;
                    if (a.job == 4) a.rest = 30;
                }
                Refresh();
                if(sheet)Focus(room,false,true);
                // 클로즈업의 나머지 멤버는 기획실에 남겨 옆자리 인물이 화면 가장자리에서 잘리는 것을 방지한다.
                manual = true;
                float extent = zoom != 0 ? (room == 3 ? 3.86f : 3.52f) : arrival || exit ? 5.32f : 4.97f;
                Vector2 framing = room == 3 ? (zoom != 0 ? new Vector2(-.84f, 1.73f) : new Vector2(.22f, 1.81f)) :
                    zoom != 0 ? new Vector2(zoom * 1.99f, 1.53f) : new Vector2(0, 1.93f);
                if (room==0 && zoom!=0)
                {
                    extent=2.99f;
                    framing=new Vector2(zoom*2.58f,1.395f);
                }
                if (room==1 && zoom!=0)
                {
                    extent=2.65f;
                    framing=new Vector2(zoom*2.74f,1.20f);
                }
                if(label is "typingSage" or "typingNavy")
                {
                    extent=1.76f;
                    framing=new Vector2(zoom*3.6f,1.54f);
                }
                if (label is "keysPiano" or "laptop" or "keysSynth")
                {
                    extent=label=="keysSynth" ? 3.45f : 2.244f;
                    float x=label=="laptop" ? WorldPerformer.Seat(1,1).x : label=="keysSynth" ? -2.34f : -3.54f;
                    framing=new Vector2(x,label=="laptop" ? 1.54f : 1.595f);
                }
                Vector2 aim = room < 0 ? buildingCentre : (Vector2)rooms[room].localPosition + framing;
                if (room < 0) extent = fit;
                centre = planned = aim;
                height = plannedHeight = extent;
                RenderFrame(start);
                bool secondWave = false;
                int n = motion ? seconds * fps : 1;
                if(label=="bandRoom" && clips.Contains("bandBuilding"))
                    samples=new int[n,people.Length];
                using var stream = motion ? File.Create(Path.Combine(folder, label + ".rgb")) : null;
                using var trace = motion && label=="typingRoom" ? new StreamWriter(Path.Combine(folder,"typing.csv")) : null;
                trace?.WriteLine("frame,actor,hand,cuffX,cuffY,shoulderX,shoulderY");
                var origin=trace==null?null:new Vector2[8];
                for (int f = 0; f < n; f++)
                {
                    float t = motion ? f / (float)fps : still;
                    if ((arrival || exit) && f == 0) MoveGroup(0, start);
                    if ((arrival || exit) && !secondWave && t >= .92f)
                    {
                        secondWave = true;
                        MoveGroup(1, start + .92f);
                    }
                    float now = start + offset + t;
                    // 각 샘플의 박자와 프레임 순서를 일치시키며 현재 에디터 프레임률에 의존하지 않는다.
                    Playback.SampleOverviewTrack(music + t);
                    nextFrame = 0;
                    centre = planned = aim;
                    height = plannedHeight = extent;
                    RenderFrame(now);
                    if (RainVisible!=sheet || surface == null || !surface.IsCreated() || !image.enabled)
                        throw new InvalidOperationException("Unexpected render path " + label);
                    if(sheet && f==0)
                    {
                        if(room==2)
                        {
                            VerifyPracticeSet();
                            rain.CheckBandRoom();
                        }
                        else VerifyFacility(1,agency.rooms[1],mask,false);
                    }
                    if(label=="typingDetail")facility.CheckDeskMotion(people);
                    if(label is "bandRoom" or "bandBuilding")
                        foreach(var actor in people)
                        {
                            int sample=actor.RehearsalSample();
                            if(samples==null)continue;
                            if(label=="bandRoom")samples[f,actor.ArtistId]=sample;
                            else if(samples[f,actor.ArtistId]!=sample)
                                throw new InvalidOperationException($"Rehearsal motion mismatch {label} artist={actor.ArtistId} frame={f}");
                        }
                    if(trace!=null)
                        foreach(var actor in people)
                        for(int hand=0;hand<=1;hand++)
                        {
                            var a=actor.SleevePixel(lens,hand,true);
                            var b=actor.SleevePixel(lens,hand,false);
                            int index=actor.ArtistId*2+hand;
                            if(f==0)origin[index]=a;
                            if(!float.IsFinite(a.x+a.y+b.x+b.y) || Vector2.Distance(origin[index],a)>.10f)
                                throw new InvalidOperationException($"Typing cuff moved, actor {actor.ArtistId}, hand {hand}, frame {f}");
                            trace.WriteLine(FormattableString.Invariant($"{f},{actor.ArtistId},{hand},{a.x:F4},{a.y:F4},{b.x:F4},{b.y:F4}"));
                        }
                    if (!sheet) foreach (var p in people)
                    {
                        if(f==0 && p.OnStage) p.CheckOverviewArt();
                        p.CheckPortrait();
                    }
                    var saved = RenderTexture.active;
                    Graphics.Blit(surface, target);
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0, 0, width, pixelsHigh), 0, 0, false);
                    RenderTexture.active = saved;
                    if (motion)
                    {
                        var data = frame.GetRawTextureData();
                        stream.Write(data, 0, data.Length);
                    }
                    else File.WriteAllBytes(Path.Combine(folder, label + ".png"), frame.EncodeToPNG());
                }
                notes.WriteLine($"{label} frames={n} offset={offset} start={start} music={music}s overview={!sheet}");
                if(label=="typingDetail")notes.WriteLine($"POSE PASS {people.Length} artists x {n} frames");
                if(samples!=null && label=="bandBuilding")
                    notes.WriteLine($"REHEARSAL SYNC PASS {label} {people.Length} artists x {n} frames");
                if(label=="bandDetail")
                {
                    if(motion)CheckRainMusic();
                    notes.WriteLine($"ENSEMBLE PASS painted seats {people.Length} artists x {n} frames");
                }
                if (!motion && zoom == 0)
                {
                    if (label.StartsWith("practice", StringComparison.Ordinal) || label=="bandRoom")
                    {
                        VerifyHands();
                        foreach (var p in people)
                            notes.WriteLine($"  HAND PASS actor={p.ArtistId} part={p.Part}");
                    }
                    if (room == 0 || room == 1 || room == 3 || room == 4)
                    {
                        VerifyRoomActions(room);
                        foreach (var p in people)
                            if (p.Room == room && p.Station != null)
                                notes.WriteLine($"  FIXTURE PASS actor={p.ArtistId} role={p.Station.Action} checks={p.Station.Contacts} maxError={p.Station.Error:F7}");
                    }
                }
                count++;

                void MoveGroup(int group, float when)
                {
                    foreach (var a in actors)
                        if (a.id % 2 == group) a.job = arrival ? 2 : 0;
                    Refresh();
                    RenderFrame(when);
                }
            }
        }
    }
}
#endif
