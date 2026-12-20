using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 琴键在演奏者坐标系里从低到高排列。转向座位时，键尾、黑键和按键轴一起翻转。
    internal static class KeyboardLayout
    {
        internal static readonly Quaternion FacingPlayer=Quaternion.Euler(21,180,0);
        internal static int NoteBank(int screenSide)=>(1-screenSide)*3;
    }

    // 乐器属于房间座位，不挂在角色身上。只有更换乐器或升级时重建网格。
    internal sealed partial class SessionGear
    {
        const int Ink=0x241F30, Slate=0x413B52, Black=0x191725, Steel=0x9FAFBE,
            Gold=0xF0B562, Ivory=0xFFEFCE, Mint=0x69EBC3, Violet=0xC294FF, Red=0xD96052;
        readonly Transform stage;
        readonly List<Mesh> meshes=new(12);
        Transform root;
        internal bool Recording { get; set; }
        internal int Part { get; private set; } = -1;
        internal int Level { get; private set; }
        internal int Pressed { get; private set; }
        internal float ContactError { get; private set; }
        internal static bool Supports(int part) => part>=0 && part<6;

        internal SessionGear(Transform stage) { this.stage=stage; }

        Transform Node(Transform parent,string label,Vector3 pos)
        {
            var t=new GameObject(label){layer=Recording?AgencyWorld.RecordingLayer:AgencyWorld.Layer}.transform;
            t.SetParent(parent,false);
            t.localPosition=pos;
            return t;
        }

        Transform Bake(Furnishing model,Transform parent,string name)
        {
            var view=model.Bake(parent,name);
            view.gameObject.layer=Recording?AgencyWorld.RecordingLayer:AgencyWorld.RehearsalLayer;
            meshes.Add(view.GetComponent<MeshFilter>().sharedMesh);
            return view.transform;
        }

        internal void Place(int part,Vector3 floor,int level)
        {
            if(!Supports(part)){Hide();return;}
            level=Clamp(level,1,3);
            if(root==null || Part!=part || Level!=level)
            {
                Dispose();
                Part=part;
                Level=level;
                root=Node(stage,"Session gear "+part,floor);
                switch(part)
                {
                    case 0:
                        if(Recording)BuildRecordingMic();
                        else BuildMic();
                        break;
                    case 1: case 4: BuildKeys(part==4); break;
                    case 3: BuildDrums(); break;
                    case 2 when Recording: BuildViolin(); break;
                    default: BuildStrings(part==5); break;
                }
                Park();
            }
            root.localPosition=floor;
            if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
        }

        static void Free(Object o)
        {
            if(Application.isPlaying)Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        internal void Dispose()
        {
            if(root!=null){root.gameObject.SetActive(false);Free(root.gameObject);}
            foreach(var mesh in meshes)if(mesh!=null)Free(mesh);
            meshes.Clear();
            active[0]=active[1]=-1;
            root=null;
            Part=-1;
            Level=Pressed=0;
            ContactError=0;
        }

        internal void Hide()
        {
            if(root!=null && root.gameObject.activeSelf){Park();root.gameObject.SetActive(false);}
        }

        internal void Park()
        {
            if(root==null)return;
            switch(Part)
            {
                case 0:
                    if(!Recording)capsule.gameObject.SetActive(false);
                    break;
                case 1: case 4: ResetKeys(); break;
                case 3: ParkDrums(); break;
                default: HoldStrings(Part==5,0,0); break;
            }
            ContactError=0;
            Pressed=0;
        }

        internal void CheckContact(Vector3 actual,Vector3 expected)
        {
            ContactError=Max(ContactError,Vector3.Distance(actual,expected));
        }

        // 手指落在白键靠座位一端，避开黑键。按下时整个键体沿局部向下移动。
        const float Pitch=.104f, KeyDepth=.27f, Top=.075f;
        // 面向观众时，高音区在画面左边。右手在相邻白键间走旋律，左手每两拍换一次低音。
        static readonly int[] PianoNotes={4,5,6,10,11,12};
        const float KeyboardBeats=8f, KeyAttack=.11f;
        static readonly (float beat,int key)[] Melody=
            { (0,1),(1,2),(2,1),(2.5f,0),(3,1),(4,2),(5.5f,1),(6,0),(7,1) };
        static readonly (float beat,int key)[] Accompaniment={ (0,1),(2,0),(4,1),(6,2) };
        readonly Transform[] keys=new Transform[6];
        readonly Vector3[] origins=new Vector3[6];
        readonly Vector3[] tips=new Vector3[6];
        readonly int[] active={-1,-1};
        Transform deck;
        void BuildKeys(bool synth)
        {
            int trim=Level==3?Gold:(synth ? Violet : Mint);
            var f=new Furnishing();
            Bench(f,synth ? 0x473755 : 0x633E35);
            for(int s=-1;s<=1;s+=2)
            {
                f.Box(s*.53f,.03f,-.31f,.32f,.06f,.35f,Black);
                if(synth)
                {
                    f.Rod(new Vector3(s*.57f,.05f,-.34f),new Vector3(-s*.65f,.91f,-.34f),.051f,Ink);
                    f.Rod(new Vector3(s*.57f,.05f,-.38f),new Vector3(-s*.65f,.91f,-.38f),.014f,Steel);
                }
                else
                {
                    f.Box(s*.65f,.48f,-.335f,.12f,.91f,.26f,Ink);
                    f.Box(s*.65f,.50f,-.47f,.036f,.71f,.014f,Slate);
                    f.Box(s*.65f,.105f,-.34f,.13f,.046f,.27f,Gold);
                }
            }
            if(!synth)
            {
                f.Box(0,.39f,-.245f,1.3f,.13f,.058f,Slate);
                for(int i=-1;i<=1;i++)f.Box(.082f*i,.058f,-.31f,.06f,.045f,.18f,Gold);
            }
            else f.Disc(0,.47f,-.407f,.08f,.08f,.03f,Violet);
            if(Level>=2)KeyboardCase(f,synth);
            Bake(f,root,synth?"X stand and seat":"Piano frame and seat");

            // 键面降到坐姿的前臂高度，给上臂留出自然下垂的空间。
            deck=Node(root,"Keyboard",new Vector3(0,.943f,-.36f));
            deck.localRotation=KeyboardLayout.FacingPlayer;
            f=new Furnishing();
            f.Box(0,-.077f,0,1.99f,.145f,.38f,Black);
            f.Box(0,-.082f,.194f,1.86f,.022f,.012f,trim);
            f.Box(0,.022f,.149f,1.96f,.102f,.094f,Slate);
            for(int s=-1;s<=1;s+=2)
            {
                f.Box(.937f*s,.015f,-.026f,.094f,.126f,.318f,synth?0x574172:0x89482F);
                f.Box(.937f*s,.085f,-.028f,.087f,.016f,.301f,synth?0x9970B5:0xBB7253);
            }
            for(int i=synth?6:0;i<17;i++)
            {
                float x=(i-8)*Pitch;
                int k=System.Array.IndexOf(PianoNotes,i);
                if(k>=0 && (!synth || k>=3)) MovingKey(k,x,-.031f,false,trim);
                else f.Box(x,.035f,-.031f,Pitch-.005f,.08f,KeyDepth,Ivory);
                if(i<16 && i%7!=2 && i%7!=6)
                    f.Box(x+Pitch*.5f,.085f,.038f,.053f,.022f,.13f,Black);
            }
            if(synth)
            {
                for(int i=0;i<3;i++)
                {
                    float x=-.746f+i*.187f;
                    MovingKey(i,x,-.082f,true,i==1?Mint:Violet);
                    f.Box(x,.041f,.049f,.163f,.079f,.103f,i==1?0xEE7C67:Gold);
                }
                f.Box(-.565f,.084f,.149f,.47f,.027f,.06f,Ink);
                f.Box(-.565f,.10f,.149f,.31f,.014f,.038f,Mint);
            }
            Bake(f,deck,"Console");
        }

        static void Bench(Furnishing f,int cushion)
        {
            for(int i=-1;i<=1;i+=2)
                for(int j=0;j<2;j++)
                    f.Box(i*.40f,.304f,.11f+.26f*j,.084f,.608f,.075f,Ink);
            f.Box(0,.573f,.243f,1.00f,.10f,.387f,Black);
            f.Box(0,.65f,.243f,1.065f,.10f,.41f,cushion);
        }

        void MovingKey(int i,float x,float z,bool pad,int trim)
        {
            var f=new Furnishing();
            float depth=pad ? .112f:KeyDepth;
            f.Box(0,.035f,0,pad ? .16f:Pitch-.005f,.08f,depth,pad?trim:Ivory);
            f.Box(0,.006f,-depth*.5f-.003f,pad ? .14f:Pitch-.017f,.018f,.006f,trim);
            keys[i]=Bake(f,deck,(pad?"Pad ":"Note ")+i);
            keys[i].localPosition=origins[i]=new Vector3(x,0,z);
            tips[i]=new Vector3(0,Top,pad?0:-.099f);
        }

        void ResetKeys()
        {
            for(int side=0;side<2;side++)
            {
                int k=active[side];
                if(k>=0 && keys[k]!=null)keys[k].localPosition=origins[k];
                active[side]=-1;
            }
        }

        internal void BeginFrame()
        {
            if(Part==1 || Part==4)ResetKeys();
            Pressed=0;
            ContactError=0;
        }

        // 掌根以这一组键的静止中点为参照，不随单键行程一起下沉。
        internal Vector3 KeyHome(int side)
        {
            int centre=KeyboardLayout.NoteBank(side<0?0:1)+1;
            return deck.TransformPoint(origins[centre]+tips[centre]);
        }

        internal Vector3 KeyTip(int side,PerformancePhrase phrase,float grip,out bool down)
        {
            var line=side==0?Melody:Accompaniment;
            float t=Repeat(phrase.Beat+KeyAttack,KeyboardBeats);
            int step=0;
            while(step+1<line.Length && line[step+1].beat<=t)step++;
            int following=(step+1)%line.Length;
            float phase=t-line[step].beat;
            float duration=(following==0?KeyboardBeats:line[following].beat)-line[step].beat;
            // 先松键，再沿浅弧移指；下一音在拍点正好按到底，衔接时高度和速度都连续。
            float travel=Min(.49f,.43f*duration);
            float released=duration-travel;
            float pressure=grip*SmoothStep(0,1,phase/KeyAttack)*SmoothStep(0,1,(released-phase)/.14f);
            float slide=SmoothStep(0,1,(phase-released)/travel);
            int bank=KeyboardLayout.NoteBank(side);
            int k=bank+line[step].key;
            int next=bank+line[following].key;
            active[side]=k;
            keys[k].localPosition=origins[k]+Vector3.down*(.023f*pressure);
            down=pressure>.015f;
            if(down)Pressed++;
            Vector3 a=keys[k].TransformPoint(tips[k]);
            Vector3 b=keys[next].TransformPoint(tips[next]);
            float lift=(side==0?.021f:.016f)*(.8f+.2f*phrase.Gain)*4*slide*(1-slide);
            return Vector3.Lerp(a,b,slide)+Vector3.up*lift;
        }
    }
}
