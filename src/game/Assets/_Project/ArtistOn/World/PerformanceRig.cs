using UnityEngine;
using V = UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 모든 연주자는 동일한 프레임에서 읽은 오디오 박자를 공유하며 몸 반응에는 약간의 지연만 있다.
    internal readonly struct PerformancePhrase
    {
        internal readonly float Beat, Nod, Reach, Gain;
        internal PerformancePhrase(float beat, int id, float strength)
        {
            Beat = beat;
            Gain = Clamp(1f+(strength-.5f)*1.32f,.42f,1.48f);
            float response = Beat - id * .027f;
            Nod = Hit(response - .09f, 1) * (.78f + .22f * Cos(PI * response));
            float bar = Repeat(response, 8);
            Reach = SmoothStep(0, 1, InverseLerp(1.1f, 3.5f, bar)) *
                    SmoothStep(0, 1, InverseLerp(7.7f, 5.5f, bar));
        }

        // 타격 전에는 빠르게 내려가고 타격 뒤에는 천천히 튕겨 올라 루프의 처음과 끝이 연속적이게 한다.
        internal static float Hit(float beat, float cycle)
        {
            float t = Repeat(beat, cycle);
            return 1 - SmoothStep(0, 1, Min(t / .45f, (cycle-t) / .26f));
        }
    }

    // 악구는 오디오 박자 수로 샘플링한다. 활 방향은 두 박마다 전환하며 현 누르기, 호흡, 무게중심은 각각의 리듬을 사용한다.
    internal readonly struct RehearsalPose
    {
        internal readonly float Draw, Note, Sway, Bob, Vowel, Breath, Belt, Dip;
        internal RehearsalPose(PerformancePhrase phrase)
        {
            float t=phrase.Beat;
            float arc=(t-.1f)*PI*.5f;
            Draw=.5f-.5f*Cos(arc);
            Note=.76f*Sin(PI*t-.2f)+.24f*Sin(3*arc);
            Sway=.82f*Sin(arc-.35f)+.18f*Sin(arc*2);
            Bob=.67f*Cos(PI*t-.33f)+.33f*Sin(arc);
            float bar=Repeat(t,8);
            Breath=SmoothStep(0,1,InverseLerp(6.55f,7.32f,bar))*SmoothStep(1,0,InverseLerp(7.46f,8,bar));
            // 호흡, 무릎 준비 동작, 긴 음을 분리한다. 강세는 매 박 반복하지 않는다.
            Dip=SmoothStep(0,1,InverseLerp(3.05f,3.65f,bar))*SmoothStep(1,0,InverseLerp(3.65f,4.4f,bar));
            Belt=SmoothStep(0,1,InverseLerp(3.55f,4.64f,bar))*SmoothStep(1,0,InverseLerp(5.44f,6.52f,bar));
            float open=.58f+.29f*Cos(2*PI*t-.35f)+.13f*Sin(3*PI*t);
            Vowel=(1-Breath)*Lerp(open,.92f+.08f*Bob,Max(Belt,phrase.Reach*.5f));
        }
    }

    internal sealed partial class PerformanceRig
    {
        // 앉은 자세는 이미 body에 반영되어 있다. 이 접촉점들은 네 원화에서 각각 측정한다.
        static readonly V[] Lips = { new(550,471), new(512,430), new(526,417), new(521,404) };
        static readonly V[] Cheek = { new(362,497), new(393,418), new(348,454), new(389,397) };
        float gesture, clock;

        internal static float Pause(float seconds, int id, int activity)
        {
            float period = activity == 7 ? 8.7f : activity == 6 ? 8.2f : 7.9f;
            float t = Repeat(seconds + id*.45f, period);
            return SmoothStep(0,1,InverseLerp(.6f,1.65f,t)) *
                   SmoothStep(0,1,InverseLerp(4.0f,2.64f,t));
        }
        const int Ink = 0x241828, Skin = 0xFFCCB0, Palm = 0xE69676;
        const int Steel = 0xADAFC3, White = 0xFFF1CD, Gold = 0xFFBF51;
        const int Mint = 0x79EDD7, Plum = 0xF179A4, Base = 0x303449;
        static readonly int[] Coat = { 0xBD542D, 0x947F4B, 0x7B1F3D, 0x41344A };
        static readonly int[] Seam = { 0x82361F, 0x483C22, 0x461229, 0x211723 };
        static readonly int[] Trim = { 0x533646, 0xF9DDC5, 0xE17EB5, 0xA99BAE };
        static readonly V[] LeftShoulder = { new(390,663), new(387,589), new(388,599), new(358,582) };
        static readonly V[] RightShoulder = { new(666,663), new(636,589), new(640,599), new(678,582) };
        V left, right, body;
        float beat;
        PerformancePhrase phrase;
        int who;

        internal void Sample(int id, int part, float t, V shift, float foot, bool singing, PerformancePhrase timing, float pause,
            SessionGear gear=null, float grip=1f, bool sofa=false, RoomStation station=null, float elapsed=0)
        {
            // The two finished vocal drawings already have a microphone and
            // hand. Other parts use the hands-free pose and jointed sleeves.
            if (singing) { renderer.enabled = false; return; }
            Begin(foot);
            who = id;
            body = shift;
            left = OnBody(LeftShoulder[id]);
            right = OnBody(RightShoulder[id]);
            phrase = timing;
            gesture = pause;
            clock = t;
            beat = part < 6 ? timing.Beat * PI : t * 4.19f + id * 1.71f;
            DrawJacketSides();
            if(grip<=0 || (station==null && part==8))
            {
                for(int side=-1;side<=1;side+=2)
                {
                    V hand=Resting(side);
                    Arm(side>0,Elbow(side,hand),hand);
                    RelaxedHand(hand,side);
                }
                Submit();
                return;
            }
            if(station!=null)
            {
                UseFixture(station,elapsed);
                Submit();
                mesh.bounds=new Bounds(new Vector3(0,733,0),new Vector3(1900,2060,2200));
                return;
            }
            if (gear!=null && gear.Part==part && SessionGear.Supports(part))
            {
                PlayGear(gear, Clamp01(grip));
                Submit();
                mesh.bounds = new Bounds(new Vector3(0,733,0), new Vector3(1700,1900,2));
                return;
            }
            switch (part)
            {
                case 0: Vocal(); break;
                case 1: Keys(false); break;
                case 2: Strings(); break;
                case 3: Drums(); break;
                case 4: Keys(true); break;
                case 5: Bass(); break;
                case 6: Desk(); break;
                case 7: Lounge(sofa); break;
            }
            Submit();
        }

        void Stand(V a, V b)
        {
            Bar(a,b,36,Ink);
            Bar(a,b,19,Steel);
            Bar(a+new V(5,0),b+new V(5,0),7,0x60687A);
        }

        void Vocal()
        {
            var mic = OnBody(Lips[who]) + new V(-135 + 26*phrase.Reach, 60 - 37*phrase.Reach);
            var grip = mic+new V(-106,149);
            var palm = right+new V(143+143*phrase.Reach,195-315*phrase.Reach*Min(1.12f,phrase.Gain)+Sin(beat)*28*phrase.Gain);
            Arm(true,right+new V(144+39*phrase.Reach,220-120*phrase.Reach),palm);
            OpenPalm(palm,1,phrase.Reach);
            Arm(false,left+new V(-74,234),grip);
            Pill(grip+new V(-38,61),mic,68,Ink);
            Bar(grip+new V(-38,61),mic,45,0x413849);
            Oval(mic,75,76,Ink);
            Oval(mic,66,66,Steel);
            Oval(mic+new V(-21,-29),34,17,White);
            Bar(mic+new V(-68,-17),mic+new V(37,60),12,Base);
            Fist(grip,-1);
        }

        void Keys(bool synth)
        {
            float chord = PerformancePhrase.Hit(phrase.Beat, 1);
            float answer = PerformancePhrase.Hit(phrase.Beat-.5f, 1);
            var l = new V((synth ? 192 : 306) + Sin(beat*.5f)*84, 844-56*(1-chord)*phrase.Gain);
            var r = new V(687+Sin(beat*.75f)*96, 844-56*(1-answer)*phrase.Gain);
            Arm(false, left+new V(-116,211),l);
            Arm(true, right+new V(129,204),r);
            Stand(new(259,971),new(775,1471));
            Stand(new(760,971),new(243,1471));
            Pill(new(172,1475),new(314,1475),37,Ink);
            Pill(new(700,1475),new(844,1475),37,Ink);
            int accent = synth ? 0xC680FF : Mint;
            Box(33,842,959,155,Ink);
            Box(43,853,938,130,Base);
            Box(54,973,917,11,accent);
            int count = synth ? 10 : 17;
            float start = synth ? 376 : 64;
            for (int i=0;i<count;i++)
            {
                float x=start+i*53;
                float finger = x<512 ? l.x : r.x;
                bool down = Abs(finger-(x+25)) < 38 && (x<512 ? chord : answer) > .48f;
                Box(x,870,49,down ? 86 : 80,down ? accent : White);
            }
            // 별도 악기 모델이 없어도 피아노 의자 방향에서 건반을 배치하고 검은 건반은 화면 아래쪽에 둔다.
            for(int i=0;i<count-1;i++)
            {
                int gap=(count-2-i)%7;
                if(gap!=2 && gap!=6) Box(start+i*53+41,905,22,46,Ink);
            }
            if (synth)
            {
                for (int j=0;j<2;j++)
                    for (int i=0;i<5;i++)
                        Box(66+i*53,868+j*46,41,35,Abs(l.x-86-i*53)<33 && chord>.48f ? White : j==0 ? Plum : Mint);
            }
            Fingers(l,-1);
            Fingers(r,1);
        }

        void Drum(V p, float w)
        {
            Box(p.x-w,p.y,2*w,133,Ink);
            Box(p.x-w+11,p.y,2*w-22,117,0xB34143);
            Box(p.x-w+15,p.y,41,117,0xDC6660);
            Box(p.x-w,p.y+99,w*2,19,Steel);
            for(int i=-1;i<=1;i++) Bar(p+new V(i*w*.72f,18),p+new V(i*w*.72f,112),10,White);
            Oval(p,w+6,37,Ink);
            Oval(p,w-7,24,White);
        }

        void Drums()
        {
            float l=PerformancePhrase.Hit(phrase.Beat,1);
            float r=PerformancePhrase.Hit(phrase.Beat-.5f,1);
            float crash=PerformancePhrase.Hit(phrase.Beat-.5f,4);
            V a=new(229,704+l*92),b=new(792,686+r*111-crash*84);
            Arm(false,left+new V(-135,218),a);
            Arm(true,right+new V(125,219),b);
            Stand(new(122,863),new(122,1440));
            Stand(new(906,866),new(906,1440));
            Oval(new(123,868),114,23,Ink);
            Oval(new(123,864),102,13,Gold);
            float ring = 14 * phrase.Gain * Sin(beat*4) * PerformancePhrase.Hit(phrase.Beat-.68f,4);
            Oval(new(906,862+ring),118,26,Ink);
            Oval(new(906,856+ring),104,15,Gold);
            Stand(new(282,1044),new(223,1465));
            Stand(new(740,1044),new(803,1465));
            Drum(new(299,965),168);
            Drum(new(722,965),168);
            Oval(new(513,1241),238,237,Ink);
            Oval(new(513,1241),221,220,Steel);
            Oval(new(513,1241),206,205,0x70313C);
            Oval(new(513,1241),183,182,0x293141);
            for(int i=0;i<8;i++)
            {
                V v = new V(Cos(PI*i/4),Sin(PI*i/4));
                Oval(new V(513,1241)+v*214,11,11,Ink);
            }
            for(int i=-2;i<=2;i++)
            {
                float h=67-Abs(i)*20;
                Pill(new(513+i*37,1241-h),new(513+i*37,1241+h),21,Gold);
            }
            // Rotate around the palm, retaining length through the stroke.
            float leftAngle = .87f - (1-l)*1.84f*Min(1.14f,phrase.Gain);
            float rightAngle = .86f - (1-r)*1.74f*Min(1.14f,phrase.Gain) + crash*1.64f;
            Stick(a,a+new V(Cos(leftAngle),Sin(leftAngle))*210,-1);
            Stick(b,b+new V(-Cos(rightAngle),Sin(rightAngle))*210,1);
        }

        void Stick(V grip, V tip, int side)
        {
            V start=grip-(tip-grip).normalized*79;
            Pill(start,tip,31,Ink);
            Pill(start,tip,17,Gold);
            Oval(tip,13,13,White);
            Fist(grip,side);
        }

        void Strings()
        {
            // Bow travels along its own axis, crossing the bridge on both strokes.
            float draw=Sin(beat*.5f+.25f);
            V bridge=body+new V(439,655);
            V neck=bridge+new V(400,110);
            V stop=V.Lerp(bridge,neck,.75f+.065f*Sin(beat*2));
            V grip=bridge+new V(-95,248)*(1+.54f*draw);
            V tip=grip+new V(161,-420);
            Arm(true,right+new V(66,262),stop);
            Arm(false,left+new V(-139,225),grip);
            V tail=bridge+new V(-159,-43);
            V centre=bridge+new V(65,18);
            int amber=0xDE772C, red=0xA64528;
            Bar(tail,centre,149,Ink);
            Oval(bridge+new V(-106,-29),139,140,Ink);
            Oval(centre,106,115,Ink);
            Bar(tail,centre,118,amber);
            Oval(bridge+new V(-106,-29),127,126,red);
            Oval(centre,94,103,amber);
            Oval(bridge+new V(-111,-45),110,97,amber);
            Oval(bridge+new V(-146,-103),51,17,Gold);
            for(int i=-1;i<=1;i+=2)
            {
                V f=bridge+new V(-41,i*67-8);
                Bar(f-new V(25,1),f+new V(25,1),10,red);
                Oval(f-new V(25,7),8,9,Ink);
                Oval(f+new V(25,7),8,9,Ink);
            }
            Bar(bridge,neck,69,Ink);
            Bar(bridge,neck,41,0x513645);
            Oval(neck,43,51,Ink);
            Oval(neck,33,40,amber);
            Bar(bridge+new V(-15,44),bridge+new V(11,-44),28,White);
            for (int i=-1;i<=1;i++)
            {
                V off=new V(0,i*13);
                Bar(tail+off,neck+off,4,White);
            }
            Oval(tail,60,36,Ink);
            Fist(stop,1);
            Bar(grip,tip,26,Ink);
            Bar(grip,tip,13,Gold);
            Bar(grip+new V(14,12),tip+new V(14,12),9,White);
            Bar(grip,grip+new V(33,18),37,Ink);
            Fist(grip,-1);
        }

        void Bass()
        {
            V pick = body+new V(392,905);
            float angle = -.39f-.14f*phrase.Reach-.042f*Cos(beat);
            V head = pick + new V(Cos(angle),Sin(angle))*604;
            V frets = V.Lerp(pick,head,.65f+.14f*Sin(beat*.5f));
            V strum = pick+new V(-45,13+122*Min(1.2f,phrase.Gain)*(PerformancePhrase.Hit(phrase.Beat,1)-.5f));
            Arm(false,left+new V(-136,173),strum);
            Arm(true,right+new V(105,221),frets);
            Bar(left,pick,42,Ink);
            Bar(left,pick,16,Gold);
            Bar(pick,head,85,Ink);
            Bar(pick,head,56,0x714544);
            for(int i=1;i<9;i++)
            {
                V p=V.Lerp(pick,head,.26f+i*.075f);
                Bar(p+new V(-13,-26),p+new V(13,26),7,Gold);
            }
            Bar(head+new V(-56,25),head+new V(49,-20),117,Ink);
            Bar(head+new V(-56,25),head+new V(49,-20),94,Mint);
            for (int i=0;i<4;i++)
            {
                V peg = head+new V(-64+i*26,-40-i*11);
                Bar(peg,peg+new V(13,31),13,Ink);
                Oval(peg,13,14,Steel);
            }
            V lower=pick+new V(-107,51);
            V upper=pick+new V(53,-26);
            Oval(lower,182,209,Ink);
            Oval(upper,132,155,Ink);
            Oval(lower,168,196,0x148380);
            Oval(upper,118,142,0x148380);
            Oval(lower+new V(0,-21),145,155,0x3DBCAF);
            Oval(upper+new V(-26,48),103,109,White);
            Oval(lower+new V(-65,96),19,19,Gold);
            Bar(pick+new V(-122,28),pick+new V(-88,98),34,Ink);
            Bar(pick+new V(4,-60),pick+new V(50,28),54,Base);
            for (int i=-1;i<=2;i++)
            {
                V off=new V(0,i*11);
                Bar(lower+off,head+off,4,Ink);
            }
            Fist(frets,1);
            Fingers(strum,-1);
        }

        void Desk()
        {
            // Side-on laptop. The keyboard and tapping hand remain visible to
            // the left of the lid, so the work pose reads at building scale.
            float tap = Sin(beat*2);
            V typing = new V(311+Sin(beat)*56,864+26*tap);
            V l = V.Lerp(typing,OnBody(Cheek[who]),gesture) - new V(244*gesture*(1-gesture),0);
            V r = new V(529+Cos(beat*.72f)*81,870-21*tap*(1-gesture));
            Arm(false,left+new V(-117-50*gesture,207-86*gesture),l);
            Arm(true,right+new V(84,231),r);
            Box(160,991,52,497,Ink);
            Box(834,991,52,497,Ink);
            Box(97,930,830,91,Ink);
            Box(111,947,804,56,0xAC6449);
            Box(112,946,803,12,0xF4BC7F);
            Box(218,878,557,58,Base);
            for(int j=0;j<2;j++)
                for(int i=0;i<10;i++)
                    Box(241+i*46,886+j*21,36,14,Steel);
            if (gesture > .7f) Fist(l,-1); else Fingers(l,-1);
            Fingers(r,1);
            Quad(new(502,645),new(954,645),new(880,932),new(446,932),Ink);
            Quad(new(516,658),new(936,658),new(868,918),new(462,918),0x56647E);
            Quad(new(519,661),new(934,661),new(929,678),new(516,678),Steel);
            for(int i=-3;i<=3;i++)
            {
                float h = 10+(4-Abs(i))*(8+6*Sin(beat*2+i));
                Pill(new(698+i*25,788-h),new(698+i*25,788+h),15,Mint);
            }
            Box(219,919,662,17,Steel);
        }

        void Lounge(bool sofa)
        {
            // Use the room sofa first. Additional visitors get a folding seat.
            if(!sofa)
            {
                Box(181,1064,667,252,Ink);
                Box(195,1079,639,223,0x864C51);
                Pill(new(184,1044),new(184,1276),164,Ink);
                Pill(new(835,1044),new(835,1276),164,Ink);
                Pill(new(184,1044),new(184,1276),137,0xB57066);
                Pill(new(835,1044),new(835,1276),137,0xB57066);
            }
            Oval(new(514,1169),300,139,Ink);
            Oval(new(514,1169),286,126,0x54797D);
            Box(227,1168,573,157,Ink);
            Box(240,1166,547,148,0x54797D);
            Box(240,1285,547,16,Mint);
            for(int i=0;i<6;i++) Box(281+87*i,1197,31,46,0x8EACAA);
            if (PersonalBreak()) return;
            V low = new V(500,812+9*Sin(clock*1.7f));
            V high = OnBody(Lips[who])-body+new V(4,81);
            V mug=body+V.Lerp(low,high,gesture);
            V l=mug+new V(-103,23),r=mug+new V(109,23);
            Arm(false,left+new V(-56-49*gesture,247-127*gesture),l);
            Arm(true,right+new V(86-66*gesture,211-117*gesture),r);
            Oval(mug+new V(110,-1),73,72,Ink);
            Oval(mug+new V(110,-1),56,56,White);
            Oval(mug+new V(110,-1),32,32,Seam[who]);
            Box(mug.x-112,mug.y-72,224,175,Ink);
            Box(mug.x-99,mug.y-70,198,157,White);
            Oval(mug+new V(0,-72),112,25,Ink);
            Oval(mug+new V(0,-68),90,14,0xA46644);
            Oval(mug+new V(0,11),36,36,0x5C9894);
            Fist(l,-1);
            Fist(r,1);
            for(int i=-1;i<=1;i++)
            {
                float rise=Repeat(clock*.77f+i*.31f,1);
                float width=(1-gesture)*Sin(PI*rise);
                if (width<.09f) continue;
                V p=mug+new V(i*48+18*Sin(clock*3+i),-93-94*rise);
                V bend=p+new V(18*Sin(clock*4+i),-32);
                Pill(p,bend,14*width,White);
                Pill(bend,p+new V(0,-68),10*width,White);
            }
        }
    }
}
