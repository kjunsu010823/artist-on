#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AgencyWorld
    {
        internal void CaptureFacilityPixels(string folder)
        {
            if (facility==null || !RainVisible) throw new InvalidOperationException("Missing painted room");
            facility.SnapshotControls(folder);
        }
    }

    internal sealed partial class RainFacility
    {
        // 复制材质，固定天气、灯和音乐。每次仅允许一位成员的一个动作改变。
        internal void SnapshotControls(string folder)
        {
            if (cast!=Vector4.one || Walking) throw new InvalidOperationException("Four stationary members required");
            var previous=RenderTexture.active;
            var test=new Material(material){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                test.SetVector(Cast,cast);
                test.SetVector(LoungeSeats,seats);
                for(int k=0;k<4;k++) test.SetVector(Motion[k],Vector4.zero);
                test.SetVector(Staff,Vector4.zero);
                test.SetVector(Clock,Vector4.zero);
                void Series(string name,int width,int height)
                {
                    string dir=Path.Combine(folder,name);
                    Directory.CreateDirectory(dir);
                    var target=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
                    var output=new Texture2D(width,height,TextureFormat.RGB24,false);
                    try
                    {
                        test.SetVector(View,new Vector4((float)width/height,15.9f,1,room));
                        test.SetVector(Cast,cast);
                        test.SetVector(Staff,Vector4.zero);
                        test.SetFloat("_SoloTake",0);
                        for(int i=-1;i<8;i++)
                        {
                            var b=Vector4.zero;
                            var h=Vector4.zero;
                            if (i>=4) h[i-4]=1; else if(i>=0)b[i]=1;
                            test.SetVector(Blink,b);
                            test.SetVector(Gesture,h);
                            Graphics.Blit(vacant,target,test,0);
                            RenderTexture.active=target;
                            output.ReadPixels(new Rect(0,0,width,height),0,0,false);
                            string file=i<0?"base":i<4?"blink"+i:"hand"+(i-4);
                            File.WriteAllBytes(Path.Combine(dir,file+".png"),output.EncodeToPNG());
                        }
                        if(room==0)
                        {
                            // Fixed office beats: resting, nod, pen, presenter blink, clipboard.
                            test.SetVector(Staff,new Vector4(1,1,0,0));
                            test.SetVector(Blink,Vector4.zero);
                            test.SetVector(Gesture,Vector4.zero);
                            float[] samples={.7f,.47f,.98f,4.96f,1.35f};
                            for(int i=0;i<samples.Length;i++)
                            {
                                test.SetVector(View,new Vector4((float)width/height,samples[i],1,room));
                                Graphics.Blit(vacant,target,test,0);
                                RenderTexture.active=target;
                                output.ReadPixels(new Rect(0,0,width,height),0,0,false);
                                File.WriteAllBytes(Path.Combine(dir,$"staff{i}.png"),output.EncodeToPNG());
                            }
                            // Same clock, level and camera for the exterior edges and the lamp.
                            test.SetVector(Cast,Vector4.zero);
                            for(int j=0;j<4;j++)
                            {
                                test.SetVector(Staff,j==0?Vector4.zero:new Vector4(1,0,0,0));
                                test.SetVector(View,new Vector4((float)width/height,samples[Math.Max(0,j-1)],1,room));
                                Graphics.Blit(vacant,target,test,0);
                                RenderTexture.active=target;
                                output.ReadPixels(new Rect(0,0,width,height),0,0,false);
                                File.WriteAllBytes(Path.Combine(dir,$"manager{j}.png"),output.EncodeToPNG());
                            }
                        }
                        if(room==3)
                        {
                            // 对三套独奏原画单独检查，不能只测四人合成画面。
                            for(int player=1;player<=3;player++)
                            {
                                var one=Vector4.zero;
                                one[player]=1;
                                test.SetFloat("_SoloTake",player+1);
                                test.SetVector(Cast,one);
                                for(int action=0;action<4;action++)
                                {
                                    test.SetVector(Blink,(action&1)!=0?one:Vector4.zero);
                                    test.SetVector(Gesture,(action&2)!=0?one:Vector4.zero);
                                    Graphics.Blit(vacant,target,test,0);
                                    RenderTexture.active=target;
                                    output.ReadPixels(new Rect(0,0,width,height),0,0,false);
                                    File.WriteAllBytes(Path.Combine(dir,$"solo{player}-{action}.png"),output.EncodeToPNG());
                                }
                            }
                        }
                    }
                    finally
                    {
                        RenderTexture.active=previous;
                        RenderTexture.ReleaseTemporary(target);
                        Object.DestroyImmediate(output);
                    }
                }
                Series("native",1672,941);
                Series("wide",1460,720);
                Series("small",730,360);
                Debug.Log($"FACILITY PIXELS room={room} poses=24");
            }
            finally { Object.DestroyImmediate(test); }
        }
    }
}
#endif
