using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        Transform fader,trimKnob;
        readonly Transform[] peaks=new Transform[2];
        static Vector3 Track(float value)=>new(-.395f,.916f+.292f*value,-.824f+.456f*value);

        void BuildConsole()
        {
            const int ink=0x262336,edge=0x524960,cream=0xFFF1CB,mint=0x68DCC4;
            float half=.87f+.124f*Level;
            var f=new Furnishing();
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(half-.105f);
                f.Box(x,.426f,-.601f,.108f,.852f,.139f,ink);
                f.Box(x,.057f,-.606f,.156f,.097f,.578f,0x554151);
                f.Box(x,.703f,-.601f,.12f,.052f,.152f,cream);
            }
            f.Box(0,.868f,-.622f,half*2,.17f,.77f,ink);
            f.Box(0,.94f,-1.002f,half*2,.07f,.054f,0xBC7650);
            f.Box(0,1.097f,-.282f,half*2,.342f,.085f,edge);
            for(int k=0;k<18;k++)
            {
                float t=k/17f;
                var pos=Track(t);
                f.Box(0,pos.y-.075f,pos.z,half*2,.112f,.058f,edge);
                for(int s=-1;s<=1;s+=2)
                    f.Box((half-.052f)*s,pos.y-.022f,pos.z,.104f,.12f,.056f,Level==1?ink:0xBE7A52);
            }
            for(int lane=-1;lane<=1;lane++)
            {
                var off=Vector3.right*(lane*.191f);
                f.Rod(Track(0)+off,Track(1)+off,.025f,ink);
                for(int k=0;k<5;k++)
                {
                    var p=Track(.07f+.217f*k)+off;
                    f.Box(p.x+.064f,p.y,p.z,.04f,.014f,.024f,cream);
                }
                if(lane==0)continue;
                var cap=Track(lane<0?.70f:.35f)+off;
                f.Box(cap.x,cap.y+.04f,cap.z-.016f,.135f,.067f,.098f,0xBBABA0);
            }
            if(Level>=2)
            {
                for(int i=0;i<6;i++)f.Box(.202f+i*.104f,.93f,-.852f,.066f,.058f,.090f,i%3==0?0xF59272:mint);
                for(int j=0;j<2;j++)f.Disc(.173f+j*.48f,1.08f,-.632f,.071f,.078f,.068f,ink);
            }
            if(Level>=3)
                for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<3;i++)f.Disc(s*.946f,.95f+i*.11f,-.809f+i*.164f,.06f,.062f,.057f,i==2?cream:ink);
            for(int i=0;i<2;i++)
            {
                float x=.016f+i*.088f;
                f.Box(x,1.05f,-.914f,.081f,.338f,.042f,ink);
                var strip=new Furnishing();
                strip.Box(0,.5f,0,.049f,1,.019f,i==0?mint:0xFFD178);
                peaks[i]=Bake(strip,"Console level");
                peaks[i].localPosition=new(x,.908f,-.948f);
            }
            Bake(f,"Recording.MixDesk");
            f=new Furnishing();
            f.Box(0,0,0,.172f,.108f,.113f,ink);
            f.Box(0,.032f,-.024f,.156f,.076f,.116f,cream);
            f.Box(0,.018f,-.086f,.152f,.023f,.016f,0xF18573);
            fader=Bake(f,"Channel fader");
            f=new Furnishing();
            f.Disc(0,0,0,.158f,.151f,.076f,ink);
            f.Disc(0,0,-.04f,.125f,.121f,.073f,0x998481);
            f.Box(0,.061f,-.107f,.026f,.097f,.022f,mint);
            trimKnob=Bake(f,"Gain");
            trimKnob.localPosition=new(.411f,1.163f,-.536f);
            ResetConsole();
        }

        void ResetConsole()
        {
            fader.localPosition=Track(.42f)+new Vector3(0,.049f,-.025f);
            trimKnob.localRotation=Quaternion.identity;
            foreach(var bar in peaks)bar.localScale=new(1,.012f,1);
        }

        internal void Mix(PerformancePhrase phrase,float time,out Vector3 fade,out Vector3 gain)
        {
            float a=.48f+.38f*Sin(2.64f*time+1.31f)+.083f*phrase.Nod;
            float b=Sin(1.98f*time-.8f)+.15f*phrase.Reach;
            fader.localPosition=Track(a)+new Vector3(0,.049f,-.025f);
            trimKnob.localRotation=Quaternion.AngleAxis(94*b,Vector3.forward);
            for(int i=0;i<2;i++)
            {
                float volume=.035f+.25f*Clamp01((.35f+.3f*a+.38f*phrase.Nod+.18f*Sin(time*10+i*1.8f))*phrase.Gain);
                peaks[i].localScale=new(1,volume,1);
            }
            fade=fader.TransformPoint(0,.067f,-.07f);
            gain=trimKnob.TransformPoint(0,.093f,-.12f);
#if UNITY_EDITOR
            MinFader=Min(MinFader,fade.y);MaxFader=Max(MaxFader,fade.y);
            MinGain=Min(MinGain,gain.x);MaxGain=Max(MaxGain,gain.x);
#endif
        }
    }
}
