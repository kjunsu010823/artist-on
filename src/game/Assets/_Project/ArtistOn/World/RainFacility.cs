using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 셰이더와 UI가 동일한 원화 좌표 및 크롭 영역을 사용한다.
    internal readonly struct PaintedRoomFrame
    {
        static readonly Vector2 Paper=new(1672,941);
        static readonly int FrameId=Shader.PropertyToID("_PaperFrame");
        readonly Vector2 centre,size;

        internal PaintedRoomFrame(RenderTexture target,float minimumHeight,bool rehearsal=false)
        {
            float aspect=(float)target.width/target.height;
            float height=Max(minimumHeight,Paper.x/aspect);
            size=new Vector2(height*aspect,height);
            centre=Paper*.5f;
            if(rehearsal)centre.y+=24*Clamp01((804-height)/108);
        }

        internal void Apply(Material material) =>
            material.SetVector(FrameId,new Vector4(centre.x,centre.y,size.x,size.y));

        internal Vector2 Project(Vector2 paper,Rect area) =>
            Vector2.Scale(area.size,new Vector2((paper.x-centre.x)/size.x+.5f,(paper.y-centre.y)/size.y+.5f));

        internal Rect Bounds
        {
            get
            {
                var unit=new Rect(0,0,1,1);
                var min=Project(Vector2.zero,unit);
                var max=Project(Paper,unit);
                return Rect.MinMaxRect(Clamp01(min.x),Clamp01(1-max.y),Clamp01(max.x),Clamp01(1-min.y));
            }
        }
    }

    // 캐릭터와 원화는 일대일로 대응한다. 화면 전환 시 현재 멤버를 바로 복원하며 업무 배정이 바뀔 때만 입퇴장 애니메이션을 재생한다.
    internal sealed partial class RainFacility : IDisposable
    {
        const string Root = AgencyWorld.Art + "RainPractice/";
        static readonly int View = Shader.PropertyToID("_View");
        static readonly int Cast = Shader.PropertyToID("_Cast");
        static readonly int Blink = Shader.PropertyToID("_Blink");
        static readonly int Gesture = Shader.PropertyToID("_Gesture");
        static readonly int DeskFocus = Shader.PropertyToID("_DeskFocus");
        static readonly int DeskScan = Shader.PropertyToID("_DeskScan");
        static readonly int DeskBreath = Shader.PropertyToID("_DeskBreath");
        static readonly int Staff = Shader.PropertyToID("_Staff");
        static readonly int Clock = Shader.PropertyToID("_Clock");
        static readonly int[] Motion = {Shader.PropertyToID("_Walk0"),Shader.PropertyToID("_Walk1"),
                                        Shader.PropertyToID("_Walk2"),Shader.PropertyToID("_Walk3")};

        sealed class Layout
        {
            internal readonly string Name;
            internal readonly Vector2[] Feet;
            internal Layout(string name,params Vector2[] feet){Name=name; Feet=feet;}
        }
        static readonly Layout[] Rooms =
        {
            new("Office",new Vector2(488,741),new Vector2(229,780),new Vector2(1155,741),new Vector2(1428,787)),
            new("Workshop",new Vector2(672,727),new Vector2(340,727),new Vector2(1001,727),new Vector2(1340,727)),
            null,
            new("Recording",new Vector2(222,706),new Vector2(565,806),new Vector2(1060,695),new Vector2(1384,794)),
            new("Lounge",new Vector2(413,764),new Vector2(649,746),new Vector2(959,786),new Vector2(1442,750))
        };
        internal static bool Supports(int id)=>id>=0 && id<Rooms.Length && Rooms[id]!=null;
        Material material;
        Texture2D vacant;
        readonly float[] arrival=new float[4];
        readonly bool[] wanted=new bool[4];
        readonly Vector4[] walks=new Vector4[4];
        int room=-1;
        float last;
        Vector4 cast,staff;
        internal bool Walking { get; private set; }
        internal PaintedRoomFrame Frame { get; private set; }

        bool Open(int id)
        {
            room=-1;
            string path=Root+Rooms[id].Name+"/";
            if(!material)
            {
                var shader=Resources.Load<Shader>(Root+"Facilities");
                if(!shader || !shader.isSupported)return false;
                var steps=Resources.Load<Texture2D>(Root+"Steps");
                if(!steps)return false;
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                material.SetTexture("_Steps",steps);
            }
            if(!LoadDecks(id,path))return false;
            if(id==3)
            {
                vacant=null;
                material.SetTexture("_Band",null);
                material.SetTexture("_Beat",null);
                material.SetTexture("_Decor",null);
                room=id;
                return true;
            }
            // 작업실은 한 줄 좌석의 원화 두 장만 사용해 이전 두 줄 악기의 동작 및 장식 레이어가 로드되지 않게 한다.
            bool row=id==1;
            vacant=Resources.Load<Texture2D>(path+(row?"RowEmpty":"Vacant"));
            var band=Resources.Load<Texture2D>(path+(row?"Row":"Band"));
            var beat=row?null:Resources.Load<Texture2D>(path+"Beat");
            var decor=row?null:Resources.Load<Texture2D>(path+"Decor");
            if(!vacant || !band || (!row && (!beat || !decor)))return false;
            material.SetTexture("_Band",band);
            material.SetTexture("_Beat",beat);
            material.SetTexture("_Decor",decor);
            room=id;
            return true;
        }

        static Vector4 Stride(Vector2 foot,float travel,bool entering)
        {
            float side=foot.x<836 ? -1 : 1;
            var door=new Vector2(side<0?-160:1832,Min(851,foot.y+92));
            float t=Clamp01(travel/.9f);
            float u=t<.8f ? t/.9f : 1-(1-t)*(1-t)/.36f;
            var at=Vector2.Lerp(door,foot,u);
            at.y+=Sin(PI*u)*18;
            return Walker(at,Abs(at.x-foot.x),side*(entering?-1:1));
        }

        static Vector4 Walker(Vector2 at,float distance,float facing)
        {
            float scale=Lerp(.75f,1.04f,InverseLerp(485,840,at.y));
            // Depth changes the drawing size. Keep the foot phase monotone when turning into the aisle.
            float step=Abs(Sin(PI*distance/151));
            return new Vector4(at.x,at.y-(1-step*step)*6,scale*facing,step>.67f?0:1);
        }

        static float Closed(float now,int id)
        {
            return Repeat(now+1.37f*id,3.23f+.23f*id)<.21f?1:0;
        }

        static float Action(int id,float now)
        {
            float t=Repeat(now*(.66f+id*.074f)+.206f*id,1);
            return t<(id==0?.25f:.43f)?1:0;
        }

        internal bool Draw(RenderTexture target,Agency agency,int id,WorldPerformer[] people,
                           float now,float beat,float strength,bool playing)
        {
            bool reset=room!=id || now<last || now-last>3;
            if(room!=id && !Open(id))return false;
            float dt=Max(0,now-last);
            last=now;
            Walking=false;
            cast=Vector4.zero;
            // 집중 모드는 오래 실행될 수 있으므로 매 프레임 멤버 목록을 읽을 때 검색 클로저를 생성하지 않는다.
            int present=0;
            foreach(var artist in agency.artists)
            {
                if(artist==null || artist.Room!=id)continue;
                present|=1<<artist.id;
            }
            if(id==4 && (present&8)!=0)navyPlace=LoungePlaces.Home(3,present);
            Vector4 hands=Vector4.zero,eyes=Vector4.zero;
            Vector4 focus=Vector4.zero,scan=Vector4.zero,breath=Vector4.zero;
            for(int k=0;k<4;k++)
            {
                bool here=(present&(1<<k))!=0;
                // 방향을 바꿀 때 같은 발 위치를 유지한다. 오랫동안 화면 밖에 있었다가 돌아와도 과거 배정 애니메이션을 다시 재생하지 않는다.
                if(reset) arrival[k]=here?1:0;
                else if(wanted[k]==here)
                {
                    float span=Abs(Rooms[id].Feet[k].x-836);
                    float duration=Lerp(1.74f,1.25f,span/700);
                    arrival[k]=MoveTowards(arrival[k],here?1:0,dt/duration);
                }
                wanted[k]=here;
                float progress=arrival[k];
                walks[k]=Vector4.zero;
                if(progress>0 && progress<1 || progress!=(here?1:0)) Walking=true;
                if(progress>=1)
                {
                    cast[k]=1;
                    if(id==1)
                    {
                        var desk=new WorkshopPose(now,k);
                        focus[k]=desk.Focus;
                        scan[k]=desk.Scan;
                        breath[k]=desk.Breath;
                        hands[k]=desk.Gesture;
                        eyes[k]=desk.Blink;
                    }
                    else
                    {
                        hands[k]=Action(k,now);
                        eyes[k]=Closed(now,k);
                    }
                }
                else if(progress>0)walks[k]=Stride(Rooms[id].Feet[id==4 && k==3?navyPlace:k],progress,here);
            }
            if(id==4)SetLoungeSeats(people,now);
            if(id==1)
            {
                material.SetVector(DeskFocus,focus);
                material.SetVector(DeskScan,scan);
                material.SetVector(DeskBreath,breath);
            }
            bool manager=agency.staff[0]>=0 || agency.Founding;
            staff=new Vector4(manager?1:0,agency.staff[1]>=0?1:0,agency.staff[3]>=0?1:0,0);
            material.SetVector(Staff,staff);
            material.SetVector(View,new Vector4((float)target.width/target.height,now,agency.rooms[id],id));
            Frame=new PaintedRoomFrame(target,847);
            Frame.Apply(material);
            material.SetVector(Clock,new Vector4(beat,strength,playing?1:0,0));
            material.SetVector(Cast,cast);
            material.SetVector(Blink,eyes);
            material.SetVector(Gesture,hands);
            for(int k=0;k<4;k++)material.SetVector(Motion[k],walks[k]);
            var previous=RenderTexture.active;
            try { Graphics.Blit(vacant,target,material,0); }
            finally { RenderTexture.active=previous; }
            return true;
        }

#if UNITY_EDITOR
        internal void CheckStaff(Agency a)
        {
            if ((staff.x>0)!=(a.Founding || a.staff[0]>=0) || (staff.y>0)!=(a.staff[1]>=0) ||
                (staff.z>0)!=(a.staff[3]>=0))
                throw new InvalidOperationException("Staff assignment changed");
        }

        internal void Verify(int id,int level,int mask,bool moving)
        {
            int shown=0;
            for(int i=0;i<4;i++)
            {
                if(cast[i]>0)shown|=1<<i;
                if(walks[i].z!=0 && cast[i]>0)throw new InvalidOperationException("Duplicate painted member");
            }
            if (!material || room!=id || !vacant || vacant.width!=2048 || vacant.height!=1024 ||
                material.GetVector(View).z!=level || shown!=mask || moving!=Walking)
                throw new InvalidOperationException($"Painting room={room} level={level} members={shown}/{mask} crossing={Walking}/{moving}");
#if UNITY_ANDROID
            if(vacant.format!=TextureFormat.ASTC_4x4)
                throw new InvalidOperationException("Uncompressed room texture: "+vacant.format);
#endif
            if(id==4)
            {
                int occupied=0;
                for(int i=0;i<4;i++)if(seats[i]>0)occupied|=1<<((int)seats[i]-1);
                if(occupied!=shown)throw new InvalidOperationException($"Lounge seats {seats} expected {shown}");
            }
            Debug.Log($"FACILITY PASS room={room} level={level} members={shown} moving={Walking} staff={staff}");
        }
#endif
        public void Dispose()
        {
            if(!material)return;
            if(Application.isPlaying)UnityEngine.Object.Destroy(material);
            else UnityEngine.Object.DestroyImmediate(material);
        }
    }

#if UNITY_EDITOR
    public sealed partial class AgencyWorld
    {
        internal void CaptureRole(int role)
        {
            if(surface.width<=surface.height)return;
            string root=System.Environment.GetEnvironmentVariable("ARTIST_ON_PREVIEWS");
            string dir=System.IO.Path.Combine(root,"..","roles");
            System.IO.Directory.CreateDirectory(dir);
            var imageCopy=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                RenderTexture.active=surface;
                imageCopy.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,$"Room{focus}-{role}.png"),imageCopy.EncodeToPNG());
            }
            finally {RenderTexture.active=previous;DestroyImmediate(imageCopy);}
        }

        internal void VerifyFacility(int id,int level,int mask,bool moving)
        {
            if(!RainFacility.Supports(id))return;
            if(!RainVisible || facility==null)throw new InvalidOperationException("Room art did not render");
            if(id==3)
            {
                CheckRecording();
                facility.CheckTake(recording,level,moving?recording.Roster:mask);
                return;
            }
            facility.Verify(id,level,mask,moving);
            facility.CheckStaff(agency);
        }
    }
#endif
}
