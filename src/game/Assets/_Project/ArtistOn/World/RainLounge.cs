using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // The three cushions and the turntable use the same left-to-right indices in both views.
    internal static class LoungePlaces
    {
        internal static int Members(Agency agency)
        {
            int mask=0;
            if(agency.artists!=null)
                foreach(var member in agency.artists)
                    if(member!=null && member.Room==4)mask|=1<<member.id;
            return mask;
        }

        internal static int Home(int member,int members)
        {
            if(member!=3)return member;
            // Only Navy has alternate hand-painted sofa plates. With three or more
            // members Navy operates the deck, even if an earlier cushion is vacant.
            int others=members&7;
            return others switch {0 or 2 or 4=>0,1=>1,_=>3};
        }

        // The nearest occupied cushion has the shortest unobstructed route to the player.
        internal static int Visitor(int occupied)=>occupied switch
        {
            1=>0, 2 or 3=>1, 4 or 5 or 6=>2, _=>-1
        };

        internal static Vector3 Foot(int seat)=>seat switch
        {
            0=>WorldPerformer.Seat(4,1), 1=>WorldPerformer.Seat(4,0),
            2=>new Vector3(-.51f,.057f,-.15f), _=>RoomStation.VinylSeat
        };
    }

    internal sealed partial class WorldPerformer
    {
        // 3D 씬과 턴테이블 예약 및 박자를 공유하며 별도 타이머를 만들지 않는다.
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
        static readonly int LoungeCup=Shader.PropertyToID("_LoungeCup");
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

        // 혼자 또는 두 명이 휴식할 때 턴테이블은 소파에서 걸어오는 멤버에게 할당한다.
        void SetLoungeSeats(WorldPerformer[] people,float now)
        {
            seats=Vector4.zero;
            float cup=-1;
            foreach(var person in people)
            {
                if(!person.OnStage || person.Room!=4)continue;
                int id=person.ArtistId;
                if(cast[id]==0)continue;
                int home=id==3?navyPlace:id;
                float t=person.VinylTrip(now,out bool back);
                // Standing and seated cels are discrete. Park the mug on the armrest
                // on that same frame so it never travels through the air on its own.
                if(home==0 && t>0)cup=1;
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
            material.SetFloat(LoungeCup,cup);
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
