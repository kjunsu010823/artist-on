#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 동일한 임시 저장 데이터와 곡 구간을 사용한다. 게임 집중 화면에서 직접 읽어 MP4 색차 압축의 영향을 피한다.
    internal sealed partial class RainFacility
    {
        // 목, 머리카락, 페이더, 박자를 고정한다. 표정 한 곳만 변경하고 원본 및 두 배율의 픽셀 경계를 확인한다.
        internal void CaptureBoothPoses(string path)
        {
            if(booth==null || cast.x!=1)throw new InvalidOperationException("No vocal close-up");
            Directory.CreateDirectory(path);
            var active=RenderTexture.active;
            var view=material.GetVector(View);
            var vocal=material.GetVector(Vocal);
            try
            {
                void Series(string prefix,int w,int h)
                {
                    var target=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
                    var frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                    try
                    {
                        material.SetVector(View,new Vector4((float)w/h,view.y,view.z,view.w));
                        void Shot(string name,float mouth,float eye)
                        {
                            material.SetVector(Vocal,new Vector4(mouth,eye,0,0));
                            Graphics.Blit(booth,target,material,boothPass);
                            RenderTexture.active=target;
                            frame.ReadPixels(new Rect(0,0,w,h),0,0,false);
                            File.WriteAllBytes(Path.Combine(path,prefix+"-"+name+".png"),frame.EncodeToPNG());
                        }
                        Shot("base",1,0);
                        Shot("blink",1,1);
                        Shot("close",0,0);
                        Shot("half",.45f,0);
                    }
                    finally
                    {
                        RenderTexture.active=active;
                        RenderTexture.ReleaseTemporary(target);
                        UnityEngine.Object.DestroyImmediate(frame);
                    }
                }
                Series("native",1672,941);
                Series("wide",1460,720);
                Series("small",730,360);
            }
            finally
            {
                material.SetVector(View,view);
                material.SetVector(Vocal,vocal);
            }
        }
    }

    public sealed partial class AgencyWorld
    {
        const int TakeWidth=1280, TakeHeight=720, TakeRate=24;
        public static int CaptureRecording(string path)
        {
            if(!Application.isBatchMode || Application.isPlaying || EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new InvalidOperationException("Use the Android review editor");
            Directory.CreateDirectory(path);
            var host=new GameObject("Recording QA",typeof(RectTransform));
            var previous=RenderTexture.active;
            var frame=new Texture2D(TakeWidth,TakeHeight,TextureFormat.RGB24,false);
            try
            {
                var rect=(RectTransform)host.transform;
                rect.sizeDelta=new Vector2(TakeWidth,TakeHeight);
                var a=new Agency{rooms=new[]{1,1,1,1,1},guided=false};
                for(int i=0;i<4;i++) a.artists.Add(new Artist{id=i,name=Agency.Names[i],job=i==0?3:0});
                a.music.paused=true;
                var world=host.AddComponent<AgencyWorld>();
                world.Init(rect,a);
                var player=host.AddComponent<AlbumPlayer>();
                player.enabled=false;
                player.Init(a,null);
                world.Playback=player;
                world.Focus(3,true);
                byte[] topDown=new byte[TakeWidth*TakeHeight*3];
                int count=0;
                for(int level=1;level<=3;level++)
                {
                    a.rooms[3]=level;
                    a.staff[3]=level==1?-1:0;
                    world.Refresh();
                    using var output=File.Create(Path.Combine(path,$"LV{level}.rgb"));
                    for(int i=0;i<5*TakeRate;i++)
                    {
                        player.ReviewPlayback(60+i/(double)TakeRate,0);
                        // 레벨 전환 시 촬영 시계를 초기화해 세 번의 재생 시각을 완전히 동일하게 유지한다.
                        world.RenderFrame(10f+i/(float)TakeRate);
                        if(i==0 || i==5*TakeRate-1)world.VerifyFacility(3,level,1,false);
                        if(world.surface.width!=TakeWidth || world.surface.height!=TakeHeight || !world.RainVisible)
                            throw new InvalidOperationException("Recording surface missing or resized");
                        RenderTexture.active=world.surface;
                        frame.ReadPixels(new Rect(0,0,TakeWidth,TakeHeight),0,0,false);
                        RenderTexture.active=previous;
                        var bottomUp=frame.GetRawTextureData();
                        const int stride=3*TakeWidth;
                        for(int row=0;row<TakeHeight;row++)
                            Buffer.BlockCopy(bottomUp,stride*(TakeHeight-1-row),topDown,stride*row,stride);
                        output.Write(topDown,0,topDown.Length);
                        if(i==0)File.WriteAllBytes(Path.Combine(path,$"LV{level}.png"),frame.EncodeToPNG());
                        count++;
                        if(i==0)world.facility.CaptureBoothPoses(Path.Combine(path,"poses",$"LV{level}"));
                    }
                }
                // 전체 멤버와 빈방, 세 종류의 악기 솔로, 방 패널 및 세로 화면을 검증한다.
                foreach(int mask in new[]{15,0,2,4,8,1})
                {
                    foreach(var member in a.artists)member.job=(mask&(1<<member.id))!=0?3:0;
                    world.Focus(3,false,true);
                    world.Refresh();
                    world.RenderFrame(30+5*mask);
                    world.VerifyFacility(3,3,mask,false);
                    world.SaveTake(path,"roster"+mask);
                }
                // 교대 첫 프레임부터 기존 씬이 직전 보컬을 다시 표시하면 안 된다.
                foreach(var exit in new[]{(1,0),(1,2),(15,14)})
                {
                    foreach(var member in a.artists)member.job=(exit.Item1&(1<<member.id))!=0?3:0;
                    world.Refresh();
                    world.RenderFrame(90);
                    world.VerifyFacility(3,3,exit.Item1,false);
                    foreach(var member in a.artists)member.job=(exit.Item2&(1<<member.id))!=0?3:0;
                    world.Refresh();
                    world.RenderFrame(90.05f);
                    world.VerifyFacility(3,3,exit.Item2,false);
                    if(world.recording.Active!=(exit.Item2==0?-1:1))
                        throw new InvalidOperationException("Unexpected artist after vocal handoff");
                    world.SaveTake(path,$"exit{exit.Item1}-{exit.Item2}");
                    world.RenderFrame(93);
                }
                foreach(var member in a.artists)member.job=member.id==0?3:0;
                foreach(var size in new[]{new Vector2(1460,720),new Vector2(730,360),new Vector2(720,1490)})
                {
                    rect.sizeDelta=size;
                    world.Focus(3,true);
                    world.Refresh();
                    world.RenderFrame(130);
                    world.VerifyFacility(3,3,1,false);
                    world.SaveTake(path,$"view{size.x}x{size.y}",(int)size.x,(int)size.y);
                }
                Debug.Log($"RECORDING REVIEW PASS frames={count} roster=6 views=3");
                return count;
            }
            finally
            {
                RenderTexture.active=previous;
                DestroyImmediate(frame);
                // CaptureReview와 동일하게 런타임 객체를 격리하며 배치 에디터 종료 시 일괄 해제한다.
                host.SetActive(false);
                var stageRoot=GameObject.Find("ARTIST ON • Diorama");
                if(stageRoot!=null)stageRoot.SetActive(false);
            }
        }

        void SaveTake(string dir,string name,int width=0,int height=0)
        {
            var prev=RenderTexture.active;
            // 집중 화면은 가로세로 비율에 따라 내부 캔버스를 구성한 뒤 최종 뷰포트에 표시한다.
            var display=width>0?RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32):null;
            var source=display!=null?display:surface;
            var tex=new Texture2D(source.width,source.height,TextureFormat.RGB24,false);
            try
            {
                if(display!=null)Graphics.Blit(surface,display);
                RenderTexture.active=source;
                tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=prev;
                if(display!=null)RenderTexture.ReleaseTemporary(display);
                DestroyImmediate(tex);
            }
        }
    }
}
#endif
