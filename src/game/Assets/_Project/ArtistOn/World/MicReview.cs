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
        // 使用固定的姿势时钟和音乐时钟。六秒后停止播放，留下两秒检查松手和静止。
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
                csv.WriteLine("frame,arm,eyes,lip,step,grip");
                for (int f=0;f<160;f++)
                {
                    Render(f);
                    if (f==17) CheckVisit(0,1);
                    if (f==37) CheckVisit(0,2);
                    if (f==70) CheckVisit(0,4);
                    var pose=paint.GetVector(PoseId);
                    float grip=paint.HasProperty("_Grip")?paint.GetVector("_Grip").x:0;
                    csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5:F5}",
                                                f,pose.x,pose.y,pose.z,pose.w,grip));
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
                // 反向播放不能跳帧，退场要在第一步前放手。
                UpdateGrip(30,true,true,false);
                UpdateGrip(30.55f,true,true,false);
                float mid=grip;
                UpdateGrip(30.55f,true,false,false);
                if (mid<=0 || mid>=1 || grip!=mid || !ChangingGrip) throw new InvalidOperationException("Interrupted grip");
                UpdateGrip(30.70f,true,false,false);
                if (grip>=mid || grip<=0) throw new InvalidOperationException("Release direction");
                UpdateGrip(30.70f,true,true,false);
                UpdateGrip(32,true,true,false);
                if (grip!=1 || ChangingGrip) throw new InvalidOperationException("Resume singing");
                UpdateGrip(32,true,true,true);
                UpdateGrip(32.33f,true,true,true);
                if (grip!=0 || ChangingGrip) throw new InvalidOperationException("Leave before walk");
                Debug.Log($"MIC PASS level={level} frames=160 reversed=1 departure=1");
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
