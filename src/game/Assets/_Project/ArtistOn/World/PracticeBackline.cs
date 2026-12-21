using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed class PracticeBackline
    {
        Transform boundRoom;
        MeshFilter shell;
        MeshRenderer drumLogo;
        Mesh original, occupiedMesh;
        bool logoVisible;

        internal bool Active => shell != null && occupiedMesh != null && shell.sharedMesh == occupiedMesh &&
            drumLogo != null && !drumLogo.enabled;
#if UNITY_EDITOR
        internal bool Restored => shell != null && shell.sharedMesh == original && drumLogo != null &&
            drumLogo.enabled == logoVisible;
#endif

        internal void SetOccupied(Transform room, bool occupied)
        {
            if (room != boundRoom || room == null) Dispose();
            if (room == null || occupied == Active) return;
            if (boundRoom == null)
            {
                boundRoom = room;
                var solid = room.Find("Room/07-1Room-Solid");
                var logo = room.Find("Room/12-1Room-Solid");
                if (solid == null || logo == null) return;
                shell = solid.GetComponent<MeshFilter>();
                drumLogo = logo.GetComponent<MeshRenderer>();
                if (shell == null || drumLogo == null) return;
                logoVisible = drumLogo.enabled;
                original = shell.sharedMesh;
                occupiedMesh = BuildOccupied(original);
            }
            if (occupiedMesh == null || shell == null || drumLogo == null) return;
            shell.sharedMesh = occupied ? occupiedMesh : original;
            drumLogo.enabled = !occupied && logoVisible;
        }

        // 씬 소품과 벽체는 배칭되어 있다. 방의 로컬 좌표로 필터링하며 임포트된 삼각형 순서에 의존하지 않는다.
        static bool Keyboard(Vector3 p) => p.x > -5.8f && p.x < -2.35f &&
            p.y > .018f && p.y < 1.7f && p.z > -1.9f && p.z < -.05f;
        static bool Drums(Vector3 p) => p.x > .05f && p.x < 4f &&
            p.y > .064f && p.y < 2.7f && p.z > .2f && p.z < 2.46f;
        static bool Mic(Vector3 p) => p.x > -.95f && p.x < .06f &&
            p.y > .009f && p.y < 2.3f && p.z > -.9f && p.z < -.1f;
        static bool RugEdge(Vector3 p) => p.y > .056f && p.y < .062f;

        static Mesh BuildOccupied(Mesh source)
        {
            if (source == null || !source.isReadable || source.subMeshCount != 1 ||
                source.vertexCount != 18932 || source.GetIndexCount(0) != 56373) return null;

            var vertices = source.vertices;
            var indices = source.triangles;
            int write = 0, keys = 0, drums = 0, mic = 0;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = vertices[indices[i]], b = vertices[indices[i+1]], c = vertices[indices[i+2]];
                if (Keyboard(a) && Keyboard(b) && Keyboard(c)) { keys++; continue; }
                if (Drums(a) && Drums(b) && Drums(c)) { drums++; continue; }
                if (Mic(a) && Mic(b) && Mic(c) && !(RugEdge(a) && RugEdge(b) && RugEdge(c)))
                {
                    mic++;
                    continue;
                }
                indices[write++] = indices[i];
                indices[write++] = indices[i+1];
                indices[write++] = indices[i+2];
            }

            // 모델 갱신 후 영역이 일치하지 않으면 독립적인 킥 드럼 로고를 포함한 기존 씬 전체를 보존한다.
            if (keys != 2236 || drums != 8088 || mic != 712) return null;
            var mesh = Object.Instantiate(source);
            mesh.name = "Practice room with live instruments";
            mesh.SetTriangles(indices, 0, write, 0, false);
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void Dispose()
        {
            if (Active)
            {
                if (shell != null) shell.sharedMesh = original;
                if (drumLogo != null) drumLogo.enabled = logoVisible;
            }
            if (occupiedMesh != null)
            {
                if (Application.isPlaying) Object.Destroy(occupiedMesh);
                else Object.DestroyImmediate(occupiedMesh);
            }
            boundRoom = null;
            shell = null;
            drumLogo = null;
            original = occupiedMesh = null;
        }
    }
}
