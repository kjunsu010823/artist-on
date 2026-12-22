using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        internal static readonly Vector3 VinylSeat = new(1.72f,.057f,-.32f);
        internal const float VinylHalfWidth=1.043f;
        internal float VinylListening { get; private set; }

        const int VinylWalnut=0x764638, VinylOak=0xB36B44, VinylHoney=0xECA965,
            VinylInk=0x231D30, VinylBrass=0xF1B967, VinylCream=0xFFE3AD, VinylMint=0x86E3CC;
        const float VinylCycle=5.8f, VinylTop=.123f, VinylLever=.655f, VinylDrop=.120f;
        static readonly Vector3 VinylKey=new(-.79f,.056f,.265f);
        static readonly Vector3 VinylHandle=new(.087f,.067f,.555f);
        static readonly Vector3 VinylPivot=new(.685f,VinylTop+VinylDrop,-.265f);
        Transform vinylDisc,vinylArm,vinylButton,vinylLight,vinylMeter;

        void BuildVinyl()
        {
            if(Level<1 || vinylDisc!=null)return;
            int trim=Level>=2?VinylBrass:VinylHoney;
            int wood=Level>=3?0x8E503B:VinylOak;
            // Softly flared feet, walnut stereo cabinet and matching woven speaker grilles.
            var f=new Furnishing();
            for(int side=-1;side<=1;side+=2)
            {
                for(int front=-1;front<=1;front+=2)
                {
                    var toe=new Vector3(side*.831f,.005f,-.725f+front*.412f);
                    var mount=new Vector3(side*.744f,.266f,-.725f+front*.341f);
                    f.Rod(toe,mount,.048f,VinylWalnut);
                    f.Rod(toe,Vector3.Lerp(toe,mount,.24f),.050f,trim);
                }
                float x=side*.654f;
                f.Box(x,.435f,-1.216f,.559f,.348f,.034f,VinylInk);
                f.Box(x,.435f,-1.239f,.505f,.304f,.026f,0x493331);
                for(int j=-4;j<=4;j++)
                    f.Box(x+j*.056f,.435f,-1.261f,.026f,.285f,.018f,Level==3?0xDE975C:0xC0865C);
                // Knurled knobs and engraved index marks either side of the VU meter.
                float knob=side*.267f;
                f.Rod(new(knob,.418f,-1.208f),new(knob,.418f,-1.263f),.081f,VinylInk);
                f.Rod(new(knob,.418f,-1.26f),new(knob,.418f,-1.296f),.064f,trim);
                f.Box(knob,.453f,-1.298f,.012f,.044f,.009f,VinylWalnut);
            }
            f.Box(0,.407f,-.714f,1.96f,.435f,.978f,VinylWalnut);
            f.Box(0,.440f,-.720f,1.995f,.421f,.976f,wood);
            f.Box(0,.633f,-.721f,2.044f,.058f,1.039f,trim);
            f.Box(0,.215f,-.718f,1.93f,.045f,.974f,0x4B2E30);
            f.Box(0,.446f,-1.222f,.355f,.217f,.022f,VinylInk);
            f.Box(0,.446f,-1.239f,.307f,.169f,.015f,VinylCream);
            for(int i=-2;i<=2;i++)f.Box(i*.052f,.501f,-1.25f,.012f,.04f,.009f,i==2?0xC04F45:VinylWalnut);
            f.Box(0,.328f,-1.228f,.195f,.044f,.022f,VinylInk);
            if(Level>=2)f.Box(0,.264f,-1.215f,1.915f,.017f,.02f,VinylHoney);
            // A sloped control surface keeps the record visible from the front of the room.
            const float rake=17f;
            var centre=new Vector3(0,.943f,-.720f);
            var tilt=Quaternion.Euler(-rake,0,0);
            for(int row=0;row<6;row++)
            {
                float dz=-.435f+row*.174f;
                float top=centre.y+Tan(rake*Deg2Rad)*(dz-.087f)-.027f;
                f.Box(0,(top+.645f)*.5f,centre.z+dz,1.964f,top-.645f,.175f,VinylWalnut);
            }
            Bake(f,"Lounge.Vinyl.Console");
            f=new Furnishing();
            f.Box(0,0,0,.166f,.023f,.016f,VinylMint);
            vinylLight=Bake(f,"Lounge.Vinyl.Play");
            vinylLight.localPosition=new Vector3(0,.328f,-1.248f);
            f=new Furnishing();
            f.Box(0,.058f,0,.015f,.116f,.01f,0x9B342E);
            vinylMeter=Bake(f,"Lounge.Vinyl.Level");
            vinylMeter.localPosition=new Vector3(0,.38f,-1.26f);

            var panel=Child("Lounge.Vinyl.Deck",centre);
            panel.localRotation=tilt;
            Transform Fit(Furnishing model,string label,Vector3 anchor)
            {
                var item=Bake(model,"Lounge.Vinyl."+label);
                item.SetParent(panel,false);
                item.localPosition=anchor;
                return item;
            }

            f=new Furnishing();
            f.Box(0,-.081f,0,2.078f,.144f,1.157f,wood);
            f.Box(0,-.011f,0,2*VinylHalfWidth,.034f,1.163f,trim);
            f.Box(0,.013f,0,2.012f,.033f,1.091f,Level>=3?0x315055:0x373142);
            const float axis=-.167f;
            VinylRim(f,axis,.03f,.077f,.506f,0x716E78,0xCBB289);
            f.Rod(new(axis,0,0),new(axis,.16f,0),.026f,VinylCream);
            f.Rod(new(VinylKey.x,.028f,VinylKey.z),new(VinylKey.x,.053f,VinylKey.z),.127f,VinylInk);
            f.Rod(new(VinylPivot.x,.022f,VinylPivot.z),VinylPivot,.106f,VinylInk);
            f.Rod(VinylPivot-Vector3.up*.102f,VinylPivot+Vector3.up*.022f,.087f,trim);
            f.Rod(new(.656f,.031f,.166f),new(.656f,.224f,.166f),.043f,0xA5978E);
            f.Box(.656f,.226f,.166f,.156f,.025f,.076f,VinylInk);
            if(Level>=2)
            {
                f.Box(-.836f,.036f,-.207f,.043f,.012f,.339f,VinylInk);
                f.Box(-.836f,.059f,-.136f,.141f,.044f,.055f,VinylCream);
                for(int j=0;j<5;j++)f.Box(-.747f,.038f,-.339f+j*.064f,.05f,.013f,.009f,trim);
            }
            Fit(f,"Plinth",Vector3.zero);

            f=new Furnishing();
            f.Rod(Vector3.zero,new(0,.049f,0),.099f,0xF28359);
            f.Rod(new(0,.049f,0),new(0,.060f,0),.071f,VinylCream);
            vinylButton=Fit(f,"Start",VinylKey);

            f=new Furnishing();
            VinylRim(f,0,-.046f,0,.468f,0x131422,0x242231);
            // Grooves and a two-tone off-centre label rotate with the record, not the plinth.
            VinylRing(f,.193f,.205f,.002f,0x45445F);
            VinylRing(f,.308f,.318f,.002f,0x353849);
            // The needle sweeps radii .353..426. Keep this annulus flush with the playing surface.
            VinylRing(f,.435f,.446f,.002f,0x494758);
            VinylRing(f,.042f,.158f,.004f,Level==3?VinylMint:0xF28769);
            VinylRing(f,.151f,.173f,.005f,VinylCream);
            VinylRing(f,.055f,.149f,.006f,Level==3?0x27766D:0xA83B3F,7,17);
            VinylRing(f,.212f,.341f,.004f,0x52546D,20,23);
            VinylRing(f,.208f,.345f,.004f,0x47465D,0,2);
            f.Box(0,.009f,.094f,.084f,.008f,.028f,VinylCream);
            vinylDisc=Fit(f,"LP",new(axis,VinylTop,0));

            f=new Furnishing();
            // One rigid gimbal rotates the counterweight, cartridge, stylus and finger lift.
            f.Rod(new(0,0,-.206f),new(0,0,.55f),.028f,0xDDD7C3);
            f.Rod(new(0,0,-.207f),new(0,0,-.093f),.067f,0x554A52);
            f.Rod(new(0,0,-.128f),new(0,0,-.1f),.069f,trim);
            f.Rod(new(0,0,.516f),new(0,0,.643f),.035f,trim);
            f.Box(0,-.025f,.624f,.100f,.067f,.15f,VinylInk);
            f.Box(0,-.068f,VinylLever,.076f,.048f,.068f,0xF18064);
            f.Rod(new(0,-.086f,VinylLever),new(0,-VinylDrop,VinylLever),.013f,VinylCream);
            f.Rod(new(0,0,VinylHandle.z),VinylHandle-Vector3.up*.017f,.018f,trim);
            f.Box(VinylHandle.x,VinylHandle.y-.014f,VinylHandle.z,.085f,.028f,.079f,VinylMint);
            vinylArm=Fit(f,"Tonearm",VinylPivot);
            ResetVinyl();
        }

        const int VinylSides=40;
        static Vector3 VinylPoint(float x,float y,float radius,int i)
        {
            float angle=i*(2*PI/VinylSides);
            return new Vector3(x+radius*Cos(angle),y,radius*Sin(angle));
        }
        static void VinylRim(Furnishing f,float x,float low,float top,float radius,int edge,int face)
        {
            Color c=Furnishing.ColorOf(face),dark=Furnishing.ColorOf(edge);
            Vector3 centre=new(x,top,0);
            for(int i=0;i<VinylSides;i++)
            {
                var a=VinylPoint(x,top,radius,i);
                var b=VinylPoint(x,top,radius,i+1);
                f.Quad(VinylPoint(x,low,radius,i),a,b,VinylPoint(x,low,radius,i+1),dark,c,c,dark);
                f.Quad(centre,b,a,centre,c,c,c,c);
            }
        }
        static void VinylRing(Furnishing f,float inner,float outer,float y,int colour,int first=0,int end=VinylSides)
        {
            Color c=Furnishing.ColorOf(colour);
            for(int i=first;i<end;i++)
                f.Quad(VinylPoint(0,y,inner,i),VinylPoint(0,y,inner,i+1),
                       VinylPoint(0,y,outer,i+1),VinylPoint(0,y,outer,i),c,c,c,c);
        }

        static float VinylEase(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
        // Integral of a linear speed ramp. At 45 rpm the entire cue gives three exact revolutions.
        static float VinylRoll(float time)
        {
            float t=Clamp(time-.4f,0,4.5f);
            float seconds=t<.5f?t*t:t<4f?t-.25f:4f-(4.5f-t)*(4.5f-t);
            return seconds*270f;
        }

        bool inUse;
        void ResetVinyl()
        {
            inUse=false;
            if(vinylDisc==null)return;
            VinylPose(0);
        }
        void VinylPose(float t)
        {
            float press=VinylEase(.28f,.39f,t)-VinylEase(.50f,.63f,t);
            vinylButton.localPosition=VinylKey-Vector3.up*(press*.038f);
            vinylDisc.localRotation=Quaternion.AngleAxis(VinylRoll(t),Vector3.up);
            float cue=VinylEase(1.13f,1.77f,t)-VinylEase(4.28f,4.96f,t);
            float track=VinylEase(2.16f,4f,t)*(1-VinylEase(4.28f,4.96f,t));
            float lift=VinylEase(.98f,1.16f,t)-VinylEase(1.78f,2.16f,t)
                      +VinylEase(4f,4.26f,t)-VinylEase(4.98f,5.25f,t);
            float pitch=Lerp(-3.2f*(1-cue),-13f,lift);
            vinylArm.localRotation=Quaternion.AngleAxis(-4f-42f*cue-7f*track,Vector3.up)
                                  *Quaternion.AngleAxis(pitch,Vector3.right);
            VinylListening=VinylEase(2.13f,2.52f,t)-VinylEase(3.83f,4.14f,t);
            bool powered=t>=.39f && t<4.9f;
            if(vinylLight.gameObject.activeSelf!=powered)vinylLight.gameObject.SetActive(powered);
            float signal=VinylListening*(34+18*Sin(12*t)+8*Sin(24*t));
            vinylMeter.localRotation=Quaternion.AngleAxis(39-signal,Vector3.forward);
        }

#if UNITY_EDITOR
        internal bool PlatterMoved,NeedleMoved,ButtonDown;

        internal void CheckVinylApproach(Vector3 foot)
        {
            // 실제 캐비닛과 기울어진 상판의 월드 경계를 사용한다.
            Bounds cabinet=root.Find("Lounge.Vinyl.Console").GetComponent<Renderer>().bounds;
            cabinet.Encapsulate(root.Find("Lounge.Vinyl.Deck/Lounge.Vinyl.Plinth").GetComponent<Renderer>().bounds);
            const float halfWidth=.44f,halfDepth=.10f;
            if(foot.x+halfWidth>cabinet.min.x && foot.x-halfWidth<cabinet.max.x &&
               foot.z+halfDepth>cabinet.min.z && foot.z-halfDepth<cabinet.max.z)
                throw new System.InvalidOperationException($"Lounge walker overlaps vinyl cabinet: {foot}, {cabinet}");
        }
#endif
        internal void SampleVinyl(float time,out Vector3 left,out float lGrip,out Vector3 right,out float rGrip)
        {
            float t=Repeat(Max(0,time)+.36f,VinylCycle);
            inUse=true;
            VinylPose(t);
#if UNITY_EDITOR
            PlatterMoved|=Quaternion.Angle(vinylDisc.localRotation,Quaternion.identity)>120;
            NeedleMoved|=Quaternion.Angle(vinylArm.localRotation,Quaternion.identity)>36;
            ButtonDown|=vinylButton.localPosition.y<VinylKey.y-.02f;
#endif
            lGrip=VinylEase(0,.28f,t)-VinylEase(.63f,.94f,t);
            rGrip=VinylEase(.57f,.98f,t)-VinylEase(2.16f,2.58f,t);
            left=vinylButton.TransformPoint(Vector3.up*.060f);
            right=vinylArm.TransformPoint(VinylHandle);
        }
    }
}
