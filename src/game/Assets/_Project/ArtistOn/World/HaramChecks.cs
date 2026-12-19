#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainPractice
    {
        // 使用与游戏一致的着色函数在无背景缓冲区独立绘制角色，检查透明边界和脚底。
        partial void RunSoloChecks(string folder)
        {
            if (ensembleLoaded || paint.GetTexture(BandId) || paint.GetTexture(SettleId) || paint.GetTexture(StepsId))
                throw new InvalidOperationException("Unexpected ensemble dependency");
            var shader = Resources.Load<Shader>(Root+"HaramSprite");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Missing solo shader");
            var actor = new Material(shader);
            actor.SetTexture(HaramId,paint.GetTexture(HaramId));
            var target = RenderTexture.GetTemporary(320,512,0,RenderTextureFormat.ARGB32);
            var frame = new Texture2D(320,512,TextureFormat.RGBA32,false);
            var previous = RenderTexture.active;
            try
            {
                var frames=Directory.CreateDirectory(Path.Combine(folder,"alpha"));
                void Save(string name,Vector4 pose,bool check=true)
                {
                    actor.SetVector(PoseId,pose);
                    Graphics.Blit(null,target,actor);
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,320,512),0,0,false);
                    File.WriteAllBytes(Path.Combine(check?folder:frames.FullName,name+".png"),frame.EncodeToPNG());
                    if (!check) return;
                    var colors = frame.GetPixels32();
                    int opaque=0,edge=0,foot=512;
                    for(int i=0;i<colors.Length;i++)
                    {
                        int x=i%320, y=i/320;
                        if(colors[i].a<128) continue;
                        if (x<2 || x>=318 || y<2 || y>=510) edge++;
                        foot=Math.Min(foot,y);
                        opaque++;
                    }
                    if(opaque<35000 || opaque>97000 || edge!=0 || Math.Abs(foot-21)>3)
                        throw new InvalidOperationException($"Haram {name} opaque={opaque} edge={edge} foot={foot}");
                    Debug.Log($"ALPHA PASS name={name} opaque={opaque} edge={edge} foot={foot}");
                }
                Save("rest",new Vector4(0,0,2,0));
                Save("vocal",new Vector4(3,0,0,0));
                Save("vowel",new Vector4(3,2,1,0));
                for(int arm=0;arm<6;arm++) Save("arm"+arm,new Vector4(arm,0,0,0));
                for(int step=1;step<=4;step++) Save("step"+step,new Vector4(0,0,2,step));
                int arms=0,steps=0,lips=0,eyes=0;
                using var trace=File.CreateText(Path.Combine(folder,"poses.csv"));
                trace.WriteLine("frame,arm,eyes,lip,step");
                for(int i=0;i<soloPoses.Length;i++)
                {
                    var pose=soloPoses[i];
                    trace.WriteLine($"{i},{pose.x},{pose.y},{pose.z},{pose.w}");
                    if (pose.w>0) steps|=1<<((int)pose.w-1);
                    else
                    {
                        arms|=1<<(int)pose.x;
                        lips|=1<<(int)pose.z;
                        eyes|=1<<(int)pose.y;
                    }
                    Save(i.ToString("D3"),pose,false);
                }
                if (steps!=15 || arms!=63 || lips!=7 || (eyes&5)!=5)
                    throw new InvalidOperationException($"Incomplete motions arms={arms} steps={steps} lips={lips} eyes={eyes}");
                Debug.Log($"HARAM PASS steps={steps} arms={arms} lips={lips} eyes={eyes} frames={soloPoses.Length}");
            }
            finally
            {
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(frame);
                UnityEngine.Object.DestroyImmediate(actor);
            }
        }
    }
}
#endif
