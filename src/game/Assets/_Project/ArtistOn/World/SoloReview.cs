#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        internal static float SoloBeat(int frame, int rate) => MixBeat(0, 60*rate+frame, rate);
    }

    public static class SoloReview
    {
        public static int Capture(bool microphone=false)
        {
            string folder = Environment.GetEnvironmentVariable("ARTIST_ON_SOLO");
            if (!Application.isBatchMode || Application.isPlaying || !Directory.Exists(folder) ||
                EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Solo capture requires the Android batch editor.");
            if (microphone)
            {
                for (int level=1;level<=3;level++)
                {
                    using var take=new RainPractice();
                    take.CaptureMicrophone(Path.Combine(folder,"LV"+level),level);
                }
            }
            using var room = new RainPractice();
            return room.CaptureSolo(folder);
        }
    }

    internal sealed partial class RainPractice
    {
        readonly Vector4[] soloPoses = new Vector4[120], soloVoice = new Vector4[120];
        partial void RunSoloChecks(string folder);

        // 실제로 바인딩된 텍스처만 집계한다. 밉맵을 포함한 블록 크기에는 드라이버 정렬, 에디터 오버헤드, APK 압축이 포함되지 않는다.
        void MeasureSolo(string folder)
        {
            var textures = new HashSet<Texture2D> { vacant };
            foreach (string key in paint.GetTexturePropertyNames())
                if (paint.GetTexture(key) is Texture2D image && AssetDatabase.GetAssetPath(image).StartsWith("Assets/"))
                    textures.Add(image);
            using var report = File.CreateText(Path.Combine(folder,"textures.csv"));
            report.WriteLine("name,width,height,format,mips,pngBytes,textureBytes");
            long source = 0, payload = 0;
            foreach (var image in textures)
            {
                string path = AssetDatabase.GetAssetPath(image);
                long size = new FileInfo(path).Length;
                long bytes = 0;
                for (int mip = 0; mip < image.mipmapCount; mip++)
                    bytes += GraphicsFormatUtility.ComputeMipmapSize(
                        Math.Max(1,image.width >> mip), Math.Max(1,image.height >> mip), image.graphicsFormat);
                report.WriteLine($"{image.name},{image.width},{image.height},{image.graphicsFormat},{image.mipmapCount},{size},{bytes}");
                source += size;
                payload += bytes;
            }
            report.WriteLine($"TOTAL,,,,,{source},{payload}");
        }

        internal int CaptureSolo(string folder)
        {
            const int width = 1460, height = 720, fps = 20, still = 70;
            var stage = new GameObject("Solo capture") { hideFlags = HideFlags.HideAndDontSave };
            var target = RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
            var capture = new Texture2D(width,height,TextureFormat.RGB24,false);
            var previous = RenderTexture.active;
            try
            {
                var haram = new Artist { id=0, name=Agency.Names[0], session=0, job=2 };
                var actor = new WorldPerformer(stage.transform,0);
                var people = new[] { actor };
                actor.Assign(haram,0,WorldPerformer.Seat(0,0),time:19);
                actor.Assign(haram,2,PracticeLayout.Foot(0),slot:0,time:20);
                if (!Supports(people) || !actor.Moving) throw new InvalidOperationException("Solo entrance failed");

                void Render(int frame, bool playing = true)
                {
                    float t = frame/(float)fps;
                    float beat = AlbumPlayer.SoloBeat(frame,fps);
                    float strength = SongDynamics.Sample(0,60+t);
                    if (!Draw(target,people,2,20+t,beat,strength,playing,default))
                        throw new InvalidOperationException("Solo render failed");
                    RenderTexture.active = target;
                    capture.ReadPixels(new Rect(0,0,width,height),0,0,false);
                }

                using (var raw = File.Create(Path.Combine(folder,"SOLO.rgb")))
                {
                    for (int frame = 0; frame < 6*fps; frame++)
                    {
                        Render(frame);
                        soloPoses[frame]=paint.GetVector(PoseId);
                        soloVoice[frame]=paint.GetVector(VoiceId);
                        if (frame == 17) CheckVisit(0,1);
                        if (frame == 37) CheckVisit(0,2);
                        if (frame == still)
                        {
                            CheckVisit(0,4);
                            File.WriteAllBytes(Path.Combine(folder,"still.png"),capture.EncodeToPNG());
                        }
                        var rgb = capture.GetRawTextureData();
                        raw.Write(rgb,0,rgb.Length);
                    }
                }
                if (handsSeen[0] != 7 || (eyesSeen[0]&5) != 5)
                    throw new InvalidOperationException("Missing vocal or eye cels");
                Render(still,false);
                if (paint.GetVector(GrooveId) != Vector4.zero || paint.GetVector(HandsId).x != 2)
                    throw new InvalidOperationException("Vocal pause failed");
                if (paint.GetVector(PoseId)!=new Vector4(3,0,2,0) || paint.GetVector(VoiceId)!=Vector4.zero) throw new InvalidOperationException("Actor did not rest");
                File.WriteAllBytes(Path.Combine(folder,"hold.png"),capture.EncodeToPNG());
                actor.Hide();
                Render(still);
                for (int i=0; i<4; i++) CheckVisit(i,0);
                File.WriteAllBytes(Path.Combine(folder,"empty.png"),capture.EncodeToPNG());
                MeasureSolo(folder);
                RunSoloChecks(folder);
                Debug.Log($"SOLO PASS level=2 artist=0 hands={handsSeen[0]} eyes={eyesSeen[0]} hold=1 frame={still}");
                return 6*fps;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(capture);
                foreach (var filter in stage.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh != null && !EditorUtility.IsPersistent(filter.sharedMesh))
                        Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(stage);
            }
        }
    }
}
#endif
