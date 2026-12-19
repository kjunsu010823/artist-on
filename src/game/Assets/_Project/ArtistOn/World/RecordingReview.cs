#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 同一张临时存档，同一段歌曲。直接读取游戏焦点视图，避开 MP4 色度压缩。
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
                        var bottomUp=frame.GetRawTextureData();
                        const int stride=3*TakeWidth;
                        for(int row=0;row<TakeHeight;row++)
                            Buffer.BlockCopy(bottomUp,stride*(TakeHeight-1-row),topDown,stride*row,stride);
                        output.Write(topDown,0,topDown.Length);
                        if(i==0)File.WriteAllBytes(Path.Combine(path,$"LV{level}.png"),frame.EncodeToPNG());
                        count++;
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
                foreach(var size in new[]{new Vector2(1460,720),new Vector2(730,360),new Vector2(720,1490)})
                {
                    rect.sizeDelta=size;
                    world.Focus(3,true);
                    world.Refresh();
                    world.RenderFrame(130);
                    world.VerifyFacility(3,3,1,false);
                    world.SaveTake(path,$"view{size.x}x{size.y}");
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

        void SaveTake(string dir,string name)
        {
            var prev=RenderTexture.active;
            var tex=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try
            {
                RenderTexture.active=surface;
                tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),tex.EncodeToPNG());
            }
            finally { RenderTexture.active=prev; DestroyImmediate(tex); }
        }
    }
}
#endif
