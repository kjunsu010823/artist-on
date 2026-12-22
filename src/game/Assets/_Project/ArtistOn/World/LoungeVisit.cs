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

            // 찻상 앞 통로를 따라 가되 캐비닛 왼쪽 바깥에서 먼저 뒤쪽으로 돈다.
            // 정면 카메라에서도 몸이 스피커를 통과하지 않고 뒤에서 LP를 조작한다.
            if(phase>=Leave)Station.ParkPlayer();
            Crossing=true;
            grip=0;
            float p=phase<Arrive?InverseLerp(WalkStart,Arrive,phase):InverseLerp(Home,Leave,phase);
            float run=deck.x-seat.x;
            float side=deck.x-RoomStation.VinylHalfWidth-.62f;
            bool ottoman=Station.Seat.x> -1;
            float front=deck.z-(ottoman?.44f:1.58f);
            Vector3 a=new(Min(seat.x+run*.29f,side-.55f),seat.y+.019f,front);
            Vector3 b=new(side-.29f,a.y,front+(ottoman?0:.20f));
            Vector3 c=new(side,deck.y,deck.z+.035f);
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
            for(int i=0;i<=352;i++)
            {
                Pose(stationTime+i*.05f,Quaternion.identity,true,i*.09f,default,.7f);
                if(Crossing || i>=167 && i<283)Station.Deck.CheckVinylApproach(root.position);
                if(i==144 && (!Crossing || root.localPosition.x<=seat.x) ||
                   i==210 && (Crossing || root.localPosition!=expected) ||
                   i==304 && !Crossing || i==352 && (root.localPosition!=seat || Station.Excursion))
                    throw new System.InvalidOperationException("Lounge route at "+i);
            }
            Station.Deck.VerifyTravel();
            if(Station.Deck.Contacts<=0 || Station.Deck.Error>.0002f)
                throw new System.InvalidOperationException("Missing LP contact");
            Debug.Log("LOUNGE PASS sofa -> aisle -> vinyl -> sofa, cabinet clearance");
        }
#endif
    }
}
