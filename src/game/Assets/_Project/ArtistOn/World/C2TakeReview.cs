#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace MusicTycoon.ArtistOn
{
    // 세 번의 녹음은 동일한 테마곡 구간을 사용한다. 전체 화면 캐릭터, 상세 원화의 악구, 등장자와 교대 지점을 대조한다.
    public sealed partial class AgencyWorld
    {
        public static void ReviewRecordingTakes(bool film=false,string output=null)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use edit mode");
            var dir=Path.GetFullPath(output??Path.Combine(Application.dataPath,"../.aibridge/tmp/recording-c2-takes"));
            Directory.CreateDirectory(dir);
            var old=RenderTexture.active;
            var host=new GameObject("Recording C2 review",typeof(RectTransform)){hideFlags=HideFlags.HideAndDontSave};
            var world=host.AddComponent<AgencyWorld>();
            try
            {
                var area=(RectTransform)host.transform;
                area.sizeDelta=new Vector2(1280,720);
                var a=new Agency{rooms=new[]{2,2,2,2,2},guided=false};
                for(int id=0;id<4;id++)
                    a.artists.Add(new Artist{id=id,name=Agency.Names[id],job=3,session=5});
                world.Init(area,a);
                world.stage.gameObject.hideFlags=HideFlags.HideAndDontSave;
                world.stage.position=new Vector3(1024,0,0);
                world.Playback=host.AddComponent<AlbumPlayer>();
                world.ReviewSky=new AgencySky(18.25f);
                world.RecordTakes(dir,film);
            }
            finally
            {
                RenderTexture.active=old;
                world.ReleaseOverview();
                DestroyImmediate(host);
            }
        }

        void RecordTakes(string dir,bool film)
        {
            const int width=1280,high=720,fps=30,frames=21*fps;
            var tex=new Texture2D(width,high,TextureFormat.RGB24,false);
            var copy=RenderTexture.GetTemporary(width,high,0,RenderTextureFormat.ARGB32);
            using var report=new StreamWriter(Path.Combine(dir,film?"film.txt":"checks.txt")){AutoFlush=true};
            void Grab(string label,Stream stream=null)
            {
                var old=RenderTexture.active;
                Graphics.Blit(surface,copy);
                RenderTexture.active=copy;
                tex.ReadPixels(new Rect(0,0,width,high),0,0,false);
                RenderTexture.active=old;
                if(stream==null) File.WriteAllBytes(Path.Combine(dir,label+".png"),tex.EncodeToPNG());
                else { var data=tex.GetRawTextureData();stream.Write(data,0,data.Length); }
            }
            void Seats(int mask,int level)
            {
                foreach(var p in agency.artists)p.job=(mask&(1<<p.id))!=0?3:0;
                agency.rooms[3]=level;
                Refresh();
            }
            int Frame(int view,float now,float music,bool set)
            {
                if(set)
                {
                    Focus(view==2?3:-1,false,view==2);
                    Refresh();
                    height=0;
                }
                Playback.SampleOverviewTrack(music);
                nextFrame=0;
                if(view==1)
                {
                    if(dirty)Arrange((float)width/high);
                    centre=planned=(Vector2)rooms[3].localPosition+new Vector2(0,1.94f);
                    height=plannedHeight=7.20f;
                }
                RenderFrame(now);
                if((view==2)!=RainVisible)throw new InvalidOperationException("Wrong camera mode");
                int sample=CheckRecording();
                if(view==2)VerifyFacility(3,agency.rooms[3],recording.Roster,false);
                return sample;
            }
            try
            {
                if(!film)
                {
                    // 실제 선택, 해제, 1인 잔류를 재현하며 멤버 목록이 캐릭터 번호순이라고 가정하지 않는다.
                    agency.artists.Reverse();
                    for(int level=1;level<=3;level++)
                    {
                        for(int mask=0;mask<16;mask++)
                        {
                            Seats(mask,level);
                            float now=50*level+mask*2;
                            int a=Frame(0,now,now,true);
                            int b=Frame(2,now,now,true);
                            if(a!=b)throw new InvalidOperationException($"View mismatch {level}:{mask}");
                            if(mask==0 || (mask&(mask-1))==0)
                            {
                                Grab($"Booth{level}-{mask}");
                                Frame(1,now,now,true);
                                Grab($"Room{level}-{mask}");
                            }
                            int seen=0;
                            for(int step=0;step<=18;step++)
                            {
                                float t=now+.9f*step;
                                Frame(2,t,t,step==0);
                                if(recording.Active>=0)seen|=1<<recording.Active;
                            }
                            if(seen!=mask)throw new InvalidOperationException($"Rotation {level} expected {mask} saw {seen}");
                        }
                        report.WriteLine($"LV{level} all 16 rosters passed including empty, solo, sparse and full");
                    }
                    // 비현재 멤버 또는 현재 멤버의 퇴장, 빈방, 재입장, 곡 전환, 화면 이동에서 악기가 남아서는 안 된다.
                    foreach(int mask in new[]{0,15,13,12,4,0,8})
                    {
                        Seats(mask,2);
                        Frame(2,300,32,true);
                        if(recording.Active!=(mask switch{0=>-1,15 or 13=>0,8=>3,_=>2}))
                            throw new InvalidOperationException("Roster change: "+mask);
                    }
                    report.WriteLine("Reassignment and immediate room changes passed");
                    Seats(15,2);
                    foreach(var size in new[]{new Vector2(720,1490),new Vector2(1460,720),new Vector2(730,360)})
                    {
                        ((RectTransform)transform).sizeDelta=size;
                        Frame(2,302,34,true);
                        var native=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
                        var save=RenderTexture.active;
                        RenderTexture.active=surface;
                        native.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0,false);
                        RenderTexture.active=save;
                        File.WriteAllBytes(Path.Combine(dir,$"View{(int)size.x}.png"),native.EncodeToPNG());
                        DestroyImmediate(native);
                    }
                    report.WriteLine("Portrait, wide and compact surface checks passed");
                    return;
                }
                int[] poses=new int[frames],owners=new int[frames];
                float[] beats=new float[frames];
                for(int view=0;view<3;view++)
                {
                    var hits=new int[4];
                    float error=0;
                    Seats(0,3);
                    Frame(0,90,31,true);
                    Seats(15,3);
                    int previous=-1,transitions=0;
                    using var stream=File.Create(Path.Combine(dir,new[]{"Building","Room","Detail"}[view]+".rgb"));
                    for(int f=0;f<frames;f++)
                    {
                        float time=f/(float)fps;
                        int pose=Frame(view,100+time,32+time,f==0);
                        int who=recording.Active;
                        var gear=recording.CheckInstruments();
                        hits[who]+=gear.Pressed;
                        error=Mathf.Max(error,gear.ContactError);
                        if(who!=previous)
                        {
                            if(who!=((previous+1)&3))throw new InvalidOperationException("Unexpected order");
                            report.WriteLine($"view={view} frame={f} artist={who} beat={recording.Beat:F4}");
                            transitions++;
                            previous=who;
                        }
                        if(view==0){poses[f]=pose;owners[f]=who;beats[f]=recording.Beat;}
                        else if(poses[f]!=pose || owners[f]!=who || beats[f]!=recording.Beat)
                            throw new InvalidOperationException($"Out of sync at {view}:{f}");
                        if(f%150==45)Grab($"Cam{view}-{who}");
                        Grab(null,stream);
                    }
                    if(transitions!=5)throw new InvalidOperationException("Did not loop");
                    if(Array.IndexOf(hits,0)>=0)throw new InvalidOperationException("Missing instrument contact");
                    report.WriteLine(view==2 ? $"PASS painted detail frames={frames} artwork, artist, beat and fade" :
                        $"PASS view={view} frames={frames} contacts={string.Join(",",hits)} maxError={error:F7}");
                }
            }
            finally
            {
                DestroyImmediate(tex);
                RenderTexture.ReleaseTemporary(copy);
            }
        }
    }
}
#endif
