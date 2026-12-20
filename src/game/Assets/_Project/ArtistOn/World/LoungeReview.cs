#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Run in an isolated Android target editor. No application launch or save store.
    public static class LoungeReview
    {
        public static void Capture()
        {
            if(!Application.isBatchMode || Application.isPlaying || EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
                throw new InvalidOperationException("Lounge review requires an Android batch editor");
            string root=Environment.GetEnvironmentVariable("ARTIST_ON_LOUNGE_PREVIEWS");
            if(!string.IsNullOrEmpty(root))Directory.CreateDirectory(root);
            var host=new GameObject("Lounge review",typeof(RectTransform));
            var previous=RenderTexture.active;
            try
            {
                var area=(RectTransform)host.transform;
                area.sizeDelta=new Vector2(1460,720);
                var agency=new Agency{rooms=new[]{1,1,1,1,1},guided=false};
                for(int id=0;id<4;id++)
                    agency.artists.Add(new Artist{id=id,name=Agency.Names[id]});
                var world=host.AddComponent<AgencyWorld>();
                world.Init(area,agency);
                world.CheckLoungeRoster(root);
            }
            finally
            {
                RenderTexture.active=previous;
                UnityEngine.Object.DestroyImmediate(host);
            }
            Debug.Log("LOUNGE ROSTER PASS masks=16 permutations=2 vinyl_round_trips=20");
        }
    }

    internal sealed partial class RainFacility
    {
        internal void CheckLoungeFrame(Vector4 expected,int visitor,bool parked)
        {
            if(seats!=expected || Walking!=(visitor>=0))
                throw new InvalidOperationException($"Painted lounge seats {seats} expected {expected}, walking={Walking}");
            for(int i=0;i<4;i++)
                if((walks[i].z!=0)!=(visitor==i))
                    throw new InvalidOperationException("Wrong lounge walker "+i);
            if((material.GetFloat(LoungeCup)>=0)!=parked)
                throw new InvalidOperationException("Lounge cup position mismatch");
        }
    }

    public sealed partial class AgencyWorld
    {
        internal void CheckLoungeRoster(string root)
        {
            // Independent expected owners; 0 = empty, 1..4 = member ID + 1.
            string[] map={"0000","1000","0200","1200","0030","1030","0230","1230",
                          "4000","1400","4200","1204","4030","1034","0234","1234"};
            int[] aisle={-1,0,1,1,2,2,2,-1,0,1,1,-1,2,-1,-1,-1};
            for(int pass=0;pass<2;pass++)
            {
                if(pass==1)agency.artists.Reverse();
                for(int mask=0;mask<16;mask++)
                {
                    float start=30+(pass*16+mask)*30;
                    // Leave the room completely to reset the excursion phase.
                    foreach(var member in agency.artists)member.rest=0;
                    Focus(4,false);Refresh();RenderFrame(start-5);
                    foreach(var member in agency.artists)member.rest=(mask&(1<<member.id))!=0?30:0;
                    Refresh();RenderFrame(start);
                    var home=Vector4.zero;
                    int loan=aisle[mask];
                    for(int i=0;i<4;i++)
                    {
                        home[i]=map[mask][i]-'0';
                        var station=stations[4,i];
                        if(station==null || station.Owner+1!=home[i] ||
                           station.Deck!=(loan==i ? stations[4,3] : null) ||
                           station.Action!=(i==3 ? RoomAction.Vinyl : RoomAction.Sofa))
                            throw new InvalidOperationException($"Lounge station mismatch pass={pass} mask={mask} seat={i}");
                        if(i>0 && station.Seat.x<=stations[4,i-1].Seat.x)
                            throw new InvalidOperationException("Lounge seat order changed");
                        if(i<3 && station.HasCup!=(home[i]!=0))
                            throw new InvalidOperationException("Mug on wrong seat "+i);
                        if(home[i]==0)continue;
                        var actor=Array.Find(people,p=>p.OnStage && p.ArtistId==station.Owner);
                        if(actor==null || actor.Room!=4 || actor.Station!=station ||
                           actor.SeatPosition!=rooms[4].localPosition+station.Seat)
                            throw new InvalidOperationException("Wrong overview occupant "+i);
                    }
                    Save("overview");
                    Frame(.1f,"seated",0);
                    if(loan<0)continue;
                    Frame(7.2f,"outbound",1);
                    Frame(10.5f,"vinyl",2);
                    Frame(15.2f,"return",1);
                    Frame(17.6f,"home",0);

                    void Frame(float t,string label,int phase)
                    {
                        Focus(4,true);Refresh();RenderFrame(start+t);
                        if(!RainVisible || facility==null)throw new InvalidOperationException("Missing painted lounge");
                        var expected=home;
                        int guest=-1;
                        if(phase!=0)
                        {
                            int owner=(int)home[loan]-1;
                            expected[loan]=0;
                            if(phase==1)guest=owner;
                            else expected.w=owner+1;
                        }
                        foreach(var actor in people)
                            if(actor.OnStage && actor.Room==4 && actor.Crossing!=(actor.ArtistId==guest))
                                throw new InvalidOperationException("Overview and painted crossing differ");
                        facility.CheckLoungeFrame(expected,guest,loan==0 && phase!=0);
                        Save(label);
                    }

                    void Save(string label)
                    {
                        if(pass!=0 || string.IsNullOrEmpty(root))return;
                        var imageCopy=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
                        var previous=RenderTexture.active;
                        try
                        {
                            RenderTexture.active=surface;
                            imageCopy.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0,false);
                            File.WriteAllBytes(Path.Combine(root,$"{mask:D2}-{label}.png"),imageCopy.EncodeToPNG());
                        }
                        finally {RenderTexture.active=previous;DestroyImmediate(imageCopy);}
                    }
                }
            }
        }
    }
}
#endif
