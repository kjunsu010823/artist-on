using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal enum RoomAction { Vocal, Mix, Laptop, Sofa, Vinyl, Planning }

    // A fixture belongs to the room, independently of who currently operates it.
    // Its origin is the actor's floor mark, including the height of any riser.
    internal sealed partial class RoomStation
    {
        readonly Transform root;
        internal readonly RoomAction Action;
        internal int Level {get;}
        internal int Owner {get;private set;}=-1;
        internal Vector3 Seat=>root.localPosition;
        internal int Part=>Action switch {RoomAction.Planning=>8, RoomAction.Vocal=>0, RoomAction.Sofa or RoomAction.Vinyl=>7, _=>6};
        internal float Sit=>Action switch { RoomAction.Planning=>164, RoomAction.Mix=>98, RoomAction.Laptop=>158, RoomAction.Sofa=>40+119*Weight, _=>0 };

        internal RoomStation(Transform room,RoomAction action,Vector3 foot,int level)
        {
            Action=action;
            Level=level;
            root=new GameObject("Station "+action){layer=AgencyWorld.Layer}.transform;
            root.SetParent(room,false);
            root.localPosition=foot;
            switch(action)
            {
                case RoomAction.Vocal: BuildBooth(); break;
                case RoomAction.Mix: BuildConsole(); break;
                case RoomAction.Laptop: BuildLaptop(); break;
                case RoomAction.Sofa: BuildSofa(); break;
                case RoomAction.Vinyl: BuildVinyl(); break;
            }
        }

        Transform Child(string name,Vector3 position)
        {
            var t=new GameObject(name){layer=AgencyWorld.Layer}.transform;
            t.SetParent(root,false);
            t.localPosition=position;
            return t;
        }
        Transform Bake(Furnishing f,string name)=>f.Bake(root,name).transform;

        internal void Reserve(int id)
        {
            if(Owner==id)return;
            Owner=id;
            switch(Action)
            {
                case RoomAction.Planning: ResetPlanning(); break;
                case RoomAction.Vocal: ResetMic(); break;
                case RoomAction.Mix: ResetConsole(); break;
                case RoomAction.Laptop: mug.gameObject.SetActive(id>=0); break;
                case RoomAction.Sofa: EndWalk();ResetSofa();break;
                case RoomAction.Vinyl: ResetVinyl(); break;
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal void Touch(Vector3 actual,Vector3 expected)
        {
#if UNITY_EDITOR
            Contacts++;
            Error=Max(Error,Vector3.Distance(actual,expected));
#endif
        }
#if UNITY_EDITOR
        internal int Contacts;
        internal float MinFader,MaxFader,MinGain,MaxGain;
        internal float Error;
        internal void BeginCheck()
        {
            Contacts=0;Error=0;
            leftTaps=rightTaps=0;
            CushionTravel=HighestSip=0;
            PlatterMoved=NeedleMoved=ButtonDown=false;
            MinFader=MinGain=float.PositiveInfinity;
            MaxFader=MaxGain=float.NegativeInfinity;
        }

        internal void VerifyTravel()
        {
            if(Action==RoomAction.Vinyl && (!PlatterMoved || !NeedleMoved || !ButtonDown))
                throw new System.InvalidOperationException($"Turntable {PlatterMoved} / {NeedleMoved} / {ButtonDown}");
            if(Action==RoomAction.Sofa && (CushionTravel<.25f || HighestSip<.99f))
                throw new System.InvalidOperationException("Sofa settling or mug lift");
            if(Action==RoomAction.Laptop && (leftTaps<3 || rightTaps<3 || Contacts!=leftTaps+rightTaps))
                throw new System.InvalidOperationException($"Typing contacts {Owner} {leftTaps}/{rightTaps}/{Contacts}");
            if(Action==RoomAction.Mix && (MaxFader-MinFader<.19f || MaxGain-MinGain<.15f))
                throw new System.InvalidOperationException("Console control travel");
        }
#endif
    }

    public sealed partial class AgencyWorld
    {
        readonly RoomStation[,] stations=new RoomStation[5,4];
        void Equip(int room)
        {
            for(int i=0;i<4;i++)stations[room,i]=null;
            int lv=interiors[room];
            if(lv<=0)return;
            var home=rooms[room];
            if(room==0)
                for(int i=0;i<4;i++)
                    stations[0,i]=new RoomStation(home,RoomAction.Planning,WorldPerformer.Seat(0,i),lv);
            if(room==4)
            {
                // Left cushion, right cushion, ottoman, record player in the painted order.
                for(int k=0;k<3;k++)
                    stations[4,k]=new RoomStation(home,RoomAction.Sofa,LoungePlaces.Foot(k),lv);
                stations[4,3]=new RoomStation(home,RoomAction.Vinyl,RoomStation.VinylSeat,lv);
            }
            if(room==1)
                for(int i=0;i<4;i++)
                    stations[1,i]=new RoomStation(home,RoomAction.Laptop,WorldPerformer.Seat(1,i),lv);
            // 녹음실 악기는 현재 솔로 연주자에 따라 표시하거나 숨긴다. 콘솔은 전담 엔지니어가 사용한다.
        }

#if UNITY_EDITOR
        internal void PreviewWalk()
        {
            foreach(var member in people)if(member.OnStage && member.Room==4)member.PreviewWalk();
            Refresh();
        }
        internal void VerifyRoomActions(int room)
        {
            if(room==3 && show==null){CheckRecording();return;}
            int mask=0;
            for(int i=0;i<4;i++)
            {
                var item=stations[room,i];
                if(item==null)continue;
                if(item.Level!=agency.rooms[room])throw new System.InvalidOperationException("Stale station");
                if(item.Owner<0)
                {
                    if((room==2 || room==3) && i<assigned[room])throw new System.InvalidOperationException("Unassigned station "+i);
                    continue;
                }
                if(room==1 && (item.Owner!=i || item.Action!=RoomAction.Laptop))
                    throw new System.InvalidOperationException("Workshop assignment "+i);
                var actor=System.Array.Find(people,p=>p.OnStage && p.ArtistId==item.Owner);
                if((mask&(1<<item.Owner))!=0 || actor==null || actor.Room!=room || actor.Station!=item)
                    throw new System.InvalidOperationException("Station ownership "+item.Action);
                mask|=1<<item.Owner;
                actor.VerifyStation();
                if(room==4 && item.Deck!=null && assigned[room]==1)actor.CheckLoungeWalk();
            }
            if(room==0 || room==1)
            {
                int expected=0;
                foreach(var a in agency.artists)if(a!=null && a.Room==room)expected|=1<<a.id;
                if(mask!=expected)throw new System.InvalidOperationException("Desk assignment mismatch in room "+room);
            }
            if(room==4 && mask!=LoungePlaces.Members(agency))
                throw new System.InvalidOperationException("Missing lounge station");
        }
#endif
    }
}
