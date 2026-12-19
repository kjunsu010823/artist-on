#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace MusicTycoon.ArtistOn
{
    public static class BandReview
    {
        public static void Capture()
        {
            string root=Environment.GetEnvironmentVariable("ARTIST_ON_SOLO");
            if (!Application.isBatchMode || Application.isPlaying || !Directory.Exists(root) ||
                EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new InvalidOperationException("Band capture requires an isolated Android editor");
            using var room=new RainPractice();
            room.CaptureBand(Path.Combine(root,"Band"));
        }
    }

    internal sealed partial class RainPractice
    {
        // 依次只改变一个部位，保留其他部位和天气的时钟。测量图来自游戏实际使用的材质。
        void Isolate(string folder,WorldPerformer[] people,int width,int height)
        {
            Directory.CreateDirectory(folder);
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                void Save(string name)
                {
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());
                }
                for (int level=1;level<=3;level++)
                {
                    if (!Draw(target,people,level,24,0,1,true,default))
                        throw new InvalidOperationException("Missing rehearsal");
                    Save("level"+level);
                }
                Draw(target,people,1,24,0,1,true,default);
                if (seats!=Vector4.one) throw new InvalidOperationException("Four players required");
                string[] channels={"mouth","keys","snare","pick","tom","fret","vocalEye","keysEye","drumEye","guitarEye"};
                for(int ch=-1;ch<channels.Length;ch++)
                for(int pose=ch<0?0:1;pose<=(ch<0?0:2);pose++)
                {
                    Vector4 eyes=Vector4.zero,hands=Vector4.zero,groove=Vector4.zero;
                    if(ch>=6)eyes[ch-6]=pose;
                    else if(ch>=4)groove[ch-4]=pose;
                    else if(ch>=0)hands[ch]=pose;
                    paint.SetVector(HandsId,hands);
                    paint.SetVector(EyesId,eyes);
                    paint.SetVector(GrooveId,groove);
                    paint.SetVector(PoseId,new Vector4(3,eyes.x,hands.x,0));
                    Graphics.Blit(vacant,target,paint,0);
                    Save(ch<0?"base":channels[ch]+pose);
                }
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        internal void CaptureBand(string folder)
        {
            const int width=1460,height=720,rate=20;
            Directory.CreateDirectory(folder);
            var stage=new GameObject("Band review"){hideFlags=HideFlags.HideAndDontSave};
            var people=new WorldPerformer[4];
            var cast=new Artist[4];
            var prev=RenderTexture.active;
            var target=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
            var image=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                for (int id=0;id<4;id++)
                {
                    var member=cast[id]=new Artist{id=id,name=Agency.Names[id],job=2};
                    member.session=member.Main;
                    var actor=people[id]=new WorldPerformer(stage.transform,id);
                    actor.Assign(member,0,WorldPerformer.Seat(0,id),time:19);
                    actor.Assign(member,2,PracticeLayout.Foot(id),slot:id,time:20);
                }
                if (!Supports(people)) throw new InvalidOperationException("Missing ensemble");
                using var raw=File.Create(Path.Combine(folder,"band.rgb"));
                using var csv=File.CreateText(Path.Combine(folder,"poses.csv"));
                csv.WriteLine("f,mouth,keys,snare,pick,tom,fret,vocalEye,keysEye,drumEye,guitarEye,arm");
                for(int f=0;f<220;f++)
                {
                    float t=f/(float)rate, now=20+t;
                    if (f==180)
                    {
                        CheckMusic();
                        Isolate(Path.Combine(folder,"native"),people,1672,941);
                        Isolate(Path.Combine(folder,"small"),people,730,360);
                        Isolate(Path.Combine(folder,"wide"),people,width,height);
                        for (int i=0;i<4;i++)
                        {
                            people[i].Pose(now,Quaternion.identity,false,0,default,1);
                            people[i].Assign(cast[i],0,WorldPerformer.Seat(0,i),time:now);
                        }
                    }
                    if (f>=180) foreach(var actor in people) actor.Pose(now,Quaternion.identity,false,0,default,1);
                    if (!Draw(target,people,1,now,AlbumPlayer.SoloBeat(f,rate),SongDynamics.Sample(0,60+t),f<160,default))
                        throw new InvalidOperationException("Missing band material");
                    if (f==17||f==37||f==70||f==190||f==219)
                        for (int i=0;i<4;i++) CheckVisit(i,f==37?2:f==70?4:f==219?0:1);
                    var h=paint.GetVector(HandsId);
                    var e=paint.GetVector(EyesId);
                    var g=paint.GetVector(GrooveId);
                    csv.WriteLine(FormattableString.Invariant($"{f},{h.x},{h.y},{h.z},{h.w},{g.x},{g.y},{e.x},{e.y},{e.z},{e.w},{paint.GetVector(PoseId).x}"));
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    if (f==70) MeasureSolo(folder);
                    var bytes=image.GetRawTextureData();
                    raw.Write(bytes,0,bytes.Length);
                }
                Debug.Log("BAND PASS frames=220 channels=10 resolutions=3");
            }
            finally
            {
                RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
                foreach(var filter in stage.GetComponentsInChildren<MeshFilter>(true))
                    if(filter.sharedMesh!=null && !EditorUtility.IsPersistent(filter.sharedMesh))
                        UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
                UnityEngine.Object.DestroyImmediate(stage);
            }
        }
    }
}
#endif
