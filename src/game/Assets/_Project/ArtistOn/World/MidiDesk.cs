using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        internal static readonly Vector3 MidiSeat=new(-1.54f,.063f,-.68f);
        const int MidiInk=0x272237, MidiSlate=0x484559, MidiMint=0x79F5D3, MidiPeach=0xFF987B;
        const int MidiOak=0xAD6140, MidiIvory=0xFFF0D6, MidiGold=0xFFC567;
        const float MidiPitch=.118f;
        static readonly int[] MidiNotes={1,2,4,7,9,10};
        static readonly int[] MidiPhrase={0,1,2,1,0,2,1,2};
        // 枢轴在白键后沿，指尖跟随按下后的实际键面，而非固定高度。
        static readonly Vector3 MidiTouch=new(0,.026f,-.263f);
        readonly Transform[] midiKeys=new Transform[6];
        readonly int[] midiHeld={-1,-1};
        Transform midiCursor,midiMeter;

        void BuildMidi()
        {
            var f=new Furnishing();
            for(int s=-1;s<=1;s+=2)
            {
                float x=.761f*s;
                f.Box(x,.031f,-.33f,.25f,.062f,.478f,MidiInk);
                f.Box(x,.424f,-.33f,.119f,.775f,.293f,MidiSlate);
                f.Box(x,.412f,-.481f,.031f,.619f,.018f,Level>=2?MidiGold:MidiOak);
                for(int i=0;i<2;i++)f.Box(.383f*s,.304f,.102f+.26f*i,.077f,.608f,.076f,MidiInk);
            }
            f.Box(0,.579f,.23f,.932f,.093f,.382f,MidiInk);
            f.Box(0,.653f,.23f,1.02f,.115f,.418f,0xBA714D);
            f.Box(0,.761f,-.334f,2.053f,.161f,.436f,MidiOak);
            f.Box(0,.768f,-.56f,1.956f,.112f,.023f,MidiInk);
            if(Level>=2)
            {
                for(int s=-1;s<=1;s+=2)
                    for(int i=0;i<3;i++)f.Box(s*(.576f+.131f*i),.767f,-.581f,.092f,.054f,.024f,i==0?MidiPeach:MidiMint);
                f.Box(0,.767f,-.578f,.562f,.068f,.019f,0x36726F);
                f.Box(0,.767f,-.593f,.36f,.018f,.015f,MidiMint);
            }
            if(Level==3)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    f.Box(1.063f*s,.917f,-.329f,.107f,.446f,.464f,MidiInk);
                    f.Box(1.063f*s,.908f,-.573f,.071f,.364f,.031f,MidiGold);
                    f.Rod(new(.771f*s,.098f,-.335f),new(1.028f*s,.737f,-.335f),.045f,MidiSlate);
                }
            }
            Bake(f,"Workroom.MidiDesk");

            var board=Child("Workroom.MidiKeys",new Vector3(0,.983f,-.35f));
            board.localRotation=Quaternion.Euler(-16,0,0);
            f=new Furnishing();
            f.Box(0,-.067f,0,2.034f,.119f,.447f,MidiInk);
            f.Box(0,-.064f,-.225f,1.957f,.023f,.016f,Level==3?MidiGold:MidiMint);
            f.Box(0,.041f,.178f,2.018f,.114f,.102f,MidiSlate);
            for(int s=-1;s<=1;s+=2)
            {
                float x=.858f*s;
                f.Box(x,.044f,-.036f,.284f,.111f,.361f,MidiSlate);
                for(int i=0;i<2;i++)
                {
                    float pad=x+(i-.5f)*.117f;
                    f.Box(pad,.116f,-.112f,.097f,.04f,.105f,i==0?MidiPeach:MidiMint);
                    f.Rod(new(pad,.094f,.036f),new(pad,.164f,.036f),.042f,i==0?MidiInk:MidiGold);
                }
            }
            for(int i=0;i<12;i++)
            {
                float x=(i-5.5f)*MidiPitch;
                int key=System.Array.IndexOf(MidiNotes,i);
                if(key<0)
                    f.Box(x,.073f,-.039f,MidiPitch-.006f,.076f,.314f,MidiIvory);
                else
                {
                    var note=new Furnishing();
                    note.Box(0,-.012f,-.157f,MidiPitch-.006f,.076f,.314f,MidiIvory);
                    note.Box(0,-.035f,-.316f,.096f,.017f,.01f,key<3?MidiPeach:MidiMint);
                    var moving=Bake(note,"Workroom.MidiNote."+i);
                    moving.SetParent(board,false);
                    moving.localPosition=new Vector3(x,.085f,.118f);
                    midiKeys[key]=moving;
                }
                if(i<11 && i%7!=2 && i%7!=6)
                    f.Box(x+MidiPitch*.5f,.14f,.037f,.055f,.059f,.153f,MidiInk);
            }
            Bake(f,"Workroom.MidiControls").SetParent(board,false);
            BuildMidiDisplay();
            ResetMidi();
        }

        // 与背景桌上的编曲、合成屏幕对齐。两台屏幕共用一条播放线和一组电平条。
        void BuildMidiDisplay()
        {
            var cursor=new Furnishing();
            var meter=new Furnishing();
            for(int i=0;i<(Level==3?2:1);i++)
            {
                float x=Level<3?.27f:i==0?-.72f:1.26f;
                cursor.Box(x,0,0,.018f,.582f,.013f,MidiPeach);
                cursor.Box(x,.305f,0,.081f,.038f,.016f,MidiGold);
                for(int k=0;k<17;k++)
                {
                    float h=.066f+.052f*Abs(Sin(k*1.7f));
                    meter.Box(x+(k-8)*.096f,h*.5f,0,.067f,h,.013f,k>13?MidiPeach:MidiMint);
                }
            }
            midiCursor=Bake(cursor,"Workroom.Playhead");
            midiMeter=Bake(meter,"Workroom.LevelMeter");
            midiMeter.localPosition=new Vector3(0,1.603f,1.89f)-MidiSeat;
        }

        void MoveMidiDisplay(float bar,float strength)
        {
            midiCursor.localPosition=new Vector3((bar-.5f)*1.64f,1.995f,1.872f)-MidiSeat;
            midiMeter.localScale=new Vector3(1,.125f+.875f*strength,1);
        }

        void ResetMidi()
        {
            for(int hand=0;hand<2;hand++)
            {
                int note=midiHeld[hand];
                if(note>=0)midiKeys[note].localRotation=Quaternion.identity;
                midiHeld[hand]=-1;
            }
            if(midiCursor!=null)MoveMidiDisplay(0,0);
        }

        internal Vector3 MidiTip(int hand, PerformancePhrase phrase,float time,out bool pressed)
        {
            float beat=phrase.Beat;
            if(hand==0)
            {
                float hit=PerformancePhrase.Hit(beat,.5f);
                MoveMidiDisplay(Repeat(beat,8)*.125f,Clamp01((.12f+.79f*hit)*phrase.Gain));
            }
            float t=beat-hand*.5f;
            int tick=FloorToInt(t+.25f);
            float phase=t-tick;
            int index=tick+hand*3;
            int k=hand*3+MidiPhrase[index&7];
            int next=hand*3+MidiPhrase[(index+1)&7];
            int prev=midiHeld[hand];
            if(prev>=0 && prev!=k)midiKeys[prev].localRotation=Quaternion.identity;
            midiHeld[hand]=k;
            float pressure=1-SmoothStep(0,1,Abs(phase)/.224f);
            midiKeys[k].localRotation=Quaternion.Euler(-7*pressure,0,0);
            pressed=pressure>.015f;
#if UNITY_EDITOR
            if(pressed)
            {
                Notes|=1<<k;
                float travel=MidiTouch.y-(midiKeys[k].localRotation*MidiTouch).y;
                KeyTravel=Max(KeyTravel,travel);
            }
#endif
            Vector3 a=midiKeys[k].TransformPoint(MidiTouch);
            Vector3 b=midiKeys[next].TransformPoint(MidiTouch);
            float slide=SmoothStep(0,1,(phase-.224f)/.526f);
            float lift=SmoothStep(0,1,Min((phase-.224f)/.196f,(.75f-phase)/.19f));
            float height=(.096f+.008f*Sin(time*2+hand))*phrase.Gain;
            return Vector3.Lerp(a,b,slide)+Vector3.up*(lift*height);
        }
    }
}
