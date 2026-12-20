#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 同一张临时存档，同一段歌曲。直接读取游戏焦点视图，避开 MP4 色度压缩。
    internal sealed partial class RainFacility
    {
        // 固定脖颈、头发、推子与节拍。只改变一处表情，并检查原图和两种缩放下的像素边界。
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
                        // 切换等级时重置拍摄时钟，三次播放的时刻完全相同。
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
                // 全员与空房、三种器乐独奏、房间面板及竖屏。
                foreach(int mask in new[]{15,0,2,4,8,1})
                {
                    foreach(var member in a.artists)member.job=(mask&(1<<member.id))!=0?3:0;
                    world.Focus(3,false,true);
                    world.Refresh();
                    world.RenderFrame(30+5*mask);
                    world.VerifyFacility(3,3,mask,false);
                    world.SaveTake(path,"roster"+mask);
                }
                // 交接第一帧就不能让旧场景再显示刚才的主唱。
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
                // 与 CaptureReview 一致，隔离运行时对象，退出批处理编辑器时统一释放。
                host.SetActive(false);
                var stageRoot=GameObject.Find("ARTIST ON • Diorama");
                if(stageRoot!=null)stageRoot.SetActive(false);
            }
        }

        void SaveTake(string dir,string name,int width=0,int height=0)
        {
            var prev=RenderTexture.active;
            // 焦点视图按宽高比分配内部画布，再显示到最终视口。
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
