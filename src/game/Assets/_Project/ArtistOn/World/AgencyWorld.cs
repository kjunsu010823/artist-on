using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace MusicTycoon.ArtistOn
{
    // The main UI owns the host. This component owns a separate, unlit 3D stage.
    // Its disabled camera only renders to the visible panel, never to the screen.
    [DisallowMultipleComponent]
    public sealed class AgencyWorld : MonoBehaviour
    {
        internal const int Layer = 30;
        internal const string Art = "AgencyWorld/";
        const float FloorHeight = 5.06f;
        static readonly string[] Models = { "Planning", "Workroom", "Practice", "Recording", "Lounge" };
        static readonly int[] Order = { 4, 2, 3, 1, 0 };
        readonly Transform[] rooms = new Transform[5];
        readonly Transform[] lifts = new Transform[2];
        readonly int[] layout = new int[5], assigned = new int[5];
        readonly WorldPerformer[] people = new WorldPerformer[4];

        Agency agency;
        RawImage image;
        Transform stage;
        Camera lens;
        RenderTexture surface;
        Vector3 target;
        float distance, pitch, yaw, nextFrame;
        int focus = -1;
        bool idle, dirty, single, suspended;

        public void Init(RectTransform parent, Agency a)
        {
            if (stage != null) return;
            agency = a;
            var panel = new GameObject("Agency view", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            image = panel.GetComponent<RawImage>();
            image.raycastTarget = false;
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
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(.07f, .08f, .14f);
            lens.nearClipPlane = .1f;
            lens.farClipPlane = 100f;
            lens.allowHDR = false;
            lens.allowMSAA = false;
            lens.useOcclusionCulling = false;
            lens.cullingMask = 1 << Layer;

            var dusk = Shape(lens.transform, "Twilight", Resources.GetBuiltinResource<Mesh>("Quad.fbx"),
                Resources.Load<Material>(Art + "Backdrop"));
            dusk.transform.localPosition = Vector3.forward * 50f;
            for (int i = 0; i < people.Length; ++i) people[i] = new WorldPerformer(stage, i);
            dirty = true;
        }

        public void Focus(int room, bool idle)
        {
            int requested = Mathf.Clamp(room, -1, 4);
            if (focus == requested && this.idle == idle) return;
            this.idle = idle;
            focus = requested;
            dirty = true;
            nextFrame = 0;
        }

        // Multiple state changes in the same UI update share a single layout pass.
        public void Refresh() => dirty = true;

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

        static void Isolate(Transform root)
        {
            root.gameObject.layer = Layer;
            for (int i = 0; i < root.childCount; ++i) Isolate(root.GetChild(i));
        }

        Transform Place(ref Transform node, string model, Vector3 offset)
        {
            if (!node)
            {
                node = Instantiate(Resources.Load<GameObject>(Art + model), stage, false).transform;
                Isolate(node);
            }
            node.localPosition = offset;
            node.gameObject.SetActive(true);
            return node;
        }

        bool Built(int index) => agency.rooms != null && index < agency.rooms.Length && agency.rooms[index] > 0;

        void Arrange(float aspect)
        {
            dirty = false;
            int count = 0;
            bool closeUp = focus >= 0 && Built(focus);
            foreach (int r in Order)
            {
                assigned[r] = 0;
                if (Built(r) && (!closeUp || r == focus)) layout[count++] = r;
                else if (rooms[r]) rooms[r].gameObject.SetActive(false);
            }
            bool paired = count >= 2 && aspect >= (count == 2 ? 1.75f : count <= 4 ? 1.08f : .97f);
            int rows = paired ? (count + 1) / 2 : count;
            int pairs = paired ? count / 2 : 0;
            for (int i = 0; i < lifts.Length; i++)
            {
                if (i < pairs) Place(ref lifts[i], i == 0 ? "Elevator1F" : "Elevator2F", Vector3.up * (i * FloorHeight));
                else if (lifts[i]) lifts[i].gameObject.SetActive(false);
            }
            for (int i = 0; i < count; ++i)
            {
                int room = layout[i];
                float x = i < pairs * 2 ? (i % 2 == 0 ? -8.65f : 8.65f) : 0;
                float y = (paired ? i / 2 : i) * FloorHeight;
                Place(ref rooms[room], Models[room], new Vector3(x, y, 0));
            }

            float left = 6f, right = -6f;
            int visible = 0;
            if (agency.artists != null)
                foreach (var artist in agency.artists)
                {
                    if (artist == null || visible >= people.Length) continue;
                    int room = artist.Room;
                    if (room < 0 || room >= 5 || !rooms[room] || !rooms[room].gameObject.activeSelf) continue;
                    Vector3 floor = rooms[room].localPosition + WorldPerformer.Seat(room, assigned[room]++);
                    people[visible++].Assign(artist.id, artist.name, room, floor);
                    left = Mathf.Min(floor.x, left);
                    right = Mathf.Max(floor.x, right);
                }
            for (int i = visible; i < people.Length; ++i) people[i].Hide();

            single = count == 1;
            float height;
            if (single)
            {
                // With a narrow phone viewport keep the actor at the centre of the crop.
                float coverage = visible == 0 ? 0 : Mathf.Clamp((left + right) * .5f, -3.45f, 3.45f);
                float narrow = Mathf.InverseLerp(1.95f, .67f, aspect);
                target = new Vector3(coverage * narrow, 1.94f, 0);
                distance = 16.3f;
                pitch = 7.3f;
                yaw = layout[0] == 0 || layout[0] == 1 || layout[0] == 2 ? 2.9f : -2.9f;
                float width = Mathf.Lerp(15.5f, 5.25f, narrow);
                if (visible > 1) width = Mathf.Max(width, (right - left + 2.15f) * 1.16f);
                height = Mathf.Max(6.64f, width / aspect);
            }
            else
            {
                distance = 55f;
                pitch = 1.6f;
                yaw = 0;
                float span = Mathf.Max(rows, 1) * FloorHeight;
                target = new Vector3(0, span * .5f - .46f, 0);
                height = Mathf.Max(span * 1.095f, (paired ? 32.55f : 13.8f) / aspect);
            }
            lens.aspect = aspect;
            lens.fieldOfView = 2f * Mathf.Atan2(height * .5f, distance) * Mathf.Rad2Deg;
        }

        void LateUpdate()
        {
            if (!stage) return;
            if (suspended || !image || !image.gameObject.activeInHierarchy)
            {
                if (stage.gameObject.activeSelf) stage.gameObject.SetActive(false);
                return;
            }
            var rect = image.rectTransform.rect;
            if (rect.width < 2 || rect.height < 2) return;
            float now = Time.unscaledTime;
            if (!stage.gameObject.activeSelf) { stage.gameObject.SetActive(true); dirty = true; nextFrame = 0; }
            if (now < nextFrame) return;
            nextFrame = now + (idle ? .125f : .04f);
            float aspect = rect.width / rect.height;
            EnsureSurface(aspect);
            if (dirty || Mathf.Abs(lens.aspect - aspect) > .001f) Arrange(aspect);

            // Use a small parallax orbit on the real room geometry. The camera
            // never wakes up the other panels or changes the host's frame rate.
            float turn = yaw + Mathf.Sin(now * .089f) * (single ? 1.45f : .32f);
            Quaternion aim = Quaternion.Euler(pitch, turn, 0);
            lens.transform.localRotation = aim;
            lens.transform.localPosition = target - aim * (Vector3.forward * distance);
            Quaternion facing = Quaternion.Euler(0, turn, 0);
            for (int i = 0; i < people.Length; i++) people[i].Pose(now, facing, idle);
            lens.Render();
            image.enabled = true;
        }

        void EnsureSurface(float aspect)
        {
            float shortEdge = Mathf.Min(720f, 2304f / Mathf.Max(aspect, 1f / aspect));
            int width = Mathf.Max(2, Mathf.RoundToInt(shortEdge * Mathf.Max(1f, aspect)));
            int height = Mathf.Max(2, Mathf.RoundToInt(shortEdge * Mathf.Max(1f, 1f / aspect)));
            if (surface && surface.width == width && surface.height == height)
            {
                if (!surface.IsCreated()) surface.Create();
                return;
            }
            ReleaseSurface();
            surface = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Agency Diorama", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false
            };
            surface.Create();
            image.texture = lens.targetTexture = surface;
            dirty = true;
        }

        void ReleaseSurface()
        {
            if (!surface) return;
            if (lens) lens.targetTexture = null;
            if (image) image.texture = null;
            surface.Release();
            Destroy(surface);
            surface = null;
        }

        void OnApplicationPause(bool paused) => suspended = paused;

        void OnDisable()
        {
            if (stage) stage.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            ReleaseSurface();
            foreach (var p in people) p?.Dispose();
            if (stage) Destroy(stage.gameObject);
            if (image) Destroy(image.gameObject);
        }
    }
}
