using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // One durable record per new unlock, even if its show finishes before the first upload.
    [Serializable]
    public sealed class StudioPlay
    {
        public long invitation;
        public string key;
        public int track,rank,producer;
        public int[] levels;
        public bool performed;
        public int acknowledged;

        internal int Stage => performed?2:1;
        internal bool Pending => acknowledged<Stage;
    }

    public sealed partial class Agency
    {
        public string studioOwner,studioGuestServer;
        public List<StudioPlay> studioPlays;
        internal bool PendingPlays => studioPlays!=null && studioPlays.Exists(p=>p.Pending);

        void RememberAlbum(Encore show)
        {
            var levels=new int[4];
            for(int i=0;i<4;i++)levels[i]=Find(show.MemberAt(i)).Skill(show.PartAt(i));
            studioPlays??=new List<StudioPlay>();
            studioPlays.Add(new StudioPlay{invitation=show.number,key=Guid.NewGuid().ToString("N"),
                track=show.track,rank=rank,producer=Math.Max(0,staff[3]),levels=levels});
        }

        void RememberPerformance(Encore show)
        {
            if(!show.IsBand || studioPlays==null)return;
            var play=studioPlays.Find(p=>p.invitation==show.number && p.track==show.track);
            if(play!=null)play.performed=true;
        }

#if UNITY_EDITOR
        internal static void VerifyStudioPlays()
        {
            int[] ids={0,1,3,2};
            var a=TestBand(0);
            if(a.PendingPlays || a.StartProduction(ids,1000)!="")throw new InvalidOperationException("New album");
            a.EndProduction();
            a.Advance(2500);
            if(a.PendingPlays || a.StartProduction(ids,2500)!="")throw new InvalidOperationException("Cancelled production");
            a.Advance(4000);
            if(!a.PendingPlays || a.studioPlays.Count!=1 || a.NextShow==null)throw new InvalidOperationException("Missing play");
            var play=a.studioPlays[0];
            if(play.track!=1 || play.performed || play.key.Length!=32 || play.levels.Length!=4 ||
               Array.Exists(play.levels,x=>x!=1) || a.CompleteShow(play.invitation+1))
                throw new InvalidOperationException("Recording snapshot");
            int sending=play.Stage;
            a.music.genre=1;
            a.Find(0).xp[0]=5000;
            if(!a.CompleteShow(play.invitation) || a.CompleteShow(play.invitation) || a.fans!=68)
                throw new InvalidOperationException("Show guard");
            play.acknowledged=sending;
            var restored=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(a));
            var pending=restored.studioPlays[0];
            if(!restored.PendingPlays || pending.key!=play.key || pending.track!=1 || pending.levels[0]!=1 ||
               pending.Stage!=2 || pending.acknowledged!=1)throw new InvalidOperationException("Late release receipt");
            pending.acknowledged=2;
            if(restored.PendingPlays)throw new InvalidOperationException("Duplicate show");
            var old=TestBand(0);
            old.Release(ids,out _,out _);
            old.studioPlays=null;
            if(!old.CompleteShow(old.NextShow.number) || old.PendingPlays)throw new InvalidOperationException("Legacy play");
            Debug.Log("STUDIO PLAYS PASS cancel offline unlock immutable show retry legacy");
        }
#endif
    }
}
