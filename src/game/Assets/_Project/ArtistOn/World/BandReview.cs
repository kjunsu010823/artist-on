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
        // 한 번에 한 부위만 변경하고 다른 부위와 날씨 시계는 유지한다. 측정 이미지는 게임에서 실제 사용하는 머티리얼로 생성한다.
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
                    if (!Draw(target,people,level,24,0,1,true,default,fullRoster:true))
                        throw new InvalidOperationException("Missing rehearsal");
                    Save("level"+level);
                }
                Draw(target,people,1,24,0,1,true,default,fullRoster:true);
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
                if (width!=1460) return;
                // 빈 좌석별로 실루엣 경계를 확인한다. 다른 연주자들의 일부가 빈자리 쪽에 나타나면 안 된다.
                paint.SetVector(HandsId,Vector4.zero);
                paint.SetVector(EyesId,Vector4.zero);
                paint.SetVector(GrooveId,Vector4.zero);
                for(int i=0;i<16;i++)
                {
                    Vector4 active=new Vector4(i&1,(i>>1)&1,(i>>2)&1,(i>>3)&1);
                    paint.SetVector(SeatsId,active);
                    paint.SetVector(ReadyId,Vector4.zero);
                    Graphics.Blit(vacant,target,paint,0);
                    Save($"seat{i:D2}");
                    paint.SetVector(SeatsId,Vector4.zero);
                    paint.SetVector(ReadyId,active);
                    Graphics.Blit(vacant,target,paint,0);
                    Save($"ready{i:D2}");
                }
                paint.SetVector(ReadyId,Vector4.zero);
                paint.SetVector(SeatsId,seats);
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        // 발걸음을 고정하고 날씨 시계만 바꾼다. 동일 프레임의 빈방을 다시 그려 유리 영역의 대조 자료로 사용한다.
        void CaptureTravel(string folder,int frame,Texture2D image,RenderTexture target)
        {
            string path=Path.Combine(folder,"travel");
            Directory.CreateDirectory(path);
            var view=paint.GetVector(ViewId);
            void Save(string name)
            {
                Graphics.Blit(vacant,target,paint,0);
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
                File.WriteAllBytes(Path.Combine(path,$"{frame:D3}-{name}.png"),image.EncodeToPNG());
            }
            paint.SetVector(ViewId,view+new Vector4(0,.137f,0,0));
            Save("weather");
            for(int i=0;i<4;i++) paint.SetVector(Routes[i],Vector4.zero);
            Save("emptyWeather");
            paint.SetVector(ViewId,view);
            Save("empty");
            for(int i=0;i<4;i++) paint.SetVector(Routes[i],walkers[i]);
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
                    if (!Draw(target,people,1,now,AlbumPlayer.SoloBeat(f,rate),SongDynamics.Sample(0,60+t),f<160,default,fullRoster:true))
                        throw new InvalidOperationException("Missing band material");
                    CheckBandRoom();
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
                    if (f==14 || f==17 || f==20 || f==27 || f==28 || f==31 || f==33 ||
                        f==189 || f==192 || f==198 || f==200 || f==203)
                        CaptureTravel(folder,f,image,target);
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
