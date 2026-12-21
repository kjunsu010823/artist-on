#if UNITY_EDITOR
using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] StudioPages={"Loft","Piano","Arrival","Ensemble","Unison","Finish","Interiors","Founders","Rise","Sessions"};

        void SeedStudio(string label)
        {
            if(label=="Founders")
            {
                a=new Agency{clock=Now};
                a.BeginFounding(Now);
                return;
            }
            a.studioTicks=0;
            foreach(var p in a.artists)
            {
                p.rest=0;p.energy=100;p.job=2;p.session=p.Main;
                if(label is "Loft" or "Arrival" || label=="Piano" && p.id!=1)p.job=0;
                if(label=="Unison")p.session=1;
                if(label=="Sessions")p.session=new[]{0,4,3,5}[p.id];
                if(label is "Interiors" or "Rise")p.job=new[]{0,1,3,4}[p.id];
            }
            if(label=="Finish")a.rooms[2]=3;
            if(label=="Interiors")for(int j=0;j<5;j++)a.rooms[j]=3;
            if(label=="Rise")a.rank=1;
        }

        void OpenStudioShot(string label)
        {
            if(label is "Founders" or "Rise")return;
            Go(Page.Idle);
            SetFocusRoom(label=="Interiors"?0:2,true);
        }

        void StudioFrame(string label,int i)
        {
            if(label=="Arrival" && (i==5 || i==39))
            {
                a.Find(1).job=i==5?2:0;
                world.Refresh();
            }
            if(label=="Finish" && i is 1 or 20 or 40)
            {
                a.rooms[2]=1+i/20;
                world.Refresh();
            }
            if(label=="Interiors" && i%15==0)SetFocusRoom(new[]{0,1,3,4}[i/15],true);
            if(label=="Rise" && i is 1 or 15 or 30 or 45)
            {
                a.rank=i/15;
                Go(Page.Home);
                world.Refresh();
            }
            if(label=="Founders" && i%4==0 && a.Founding)ProgressFounding(false);
        }

        // 기존 1인 입퇴장 비교를 유지하고 네 사람이 순서대로 도착해 합주하는 UI 없는 장면을 별도로 저장한다.
        void CaptureEntrances(string folder,Camera cam,RenderTexture target,Texture2D tex)
        {
            QuietFocus(true);
            int[] start={0,10,5,15};
            using var raw=System.IO.File.Create(System.IO.Path.Combine(folder,"BandArrival.rgb"));
            for(int f=0;f<120;f++)
            {
                float time=f/20f;
                for(int id=0;id<4;id++) if(f==start[id])
                {
                    a.Find(id).job=2;
                    world.Refresh();
                }
                player.ReviewPlayback(60+time,0);
                Canvas.ForceUpdateCanvases();
                world.RenderFrame(20+time);
                world.CheckBandRoom();
                for(int id=0;id<4;id++)
                    switch(f-start[id])
                    {
                        case 17: world.CheckArrival(id,1);break;
                        case 37: world.CheckArrival(id,2);break;
                        case 47: world.CheckArrival(id,4);break;
                    }
                cam.Render();
                RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0,false);
                var rgb=tex.GetRawTextureData();
                raw.Write(rgb,0,rgb.Length);
            }
            // 퇴장 도중 취소하면 다시 착석할 수 있어야 하며 이동 중인 인물의 복제본이 남아서는 안 된다.
            a.Find(1).job=0;world.Refresh();world.RenderFrame(27);
            world.RenderFrame(27.8f);world.CheckArrival(1,1);
            a.Find(1).job=2;world.Refresh();world.RenderFrame(27.8f);
            world.CheckArrival(1,1);world.RenderFrame(30);world.CheckArrival(1,4);
            a.Find(1).session=4;world.Refresh();world.RenderFrame(31);
            if (world.RainVisible) throw new InvalidOperationException("Alternate rehearsal");
            a.Find(1).job=0;world.Refresh();world.RenderFrame(32);
            world.RenderFrame(32.8f);
            if (world.RainVisible) throw new InvalidOperationException("Departing alternate musician");
            world.RenderFrame(34);
            if (!world.RainVisible) throw new InvalidOperationException("Return to original rehearsal");
            Debug.Log("RAIN DEPARTURE PASS alternate to main after exit");
            QuietFocus(false);
        }
    }
}
#endif
