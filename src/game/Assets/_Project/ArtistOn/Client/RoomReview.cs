#if UNITY_EDITOR
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] RoomPages={"Booth","Mix","Midi","Sofa","Vinyl","Takes","Arrange","Break","Rotation","Transfer"};
        static int ShotRoom(string label)=>label switch {
            "Booth" or "Mix" or "Takes" or "Transfer"=>3,
            "Midi" or "Arrange"=>1, _=>4
        };

        void SeedRoomShot(string label)
        {
            a.studioTicks=0;
            int mask=label switch
            {
                "Booth"=>1, "Mix"=>3, "Midi"=>2, "Sofa"=>5, "Vinyl"=>11, "Rotation"=>8, _=>15
            };
            int room=ShotRoom(label);
            a.rooms[room]=3;
            foreach(var p in a.artists)
            {
                p.job=(mask & (1<<p.id))!=0?room:0;
                p.rest=p.job==4?30:0;
                p.energy=p.rest>0?48:100;
                p.session=p.Main;
            }
        }

        void RoomFrame(string label,int frame)
        {
            if(label!="Transfer" || frame%10!=0)return;
            int n=frame/10;
            a.rooms[3]=1+n%3;
            foreach(var p in a.artists)p.job=(p.id+n)%4<n%4+1?3:0;
            world.Refresh();
        }
    }
}
#endif
