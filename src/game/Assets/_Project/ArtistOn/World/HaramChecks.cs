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
            if (ensembleLoaded || paint.GetTexture(BandId) || paint.GetTexture(SettleId))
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
                void Save(string name,Vector4 pose)
                {
                    actor.SetVector(PoseId,pose);
                    Graphics.Blit(null,target,actor);
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,320,512),0,0,false);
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
                    File.WriteAllBytes(Path.Combine(folder,name+".png"),frame.EncodeToPNG());
                    Debug.Log($"ALPHA PASS name={name} opaque={opaque} edge={edge} foot={foot}");
                }
                Save("rest",new Vector4(0,0,2,0));
                Save("vocal",new Vector4(3,0,0,0));
                Save("vowel",new Vector4(3,2,1,0));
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
