#if UNITY_EDITOR
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] RoomPages={"Booth","Mix","Midi","Sofa","Vinyl","Takes","Arrange","Break","Rotation","Transfer"};
        static readonly string[] FacilityPages={"Office","Workshop","Recording","Lounge"};
        static bool FacilityShot(string label)=>System.Array.IndexOf(FacilityPages,label)>=0 &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-artistFacilities")>=0;
        static int ShotRoom(string label)=>label switch {
            "Office"=>0, "Workshop"=>1,"Recording"=>3,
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
            a.rooms[room]=FacilityShot(label)?1:3;
            if(FacilityShot(label))for(int i=0;i<4;i++)a.staff[i]=0;
            foreach(var p in a.artists)
            {
                p.job=(mask & (1<<p.id))!=0?room:0;
                p.rest=p.job==4?30:0;
                p.energy=p.rest>0?48:100;
                p.session=p.Main;
            }
        }

        void CheckFacilityRoles(int room)
        {
            if(!RainFacility.Supports(room))return;
            for(int test=0;test<5;test++)
            {
                foreach(var member in a.artists)
                {
                    member.job=member.id==test?room:(room==0?1:0);
                    member.rest=member.job==4?30:0;
                }
                a.rooms[room]=1+test%3;
                if(test==4) a.staff[1]=a.staff[3]=-1;
                world.Refresh();
                world.RenderFrame(30+5*test);
                world.VerifyFacility(room,a.rooms[room],test==4?0:1<<test,false);
                world.CaptureRole(test);
            }
            // 네 명이 동시에 입장하고 도중에 업무를 바꿨다가 돌아온다. 한 좌석에 두 사람이 남아서는 안 된다.
            for(int i=0;i<=35;i++)
            {
                if(i is 0 or 6 or 10)
                {
                    foreach(var member in a.artists)
                    {
                        member.job=i==6?(room==0?1:0):room;
                        member.rest=member.job==4?30:0;
                    }
                    world.Refresh();
                }
                world.RenderFrame(50.2f+.1f*i);
                if(i is 4 or 8 or 14 or 35)world.VerifyFacility(room,a.rooms[room],i==35?15:0,i!=35);
            }
            if(room!=4)return;
            for(int id=0;id<4;id++)
            {
                foreach(var member in a.artists)
                {
                    member.job=member.id==id?4:0;
                    member.rest=member.job==4?30:0;
                }
                a.rooms[room]=1;
                float start=60+25*id;
                world.Refresh();
                world.RenderFrame(start);
                float[] times={7.2f,10.5f,15.2f,17.6f};
                for(int i=0;i<times.Length;i++)
                {
                    world.RenderFrame(start+times[i]);
                    world.VerifyVisitToDeck(id,i);
                }
            }
        }

        void RoomFrame(string label,int frame)
        {
            if(FacilityShot(label))
            {
                int room=ShotRoom(label);
                if(frame==20 || frame==40)a.rooms[room]=1+frame/20;
                else if(frame==4 || frame==21)
                {
                    var member=a.Find(3);
                    member.job=frame==4?(room==0?1:0):room;
                    member.rest=member.job==4?30:0;
                }
                else return;
                world.Refresh();
                return;
            }
            if(label!="Transfer" || frame%10!=0)return;
            int n=frame/10;
            a.rooms[3]=1+n%3;
            foreach(var p in a.artists)p.job=(p.id+n)%4<n%4+1?3:0;
            world.Refresh();
        }
    }
}
#endif
