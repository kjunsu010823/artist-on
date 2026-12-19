using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal enum RoomAction { Vocal }

    // A fixture belongs to the room, independently of who currently operates it.
    // Its origin is the actor's floor mark, including the height of any riser.
    internal sealed partial class RoomStation
    {
        readonly Transform root;
        internal readonly RoomAction Action;
        internal int Level {get;}
        internal int Owner {get;private set;}=-1;
        internal Vector3 Seat=>root.localPosition;
        internal int Part=>0;
        internal float Sit=>0;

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
                case RoomAction.Vocal: ResetMic(); break;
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
        internal float Error;
        internal void BeginCheck(){Contacts=0;Error=0;}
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
            if(room==3)
            {
                stations[3,0]=new RoomStation(home,RoomAction.Vocal,WorldPerformer.Seat(3,0),lv);
            }
        }

#if UNITY_EDITOR
        internal void VerifyRoomActions(int room)
        {
            int mask=0;
            for(int i=0;i<4;i++)
            {
                var item=stations[room,i];
                if(item==null)continue;
                if(item.Level!=agency.rooms[room])throw new System.InvalidOperationException("Stale station");
                if(item.Owner<0)
                {
                    if(i<assigned[room])throw new System.InvalidOperationException("Unassigned station "+i);
                    continue;
                }
                var actor=System.Array.Find(people,p=>p.OnStage && p.ArtistId==item.Owner);
                if((mask&(1<<item.Owner))!=0 || actor==null || actor.Room!=room || actor.Station!=item)
                    throw new System.InvalidOperationException("Station ownership "+item.Action);
                mask|=1<<item.Owner;
                actor.VerifyStation();
            }
        }
#endif
    }
}
