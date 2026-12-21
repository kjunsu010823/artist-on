using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    [Serializable]
    public sealed class Encore
    {
        public long number, income;
        public int a,b,partA,partB,track,newFans;
        // Older saves have only a and b. Band invitations store all four IDs by part.
        public int[] band;
        internal bool IsBand => band!=null && band.Length==4;
        internal int Count => IsBand ? 4 : 2;
        internal int MemberAt(int index) => IsBand ? band[index] : index==0 ? a : b;
        internal int PartAt(int index) => IsBand ? Agency.Parts[track<=3?0:1][index] : index==0 ? partA : partB;
        internal int Role(int id)
        {
            if(!IsBand)return id==a?partA:id==b?partB:-1;
            int slot=Array.IndexOf(band,id);
            return slot<0 ? -1 : PartAt(slot);
        }
        internal float StageX(int id)
        {
            if(!IsBand)return id==a ? -1.57f : 1.57f;
            // Keep the original order on stage, even after a genre or lineup change.
            return Array.IndexOf(band,id) switch { 1=>-3.6f,0=>-1.2f,3=>1.2f,_=>3.6f };
        }
        internal string PairName => IsBand ? "4인 풀 세션" : Agency.Names[a]+" × "+Agency.Names[b];
    }

    public sealed partial class Agency
    {
        // The recording is a snapshot. Later shifts, edited lineups and genre changes cannot change it.
        public List<Encore> invitations;
        public long fans,encoreCount,lastEncore;
        internal Encore NextShow => invitations!=null && invitations.Count>0 ? invitations[0] : null;

        void Invite(int[] ids,int tier,long fee)
        {
            if(tier<=0)return;
            Duet(ids,out int x,out int y);
            var parts=Parts[music.genre];
            int left=parts[Array.IndexOf(ids,x)],right=parts[Array.IndexOf(ids,y)];
            int growth=12+tier*6+2*(Find(x).Skill(left)+Find(y).Skill(right));
            invitations??=new List<Encore>();
            invitations.Add(new Encore{number=published,a=x,b=y,track=music.Target(music.genre),
                partA=left,partB=right,newFans=growth,income=Math.Min(fee/10,growth*60L*(1L<<(rank*2)))});
        }

        void InviteBand(int[] ids,long fee)
        {
            const int baseFans=60, fansPerLevel=2;
            int growth=baseFans;
            for(int i=0;i<4;i++)growth+=fansPerLevel*Find(ids[i]).Skill(Parts[music.genre][i]);
            invitations??=new List<Encore>();
            invitations.Add(new Encore{number=published,band=(int[])ids.Clone(),track=music.Target(music.genre),
                newFans=growth,income=Math.Min(fee/8,growth*60L*(1L<<(rank*2)))});
        }

        internal bool CompleteShow(long number)
        {
            var show=NextShow;
            if(show==null || show.number!=number || number<=lastEncore || number>published)return false;
            invitations.RemoveAt(0);
            lastEncore=number;
            encoreCount++;
            fans+=show.newFans;
            RememberPerformance(show);
            Give(show.income);
            return true;
        }

#if UNITY_EDITOR
        internal static void VerifyShows()
        {
            var t=new Agency{clock=1000};
            Puzzles.Init(t);t.StartAgency(0);t.AdvanceTour(1000,true);
            t.artists.Add(new Artist{id=1,name=Names[1]});t.money=900000;
            int[] ids={0,1,-1,-1};
            if(!t.Release(ids,out _,out _) || t.NextShow!=null)throw new InvalidOperationException("Show below threshold");
            t.Together(3,4);
            if(!t.Release(ids,out _,out _) || t.NextShow==null)throw new InvalidOperationException("Missing invitation");
            var first=t.NextShow;
            t.music.genre=1;
            if(!t.Release(ids,out _,out _) || t.NextShow!=first || first.track!=1 || first.partB!=1 ||
               t.invitations[1].partB!=4 || t.CompleteShow(t.published))
                throw new InvalidOperationException("Show order");
            var restored=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(t));
            long money=restored.money,earned=restored.earned;
            if(!restored.CompleteShow(first.number) || restored.CompleteShow(first.number) ||
                restored.money!=money+first.income || restored.earned!=earned+first.income ||
                restored.fans!=first.newFans || restored.encoreCount!=1 || first.income>t.RecordCost(ids)/10)
                throw new InvalidOperationException("Invalid show reward");
            var again=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(restored));
            if(again.CompleteShow(first.number) || !again.CompleteShow(t.published) || again.NextShow!=null)
                throw new InvalidOperationException("Repeated show claim");
            VerifyBandReleases();
            Debug.Log("LIVE PASS queue=2 order=ok postSaveReplay=blocked fans=ok ledger=ok");
        }
#endif
    }
}
