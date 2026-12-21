using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        // Only the seat next to the aisle can borrow an unoccupied turntable.
        internal RoomStation Deck {get;private set;}
        internal bool Excursion {get;private set;}
        internal void Offer(RoomStation deck)
        {
            if(Deck==deck)return;
            if(Deck!=null && Deck.Owner<0)Deck.ResetVinyl();
            Deck=deck;
            Excursion=false;
        }

        internal void StartWalk()
        {
            if(Excursion)return;
            Excursion=true;
            ResetSofa();
        }
        internal void ParkPlayer()
        {
            if(Deck!=null && Deck.Owner<0 && Deck.inUse)Deck.ResetVinyl();
        }
        internal void EndWalk()
        {
            if(!Excursion)return;
            if(Deck!=null && Deck.Owner<0)Deck.ResetVinyl();
            Excursion=false;
        }
    }

    internal sealed partial class WorldPerformer
    {
        internal bool Crossing {get;private set;}
        // 걷기에 약 3초를 할당하고 턴테이블의 기존 5.8초 접촉 주기를 유지한다.
        const float WalkStart=5.26f,Arrive=8.32f,Leave=14.12f,Home=17.18f;
        RoomStation Visit(ref float elapsed,ref float grip,ref float step,out float seatWeight)
        {
            Crossing=false;
            seatWeight=1;
            if(Station?.Deck==null || Station.Deck.Owner>=0)return Station;
            float phase=Repeat(elapsed,24);
            if(phase<WalkStart-.48f || phase>=Home)
            {
                Station.EndWalk();
                root.localPosition=seat;
                if(phase>=Home)
                {
                    seatWeight=SmoothStep(0,1,InverseLerp(Home,Home+.45f,phase));
                    elapsed=6+6*InverseLerp(Home,24,phase);
                }
                else elapsed=phase;
                return Station;
            }
            if(phase<WalkStart)
            {
                elapsed=phase;
                seatWeight=SmoothStep(1,0,InverseLerp(WalkStart-.48f,WalkStart,phase));
                root.localPosition=seat;
                return Station;
            }
            Station.StartWalk();
            seatWeight=0;
            Vector3 deck=seat+Station.Deck.Seat-Station.Seat;
            if(phase>=Arrive && phase<Leave)
            {
                root.localPosition=deck;
                elapsed=phase-Arrive;
                return Station.Deck;
            }

            // Walk in front of the tea table, then around the left speaker.
            if(phase>=Leave)Station.ParkPlayer();
            Crossing=true;
            grip=0;
            float p=phase<Arrive?InverseLerp(WalkStart,Arrive,phase):InverseLerp(Home,Leave,phase);
            // 통로로 나서면서 동시에 목표 방향으로 이동해 직교 카메라에서 제자리걸음하는 시간을 줄인다.
            float run=deck.x-seat.x;
            Vector3 a=new(seat.x+run*.29f,seat.y+.019f,-1.9f);
            Vector3 b=new(deck.x-run*.23f,a.y,a.z);
            Vector3 c=new(deck.x-run*.095f,deck.y,Lerp(a.z,deck.z,.45f));
            step = C2Travel(p, seat, a, b, c, deck, phase>=Leave);
            return null;
        }
#if UNITY_EDITOR
        internal void PreviewWalk(){stationTime-=5.5f;}
        internal void CheckLoungeWalk()
        {
            if(Station?.Deck==null)throw new System.InvalidOperationException("Missing turntable route");
            Vector3 expected=seat+Station.Deck.Seat-Station.Seat;
            Station.Deck.BeginCheck();
            for(int i=0;i<=176;i++)
            {
                Pose(stationTime+i*.1f,Quaternion.identity,true,i*.18f,default,.7f);
                if(i==72 && (!Crossing || root.localPosition.z> -1.4f) ||
                   i==105 && (Crossing || root.localPosition!=expected) ||
                   i==152 && !Crossing || i==176 && (root.localPosition!=seat || Station.Excursion))
                    throw new System.InvalidOperationException("Lounge route at "+i);
            }
            Station.Deck.VerifyTravel();
            if(Station.Deck.Contacts<=0 || Station.Deck.Error>.0002f)
                throw new System.InvalidOperationException("Missing LP contact");
            Debug.Log("LOUNGE PASS sofa -> aisle -> vinyl -> sofa");
        }
#endif
    }
}
