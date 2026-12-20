using UnityEngine;
namespace MusicTycoon.ArtistOn
{
    // The instrument belongs to a room bay even when nobody is playing it.
    internal sealed class PracticeLayout
    {
        readonly SessionGear[] gear=new SessionGear[4];
        readonly int[] owners=new int[4];
        static readonly int[] DefaultParts={1,0,3,2};
        internal static int Preferred(int part)=>part switch {1 or 4=>0,0=>1,3=>2,_=>3};
        internal static Vector3 Foot(int i)=>new(-3.99f+2.66f*i,.028f,(i&1)==0?.32f:-1.32f);
        internal int Bay(int id)=>System.Array.IndexOf(owners,id);
        internal SessionGear Instrument(int slot, int part) =>
            slot<0 || gear[slot]==null || gear[slot].Part!=part ? null: gear[slot];

        internal void Arrange(Transform stage,Transform room,Agency a,bool concert)
        {
            System.Array.Fill(owners,-1);
            if(room==null || a.rooms[2]<=0 || !room.gameObject.activeSelf || concert)
            {
                foreach(var tool in gear)tool?.Hide();
                return;
            }
            // Fix primary players first. A second pianist cannot take the drummer's only position.
            for(int pass=0;pass<2;pass++)foreach(var p in a.artists)
            {
                if(p.Room!=2 || Bay(p.id)>=0)continue;
                int slot=Preferred(p.session);
                if(owners[slot]>=0)
                {
                    if(pass==0)continue;
                    slot=System.Array.IndexOf(owners,-1);
                }
                if(slot>=0)owners[slot]=p.id;
            }
            for(int j=0;j<4;j++)
            {
                int id=owners[j];
                int part=id<0?DefaultParts[j]:a.Find(id).session;
                gear[j]??=new SessionGear(stage);
                gear[j].Place(part,room.localPosition+Foot(j),a.rooms[2]);
                gear[j].Park();
            }
        }

        internal void Dispose(){foreach(var tool in gear)tool?.Dispose();}
#if UNITY_EDITOR
        internal static void CheckUpgrades(Transform stage)
        {
            var item=new SessionGear(stage);
            try
            {
                for(int part=0;part<6;part++)
                {
                    int last=0;
                    for(int level=1;level<=3;level++)
                    {
                        item.Place(part,Vector3.zero,level);
                        item.Park();
                        int count=item.VertexCount;
                        if(count<=last || item.Level!=level)
                            throw new System.InvalidOperationException("Gear level "+part+" / "+level);
                        Debug.Log($"FINISH PASS part={part} level={level} vertices={count}");
                        last=count;
                    }
                }
            }
            finally{item.Dispose();}
        }
        internal void Check(Agency a)
        {
            int seen=0;
            for(int i=0;i<4;i++)
            {
                int id=owners[i];
                if(id<0)continue;
                if((seen & (1<<id))!=0 || a.Find(id).Room!=2)throw new System.InvalidOperationException("Duplicate practice reservation");
                seen|=1<<id;
                int part=a.Find(id).session;
                if(SessionGear.Supports(part) && (gear[i].Part!=part || gear[i].Level!=a.rooms[2]))
                    throw new System.InvalidOperationException("Instrument selection");
            }
            foreach(var p in a.artists)if(p.Room==2 && Bay(p.id)<0)throw new System.InvalidOperationException("Lost practice reservation");
        }
#endif
    }
}
