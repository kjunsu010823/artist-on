using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector2;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        Transform boom, micGrip, micMeter;
        void BuildBooth()
        {
            const int ink=0x272332,edge=0x84768B,gold=0xDB9E56,light=0xFFE5AB;
            var f=new Furnishing();
            f.Disc(.91f,.064f,-.30f,.307f,.058f,.252f,ink);
            f.Rod(new(.91f,.06f,-.30f),new(.91f,1.17f,-.30f),.042f,ink);
            f.Rod(new(.91f,1.12f,-.30f),new(.91f,1.68f,-.30f),.032f,edge);
            f.Box(.91f,1.18f,-.30f,.139f,.108f,.138f,gold);
            if(Level>=2)
            {
                f.Box(.91f,.59f,-.30f,.28f,.54f,.14f,ink);
                for(int k=0;k<3;k++)f.Disc(.99f,.46f+k*.125f,-.395f,.028f,.028f,.03f,k<2?edge:gold);
            }
            Bake(f,"Booth stand");
            f=new Furnishing();
            f.Box(.86f,.4f,-.395f,.065f,1,.022f,0x74EAD2);
            micMeter=Bake(f,"Input meter");
            micMeter.gameObject.SetActive(Level>=2);
            boom=Child("Mic height",Vector3.zero);
            f=new Furnishing();
            f.Rod(new(.765f,-.68f,0),new(.765f,.49f,0),.026f,edge);
            f.Rod(new(1.04f,.48f,0),new(.46f,.36f,0),.034f,ink);
            f.Disc(.765f,.43f,0,.069f,.071f,.062f,gold);
            f.Rod(new(.46f,.39f,0),new(.46f,.14f,0),.033f,edge);
            f.Box(.46f,.108f,0,.168f,.21f,.17f,Level>1?gold:edge);
            f.Disc(.46f,-.039f,0,.105f,.126f,.092f,light);
            for(int i=0;i<4;i++)f.Box(.46f,-.094f+i*.038f,-.09f,.148f,.012f,.018f,0x97744F);
            if(Level>=3)
            {
                f.Box(.46f,.10f,0,.34f,.032f,.25f,ink);
                for(int s=-1;s<=1;s+=2)f.Rod(new(.46f+s*.15f,.08f,-.114f),new(.46f+s*.064f,.21f,-.114f),.012f,gold);
            }
            f.Rod(new(.46f,.17f,0),new(.302f,.068f,.104f),.016f,ink);
            f.Disc(.305f,-.018f,.111f,.049f,.162f,.13f,ink);
            f.Disc(.29f,-.018f,.10f,.041f,.137f,.116f,0x534754);
            Bake(f,"Condenser and pop filter").SetParent(boom,false);
            f=new Furnishing();
            f.Rod(new(.91f,0,0),new(.528f,0,0),.024f,ink);
            f.Rod(new(.49f,0,0),new(.656f,0,0),.051f,0x7E5A45);
            f.Disc(.493f,0,0,.058f,.058f,.055f,gold);
            micGrip=Bake(f,"Adjustable clamp");
            ResetMic();
        }

        void ResetMic()
        {
            boom.localPosition=new(.145f,1.88f,-.30f);
            micGrip.localPosition=new(0,1.275f,-.30f);
            micMeter.localScale=new(1,.035f,1);
        }

        internal Vector3 Record(Vector3 lips,float level,float adjust)
        {
            var p=root.InverseTransformPoint(lips);
            // Set the boom to the singer's height, with a small range for a breath.
            boom.localPosition=new(.145f,Clamp(p.y+.03f,1.69f,2.20f),-.30f);
            micGrip.localPosition=new(0,1.265f+adjust*.065f,-.30f);
            float h=.07f+.34f*Clamp01(level);
            micMeter.localScale=new(1,h,1);
            micMeter.localPosition=new(0,.365f+.1f*h,0);
            return micGrip.TransformPoint(.555f,0,-.05f);
        }
    }

    internal sealed partial class PerformanceRig
    {
        void UseFixture(RoomStation item,float elapsed)
        {
            switch(item.Action)
            {
                case RoomAction.Vocal: SingIntoMic(item,elapsed);break;
                case RoomAction.Sofa: SofaBreak(item,elapsed);break;
                case RoomAction.Midi:
                    for(int hand=0;hand<2;hand++)
                    {
                        var key=item.MidiTip(hand,phrase,elapsed,out bool down);
                        Reach(null,hand==0?-1:1,key,1,true,down,item);
                    }
                    break;
                case RoomAction.Mix:
                    item.Mix(phrase,elapsed,out var fade,out var gain);
                    TouchObject(item,-1,fade,1);
                    TouchObject(item,1,gain,1);
                    break;
            }
        }

        void TouchObject(RoomStation station,int side,Vector3 position,float grip,bool finger=true)
            =>Reach(null,side,position,grip,finger,grip>=1,station);

        void SingIntoMic(RoomStation item,float elapsed)
        {
            V lip=body+Lips[who];
            var mouth=renderer.transform.TransformPoint(lip.x-512,bottom-lip.y,0);
            float slide=.5f+.5f*Cos(elapsed*2);
            float listen=SmoothStep(0,1,InverseLerp(-.48f,.5f,Sin(elapsed*1.66f+1.3f)));
            float power=phrase.Gain*(.31f+.38f*phrase.Nod+.24f*Cos(2*beat)+.12f*Sin(elapsed*9));
            var clamp=item.Record(mouth,power,slide);
            TouchObject(item,1,clamp,1,false);
            V ear=body+Cheek[who]+new V(-22,-12);
            V open=left+new V(-116-85*phrase.Reach,267+60*Sin(beat*.5f));
            V hand=V.Lerp(open,ear,listen);
            Arm(false,Elbow(-1,hand),hand);
            if(listen>.72f)Fist(hand,-1);else Fingers(hand,-1);
        }
    }
}
