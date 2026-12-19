using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // 与三维场景共用唱机的预约和节拍，不另开计时器。
        internal float VinylTrip(float now,out bool returning)
        {
            returning=false;
            if(Station?.Deck==null || Station.Deck.Owner>=0)return 0;
            float phase=Repeat(Max(0,now-stationTime),24);
            if(phase<WalkStart || phase>=Home)return 0;
            if(phase<Arrive)return InverseLerp(WalkStart,Arrive,phase);
            if(phase<Leave)return 1;
            returning=true;
            return InverseLerp(Home,Leave,phase);
        }
    }

    internal sealed partial class RainFacility
    {
        static readonly int LoungeSeats=Shader.PropertyToID("_LoungeSeats");
        static readonly int[] Decks={Shader.PropertyToID("_Deck0"),Shader.PropertyToID("_Deck1"),Shader.PropertyToID("_Deck2")};
        Vector4 seats;
        int navyPlace=3;

        bool LoadDecks(int id,string path)
        {
            for(int i=0;i<3;i++)
            {
                var texture=id==4?Resources.Load<Texture2D>(path+"Deck"+i):null;
                if(id==4 && !texture)return false;
                material.SetTexture(Decks[i],texture);
            }
            return true;
        }

        // 独处或两人休息时，唱机留给从沙发走来的成员。
        void SetLoungeSeats(WorldPerformer[] people,float now)
        {
            seats=Vector4.zero;
            foreach(var person in people)
            {
                if(!person.OnStage || person.Room!=4)continue;
                int id=person.ArtistId;
                if(cast[id]==0)continue;
                int home=id==3?navyPlace:id;
                float t=person.VinylTrip(now,out bool back);
                if(t<=0) seats[home]=id+1;
                else if(t>=1)seats.w=id+1;
                else
                {
                    var origin=Rooms[4].Feet[home];
                    var deck=Rooms[4].Feet[3];
                    float u=SmoothStep(0,1,t);
                    var foot=Vector2.Lerp(origin,deck,u);
                    float aisle=Min(1,Min(t,1-t)*4);
                    foot.y=Lerp(foot.y,842,SmoothStep(0,1,aisle));
                    walks[id]=Walker(foot,foot.x-origin.x,back?-1:1);
                    cast[id]=0;
                    Walking=true;
                }
            }
            material.SetVector(LoungeSeats,seats);
        }

#if UNITY_EDITOR
        internal void CheckVisit(int id,bool crossing,bool atDeck)
        {
            Verify(4,1,crossing?0:1<<id,crossing);
            if((atDeck?seats.w!=id+1:seats.w!=0) || (walks[id].z!=0)!=crossing)
                throw new System.InvalidOperationException("Lounge excursion lost its visitor");
        }
#endif
    }

#if UNITY_EDITOR
    public sealed partial class AgencyWorld
    {
        internal void VerifyVisitToDeck(int id,int stage)
        {
            facility.CheckVisit(id,stage==0 || stage==2,stage==1);
            CaptureRole(10+4*id+stage);
        }
    }
#endif
}
