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
    }
}
#endif
