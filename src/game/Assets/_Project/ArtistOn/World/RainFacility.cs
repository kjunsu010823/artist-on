using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 角色与画稿一一对应。换画面时直接复原当前成员，只有派工变化才播放进出动画。
    internal sealed partial class RainFacility : IDisposable
    {
        const string Root = AgencyWorld.Art + "RainPractice/";
        static readonly int View = Shader.PropertyToID("_View");
        static readonly int Cast = Shader.PropertyToID("_Cast");
        static readonly int Blink = Shader.PropertyToID("_Blink");
        static readonly int Gesture = Shader.PropertyToID("_Gesture");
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
            new("Workshop",new Vector2(621,521),new Vector2(361,789),new Vector2(1017,520),new Vector2(1328,809)),
            null,
            new("Recording",new Vector2(222,706),new Vector2(565,806),new Vector2(1060,695),new Vector2(1384,794)),
            new("Lounge",new Vector2(413,764),new Vector2(649,746),new Vector2(959,786),new Vector2(1442,750))
        };
        internal static bool Supports(int id)=>id>=0 && id<Rooms.Length && Rooms[id]!=null;
        Material material;
        Texture2D vacant;
        static readonly int Vocal=Shader.PropertyToID("_Vocal");

        // 前半句连唱，后半句拉长尾音后换气。音乐时钟只驱动发声，眨眼和呼吸使用独立时钟。
        static Vector4 VocalPose(float now,float beat,float strength,bool playing)
        {
            float phase=Repeat(playing?beat:now*1.23f,8f);
            float syllable=phase<3?phase*2:phase<5?6+(phase-3):8+(phase-5)*1.5f;
            float note=Repeat(syllable+.08f,1);
            float sustain=SmoothStep(0,1,InverseLerp(5.3f,6.2f,phase));
            float envelope=SmoothStep(0,1,InverseLerp(0,.21f,note))*
                           (1-SmoothStep(0,1,InverseLerp(.58f,1,note)));
            float breath=SmoothStep(0,1,InverseLerp(7,7.55f,phase));
            float voice=Lerp(.17f+.8f*envelope,.86f+.07f*Sin(phase*13),sustain)*(1-breath);
            voice*=SmoothStep(0,1,InverseLerp(0,.19f,phase));
            float blink=1-SmoothStep(0,1,InverseLerp(.035f,.126f,Abs(Repeat(now+.46f,3.74f)-1.87f)));
            float feeling=SmoothStep(0,1,InverseLerp(5.6f,5.84f,phase))*
                          (1-SmoothStep(0,1,InverseLerp(6.38f,6.7f,phase)));
            float lift=Sin(phase*PI*.25f-.63f);
            float dip=Sin(phase*PI+.48f)*(.6f+.4f*strength)+.55f*lift;
            return new Vector4(Clamp01(voice*(.91f+.18f*strength)),Max(blink,feeling),lift,dip);
        }

        static readonly int Engineer=Shader.PropertyToID("_Engineer");

        // 推子先推、停留、微调再回中。监听时的点头略晚于拍点，手腕不跟着每个音节抽动。
        static Vector4 EngineerPose(float now,float beat,float strength,bool playing)
        {
            float clock=playing?beat:now*1.23f;
            float bar=Repeat(clock,8);
            float Slide(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,bar));
            float fader=-7.5f*Slide(.32f,1.34f)+3.25f*Slide(1.8f,2.32f)
                       +9.5f*Slide(3.15f,4.21f)-2.75f*Slide(4.62f,5.21f)-2.5f*Slide(6.1f,7.26f);
            float nod=Sin((clock-.16f)*PI)*(.63f+.37f*strength);
            float lean=Sin(bar*PI*.25f)+.21f*nod;
            return new Vector4(fader,nod,lean,bar*.125f);
        }

        Texture2D booth;
        int boothLevel, boothPass;
        bool vocalTake;

        // 录音镜头按派工选择。其他成员仍参与结算，在画外候场。
        bool SelectBooth(int level)
        {
            if(boothLevel==level && booth!=null)return true;
            boothPass=material.FindPass("VocalBooth");
            if(boothPass<0)return false;
            booth=Resources.Load<Texture2D>(Root+"Recording/Booth"+level);
            boothLevel=level;
            if(level>=2)material.EnableKeyword("BOOTH_MIX");
            else material.DisableKeyword("BOOTH_MIX");
            return booth!=null;
        }
        readonly float[] arrival=new float[4];
        readonly bool[] wanted=new bool[4];
        readonly Vector4[] walks=new Vector4[4];
        int room=-1,soloTake=-1;
        float last;
        Vector4 cast,staff;
        internal bool Walking { get; private set; }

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
            var clean=id==3?Resources.Load<Texture2D>(path+"LiveRoom"):
                      id==1?Resources.Load<Texture2D>(path+"Bare"):null;
            var players=id==3?Resources.Load<Texture2D>(path+"Players"):
                        id==1?Resources.Load<Texture2D>(path+"Monitor"):null;
            var staged=id==1?Resources.Load<Texture2D>(path+"Seated"):null;
            if ((id==3 || id==1) && (!clean || !players)) return false;
            if (id==1 && !staged) return false;
            material.SetTexture("_Seated",staged);
            material.SetTexture("_Clean",clean);
            material.SetTexture("_Players",players);
            if(id==3)
            {
                var producer=Resources.Load<Texture2D>(path+"Producer");
                var alone=Resources.Load<Texture2D>(path+"ProducerAlone");
                if(!producer || !alone)return false;
                material.SetTexture("_Producer",producer);
                material.SetTexture("_ProducerAlone",alone);
            }
            else
            {
                material.SetTexture("_Producer",null);
                material.SetTexture("_ProducerAlone",null);
            }
            vacant=Resources.Load<Texture2D>(path+"Vacant");
            var band=Resources.Load<Texture2D>(path+"Band");
            var beat=Resources.Load<Texture2D>(path+"Beat");
            var decor=Resources.Load<Texture2D>(path+"Decor");
            if(!vacant || !band || !beat || !decor)return false;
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

        // 录音室右侧的谱架和座椅前方留出过道。走动时脚底不穿过坐着的监听员。
        static Vector4 StudioWalk(int id,bool solo,float t,bool entering)
        {
            if (id==0 || (id==1 && !solo)) return Stride(Rooms[3].Feet[id],t,entering);
            Vector2 end=solo?new Vector2(1254,790):Rooms[3].Feet[id];
            float u=SmoothStep(0,1,Clamp01(t/.93f));
            float x=Lerp(1832,end.x,Min(1,u*1.29f));
            float y=Lerp(892,end.y,SmoothStep(0,1,InverseLerp(.73f,1,u)));
            return Walker(new Vector2(x,y),Abs(x-end.x)+Abs(y-end.y),entering?-1:1);
        }

        static Vector4 Walker(Vector2 at,float distance,float facing)
        {
            float scale=Lerp(.75f,1.04f,InverseLerp(485,840,at.y));
            float step=Abs(Sin(PI*distance/(151*scale)));
            return new Vector4(at.x,at.y-(1-step*step)*6,scale*facing,step>.67f?0:1);
        }

        static float Closed(float now,int id)
        {
            return Repeat(now+1.37f*id,3.23f+.23f*id)<.21f?1:0;
        }

        static float Action(int roomId,int id,float now,float beat,float strength,bool playing)
        {
            if(roomId==3 && playing)
            {
                // 麦克风前的换气比翻谱和监听更频繁。
                float cycle=id switch {0=>.75f,1=>2f,2=>3f,_=>4f};
                return Repeat(beat+.13f*id,cycle)<cycle*(.32f+.23f*strength)?1:0;
            }
            if(roomId==1 && playing && id!=3)
            {
                float cycle=id==2?2:1;
                float phase=Repeat(beat+(id==0?.5f:0),cycle);
                return phase<cycle*Lerp(.30f,.55f,strength)?1:0;
            }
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
            // 集中模式长时间运行，逐帧读取名单时避免创建查找闭包。
            int present=0,count=0;
            foreach(var artist in agency.artists)
            {
                if(artist==null || artist.Room!=id)continue;
                present|=1<<artist.id;
                count++;
            }
            if(id==4 && (present&8)!=0)navyPlace=LoungePlaces.Home(3,present);
            // 先结束当前通道的行走，再切换录音位置。独奏中没有人在旁等候。
            if(id==3)
            {
                if(reset || count>0)
                    soloTake=count==1 ? present switch {2=>1,4=>2,8=>3,_=>-1} : -1;
                material.SetFloat("_SoloTake",soloTake+1);
            }
            Vector4 hands=Vector4.zero,eyes=Vector4.zero;
            for(int k=0;k<4;k++)
            {
                bool here=(present&(1<<k))!=0;
                // 变更方向时保留同一落脚点。长时间离屏不补播以前的派工。
                // 切离特写时主唱已经退场，不在旧机位重复播放退场。
                if(reset || (id==3 && k==0 && !here && vocalTake)) arrival[k]=here?1:0;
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
                    hands[k]=Action(id,k,now,beat,strength,playing);
                    eyes[k]=Closed(now,k);
                }
                else if(progress>0 && id==3) walks[k]=StudioWalk(k,k==soloTake,progress,here);
                else if(progress>0)walks[k]=Stride(Rooms[id].Feet[id==4 && k==3?navyPlace:k],progress,here);
            }
            if(id==4)SetLoungeSeats(people,now);
            bool manager=agency.staff[0]>=0 || agency.Founding;
            staff=new Vector4(manager?1:0,agency.staff[1]>=0?1:0,agency.staff[3]>=0?1:0,0);
            material.SetVector(Staff,staff);
            material.SetVector(View,new Vector4((float)target.width/target.height,now,agency.rooms[id],id));
            var clock=new Vector4(beat,strength,playing?1:0,0);
            material.SetVector(Cast,cast);
            material.SetVector(Blink,eyes);
            material.SetVector(Gesture,hands);
            for(int k=0;k<4;k++)material.SetVector(Motion[k],walks[k]);
            var previous=RenderTexture.active;
            // 单独的画稿只在主唱在场时使用，切换房间或调走主唱不会留下人影。
            vocalTake=id==3 && (present&1)!=0 && SelectBooth(Clamp(agency.rooms[id],1,3));
            try
            {
                if(vocalTake)
                {
                    var vocal=VocalPose(now,beat,strength,playing);
                    material.SetVector(Vocal,vocal);
                    clock.w=vocal.x;
                    material.SetVector(Clock,clock);
                    if(boothLevel>=2)material.SetVector(Engineer,EngineerPose(now,beat,strength,playing));
                    Graphics.Blit(booth,target,material,boothPass);
                }
                else
                {
                    material.SetVector(Clock,clock);
                    Graphics.Blit(vacant,target,material,0);
                }
            }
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
            if(!moving && (vocalTake!=(id==3 && (mask&1)!=0) ||
                (vocalTake && (boothLevel!=level || booth==null || booth.width!=2048 || booth.height!=1024))))
                throw new InvalidOperationException("Incorrect vocal recording take");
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
            facility.Verify(id,level,mask,moving);
            facility.CheckStaff(agency);
        }
    }
#endif
}
