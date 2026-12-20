using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Physical room coordinates. Contacts include raised floors, rugs and booth.
    internal sealed partial class WorldPerformer
    {
        static readonly Vector3[,] Seats =
        {
            { new(1.60f,.067f,.42f), new(-3.62f,.033f,.67f), new(-1.46f,.034f,.83f), new(4.12f,.034f,-2.12f) },
            { new(-1.54f,.063f,-.68f), new(1.42f,.063f,-.52f), new(-3.67f,.063f,-1.81f), new(3.65f,.063f,-1.81f) },
            { new(-1.25f,.028f,-.25f), new(-3.85f,.028f,-2.42f), new(.68f,.028f,-1.45f), new(2.78f,.028f,-1.45f) },
            { new(-3.343f,.196f,1.645f), new(1.656f,.065f,-.572f), new(-1.51f,.028f,-1.93f), new(4.87f,.028f,-2.41f) },
            { new(-2.02f,.045f,.84f), new(-3.73f,.045f,.84f), new(.47f,.057f,-1.59f), new(3.94f,.035f,-1.12f) }
        };
        internal static Vector3 Seat(int room, int number) => Seats[room, number];

        static readonly string[] Cast = { "Haram", "Sage", "Plum", "Navy" };
        static readonly string[] Activities = { "mic", "piano", "strings", "drum", "synth", "bass", "briefcase", "headphones", "calendar" };
        // Transparent gap underneath each pair of shoes, measured on 1024x1536 originals.
        static readonly float[] Feet = { 1529, 1507, 1523, 1518 };
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        // Follow the jacket edge between shoulder and hip. Unused painted
        // sleeves disappear behind the two articulated arms, without modifying
        // the source textures used by the artist sheet and other screens.
        static readonly int[] Band = { 0, 375, 423, 450, 505, 578, 654, 745, 838, 895, 950, 1005, 1080, 1120, 1240, 1400, 1536 };
        static readonly int[,] Left =
        {
            { 0,0,0,0,0,340,370,372,347,350,350,350,350,310,0,0,0 },
            { 0,0,60,265,303,353,363,332,219,200,0,0,0,0,0,0,0 },
            { 0,0,0,0,300,362,385,374,374,370,365,360,352,0,0,0,0 },
            { 0,0,0,200,340,366,365,363,343,328,303,0,0,0,0,0,0 }
        };
        static readonly int[,] Right =
        {
            { 1024,1024,1024,1024,1024,698,684,677,690,687,686,686,688,728,1024,1024,1024 },
            { 1024,1024,1024,1024,1024,714,656,661,668,709,798,1024,1024,1024,1024,1024,1024 },
            { 1024,1024,1024,1024,728,656,644,651,654,654,660,663,675,1024,1024,1024,1024 },
            { 1024,1024,1024,864,714,681,671,676,714,767,1024,1024,1024,1024,1024,1024,1024 }
        };
        const int Rows = 16;
        const float Height = 2.69f;
        const float Unit = Height / 1536;
        readonly PerformanceRig rig;
        readonly Vector2[] source = new Vector2[2 * (Rows+1)];
        int part = -1;
        bool Singing => Station==null && gear==null && part == 0 && (identity == 0 || identity == 2);
        float Floor => Singing ? (identity == 0 ? 1522 : 1508) : Feet[identity];
        readonly Transform root, tag;
        readonly Mesh body, disc, icon;
        readonly MeshRenderer artist, action;
        readonly MaterialPropertyBlock texture = new();
        readonly MaterialPropertyBlock portrait = new();
        static readonly int Expression = Shader.PropertyToID("_Expression");
        static readonly int Lip = Shader.PropertyToID("_Lip");
        static readonly int Eyes = Shader.PropertyToID("_Eyes");
        static readonly int Ends = Shader.PropertyToID("_Ends");
        static readonly int LT = Shader.PropertyToID("_LidLT"), LB = Shader.PropertyToID("_LidLB");
        static readonly int RT = Shader.PropertyToID("_LidRT"), RB = Shader.PropertyToID("_LidRB");
        static readonly int Skin = Shader.PropertyToID("_Skin");

        // 五个采样点跟随原画的上下眼线，避免闭眼时盖住刘海。最后两个为歌手专用姿势。
        readonly struct Face
        {
            readonly Vector4 eyes, lt, lb, rt, rb, ends, lip;
            readonly Vector3 skin;
            public Face(Vector4 eyes, Vector4 lt, Vector4 lb, Vector4 rt, Vector4 rb, Vector4 ends, Vector4 lip, Vector3 skin)
            {
                this.eyes=eyes; this.lt=lt; this.lb=lb; this.rt=rt; this.rb=rb;
                this.ends=ends; this.lip=lip; this.skin=skin/255f;
            }
            internal void Apply(MaterialPropertyBlock block)
            {
                block.SetVector(Eyes,eyes); block.SetVector(Ends,ends);
                block.SetVector(LT,lt); block.SetVector(LB,lb);
                block.SetVector(RT,rt); block.SetVector(RB,rb);
                block.SetVector(Lip,lip); block.SetVector(Skin,skin);
            }
        }
        static readonly Face[] Faces = {
            new(new(401,516,575,680),new(394,386,378,374),new(401,422,420,416),new(396,368,359,356),new(402,407,408,406),
                new(398,403,366,380),new(550,468,-.08f,44),new(253,196,164)),
            new(new(392,430,475,557),new(283,279,279,284),new(301,328,330,329),new(311,296,297,307),new(319,346,348,346),
                new(302,316,321,335),new(449,389,.23f,29),new(250,200,176)),
            new(new(393,498,554,660),new(338,330,323,319),new(351,366,367,365),new(346,315,306,303),new(353,361,361,358),
                new(345,354,315,329),new(526,417,-.03f,43),new(252,194,165)),
            new(new(385,415,448,527),new(246,243,242,243),new(259,270,273,271),new(235,219,217,218),new(241,256,256,249),
                new(248,256,222,236),new(448,323,.15f,27),new(253,197,175)),
            new(new(508,585,622,660),new(318,305,296,289),new(326,330,330,324),new(281,267,259,254),new(288,294,295,291),
                new(292,307,254,273),new(616,370,-.34f,35),new(253,202,177)),
            new(default,default,default,default,default,default,new(621,392,-.54f,25),new(252,194,165))
        };
        readonly Vector3[] points = new Vector3[2 * (Rows + 1)];
        int identity = -1, room = -1;
        float offset;
        internal int ArtistId { get; private set; }
        internal int Room => room;
        internal int Part => part;
        internal bool AtMainPart => member!=null && part==member.Main;
        internal bool OnStage => root.gameObject.activeSelf;
        internal Vector3 SeatPosition => seat;
        Vector3 seat, destination;
        int bay=-1, pending=-1;
        float started;
        internal bool Moving {get;private set;}
        const float ArriveSeconds=2.14f, DepartSeconds=1.72f;
        internal bool Departing => pending>=0;
        internal float VisitProgress(float time)
        {
            if (!Moving) return 1;
            return Departing ? 1-Mathf.Clamp01((time-started)/DepartSeconds)
                              : Mathf.Clamp01((time-started)/ArriveSeconds);
        }

        // Use the front aisle, then approach the playing side of the instrument.
        // Keep the framing anchored on the seat while the actor is travelling.
        float Approach(float now,out float step)
        {
            step=0;
            if(!Moving)return 1;
            bool leaving=Departing;
            float u=VisitProgress(now);
            if(leaving ? u<=0 : u>=1)
            {
                Moving=false;
                if(leaving)
                {
                    Assign(member,pending,destination,station:destinationStation);
                    stationTime=now;
                }
                else root.localPosition=seat;
                return 1;
            }
            Vector3 origin=seat-PracticeLayout.Foot(bay);
            Vector3 lane=origin+new Vector3(0,.028f,-2.79f);
            Vector3 side=seat+Vector3.right*((bay&1)==0?1.30f:-1.30f);
            Vector3 bend=new(side.x,lane.y,lane.z);
            Vector3 door=lane+Vector3.right*(bay<2?5.62f:-5.62f);
            float progress=Mathf.Clamp01(u/.84f);
            Vector3 floor=progress<.54f?Vector3.Lerp(door,bend,progress/.54f):
                progress<.85f?Vector3.Lerp(bend,side,(progress-.54f)/.31f):
                    Vector3.Lerp(side,seat,(progress-.85f)/.15f);
            step=Mathf.Sin(progress*12*Mathf.PI);
            root.localPosition=floor+Vector3.up*(.105f*Mathf.Abs(step));
            return leaving?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,1,u));
        }

        // Compare taps with the performer as projected into the rendered texture.
        // Small distant figures get a minimum target; neighbours resolve by distance.
        internal float TapDistance(Camera lens, Vector2 viewport, Vector2 frame)
        {
            if (!root.gameObject.activeSelf || !artist.enabled) return float.PositiveInfinity;
            Vector2 centre = lens.WorldToViewportPoint(root.position + Vector3.up * (Height * .5f));
            Vector2 delta = Vector2.Scale(viewport - centre, frame);
            float scale = frame.y / (2 * lens.orthographicSize);
            float radius = Mathf.Max(19, scale * .95f);
            float halfHeight = Mathf.Max(23, scale * 1.47f);
            bool onFigure = Mathf.Abs(delta.x) <= radius && Mathf.Abs(delta.y) <= halfHeight;
            Vector2 marker = lens.WorldToViewportPoint(tag.position);
            bool onBadge = tag.gameObject.activeSelf &&
                Vector2.Distance(Vector2.Scale(viewport - marker, frame), Vector2.zero) <= Mathf.Max(10, scale * .32f);
            return onFigure || onBadge ? delta.sqrMagnitude : float.PositiveInfinity;
        }

        public WorldPerformer(Transform scene, int index)
        {
            root = new GameObject("Performer " + (index + 1)).transform;
            root.SetParent(scene, false);
            root.gameObject.SetActive(false);
            var cut = Resources.Load<Material>(AgencyWorld.Art + "Artist");
            var matte = Resources.Load<Material>(AgencyWorld.Art + "Emblem");
            var shadow = Resources.Load<Mesh>(AgencyWorld.Art + "50-Shadow-Blend");
            AgencyWorld.Shape(root, "Foot contact", shadow, Resources.Load<Material>(AgencyWorld.Art + "50-Shadow-Blend"));
            body = Strip();
            artist = AgencyWorld.Shape(root, "Cartoon", body, cut);
            rig = new PerformanceRig(root, matte, Unit);
            disc = Badge();
            tag = AgencyWorld.Shape(root, "Activity", disc, matte).transform;
            icon = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            action = AgencyWorld.Shape(tag, "Symbol", icon, cut);
            action.transform.localPosition = Vector3.back * .008f;
            action.transform.localScale = Vector3.one * .28f;
        }

        static Mesh Strip()
        {
            var mesh = new Mesh { name = "Standing artist" };
            mesh.MarkDynamic();
            var vertices = new Vector3[(Rows + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var colors = new Color32[vertices.Length];
            var triangles = new int[Rows * 6];
            for (int i = 0; i <= Rows; i++)
            {
                int v = 2 * i, t = 6 * i;
                uv[v] = new Vector2(0, (float)i / Rows);
                uv[v+1] = new Vector2(1, (float)i / Rows);
                colors[v] = colors[v+1] = new Color32(255, 255, 255, 255);
                if (i == Rows) break;
                triangles[t] = v; triangles[t+1] = v+2; triangles[t+2] = v+1;
                triangles[t+3] = v+1; triangles[t+4] = v+2; triangles[t+5] = v+3;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(new Vector3(0, 1.32f, 0), new Vector3(2.16f, 3, .06f));
            return mesh;
        }

        static Mesh Badge()
        {
            const int sides = 24;
            var v = new Vector3[sides * 2 + 1];
            var c = new Color32[v.Length];
            var ix = new int[sides * 9];
            c[0] = new Color32(35, 45, 59, 255);
            for (int i = 0; i < sides; ++i)
            {
                float a = -2f * Mathf.PI * i / sides;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                int inner = 1 + i, next = 1 + (i + 1) % sides, t = i * 9;
                v[inner] = dir * .195f;
                v[inner+sides] = dir * .229f;
                c[inner] = c[0];
                c[inner+sides] = new Color32(246, 207, 148, 255);
                ix[t] = 0; ix[t+1] = inner; ix[t+2] = next;
                ix[t+3] = inner; ix[t+4] = inner+sides; ix[t+5] = next+sides;
                ix[t+6] = inner; ix[t+7] = next+sides; ix[t+8] = next;
            }
            return new Mesh { name = "Activity badge", vertices = v, colors32 = c, triangles = ix };
        }

        void TextureFor(MeshRenderer r, string resource)
        {
            var art = Resources.Load<Texture2D>(resource);
            if (!art)
            {
                var sprite = Resources.Load<Sprite>(resource);
                if (sprite) art = sprite.texture;
            }
            r.enabled = art != null;
            var block = r == artist ? portrait : texture;
            block.SetTexture(MainTex, art);
            r.SetPropertyBlock(block);
        }

        SessionGear gear;
        internal RoomStation Station {get;private set;}
        RoomStation destinationStation;
        float stationTime;
        Artist member;
        public void Assign(Artist artistData, int place, Vector3 floor, int performancePart=-1, SessionGear instrument=null, int slot=-1, float time=-1, RoomStation station=null)
        {
            bool same=OnStage && member==artistData && time>=0 && performancePart<0;
            if(same && room==2 && place!=2 && bay>=0)
            {
                if(pending<0)
                {
                    // Reverse a visit cancelled on the way in without jumping to the bench.
                    started=time-(1-VisitProgress(time))*DepartSeconds;
                    Moving=true;
                }
                pending=place;
                destination=floor;
                destinationStation=station;
                return;
            }
            if(same && slot>=0 && (room!=2 || pending>=0))
            {
                float t=pending>=0 && slot==bay?VisitProgress(time):0;
                started=time-t*ArriveSeconds;
                Moving=true;
            }
            else if(!same || slot<0 || bay!=slot)Moving=false;
            seat=floor;
            pending=-1;
            bay=slot;
            bool changedGear=(gear==null)!=(instrument==null) || Station!=station;
            if(!same || changedGear)stationTime=time;
            Station=station;
            destinationStation=null;
            gear=instrument;
            member=artistData;
            string name=member.name;
            int id=member.id, session=performancePart>=0?performancePart:member.session;
            ArtistId = id;
            int key = name switch
            {
                "윤하람" or "하람" => 0, "세이지" => 1, "플럼" => 2, "네이비" => 3,
                _ => Mathf.Clamp(id, 0, Cast.Length - 1)
            };
            int next = station?.Part ?? place switch { 0 => 8, 1 => 6, 4 => 7, _ => Mathf.Clamp(session, 0, 5) };
            if (identity != key || part != next || changedGear)
            {
                identity = key;
                part = next;
                offset = key * 1.71f;
                bool neutral = !Singing && (key == 0 || key == 2);
                Faces[Singing ? (key==0 ? 4 : 5) : key].Apply(portrait);
                TextureFor(artist, (neutral ? AgencyWorld.Art + "Band/" : "Cartoons/") + Cast[key]);
                TextureFor(action, "Icons/ic_" + Activities[part]);
                for (int i = 0; i <= Rows; i++)
                {
                    float v = 1 - Band[i]/1536f;
                    source[i*2] = new Vector2(Singing ? 0 : Left[key,i]/1024f,v);
                    source[i*2+1] = new Vector2(Singing ? 1 : Right[key,i]/1024f,v);
                }
                body.uv = source;
            }
            room = place;
            root.localPosition = floor;
            root.gameObject.SetActive(true);
        }

        public void Hide() => root.gameObject.SetActive(false);

        // 肩部和手臂使用同一位移。头部绕颈部转动，原画中手持麦克风的歌手则连同手臂绕腰转动。
        Vector3 Joint(int v, float y, float x, float h, float pivot, float sin, float cos)
        {
            float dx = 1024*source[v].x - 512;
            float dy = pivot - y;
            return new Vector3(x + dx*cos - dy*sin, h + dx*sin + dy*(cos-1), 0) * Unit;
        }

        public void Pose(float time, Quaternion facing, bool idle, float songBeat, MemberCue cue, float strength)
        {
            if (!root.gameObject.activeSelf) return;
            float grip=Approach(time,out float step);
            root.localRotation = facing;
            bool performing = part < 6;
            float rhythm = time * (room == 4 ? 1.1f : 2.03f) + offset;
            float breath = Mathf.Sin(1.86f * time + offset);
            float sway = Mathf.Sin(rhythm) * 9;
            float lift = 7 * breath;
            float roll = 0;
            var phrase = new PerformancePhrase(songBeat, identity, strength);
            float pause = performing ? 0 : PerformanceRig.Pause(time, identity, part);
            if (performing)
            {
                float pendulum = Mathf.Sin(phrase.Beat * Mathf.PI * .5f + offset);
                float pitch = Mathf.Sin(phrase.Beat * Mathf.PI - .25f);
                sway = (part == 3 ? 14 : 34) * pendulum + 9 * pitch;
                lift += (part == 0 ? 20 : 8) * phrase.Reach - (part == 3 ? 35 : 19) * phrase.Nod;
                roll = part switch {
                    0 => (identity == 2 ? -.084f : .074f) * (phrase.Reach - .42f) + .037f * pendulum,
                    2 => -.052f + .043f * pitch,
                    3 => .065f * pitch + .05f * phrase.Nod,
                    5 => .078f * pendulum - .054f * phrase.Nod,
                    _ => .041f * pendulum + .07f * phrase.Nod
                };
            }
            else
            {
                sway += pause * (part == 7 ? -10 : part == 6 ? -31 : 17);
                lift += pause * (part == 7 ? -22 : 14);
                roll = .019f * breath + pause * (part == 7 ? .046f : part == 6 ? .115f : -.088f);
            }
            float elapsed=Mathf.Max(0,time-stationTime);
            var active=Visit(ref elapsed,ref grip,ref step,out float seatWeight);
            if(active?.Action==RoomAction.Sofa)active.Settle(elapsed,seatWeight);
            float sit = seatWeight*(active?.Sit ?? (room == 4 ? 145 : gear!=null && (part is 1 or 3 or 4) ? 118*grip : 0));
            float cycle = Mathf.Repeat(time + identity*1.16f + .16f,3.35f + identity*.18f);
            float blink = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.074f,.21f,Mathf.Abs(cycle-.12f)));
            float smile = part==7 ? pause : performing ? phrase.Reach*.48f : pause*.54f;
            cue.React(this, ref sway, ref lift, ref roll, ref smile);
            if (AgencyWorld.Enhanced)
            {
                float reaction = cue.Lead==this ? cue.Reply : cue.Partner==this ? cue.Prompt : 0;
                CharacterActing.Sample(identity,member.energy,room==4,performing,
                    performing ? songBeat : time*1.16f+offset,reaction,
                    ref sway,ref lift,ref roll,ref smile,ref blink);
            }
            if (performing)
            {
                // 缩放肩部和头部的运动幅度，手脚触点和同伴提示的节拍不变。
                sway *= phrase.Gain;
                lift *= phrase.Gain;
                roll = Mathf.Clamp(roll*phrase.Gain,-.29f,.29f);
            }
            if(Moving || Crossing)
            {
                sway=Mathf.Lerp(step*30,sway,grip);
                roll=Mathf.Lerp(step*.053f,roll,grip);
                lift*=grip;
            }
            if(Station?.Action==RoomAction.Vocal)
            {
                sway=57+phrase.Reach*54+15*breath;
                lift=.65f*lift+7*Mathf.Sin(elapsed*3.1f);
                roll=-.028f-.042f*phrase.Reach+.029f*breath;
            }
            else if(Station?.Action==RoomAction.Mix)
            {
                float sweep=Mathf.Sin(elapsed*2.64f+1.31f);
                roll=.07f*sweep+.026f*breath;
                sway=-25*sweep+phrase.Nod*19;
                lift+=6*breath-13*phrase.Nod;
            }
            else if(Station?.Action==RoomAction.Midi)
            {
                float follow=Mathf.Sin(phrase.Beat*Mathf.PI*.5f);
                sway+=follow*19;lift-=phrase.Nod*19;
                roll=.048f*follow+.014f*breath;
            }
            else if(active?.Action==RoomAction.Vinyl)
            {
                float nod=active.VinylListening;
                sway=Mathf.Lerp(-44,54,Mathf.SmoothStep(0,1,Mathf.Repeat(elapsed,5.8f))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.8f,4.7f,Mathf.Repeat(elapsed,5.8f))))+nod*31*breath;
                roll=.048f*Mathf.Sin(elapsed*3)+nod*.055f*breath;
                lift=-10*breath-24*phrase.Nod*nod;
                smile=Mathf.Max(smile,.83f*nod);
                blink=Mathf.Max(blink,.93f*nod);
            }
            else if(active?.Action==RoomAction.Sofa)
            {
                float tilt=Station.ArmSide*(1-Station.Sip);
                lift=breath*7+15*Station.Sip;
                roll=-.055f*tilt-.08f*Station.Sip;
                sway=44*tilt+8*breath;
                blink=Mathf.Max(blink,Station.Sip);
                smile=Mathf.Max(smile,.68f*Station.Weight);
            }
            float sing = part==0 ? .5f+.5f*Mathf.Cos(songBeat*2*Mathf.PI+.23f) : 0;
            if (part==0) sing*=Mathf.Min(1f,phrase.Gain);
            if (part==7 && (Station==null || active?.Action==RoomAction.Sofa && Station.TeaPhase(elapsed)>=6))
            {
                int prop=PerformanceRig.Prop(identity,time);
                if (prop==4) blink=Mathf.Max(blink,pause);
                else
                {
                    float action = Mathf.Sin(time*(prop==2 ? 7.3f : 2.65f)+identity);
                    roll += prop==2 ? .095f*action : .034f*action;
                    lift += prop==2 ? 24*action : -12*pause;
                    if (prop==1) blink=Mathf.Max(blink,Mathf.InverseLerp(.88f,1,pause));
                }
            }
            portrait.SetVector(Expression,new Vector4(blink,part==0 ? 1-sing : 0,smile,1));
            artist.SetPropertyBlock(portrait);
            float foot = Floor;
            for (int i = 0; i <= Rows; i++)
            {
                float y = Band[i];
                float upper = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1350, 820, y));
                float x = upper * sway+(1-upper)*step*36;
                float h = foot - y + upper*lift - sit*Mathf.InverseLerp(1350, 950, y);
                float pivot = Singing ? 931 : 510;
                float turn = roll * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(pivot + 175, pivot - 105, y));
                float sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
                points[i*2] = Joint(i*2, y, x, h, pivot, sin, cos);
                points[i*2+1] = Joint(i*2+1, y, x, h, pivot, sin, cos);
            }
            body.SetVertices(points, 0, points.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            rig.Sample(identity, part, time, new Vector2(sway, sit-lift), foot, Singing, phrase, pause,gear,grip,room==4 && seat.z>0,active,elapsed);
            // The overhead stamina bar is the only status marker for the lounge.
            bool showActivity = !idle && room != 4;
            if (tag.gameObject.activeSelf != showActivity) tag.gameObject.SetActive(showActivity);
            if (showActivity) tag.localPosition = new Vector3(.44f, 2.81f + .045f * breath, -.065f);
        }

#if UNITY_EDITOR
        internal void VerifyStation()
        {
            var item=Station;
            item.BeginCheck();
            for(int i=0;i<48;i++)
                Pose(stationTime+i*.125f,Quaternion.identity,true,i*.25f,default,.76f);
            item.VerifyTravel();
            if(item.Contacts==0 || !float.IsFinite(item.Error) || item.Error>.0002f)
                throw new System.InvalidOperationException($"Contact {item.Action} errors={item.Error} contacts={item.Contacts}");
            Debug.Log($"FIXTURE PASS {item.Action} actor={ArtistId} level={item.Level} contacts={item.Contacts} error={item.Error:F7}");
        }

        internal int CheckHands()
        {
            if(gear==null)return 0;
            int contacts=0;
            float maxError=0;
            for(int k=0;k<32;k++)
            {
                Pose(20f+k*.125f,Quaternion.identity,true,k*.25f,default,.8f);
                contacts+=gear.Pressed;
                maxError=Mathf.Max(maxError,gear.ContactError);
            }
            if(contacts==0 || !float.IsFinite(maxError) || maxError>.0002f)
                throw new System.InvalidOperationException($"Hand contact part={part} count={contacts} error={maxError}");
            return contacts;
        }
#endif
        internal void Dispose()
        {
            rig.Dispose();
            Object.Destroy(body);
            Object.Destroy(disc);
        }
    }
}
