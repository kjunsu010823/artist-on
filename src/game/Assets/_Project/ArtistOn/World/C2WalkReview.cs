#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        internal float WalkSample(int frame)
        {
            // 턴테이블 위치에서 가는 구간과 오는 구간을 연결한다. 실제 자세는 휴게실의 동일 경로에서 가져온다.
            bool returning=frame>=72;
            float t=(frame%72)/71f;
            float elapsed=returning?Mathf.Lerp(Leave,Home-.001f,t):Mathf.Lerp(WalkStart,Arrive-.001f,t);
            Pose(stationTime+elapsed,Quaternion.identity,true,elapsed,default,.7f);
            CheckOverviewArt();
            CheckPortrait();
            if(t>.25f && t<.75f && (walkCell<0 || walkCell>=24 || (walkFacing<0)!=returning))
                throw new InvalidOperationException($"Wrong profile {identity}, frame {frame}");
            if((t==0 || t==1) && walkCell!=-1)
                throw new InvalidOperationException($"Unfinished turn {identity}, frame {frame}");
            return root.localPosition.x;
        }

        internal void ReleaseReviewMeshes()
        {
            if(walkMesh!=null && walkFilter.sharedMesh!=walkMesh)Object.DestroyImmediate(walkMesh);
            if(walkFilter!=null && walkFilter.sharedMesh!=body)Object.DestroyImmediate(body);
        }
    }

    // 각 멤버에 추적 관찰 프레임을 하나씩 두고 기존 카메라 방향과 발바닥 높이를 유지하여 소맷단과 발 교대를 가까이에서 확인한다.
    public static class C2WalkReview
    {
        public static int Capture(string output)
        {
            if(!Application.isBatchMode || Application.isPlaying)
                throw new InvalidOperationException("Isolated editor required");
            Directory.CreateDirectory(output);
            const int width=1280,height=460;
            var parent=new GameObject("C2 walk review");
            var old=RenderTexture.active;
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var frame=new Texture2D(width,height,TextureFormat.RGB24,false);
            var actors=new WorldPerformer[4];
            var tracks=new Transform[4];
            try
            {
                var cam=parent.AddComponent<Camera>();
                cam.enabled=false;
                cam.transform.position=new Vector3(0,1.30f,-12);
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.91f,.88f,.84f);
                cam.orthographic=true;
                cam.orthographicSize=1.64f;
                cam.cullingMask=1<<AgencyWorld.Layer;
                cam.allowHDR=false;
                cam.targetTexture=target;
                for(int i=0;i<4;i++)
                {
                    tracks[i]=new GameObject("Track "+i).transform;
                    tracks[i].SetParent(parent.transform,false);
                    var fixtures=new GameObject("Sofa and turntable");
                    fixtures.transform.SetParent(tracks[i],false);
                    fixtures.SetActive(false);
                    var actor=actors[i]=new WorldPerformer(tracks[i],i);
                    var sofa=new RoomStation(fixtures.transform,RoomAction.Sofa,LoungePlaces.Foot(LoungePlaces.Home(i,1<<i)),1);
                    var deck=new RoomStation(fixtures.transform,RoomAction.Vinyl,RoomStation.VinylSeat,1);
                    sofa.Reserve(i);
                    sofa.Offer(deck);
                    actor.Assign(new Artist{id=i,name=Agency.Names[i],rest=10,energy=35},4,sofa.Seat,time:0,station:sofa);
                    actor.CheckLoungeWalk();
                }
                using var file=File.Create(Path.Combine(output,"C2Walk.rgb"));
                for(int f=0;f<144;f++)
                {
                    for(int i=0;i<4;i++)
                    {
                        float x=actors[i].WalkSample(f);
                        tracks[i].position=Vector3.right*((i-1.5f)*2.26f-x);
                    }
                    cam.Render();
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    var bytes=frame.GetRawTextureData();
                    file.Write(bytes,0,bytes.Length);
                    if(f is 0 or 5 or 8 or 12 or 24 or 37 or 71 or 97 or 130 or 143)
                        File.WriteAllBytes(Path.Combine(output,$"Walk-{f:D3}.png"),frame.EncodeToPNG());
                }
                cam.targetTexture=null;
                return 144;
            }
            finally
            {
                RenderTexture.active=old;
                foreach(var actor in actors)actor?.ReleaseReviewMeshes();
                foreach(var filter in parent.GetComponentsInChildren<MeshFilter>(true))
                    if(filter.sharedMesh!=null && !UnityEditor.EditorUtility.IsPersistent(filter.sharedMesh))
                        Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(frame);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
#endif
