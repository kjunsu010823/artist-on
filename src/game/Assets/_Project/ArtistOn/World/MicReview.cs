#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainPractice
    {
        // 고정 자세 시계와 음악 시계를 사용한다. 6초 후 재생을 멈추고 2초 동안 손을 놓는 동작과 정지 자세를 확인한다.
        internal void CaptureMicrophone(string folder,int level)
        {
            const int width=1460,height=720,rate=20;
            Directory.CreateDirectory(folder);
            var stage=new GameObject("Mic review"){hideFlags=HideFlags.HideAndDontSave};
            var target=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            var prev=RenderTexture.active;
            try
            {
                var haram=new Artist {id=0,name=Agency.Names[0],session=0,job=2};
                var actor=new WorldPerformer(stage.transform,0);
                var people=new[]{actor};
                actor.Assign(haram,0,WorldPerformer.Seat(0,0),time:19);
                actor.Assign(haram,2,PracticeLayout.Foot(0),slot:0,time:20);
                if(!Supports(people) || !actor.Moving) throw new InvalidOperationException("Mic entrance");
                void Render(int f)
                {
                    float t=f/(float)rate;
                    if (!Draw(target,people,level,20+t,AlbumPlayer.SoloBeat(f,rate),
                              SongDynamics.Sample(0,60+t),f<120,default))
                        throw new InvalidOperationException("Missing studio material");
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                }
                void Save(string label)=>File.WriteAllBytes(Path.Combine(folder,label+".png"),image.EncodeToPNG());
                using var raw=File.Create(Path.Combine(folder,"mic.rgb"));
                using var csv=File.CreateText(Path.Combine(folder,"poses.csv"));
                csv.WriteLine("frame,arm,eyes,lip,step,singing,lean,lift");
                for (int f=0;f<160;f++)
                {
                    Render(f);
                    if (f==17) CheckVisit(0,1);
                    if (f==37) CheckVisit(0,2);
                    if (f==70) CheckVisit(0,4);
                    var pose=paint.GetVector(PoseId);
                    var voice=paint.GetVector(VoiceId);
                    if (voice.x!=(f>=34 && f<120 ? 1f : 0f) || (f>=34 && pose.x!=3))
                        throw new InvalidOperationException($"Chest pose frame={f} voice={voice}");
                    csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7}",
                                                f,pose.x,pose.y,pose.z,pose.w,voice.x,voice.y,voice.z));
                    if (f==50) Save("reach");
                    if (f==70) Save("held");
                    if (f==128) Save("release");
                    if (f==152) Save("rest");
                    var pixels=image.GetRawTextureData();
                    raw.Write(pixels,0,pixels.Length);
                }
                MeasureSolo(folder);
                actor.Hide();
                Render(70);
                CheckVisit(0,0);
                Save("empty");
                if (paint.GetVector(VoiceId)!=Vector4.zero) throw new InvalidOperationException("Empty singer");
                Debug.Log($"MIC PASS level={level} frames=160 firstVoice=34 firstRest=120");
            }
            finally
            {
                RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
                foreach (var filter in stage.GetComponentsInChildren<MeshFilter>(true))
                    if(filter.sharedMesh != null && !EditorUtility.IsPersistent(filter.sharedMesh))
                        UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
                UnityEngine.Object.DestroyImmediate(stage);
            }
        }
    }
}
#endif
