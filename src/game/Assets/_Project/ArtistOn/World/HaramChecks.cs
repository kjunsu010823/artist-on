#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainPractice
    {
        // 采样点以 320×512 透明图的左上角为原点。用亮度和通道差检查闭眼残留与串色。
        static void CheckFace(Color32[][] faces)
        {
            static int Delta(Color32 a,Color32 b) =>
                Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));
            int leaks=0;
            for (int index=0;index<faces.Length;index++)
            {
                int nearEye=0,farEye=0,mouth=0;
                var current=faces[index];
                for (int y=0;y<512;y++)
                for (int x=0;x<320;x++)
                {
                    int p=(511-y)*320+x;
                    var c=current[p];
                    if (c.a!=faces[0][p].a) leaks++;
                    int blink=Delta(c,faces[index%3][p]);
                    int vowel=Delta(c,faces[index-index%3][p]);
                    bool left=x>=115 && x<=157 && y>=100 && y<136;
                    bool right=x>=164 && x<=185 && y>=91 && y<120;
                    bool lips=x>=153 && x<=178 && y>=124 && y<148 && x+y<319;
                    if ((blink>0 && !left && !right) || (vowel>0 && !lips) || (blink>0 && vowel>0)) leaks++;
                    if (blink>=12 && left) nearEye++;
                    if (blink>=12 && right) farEye++;
                    if (vowel>=12) mouth++;
                    // 闭眼时不能残留原瞳孔，也不能多出一个鼻尖。
                    if (index>=3 && x==152 && y==126 && (c.g<140 || c.b<95)) leaks++;
                    if (index>=3 && x==173 && y==117 && c.g<145) leaks++;
                }
                if ((index>=3 && (nearEye<200 || farEye<70)) || (index%3!=0 && mouth<100))
                    throw new InvalidOperationException($"Inactive face {index} L={nearEye} R={farEye} lips={mouth}");
            }
            if (leaks!=0) throw new InvalidOperationException($"Haram face leakage: {leaks}");
            Debug.Log("HARAM FACE PASS combinations=9 leaks=0");
        }

        // 使用与游戏一致的着色函数在无背景缓冲区独立绘制角色，检查透明边界和脚底。
        partial void RunSoloChecks(string folder)
        {
            if (ensembleLoaded || paint.GetTexture(BandId) || paint.GetTexture(SettleId) || paint.GetTexture(StepsId))
                throw new InvalidOperationException("Unexpected ensemble dependency");
            var shader = Resources.Load<Shader>(Root+"HaramSprite");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Missing solo shader");
            var actor = new Material(shader);
            actor.SetTexture(HaramId,paint.GetTexture(HaramId));
            actor.SetTexture("_GripArt",paint.GetTexture("_GripArt"));
            var target = RenderTexture.GetTemporary(320,512,0,RenderTextureFormat.ARGB32);
            var frame = new Texture2D(320,512,TextureFormat.RGBA32,false);
            var previous = RenderTexture.active;
            try
            {
                var frames=Directory.CreateDirectory(Path.Combine(folder,"alpha"));
                void RenderActor(Vector4 pose)
                {
                    actor.SetVector(PoseId,pose);
                    Graphics.Blit(null,target,actor);
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,320,512),0,0,false);
                }
                void Save(string name,Vector4 pose,bool check=true)
                {
                    RenderActor(pose);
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
                // 穷举眼睛与嘴的组合，避免只检查动画时序却漏掉边缘闪烁。
                var faces=new Color32[9][];
                for(int index=0;index<faces.Length;index++)
                {
                    RenderActor(new Vector4(3,index/3,index%3,0));
                    faces[index]=frame.GetPixels32();
                }
                CheckFace(faces);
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
                    actor.SetVector(GripId,new Vector4(pose.x==3 ? 1 : 0,1,0,0));
                    Save(i.ToString("D3"),pose,false);
                }
                if (steps!=15 || arms!=8 || lips!=7 || (eyes&5)!=5)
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
