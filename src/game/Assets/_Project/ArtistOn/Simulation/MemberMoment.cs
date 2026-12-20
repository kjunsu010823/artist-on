using System;
using System.Linq;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        // Zero is the empty slot in existing saves. One outstanding choice survives absence and restart.
        public int momentOwner,momentPartner,momentWork,momentCooldown,momentNumber;
        public bool HasMoment => momentOwner>=1 && momentOwner<=4 && Find(momentOwner-1)!=null;
        internal Artist MomentLead => HasMoment ? Find(momentOwner-1) : null;
        internal Artist MomentGuest => momentPartner>0 && momentPartner!=momentOwner ? Find(momentPartner-1) : null;

        void MomentTick(int participants)
        {
            if(momentCooldown>0){momentCooldown--;return;}
            if(participants==0 || HasMoment)return;
            if(++momentWork>=20)OfferMoment(participants);
        }

        void OfferMoment(int participants)
        {
            if(Touring || participants==0 || HasMoment || momentCooldown>0)return;
            // Choose among participants without advancing scouting or puzzle RNG.
            uint pick=unchecked((uint)seed+0x9e3779b9u*(uint)(momentNumber+1));
            pick=unchecked((pick^(pick>>16))*0x7feb352du);
            var choices=artists.Where(m=>(participants&(1<<m.id))!=0).ToArray();
            if(choices.Length==0)return;
            int who=choices[pick%(uint)choices.Length].id;
            var guest=artists.Where(m=>m.id!=who && BondPoints(who,m.id)<Close)
                .OrderBy(m=>BondPoints(who,m.id)).ThenBy(m=>m.id).FirstOrDefault();
            momentNumber++;momentOwner=who+1;
            momentPartner=guest==null ? 0 : guest.id+1;
            momentWork=0;
        }

        internal int MomentBenefit(bool practice)
        {
            var lead=MomentLead;
            if(lead==null)return 0;
            if(practice)return Math.Clamp((int)(lead.Cap(lead.Main)-lead.xp[lead.Main]),0,24);
            var other=MomentGuest;
            return other==null ? (lead.rest>0 ? 0 : Math.Clamp(120-lead.energy,0,12)) :
                Math.Min(5,Close-BondPoints(lead.id,other.id));
        }

        internal bool DecideMoment(int number,bool practice,out string result)
        {
            result="";
            if(!HasMoment || number!=momentNumber)return false;
            var lead=MomentLead;var other=MomentGuest;
            int add=MomentBenefit(practice);
            if(add==0)
            {
                Give(300);
                result="짧은 인터뷰 출연료 +300원";
            }
            else if(practice)
            {
                lead.xp[lead.Main]+=add;
                result=lead.name+"  ·  "+Sessions[lead.Main]+" 경험치 +"+add;
            }
            else if(other!=null)
            {
                Together((1<<lead.id)|(1<<other.id),add);
                result=lead.name+" × "+other.name+"  ·  친밀도 +"+add;
            }
            else
            {
                lead.energy+=add;
                result=lead.name+"  ·  체력 +"+add;
            }
            momentOwner=momentPartner=momentWork=0;momentCooldown=10;
            return true;
        }

#if UNITY_EDITOR
        internal static void VerifyMoments()
        {
            for(int i=0;i<4;i++)
            {
                var t=new Agency{clock=1000};
                Puzzles.Init(t);t.StartAgency(i);t.AdvanceTour(1000,true);
                int seed=t.seed;
                for(int n=0;n<19;n++)t.MomentTick(1<<i);
                if(t.HasMoment)throw new InvalidOperationException("Moment too early");
                t.MomentTick(1<<i);
                t.OfferMoment(15);
                if(t.momentNumber!=1 || t.momentOwner!=i+1 || t.seed!=seed)throw new InvalidOperationException("Moment overwrite");
                var copy=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(t));
                var owner=copy.Find(i);
                owner.xp[owner.Main]=owner.Cap(owner.Main)-2;
                if(!copy.DecideMoment(1,true,out _) || owner.xp[owner.Main]!=owner.Cap(owner.Main) ||
                    copy.DecideMoment(1,false,out _))throw new InvalidOperationException("Moment restore or cap");
                copy.OfferMoment(1<<i);
                if(copy.HasMoment)throw new InvalidOperationException("Cooldown");
                for(int n=0;n<10;n++)copy.MomentTick(0);
                copy.OfferMoment(1<<i);
                if(!copy.HasMoment || copy.DecideMoment(1,true,out _))throw new InvalidOperationException("Stale choice");
                t.Find(i).energy=116;
                if(!t.DecideMoment(1,false,out _) || t.Find(i).energy!=120)throw new InvalidOperationException("Solo recovery");
            }
            Debug.Log("MOMENT PASS stories=4 restore=ok caps=ok cooldown=ok duplicate=blocked");
        }
#endif
    }
}
