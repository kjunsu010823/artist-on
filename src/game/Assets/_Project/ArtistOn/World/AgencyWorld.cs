using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using Unity.Profiling;
using MusicTycoon.Core.UI.Kit;

namespace MusicTycoon.ArtistOn
{
    // The main UI owns the host. This component owns a separate, unlit 3D stage.
    // Its disabled camera only renders to the visible panel, never to the screen.
    [DisallowMultipleComponent]
    public sealed partial class AgencyWorld : MonoBehaviour
    {
        internal const int Layer = 30;
        internal const int RehearsalLayer = 29;
        internal const string Art = "AgencyWorld/";
        const float FloorHeight = 5.06f;
        // Construction order doubles as the permanent floor plan. Neither a
        // viewport rotation nor a close-up changes the location of a room.
        static readonly int[] Order = { 0, 2, 1, 4, 3 };
        const float RoomHalf = 6.25f;
        static readonly Quaternion Front = Quaternion.Euler(4f, 0, 0);
        const float SlabBottom=-.43f,SlabFront=-3.38f;
        const float ManualBottom=98f,FloorMargin=.16f;
        static float SlabY(float y)=>(Quaternion.Inverse(Front)*new Vector3(0,y+SlabBottom,SlabFront)).y;
        static readonly int FrameId = Shader.PropertyToID("_Frame");
        static readonly int FocusLightId = Shader.PropertyToID("_ArtistOnFocusLight");
        static readonly int RoofId = Shader.PropertyToID("_Roof");
        static readonly int ClimateId = Shader.PropertyToID("_Climate");
        static readonly int SkyTimeId = Shader.PropertyToID("_SkyTime");
#if UNITY_EDITOR
        internal AgencySky? ReviewSky { get; set; }
#endif
        readonly Transform[] rooms = new Transform[5];
        readonly Transform[] vacant=new Transform[6];
        int builtSlots,priorSlots;
        float raisingAt;
        bool raising;
        readonly StudioStaff staff=new();
        readonly int[] assigned = new int[5];
        readonly WorldPerformer[] people = new WorldPerformer[4];
        readonly MemberCue[] cues = new MemberCue[5];
        readonly int[] interiors=new int[5];
        readonly PracticeLayout practice=new();
        RainPractice rain;
        internal bool RainVisible { get; private set; }
        bool roomView;
        RainFacility facility;
        RoomAtmosphere atmosphere;
        MaterialPropertyBlock sky;

        Agency agency;
        internal AlbumPlayer Playback { get; set; }
        RawImage image;
        WorldGestures gestures;
        MeshRenderer dusk;
        Mesh parapet;
        Transform terrace;
        Transform stage;
        Camera lens;
        // Home and the member sheet alternate between two stable aspect ratios.
        RenderTexture surface, spare;
        bool allowSpare = true;
        int placedRooms = -1;
        static readonly ProfilerMarker CreateTarget = new("ArtistOn.World.CreateTarget");
        static readonly ProfilerMarker PlaceRooms = new("ArtistOn.World.PlaceRooms");
        static readonly ProfilerMarker RenderWorld = new("ArtistOn.World.Render");
        Vector2 centre, planned, buildingCentre, buildingSize;
        float height, plannedHeight, fit, nextFrame, lastFrame, frameTime;
        int focus = -1, follow = -1;
        bool idle, dirty, suspended, manual, interactive;

        public System.Action<int> ArtistTapped;
        public System.Action<int> RoomTapped;
        public bool Interactive
        {
            get => interactive && !idle;
            set
            {
                if (interactive == value) return;
                interactive = value;
                if (image) image.raycastTarget = Interactive;
                if (!Interactive && gestures) gestures.Cancel();
            }
        }

        public bool IsZoomed => manual || focus >= 0;
        internal int SelectedRoom => manual || roomView || follow >= 0 ? -1 : focus;

        // 메인 화면은 안전 영역 전체를 채운다. 건물 구도에만 플로팅 버튼 공간을 남기고 하늘과 지면은 화면 끝까지 채운다.
        float homeTop, homeSide, homeBottom;
        RectTransform dimLayer;
        readonly RectTransform[] outside=new RectTransform[4];
        Rect lastBoundary;

        // 세로 화면에는 인접 층도 보이므로 선택한 방 이외의 부분만 어둡게 처리한다. 오버레이는 핀치나 스와이프를 막지 않는다.
        void DrawHomeFocus(Rect area)
        {
            if(homeTop<=0 || SelectedRoom<0 || !TryRoomRect(SelectedRoom,out var rect))
            {
                if(dimLayer && dimLayer.gameObject.activeSelf)dimLayer.gameObject.SetActive(false);
                return;
            }
            if(!dimLayer)
            {
                dimLayer=Ui.Isolate(Ui.Fill(Ui.Node(image.rectTransform,"Room spotlight")));
                dimLayer.SetAsFirstSibling();
                for(int i=0;i<outside.Length;i++)
                    outside[i]=Ui.Shape(dimLayer,"Surround",null,new Color(.02f,.04f,.09f,.56f),Image.Type.Simple).rectTransform;
            }
            if(!dimLayer.gameObject.activeSelf)dimLayer.gameObject.SetActive(true);
            float left=Mathf.Round(Mathf.Clamp01(rect.xMin)*area.width);
            float right=Mathf.Round(Mathf.Clamp01(rect.xMax)*area.width);
            float top=Mathf.Round(Mathf.Clamp01(1-rect.yMax)*area.height);
            float bottom=Mathf.Round(Mathf.Clamp01(1-rect.yMin)*area.height);
            var box=Rect.MinMaxRect(left,top,right,bottom);
            if(lastBoundary==box)return;
            lastBoundary=box;
            Ui.Place(outside[0],0,0,area.width,top);
            Ui.Place(outside[1],0,bottom,area.width,area.height-bottom);
            Ui.Place(outside[2],0,top,left,box.height);
            Ui.Place(outside[3],right,top,area.width-right,box.height);
        }
        internal void HomeInsets(float top=0, float side=0, float bottom=0)
        {
            if (homeTop==top && homeSide==side && homeBottom==bottom) return;
            homeTop=top;
            homeSide=side;
            homeBottom=bottom;
            dirty=true;
        }

        float FrameHome(Vector2 span,float bottom,ref Vector2 midpoint)
        {
            Vector2 area=image.rectTransform.rect.size;
            float scale=Mathf.Min((area.x-2*homeSide)/span.x, (area.y-homeTop-bottom)/span.y);
            midpoint.y+=(homeTop-bottom)*.5f/scale;
            return area.y/scale;
        }

        public void ResetView()
        {
            roomView = false;
            focus = follow = -1;
            manual = false;
            dirty = true;
            nextFrame = 0;
        }

        // Bottom-left viewport coordinates, intentionally not clipped when
        // a room extends beyond the current zoom. Use the front slab as bounds.
        public bool TryRoomRect(int room, out Rect bounds)
        {
            bounds = default;
            if (!lens || height <= 0 || room < 0 || room >= rooms.Length ||
                (!Built(room) && !agency.Founding) || !rooms[room] || !rooms[room].gameObject.activeInHierarchy) return false;
            var origin = rooms[room].position;
            Vector2 min = lens.WorldToViewportPoint(origin + new Vector3(-RoomHalf, SlabBottom, SlabFront));
            Vector2 max = lens.WorldToViewportPoint(origin + new Vector3(RoomHalf, FloorHeight+SlabBottom, SlabFront));
            bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        // 클릭, 드래그 앤 드롭, 방 마스크는 동일한 실시간 투영을 사용한다. 오른쪽과 위쪽 경계는 인접 방에 속한다.
        internal int ProjectedRoom(Vector2 uv)
        {
            if(uv.x<0 || uv.x>=1 || uv.y<0 || uv.y>=1)return -1;
            for(int i=0;i<rooms.Length;i++)
                if(Built(i) && TryRoomRect(i,out var rect) && rect.Contains(uv))return i;
            return -1;
        }

        public void Init(RectTransform parent, Agency a)
        {
            if (stage != null) return;
            Application.lowMemory += DropCache;
            agency = a;
            sky = new MaterialPropertyBlock();
            var panel = new GameObject("Agency view", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            image = panel.GetComponent<RawImage>();
            image.raycastTarget = Interactive;
            gestures = panel.AddComponent<WorldGestures>();
            gestures.world = this;
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.enabled = false;

            stage = new GameObject("ARTIST ON • Diorama").transform;
            stage.position = new Vector3(512f, 0, 0);
            lens = new GameObject("Diorama camera").AddComponent<Camera>();
            lens.enabled = false;
            lens.transform.SetParent(stage, false);
            lens.orthographic = true;
            lens.transform.localRotation = Front;
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(.07f, .08f, .14f);
            lens.nearClipPlane = .1f;
            lens.farClipPlane = 100f;
            lens.allowHDR = false;
            lens.allowMSAA = false;
            lens.useOcclusionCulling = false;
            lens.cullingMask = (1 << Layer) | (1 << RehearsalLayer) | (1 << RecordingLayer);

            dusk = Shape(lens.transform, "Twilight", Resources.GetBuiltinResource<Mesh>("Quad.fbx"),
                Resources.Load<Material>(Art + "Backdrop"));
            dusk.transform.localPosition = Vector3.forward * 50f;
            for (int i = 0; i < people.Length; ++i) people[i] = new WorldPerformer(stage, i);
            dirty = true;
        }

        Encore show;
        internal void Concert(Encore ticket)
        {
            show=ticket;
            if(ticket!=null)Focus(Built(2)?2:3,true);
            height=0;dirty=true;nextFrame=0;
        }

        public void Focus(int room, bool idle, bool roomSheet = false)
        {
            int requested = Mathf.Clamp(room, -1, 4);
            bool preview = requested>=0 && (roomSheet || idle);
            if (focus == requested && this.idle == idle && roomView == preview && !(homeTop>0 && follow>=0)) return;
            roomView = preview;
            this.idle = idle;
            focus = requested;
            follow = -1;
            manual = false;
            if (image) image.raycastTarget = Interactive;
            if (gestures) gestures.Cancel();
            dirty = true;
            nextFrame = 0;
        }

        // Multiple state changes in the same UI update share a single layout pass.
        public void Refresh() => dirty = true;

        // 드롭이 성공하면 지정한 아티스트를 새 위치에 즉시 다시 연결하여 연습실 입퇴장 대기열을 건너뛴다.
        // 다른 멤버는 현재 연주, 휴식, 이동 진행 상태를 유지한다.
        internal void SnapAssignment(int artistId)
        {
            foreach(var actor in people)
                if(actor.OnStage && actor.ArtistId==artistId)actor.Hide();
            Refresh();
        }

        internal static MeshRenderer Shape(Transform root, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }

        bool Built(int index) => agency.rooms != null && index >= 0 && index < agency.rooms.Length && agency.rooms[index] > 0;

        static Vector3 Origin(int slot) => new(slot % 2 == 0 ? -RoomHalf : RoomHalf, slot / 2 * FloorHeight, 0);

        static float Fit(int slots, float aspect, out Vector2 middle, out Vector2 size)
        {
            size = new Vector2(slots < 2 ? 2*RoomHalf : 4*RoomHalf, Mathf.Max(1, (slots+1)/2) * FloorHeight);
            middle = new Vector2(slots < 2 ? -RoomHalf : 0, size.y * .5f - .47f);
            return Mathf.Max(size.y + 2.65f, (size.x + 2.35f) / aspect);
        }

        void PlaceStructure(int mask,int slots)
        {
            using var marker = PlaceRooms.Auto();
            placedRooms = mask;
            for (int i = 0; i < Order.Length; ++i)
            {
                int room = Order[i];
                if(rooms[room]==null || interiors[room]!=agency.rooms[room])
                {
                    StudioInterior.Release(rooms[room]);
                    rooms[room]=StudioInterior.Build(stage,room,agency.rooms[room]);
                    interiors[room]=agency.rooms[room];
                    Equip(room);
                }
                rooms[room].localPosition=Origin(i);
                rooms[room].gameObject.SetActive(true);
            }

            if(slots!=builtSlots)
            {
                priorSlots=builtSlots;
                builtSlots=slots;
                raisingAt=frameTime;
                raising=priorSlots>0 && builtSlots>priorSlots;
            }
            for(int k=0;k<vacant.Length;k++)
            {
                int slot=Order.Length+k;
                if(slot<slots)
                {
                    if(!vacant[k])vacant[k]=StudioInterior.Build(stage,0,0);
                    vacant[k].localPosition=Origin(slot);
                    vacant[k].localScale=Vector3.one;
                    vacant[k].gameObject.SetActive(true);
                }
                else if(vacant[k])vacant[k].gameObject.SetActive(false);
            }
            // 증축할 때마다 방 두 개를 추가하며 최상층 오른쪽에는 항상 테라스를 남긴다.
            if (terrace==null)
            {
                parapet=WorldTrim.Terrace();
                terrace=Shape(stage,"Rooftop",parapet,Resources.Load<Material>(Art+"Emblem")).transform;
            }
            terrace.localPosition=Origin(slots);
        }

        // The terrace rises while the two new rooms fill the old roof footprint and the floor above.
        void RaiseRoof(float now)
        {
            float t=Mathf.Clamp01((now-raisingAt)/1.15f);
            float rise=Mathf.SmoothStep(0,1,Mathf.Clamp01(t*1.16f));
            terrace.localPosition=Vector3.Lerp(Origin(priorSlots),Origin(builtSlots),rise);
            for(int slot=priorSlots;slot<builtSlots;slot++)
            {
                float k=(slot-priorSlots)/(float)(builtSlots-priorSlots);
                float h=Mathf.SmoothStep(.002f,1,Mathf.InverseLerp(.03f+k*.38f,.78f+k*.27f,t));
                vacant[slot-Order.Length].localScale=new Vector3(1,h,1);
            }
            raising=t<1;
            if(raising)nextFrame=now;
        }

        void Arrange(float aspect)
        {
            dirty = false;
            lens.aspect = aspect;
            int slots=Order.Length+2*Mathf.Clamp(agency.rank,0,3);
            int mask=slots;
            for(int i=0;i<Order.Length;i++)
            {
                assigned[i]=0;
                mask|=agency.rooms[i]<<(8+2*i);
            }
            if (placedRooms != mask) PlaceStructure(mask,slots);

            practice.Arrange(stage,rooms[2],agency,show!=null);
            int recordingMask=0;
            // The rehearsal camera crops the aisle where staff coach the band.
            staff.Arrange(stage,rooms,agency,show!=null || idle && focus==2);
            int loungeMask=show==null && Built(4)?LoungePlaces.Members(agency):0;
            int occupiedSeats=0, deskSeats=0;
            int visible = 0;
            if (agency.artists != null)
                foreach (var artist in agency.artists)
                {
                    if (artist == null || visible >= people.Length) continue;
                    int part=show?.Role(artist.id)??-1;
                    if(show!=null && part<0)continue;
                    int room = show!=null ? focus : artist.Room;
                    if (!Built(room)) continue;
                    int index=assigned[room]++;
                    // 기획실과 작업실은 각각 네 명의 원화 좌석을 고정하며 출석 순서대로 빈자리를 채우지 않는다.
                    if((room==0 || room==1) && show==null)
                    {
                        index=artist.id;
                        deskSeats|=1<<(room*4+index);
                    }
                    if(room==4 && show==null)
                    {
                        index=LoungePlaces.Home(artist.id,loungeMask);
                        occupiedSeats|=1<<index;
                    }
                    var station=show==null?stations[room,index]:null;
                    station?.Reserve(artist.id);
                    Vector3 seat = rooms[room].localPosition + (station?.Seat ?? WorldPerformer.Seat(room,index));
                    if(show!=null)seat=rooms[room].localPosition+new Vector3(show.StageX(artist.id),
                        room==2?.028f:.065f,-1.50f);
                    int slot=room==2 && show==null ? practice.Bay(artist.id) : -1;
                    if(slot>=0)seat=rooms[room].localPosition+PracticeLayout.Foot(slot);
                    var instrument=practice.Instrument(slot,artist.session);
                    if(room==3 && show==null)
                    {
                        recordingMask|=1<<artist.id;
                        seat=rooms[3].localPosition+WorldPerformer.Seat(3,0);
                        instrument=recording.Equip(stage,artist,seat,agency.rooms[3]);
                    }
                    people[visible++].Assign(artist,room,seat,part,instrument,slot,frameTime,station);
                }
            for (int i = visible; i < people.Length; ++i) people[i].Hide();
            recording.SetRoster(recordingMask);
            recording.Show(people);
            for(int r=0;r<2;r++)
                for(int i=0;i<4;i++)if((deskSeats&(1<<(r*4+i)))==0)stations[r,i]?.Reserve(-1);
            for(int r=2;r<4;r++)
                for(int i=show==null?assigned[r]:0;i<4;i++)stations[r,i]?.Reserve(-1);
            // The lounge is sparse. A visitor keeps the sofa reserved during a record change.
            int visitor=LoungePlaces.Visitor(occupiedSeats);
            for(int i=0;i<4;i++)
            {
                if((occupiedSeats&(1<<i))==0)stations[4,i]?.Reserve(-1);
                if(i<3)stations[4,i]?.Offer(i==visitor?stations[4,3]:null);
            }

            fit = Fit(slots, aspect, out buildingCentre, out buildingSize);
            sky.SetVector(RoofId, new Vector4(buildingCentre.x, buildingSize.y - .45f, buildingSize.x, 0));
            bool home=HomeCamera;
            if(home)fit=FrameHome(buildingSize+new Vector2(.5f,.65f),16,ref buildingCentre);

            if (manual)
            {
                height = plannedHeight = Mathf.Clamp(height, MinHeight, fit);
                centre = planned = ClampToBounds(centre, height);
            }
            else if (home && Built(focus) && follow<0)
            {
                // 멤버 위치에 따라 방 전체의 구도가 달라지지 않는다. 양쪽 직원과 가장 바깥 악기는 항상 화면에 남긴다.
                var origin=rooms[focus].localPosition;
                planned=new Vector2(origin.x,SlabY(origin.y+FloorHeight*.5f));
                plannedHeight=FrameHome(new Vector2(12.88f,FloorHeight+2*FloorMargin),homeBottom,ref planned);
            }
            else if (Built(focus))
            {
                Vector3 roomCentre = rooms[focus].localPosition;
                float left = float.PositiveInfinity, right = float.NegativeInfinity;
                for (int i = 0; i < visible; ++i)
                {
                    var actor = people[i];
                    if (actor.Room != focus || follow >= 0 && actor.ArtistId != follow) continue;
                    float x = actor.SeatPosition.x - roomCentre.x;
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                }
                if(focus==4 && visitor>=0 && (follow<0 || follow==stations[4,visitor].Owner))
                    right=Mathf.Max(right,RoomStation.VinylSeat.x+.22f);
                bool occupied = right >= left;
                float narrow = Mathf.InverseLerp(2.2f, .68f, aspect);
                float width = Mathf.Lerp(idle?11.8f:13.75f, occupied ? 5.3f : 11f, narrow);
                if (Interactive && aspect < .95f && follow < 0)
                    width = Mathf.Max(width, 10.2f);
                if(show!=null)width=show.IsBand?10.5f:7.3f;
                if (occupied) width = Mathf.Max(width, right - left + (focus==3 && follow<0 ? 2.92f : 2.4f));
                float offset = occupied ? (left + right) * .5f : 0;
                float limit = Mathf.Max(0, RoomHalf - .01f - width * .5f);
                planned = new Vector2(roomCentre.x + Mathf.Clamp(offset, -limit, limit), roomCentre.y + 2.02f);
                plannedHeight = Mathf.Min(fit, Mathf.Max(5.85f, width / aspect));
            }
            else
            {
                planned = buildingCentre;
                plannedHeight = fit;
            }
            if (height <= 0)
            {
                height = plannedHeight;
                centre = planned;
            }
        }

        bool HomeCamera=>homeTop>0 && !idle && !roomView && show==null;
        float MinHeight
        {
            get
            {
                if(!HomeCamera)return Mathf.Max(4.15f,3.35f/lens.aspect);
                float pixels=image.rectTransform.rect.height;
                float oneFloor=(FloorHeight+2*FloorMargin)*pixels/Mathf.Max(1,pixels-homeTop-ManualBottom);
                return Mathf.Min(fit,Mathf.Max(oneFloor,3.35f/lens.aspect));
            }
        }
        Vector2 Window(float h) => new(lens.aspect * h, h);

        static Vector2 Reframe(Vector2 point, Vector2 previous, Vector2 current, Vector2 before, Vector2 after)
        {
            Vector2 origin = Vector2.one * .5f;
            return point + Vector2.Scale(previous - origin, before) - Vector2.Scale(current - origin, after);
        }

        Vector2 ClampToBounds(Vector2 p, float h)
        {
            var limit = (buildingSize - Window(h)) * .5f + new Vector2(.95f, .95f);
            limit = Vector2.Max(Vector2.zero, limit);
            var bounded=Vector2.Max(buildingCentre-limit,Vector2.Min(p,buildingCentre+limit));
            if(!HomeCamera)return bounded;
            if(h>=fit-.001f)return buildingCentre;
            // The overview centre includes a HUD offset at the overview scale.
            // Derive pan limits from the projected slabs at the current scale instead.
            float unit=h/image.rectTransform.rect.height;
            float side=Mathf.Max(.95f,homeSide*unit+FloorMargin);
            float reach=Mathf.Max(0,(buildingSize.x-h*lens.aspect)*.5f+side);
            bounded.x=Mathf.Clamp(p.x,buildingCentre.x-reach,buildingCentre.x+reach);
            float bottom=SlabY(0)-FloorMargin+h*.5f-ManualBottom*unit;
            float top=SlabY(buildingSize.y)+FloorMargin-h*.5f+homeTop*unit;
            bounded.y=bottom<top?Mathf.Clamp(p.y,bottom,top):(bottom+top)*.5f;
            return bounded;
        }

        internal void Move(Vector2 previous, Vector2 current, float ratio)
        {
            if (!Interactive || height <= 0) return;
            // Keep the same spot under the fingers while translating and zooming.
            float h = Mathf.Clamp(height / ratio, MinHeight, fit);
            var point = Reframe(centre, previous, current, Window(height), Window(h));
            // 1층에서 핀치를 시작하면 층 전체가 위아래 툴바 사이에 있도록 유지한다. 한 손가락 이동으로 다른 층을 둘러볼 수 있다.
            float pivotY=centre.y+(previous.y-.5f)*height;
            if(HomeCamera && ratio>1 && pivotY<=SlabY(FloorHeight)+FloorMargin)
            {
                float unit=h/image.rectTransform.rect.height;
                float low=SlabY(FloorHeight)+FloorMargin-h*.5f+homeTop*unit;
                float high=SlabY(0)-FloorMargin+h*.5f-ManualBottom*unit;
                point.y=Mathf.Clamp(point.y,low,Mathf.Max(low,high));
            }
            centre = planned = ClampToBounds(point, h);
            height = plannedHeight = h;
            manual = h < fit - .001f;
            focus = follow = -1;
            nextFrame = 0;
        }

        // 어두워진 인접 방으로도 전환할 수 있다. 현재 집중 화면에서 다른 멤버 정보를 바로 열지는 않는다.
        float ActorDistance(WorldPerformer actor,Vector2 uv,Vector2 size)
            => SelectedRoom>=0 && actor.Room!=SelectedRoom?float.PositiveInfinity:actor.TapDistance(lens,uv,size);

        WorldPerformer ArtistAt(Vector2 uv)
        {
            float best = float.PositiveInfinity;
            WorldPerformer found = null;
            foreach (var p in people)
            {
                float score = ActorDistance(p,uv,image.rectTransform.rect.size);
                if (score < best) { found = p; best = score; }
            }
            return found;
        }

        internal void Pick(Vector2 uv)
        {
            if (!Interactive || height <= 0) return;
            int employee=StaffAt(uv);
            if(employee>=0){StaffTapped(employee);return;}
            if (ArtistTapped != null)
            {
                var found=ArtistAt(uv);
                if (found != null)
                {
                    Focus(found.Room, false);
                    follow = found.ArtistId;
                    manual = false;
                    Refresh();
                    ArtistTapped(found.ArtistId);
                    return;
                }
            }
            if (RoomTapped == null) return;
            int room = ProjectedRoom(uv);
            if (room>=0) RoomTapped(room);
        }

#if UNITY_EDITOR
        // Run on a disposable rendered home preview. Test both the overview
        // and its character-specific close-up using the actual camera matrices.
        public void CheckPicks()
        {
            var artistTap = ArtistTapped;
            var roomTap = RoomTapped;
            bool enabledBefore = interactive;
            int picked = -1;
            Interactive = true;
            ArtistTapped = id => picked = id;
            RoomTapped = null;
            void Snap()
            {
                Arrange(lens.aspect);
                height = plannedHeight;
                centre = planned;
                ApplyCamera();
            }
            try
            {
                ResetView();
                Snap();
                // 실제 카메라 투영으로 양쪽 방이 맞닿는지 검증한다. 경계 양쪽에서 각각 1픽셀 위치에 별도로 드롭할 수 있어야 한다.
                for(int slot=0;slot<Order.Length;slot++)
                {
                    int room=Order[slot];
                    if(!Built(room))continue;
                    if(!TryRoomRect(room,out var rect) || ProjectedRoom(rect.center)!=room)
                        throw new System.InvalidOperationException("Missing projected room "+room);
                    if(slot%2==0 || !Built(Order[slot-1]))continue;
                    int other=Order[slot-1];
                    float pixel=1/image.rectTransform.rect.width;
                    var seam=new Vector2(rect.xMin,rect.center.y);
                    if(!TryRoomRect(other,out var left) || Mathf.Abs(left.xMax-rect.xMin)>pixel*.1f ||
                        ProjectedRoom(seam-Vector2.right*pixel)!=other || ProjectedRoom(seam+Vector2.right*pixel)!=room)
                        throw new System.InvalidOperationException("Room boundary "+slot);
                }
                if(ProjectedRoom(lens.WorldToViewportPoint(stage.TransformPoint(Origin(builtSlots)+Vector3.up)))!=-1)
                    throw new System.InvalidOperationException("Roof selected as a playable room");
                foreach (var actor in people)
                {
                    if (!actor.OnStage || actor.Room < 0) continue;
                    ResetView();
                    Snap();
                    for (int i = 0; i < 2; i++)
                    {
                        Vector2 uv = lens.WorldToViewportPoint(stage.TransformPoint(actor.SeatPosition + Vector3.up * 1.25f));
                        picked = -1;
                        Pick(uv);
                        if (picked != actor.ArtistId || !new Rect(0,0,1,1).Contains(uv)
                            || !TryRoomRect(actor.Room, out Rect roomBounds) || !roomBounds.Contains(uv))
                            throw new System.InvalidOperationException("Actor selection " + actor.ArtistId + " at " + uv);
                        Snap();
                        if (focus != actor.Room || height >= fit)
                            throw new System.InvalidOperationException("Actor close-up failed.");
                    }
                }
            }
            finally
            {
                Interactive = enabledBefore;
                ArtistTapped = artistTap;
                RoomTapped = roomTap;
                ResetView();
                Snap();
            }
        }

        public static void Smoke()
        {
            var backdrop = Resources.Load<Material>(Art + "Backdrop");
            if (!backdrop || !backdrop.mainTexture || backdrop.mainTexture.name != "AgencyBuilding")
                throw new System.InvalidOperationException("Original hub skyline is missing.");
            if (Origin(0).x+RoomHalf!=Origin(1).x-RoomHalf)
                throw new System.InvalidOperationException("Gap between the two room columns.");
            foreach (float aspect in new[]{.5f, 1f, 2.2f, 3.4f})
            for (int slots = 1; slots <= Order.Length; slots++)
            {
                float h = Fit(slots, aspect, out var middle, out var size);
                var span = new Vector2(h * aspect, h);
                if (span.x < size.x || span.y < size.y) throw new System.InvalidOperationException("Building cropped.");
                for (int i = 0; i < slots; i++)
                {
                    int room = Order[i];
                    Vector2 point = Origin(i) + WorldPerformer.Seat(room,0) + Vector3.up;
                    Vector2 uv = (point - middle) / span + Vector2.one * .5f;
                    if (Mathf.Abs(point.x-Origin(i).x)>=RoomHalf || !new Rect(0,0,1,1).Contains(uv))
                        throw new System.InvalidOperationException("Room slot projection failed.");
                    var target = new Vector2(.33f,.4f);
                    Vector2 zoomed = Reframe(middle, uv, target, span, span * .5f);
                    Vector2 after = zoomed + Vector2.Scale(target - Vector2.one * .5f, span * .5f);
                    if ((after-point).sqrMagnitude > .00001f)
                        throw new System.InvalidOperationException("Pinch lost its anchor.");
                }
            }
        }
#endif

        // 카메라는 집중 모드 렌더링에만 영향을 주며 관리 화면이나 수동 터치 구도 매개변수를 바꾸지 않는다.
#if ARTIST_ON_STAGE
        internal static bool Enhanced => StageProbe.BudgetTest || !StageProbe.Legacy;
#else
        internal static bool Enhanced => true;
#endif
        bool StageView => Enhanced && idle && !manual && (focus==2 || focus==3) && assigned[focus]>0;

        StageGenre GenreOfSong => Playback != null ? Playback.NowPlaying : StageGenre.Default;

        void Compose(float beat, ref Vector2 aim, ref float extent)
        {
            // 응답하는 멤버의 네 마디를 한 주기로 한다. 양 끝은 전경이며 파트너가 바뀔 때 카메라가 좌우로 튀지 않는다.
            float cycle = Mathf.Repeat(beat+6,16);
            float weight = Mathf.SmoothStep(0,1,cycle/4.5f) *
                           Mathf.SmoothStep(0,1,(14-cycle)/5f);
            var style=GenreOfSong;
            if (style==StageGenre.Ballad)
                weight = Mathf.SmoothStep(0,1,cycle/6.4f)*Mathf.SmoothStep(0,1,(16-cycle)/6f);
            if (style==StageGenre.Rnb)
                weight *= .78f+.107f*Mathf.Cos((cycle-5)*Mathf.PI*.5f);
            if (weight <= 0) return;
            float signal = beat-cycle+5;
            var pair = MemberCue.At(people,focus,signal,0,true);
            var lead = pair.Lead;
            if (lead == null)
                foreach (var actor in people)
                    if (actor.OnStage && actor.Room==focus) { lead=actor; break; }
            if (lead == null) return;
            Vector3 a = lead.SeatPosition;
            Vector3 b = pair.Partner == null ? a : pair.Partner.SeatPosition;
            float drift = Mathf.SmoothStep(.39f,.61f,Mathf.InverseLerp(3,9,cycle));
            if (style==StageGenre.Ballad) drift=Mathf.SmoothStep(.46f,.54f,cycle/16);
            if (style==StageGenre.Rnb) drift=.5f+.14f*Mathf.Sin((cycle-3)*Mathf.PI*.25f);
            float span = Mathf.Abs(a.x-b.x);
            float close = Mathf.Max(style==StageGenre.Rnb ? 4.55f : 4.16f,(span*1.23f+2.3f)/lens.aspect);
            float target = Mathf.Min(plannedHeight,close);
            // 가로 화면에서는 팀 전체를, 세로 화면에서는 대화 중인 두 명을 유지한다. 가장자리에 악기와 머리카락 여유를 둔다.
            float left = Mathf.Min(a.x,b.x), right = Mathf.Max(a.x,b.x);
            if (lens.aspect>1.58f)
                foreach (var actor in people)
                    if (actor.OnStage && actor.Room==focus)
                    {
                        left = Mathf.Min(left,actor.SeatPosition.x);
                        right = Mathf.Max(right,actor.SeatPosition.x);
                    }
            float margin = focus==3 && assigned[3]>1 ? 1.36f : focus == 2 ? 1.23f : .97f;
            target = Mathf.Min(plannedHeight,Mathf.Max(target,(right-left+margin*2)/lens.aspect));
            float x = Mathf.Lerp(a.x,b.x,drift);
            float half = lens.aspect*target*.5f;
            float room = rooms[focus].localPosition.x;
            float bound = Mathf.Max(0,6.12f-half);
            x = Mathf.Clamp(x,room-bound,room+bound);
            x = Mathf.Clamp(x,right+margin-half,left-margin+half);
            float y = Mathf.Lerp(a.y,b.y,drift)+1.42f;
            aim = Vector2.Lerp(aim,new Vector2(x,y),weight);
            extent = Mathf.Lerp(extent,target,weight);
        }

#if UNITY_EDITOR
        internal void VerifyDirector()
        {
            if (!StageView) throw new System.InvalidOperationException("Stage framing unavailable");
            Vector2 prev = default;
            float min = plannedHeight, last=0;
            for (int i=0;i<=48*12;i++)
            {
                float beat=90+i/12f;
                Vector2 aim=planned;
                float extent=plannedHeight;
                Compose(beat,ref aim,ref extent);
                if (i>0 && (Vector2.Distance(prev,aim)>.19f || Mathf.Abs(last-extent)>.56f))
                    throw new System.InvalidOperationException("Abrupt lens move at " + beat);
                if (i%192==0 && (aim!=planned || extent!=plannedHeight))
                    throw new System.InvalidOperationException("Missing wide shot");
                var pair=MemberCue.At(people,focus,beat,0,true);
                if (pair.Partner!=null)
                    foreach (var actor in people)
                        if ((actor==pair.Lead || actor==pair.Partner || lens.aspect>1.58f && actor.OnStage && actor.Room==focus) &&
                            Mathf.Abs(actor.SeatPosition.x-aim.x)+.69f>extent*lens.aspect*.5f)
                            throw new System.InvalidOperationException($"Crop in duo {actor.ArtistId}, beat {beat:F2}, extent {extent:F2}, aspect {lens.aspect:F3}");
                prev=aim;
                min=Mathf.Min(min,extent);
                last=extent;
            }
            if (min>=plannedHeight) throw new System.InvalidOperationException("Missing close shot");
            Debug.Log($"DIRECTOR PASS samples=577 aspect={lens.aspect:F3} height={min:F2}..{plannedHeight:F2}");
        }
#endif

        void LateUpdate() => RenderFrame(Time.unscaledTime);

        // The editor review renders the same pose independently of startup time.
        internal void RenderFrame(float now)
        {
            if (!stage) return;
            if (suspended || !image || !image.gameObject.activeInHierarchy)
            {
                if (stage.gameObject.activeSelf) stage.gameObject.SetActive(false);
                return;
            }
            var rect = image.rectTransform.rect;
            if (rect.width < 2 || rect.height < 2) return;
            if (!stage.gameObject.activeSelf) { stage.gameObject.SetActive(true); dirty = true; nextFrame = 0; }
            if (!dirty && now < nextFrame)
            {
                // Keep gauges smooth while the building view reuses its last frame.
                UpdateLoungeGauges(rect);
                UpdateStaffMarkers(rect);
                DrawGains(rect,now);
                return;
            }
            frameTime=now;
            float aspect = rect.width / rect.height;
            EnsureSurface(aspect);
            if (dirty || Mathf.Abs(lens.aspect - aspect) > .001f) Arrange(aspect);

            // Fixed frontal projection. Only the framing changes, so touch
            // targets remain stable even while performers animate.
            float t = 1f - Mathf.Exp(-(now - lastFrame) * (idle ? 5f : 13f));
            lastFrame = now;
            centre = Vector2.Lerp(centre, planned, t);
            height = Mathf.Lerp(height, plannedHeight, t);
            // 40 ms throttling on a 30 Hz game would skip every other zoom frame.
            bool moving = (planned-centre).sqrMagnitude > .0001f || Mathf.Abs(height-plannedHeight)>.01f;
            float strength=.5f;
            float? audioBeat=Playback!=null ? Playback.ReadPerformance(out strength) : null;
            float songBeat=audioBeat ?? 0f;
            // 오디오 트랙을 로드하기 전에는 연습 박자를 사용한다. 재생이 일시 정지되어도 기존 샘플 위치를 유지한다.
            float rehearsalBeat=audioBeat ?? now*(80f/60f);
            bool playing = Playback != null && Playback.Performing;
            recording.Direct(people,now,playing ? audioBeat : null);
            staff.SampleRecording(now,recording.Beat,strength,true,recording.Active>=0);
            Vector2 aim = centre;
            float extent = height;
            if (StageView)
            {
                Compose(songBeat,ref aim,ref extent);
                // 방 입장과 퇴장 시 기존 전환을 유지하며 근접 화면에서 대상 방으로 즉시 이동하지 않는다.
                float blend = Mathf.SmoothStep(0,1,1-Vector2.Distance(centre,planned)/1.8f);
                aim=Vector2.Lerp(centre,aim,blend);
                extent=Mathf.Lerp(height,extent,blend);
            }
            // Keep neighbouring floors outside the concert frame.
            if(show!=null)
            {
                var origin=rooms[focus].localPosition;
                float sway=Mathf.Sin(songBeat*(GenreOfSong==StageGenre.Rnb?1.57f:.52f));
                extent=Mathf.Max((show.IsBand?10.5f:5.94f)/aspect,4.26f+.10f*sway);
                aim=new Vector2(origin.x+.08f*sway,origin.y+1.53f);
            }
            nextFrame = now + (StageView && playing ? 0 : idle ? .125f : moving ? 0f : .04f);
            if (show==null && assigned[2]>0 && (focus==2 || focus<0) && !moving)
                nextFrame=now+.032f;
            if(recording.Active>=0 && (focus==3 || focus<0) && !moving)
                nextFrame=now+.032f;
            if(raising)RaiseRoof(now);
            ApplyCamera(aim,extent);
            sky.SetVector(FrameId, new Vector4(aim.x, aim.y, lens.aspect * extent, extent));
            var season = AgencySky.At(System.DateTime.Now);
#if UNITY_EDITOR
            if (ReviewSky.HasValue) season = ReviewSky.Value;
#endif
            sky.SetVector(ClimateId,season.Light);
            sky.SetVector(SkyTimeId,new Vector4(season.Hour,now,0,0));
            dusk.SetPropertyBlock(sky);
            for (int r=0; r<cues.Length; r++)
                cues[r] = assigned[r]>1 ? MemberCue.At(people,r,songBeat,now,playing,agency) : default;
            foreach (var person in people)
                if (person.OnStage)
                {
                    bool recordingNow=person.Room==3 && show==null;
                    float timing=recordingNow?recording.Beat:person.Room==2 && show==null?rehearsalBeat:songBeat;
                    person.HideActivityBadge=person.Room is 1 or 2 && !agency.Touring && (roomView || Interactive && ArtistTapped!=null);
                    person.Pose(now,Quaternion.identity,idle,timing,recordingNow?default:cues[person.Room],strength);
                    if(person.Moving || person.Crossing)nextFrame=now;
                }
            bool detail = Built(focus);
            if (detail && atmosphere == null) atmosphere = new RoomAtmosphere(stage);
            if (atmosphere != null)
                atmosphere.Sample(detail ? rooms[focus] : null, focus, now, detail && assigned[focus] > 0,
                    songBeat, detail ? cues[focus] : default, season,strength,GenreOfSong);
            RainVisible = false;
            if (idle && roomView && focus==2 && detail && show==null && RainPractice.Supports(people))
            {
                rain ??= new RainPractice();
                using (RenderWorld.Auto())
                {
                    // 상세 화면과 전체 화면 감상에는 원화 합주를 사용한다. 사옥 전체 화면에서는 씬의 C2 연주자들이 연주한다.
                    RainVisible=rain.Draw(surface,people,agency.rooms[2],now,
                        rehearsalBeat,strength,playing || !audioBeat.HasValue,cues[2],fullRoster:true);
                }
            }
            else if(idle && roomView && detail && show==null && RainFacility.Supports(focus))
            {
                facility ??= new RainFacility();
                using (RenderWorld.Auto())
                    RainVisible=focus==3 ? DrawTake(now,strength) :
                        facility.Draw(surface,agency,focus,people,now,songBeat,strength,playing);
                if(facility.Walking) nextFrame=now;
            }
            if(!RainVisible && idle && focus>=0)
            {
                float intensity=.95f+.05f*Mathf.Sin(now*.7f);
                var light=focus switch {
                    1=>new Vector4(.024f,.102f,.196f,intensity),
                    2=>new Vector4(.126f,.078f,.045f,intensity),
                    3=>new Vector4(.162f,.06f,.163f,intensity),
                    4=>new Vector4(.187f,.067f,.055f,intensity),
                    _=>new Vector4(.175f,.091f,.018f,intensity)
                };
                light=new Vector4(light.x*intensity,light.y*intensity,light.z*intensity,extent);
                Shader.SetGlobalVector(FocusLightId,light);
                try { using (RenderWorld.Auto()) lens.Render(); }
                finally { Shader.SetGlobalVector(FocusLightId,Vector4.zero); }
            }
            else if(!RainVisible) using (RenderWorld.Auto()) lens.Render();
            DrawHomeFocus(rect);
            UpdateLoungeGauges(rect);
            UpdateStaffMarkers(rect);
            DrawGains(rect,now);
            image.enabled = true;
#if ARTIST_ON_STAGE
            if (StageProbe.Active) StageProbe.Rendered(songBeat, strength, lens.orthographicSize * 2f, focus, idle);
#endif
        }

#if UNITY_EDITOR
        internal void VerifyCues(bool ensemble)
        {
            var cue = MemberCue.At(people,2,95,10,true);
            if (!ensemble)
            {
                if (cue.Lead != null) throw new System.InvalidOperationException("A solo member received a cue");
                return;
            }
            var reply = MemberCue.At(people,2,97,10,true);
            var next = MemberCue.At(people,2,111,10,true);
            if (cue.Lead==null || cue.Partner==null || cue.Partner==cue.Lead || cue.Lead.Part!=0 ||
                cue.Prompt<=cue.Reply || reply.Prompt>=reply.Reply || reply.Partner!=cue.Partner ||
                next.Partner==cue.Partner || MemberCue.At(people,2,103,10,true).Lead!=null ||
                MemberCue.At(people,2,95,10,false).Lead!=null)
                throw new System.InvalidOperationException("Ensemble cue timing or partner mismatch");
        }

        internal void VerifyRise(int frame)
        {
            int rank=frame/15;
            int count=5+2*rank;
            bool moving=rank>0 && frame%15==5;
            if(agency.rooms.Length!=5 || builtSlots!=count || raising!=moving ||
               !moving && terrace.localPosition!=Origin(count))throw new System.InvalidOperationException("Roof "+frame);
            for(int i=0;i<vacant.Length;i++)
                if((vacant[i] && vacant[i].gameObject.activeSelf)!=(i<2*rank) ||
                   ProjectedRoom(lens.WorldToViewportPoint(stage.TransformPoint(Origin(Order.Length+i)+Vector3.up)))!=-1)
                    throw new System.InvalidOperationException("Vacant room "+i);
            Debug.Log($"EXPAND PASS frame={frame} slots={count} moving={moving}");
        }
        internal void VerifyFounding(int step)
        {
            int count=0;
            for(int i=0;i<5;i++)
            {
                if(!rooms[i] || !rooms[i].gameObject.activeSelf || interiors[i]!=agency.rooms[i])
                    throw new System.InvalidOperationException("Missing facility shell "+i);
                if(interiors[i]>0)count++;
            }
            if(agency.founderStep!=step ||
               step==0 && (count!=1 || staff.Visible()!=1 || agency.artists.Count!=0) ||
               step==14 && (count!=5 || staff.Visible()!=4 || agency.artists.Count!=4 || agency.published!=1))
                throw new System.InvalidOperationException("Founding state "+step);
            Debug.Log($"FOUNDING PASS step={step} rooms={count} staff={staff.Visible()} band={agency.artists.Count} releases={agency.published}");
        }
        internal void VerifyFurnishings()
        {
            for(int id=0;id<5;id++)
            {
                if(rooms[id]==null || interiors[id]!=agency.rooms[id])throw new System.InvalidOperationException("Incorrect room");
                if(id==2)continue;
                int last=0;
                for(int lv=1;lv<=3;lv++)
                {
                    var test=StudioInterior.Build(stage,id,lv);
                    int total=0;
                    foreach(var f in test.GetComponentsInChildren<MeshFilter>())total+=f.sharedMesh.vertexCount;
                    if(total<=last)throw new System.InvalidOperationException("Missing upgrade "+id);
                    last=total;
                    StudioInterior.Release(test);
                }
            }
            Debug.Log("INTERIOR PASS 4 rooms x 3 levels");
        }
        internal void CheckArrival(int id,int state) => rain.CheckVisit(id,state);
        internal void CheckBandRoom() => rain.CheckBandRoom();
        internal void CheckRainMusic() => rain.CheckMusic();

        internal void VerifyVisit(int frame)
        {
            practice.Check(agency);
            rain.CheckVisit(1,frame==58?0:frame==30?4:1);
            foreach(var p in people)
            {
                if (!p.OnStage || p.ArtistId!=1)continue;
                bool present=frame<39;
                if(p.Moving!=(frame==10 || frame==44) || p.Room!=(frame==58?0:2) ||
                   (practice.Bay(1)>=0)!=present || (frame==30 && p.CheckHands()==0))
                    throw new System.InvalidOperationException("Visit/reservation "+frame);
                Debug.Log($"VISIT PASS frame={frame} moving={p.Moving} bay={practice.Bay(1)}");
                return;
            }
            throw new System.InvalidOperationException("Lost member");
        }
        internal void VerifyHands()
        {
            practice.Check(agency);
            if(idle && focus==2 && staff.Visible()!=0)throw new System.InvalidOperationException("Staff cropped in rehearsal shot");
            int total=0;
            foreach(var actor in people) if(actor.OnStage && actor.Room==2) total+=actor.CheckHands();
            if(total==0)throw new System.InvalidOperationException("No 3D contacts");
            Debug.Log("GEAR PASS key/touch samples="+total);
        }
        internal void VerifyPracticeSet()
        {
            practice.Check(agency);
            if (idle && roomView && focus==2 && RainPractice.Supports(people))
            {
                if (!RainVisible) throw new System.InvalidOperationException("Missing rain practice");
                rain.Verify(agency);
            }
            Transform room=rooms[2];
            var floor=room.Find("Oak floor and plaster").GetComponent<MeshFilter>().sharedMesh;
            if(floor.bounds.size.z<6 || floor.bounds.size.x<12 || room.Find("Combo amp")==null ||
                room.Find("Seoul at dusk")==null || interiors[2]!=agency.rooms[2])
                throw new System.InvalidOperationException("Missing 3D practice shell");
            int lv=agency.rooms[2];
            if(!room.Find("Acoustic panel and pin lights") || !room.Find("Walnut slats and reading lamp") ||
               !room.Find("Studio rug") || !room.Find("Potted ficus") ||
               (room.Find("Road case and songbook")!=null)!=(lv>=2) ||
               (room.Find("Gold record and fairy lights")!=null)!=(lv==3))
                throw new System.InvalidOperationException("Room detail level");
            if(lv==3)PracticeLayout.CheckUpgrades(stage);
            Debug.Log("STUDIO PASS geometry="+floor.vertexCount+" depth="+floor.bounds.size.z+" level="+interiors[2]);
        }
#endif

        void ApplyCamera() => ApplyCamera(centre,height);
        void ApplyCamera(Vector2 aim,float extent)
        {
            lens.orthographicSize = extent * .5f;
            lens.transform.localPosition = Front * new Vector3(aim.x, aim.y, -45f);
        }

        static Vector2Int SurfaceSize(float aspect)
        {
            // Cap each target at 1.25 MP, ~10 MiB with RGBA8 and 32-bit depth.
            float ratio = Mathf.Max(aspect, 1f / aspect);
            float edge = Mathf.Min(720f, Mathf.Min(2304f/ratio, Mathf.Sqrt(1310720f/ratio)));
            return new Vector2Int(Mathf.Max(2, Mathf.FloorToInt(edge*Mathf.Max(1,aspect))),
                Mathf.Max(2, Mathf.FloorToInt(edge*Mathf.Max(1,1/aspect))));
        }

        static bool Matches(RenderTexture rt, Vector2Int size) =>
            rt && rt.width == size.x && rt.height == size.y;

        static RenderTexture AllocateTarget(Vector2Int size)
        {
            using var marker = CreateTarget.Auto();
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32)
            {
                name = "Agency Diorama", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false
            };
            rt.Create();
            return rt;
        }

        internal void WarmDetailSurface(float aspect)
        {
            if (suspended || !allowSpare || !surface) return;
            var size = SurfaceSize(aspect);
            if (Matches(surface,size) || Matches(spare,size)) return;
            FreeTarget(ref spare);
            spare = AllocateTarget(size);
        }

        internal bool ReduceStage { get; set; }

        void EnsureSurface(float aspect)
        {
            var size = FocusBudget.Size(SurfaceSize(aspect),ReduceStage && idle);
            if (Matches(surface,size))
            {
                if (!surface.IsCreated()) surface.Create();
                return;
            }
            if (!Matches(spare,size))
            {
                FreeTarget(ref spare);
                spare = AllocateTarget(size);
            }
            (surface,spare) = (spare,surface);
            if (!surface.IsCreated()) surface.Create();
            image.texture = lens.targetTexture = surface;
            if (!allowSpare) FreeTarget(ref spare);
            dirty = true;
        }

        static void FreeTarget(ref RenderTexture target)
        {
            if (!target) return;
            target.Release();
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
            target=null;
        }

        void DropCache()
        {
            allowSpare = false;
            FreeTarget(ref spare);
        }

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused) FreeTarget(ref spare);
            if (gestures) gestures.Cancel();
        }

        void OnDisable()
        {
            if (stage) stage.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            Application.lowMemory -= DropCache;
            if (lens) lens.targetTexture = null;
            if (image) image.texture = null;
            FreeTarget(ref spare);
            FreeTarget(ref surface);
            practice.Dispose();
            recording.Dispose();
            rain?.Dispose();
            facility?.Dispose();
            foreach(var room in rooms)StudioInterior.Release(room);
            foreach(var room in vacant)StudioInterior.Release(room);
            if (atmosphere != null) atmosphere.Dispose();
            foreach (var p in people) p?.Dispose();
            if (parapet) Destroy(parapet);
            if (stage) Destroy(stage.gameObject);
            if (image) Destroy(image.gameObject);
        }
    }
}
