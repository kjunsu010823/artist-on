using UnityEngine;
using V = UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 所有乐手共用同一帧读取的音频节拍，仅身体反应有少量延迟。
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

        // 击打前快速落下，击中后较慢地弹回，保证循环首尾连续。
        internal static float Hit(float beat, float cycle)
        {
            float t = Repeat(beat, cycle);
            return 1 - SmoothStep(0, 1, Min(t / .45f, (cycle-t) / .26f));
        }
    }

    internal sealed partial class PerformanceRig
    {
        // 坐姿已计入 body。这些接触点在四张原画上分别量取。
        static readonly V[] Lips = { new(550,471), new(448,384), new(526,417), new(447,321) };
        static readonly V[] Cheek = { new(362,497), new(350,421), new(348,454), new(349,363) };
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
        static readonly int[] Coat = { 0xB6512E, 0x99844C, 0x802040, 0x473C55 };
        static readonly int[] Seam = { 0x85331F, 0x5A4C2B, 0x4D0D28, 0x2D2439 };
        static readonly int[] Trim = { 0x533646, 0xFFF0CF, 0xF193C7, 0xB8A9BB };
        static readonly V[] LeftShoulder = { new(390,663), new(377,540), new(388,599), new(373,539) };
        static readonly V[] RightShoulder = { new(666,663), new(593,557), new(640,599), new(694,539) };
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
            left = LeftShoulder[id] + shift;
            right = RightShoulder[id] + shift;
            phrase = timing;
            gesture = pause;
            clock = t;
            beat = part < 6 ? timing.Beat * PI : t * 4.19f + id * 1.71f;
            Jacket();
            if(grip<=0)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    V hand=Resting(side);
                    Arm(side>0,Elbow(side,hand),hand);
                    Fist(hand,side);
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
                default: Planner(); break;
            }
            Submit();
        }

        // Continue the lapel, hem and shirt underneath the book/hand in the
        // original quarter-view Sage/Navy portraits. Keep their rolled cuffs.
        void Jacket()
        {
            if (who == 1)
            {
                Quad(body+new V(468,610), body+new V(638,612), body+new V(633,834), body+new V(404,838), White);
                Quad(body+new V(644,600),body+new V(667,618),body+new V(710,885),body+new V(598,836),Coat[who]);
                Quad(body+new V(372,575),body+new V(515,596),body+new V(462,841),body+new V(317,856),Coat[who]);
                Bar(body+new V(516,592),body+new V(456,870),12,Seam[who]);
                Bar(body+new V(637,606),body+new V(606,840),12,Seam[who]);
                Oval(body+new V(465,652),15,15,0xDCAE67);
                Oval(body+new V(448,741),15,15,0xDCAE67);
            }
            if (who == 3)
            {
                Quad(body+new V(492,611),body+new V(621,613),body+new V(613,801),body+new V(492,801),0x495F60);
                Quad(body+new V(559,599),body+new V(671,586),body+new V(705,781),body+new V(567,818),Coat[who]);
                Bar(body+new V(558,585),body+new V(567,820),11,Ink);
                Bar(body+new V(603,736),body+new V(681,721),25,Seam[who]);
            }
        }

        // Shoulder, elbow, wrist and the fingers share their contact point.
        // The hand itself is drawn after the tool handle or key bed.
        void Arm(bool far, V elbow, V contact)
        {
            V shoulder = far ? right : left;
            int sign = far ? 1 : -1;
            V axis = (contact-elbow).normalized;
            V wrist = contact-axis*33;
            bool rolled = who == 1 || who == 3;
            V sleeve = rolled ? V.Lerp(elbow,wrist,.21f) : wrist-axis*14;
            int shade = Seam[who], cloth = Coat[who];
            V outer = new V(sign*19,-7);
            Pill(shoulder,elbow,135,Ink);
            Pill(elbow,wrist,rolled ? 78 : 117,Ink);
            Pill(shoulder,elbow,114,shade);
            Pill(shoulder,elbow-outer*.57f,94,cloth);
            Pill(elbow,sleeve,105,shade);
            Pill(elbow-outer*.46f,sleeve,88,cloth);
            if (who == 2)
            {
                Pill(shoulder+outer*1.8f,elbow+outer*1.65f,23,Trim[who]);
                Pill(elbow+outer*1.65f,sleeve-axis*12+V.Perpendicular(axis)*sign*21,19,Trim[who]);
            }
            if (rolled)
            {
                Pill(sleeve,wrist,76,Ink);
                Pill(sleeve,wrist,57,Skin);
            }
            V cuff = rolled ? sleeve : wrist;
            Bar(cuff-axis*32,cuff+axis*7,125,Ink);
            Bar(cuff-axis*27,cuff,107,who == 2 ? Coat[2] : Trim[who]);
            if (!rolled)
                for(int i=-1;i<=1;i++)
                {
                    var ridge = cuff + V.Perpendicular(axis)*(i*28);
                    Bar(ridge-axis*25,ridge,5,Ink);
                }
        }

        void Fist(V p, int side)
        {
            Oval(p,58,53,Ink);
            Oval(p,48,43,Palm);
            Oval(p+new V(3,-6),44,36,Skin);
            Pill(p+new V(-side*34,1), p+new V(-side*11,-23),34,Palm);
            Pill(p+new V(-side*34,-6),p+new V(-side*11,-29),28,Skin);
            for (int i=-1;i<=1;i++)
                Bar(p+new V(side*16,i*13),p+new V(side*38,i*13+5),4,Palm);
        }

        void Fingers(V p, int side)
        {
            Oval(p,61,42,Ink);
            Oval(p,52,34,Skin);
            for (int i=-1;i<=1;i++)
            {
                V a = p + new V(i*25,6);
                V b = a + new V(-side*12,24-Abs(i)*6);
                Pill(a,b,26,Palm);
                Pill(a,b-new V(0,5),21,Skin);
            }
        }

        void Stand(V a, V b)
        {
            Bar(a,b,36,Ink);
            Bar(a,b,19,Steel);
            Bar(a+new V(5,0),b+new V(5,0),7,0x60687A);
        }

        void Vocal()
        {
            var mic = body + new V(313 + 26*phrase.Reach, (who==1 ? 440 : 391) - 37*phrase.Reach);
            var grip = mic+new V(-106,149);
            var palm = right+new V(143+143*phrase.Reach,195-315*phrase.Reach*Min(1.12f,phrase.Gain)+Sin(beat)*28*phrase.Gain);
            Arm(true,right+new V(144+39*phrase.Reach,220-120*phrase.Reach),palm);
            Fingers(palm,1);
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
            var l = new V((synth ? 192 : 306) + Sin(beat*.5f)*84, 899-56*(1-chord)*phrase.Gain);
            var r = new V(687+Sin(beat*.75f)*96, 899-56*(1-answer)*phrase.Gain);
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
                if (i < count-1 && i%7 != 2 && i%7 != 6) Box(x+43,868,22,52,Ink);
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
            V l = V.Lerp(typing,body+Cheek[who],gesture) - new V(244*gesture*(1-gesture),0);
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
            V high = Lips[who]+new V(who==1 || who==3 ? -17 : 4,81);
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

        void Planner()
        {
            V pad=body+new V(512+9*Sin(clock),814-118*gesture);
            V grip=pad+new V(162,15);
            float line = Repeat(clock*.68f+who*.43f,1);
            float stroke = SmoothStep(0,1,line/.75f) - SmoothStep(0,1,(line-.75f)/.25f);
            V writing = pad+new V(-142+133*stroke,-72+Sin(beat*2)*25);
            V pen=V.Lerp(writing,body+new V(213,552+18*Sin(clock*3)),gesture);
            Arm(false,left+new V(-110-68*gesture,225-79*gesture),pen);
            Arm(true,right+new V(110,198),grip);
            Box(pad.x-189,pad.y-135,378,278,Ink);
            Box(pad.x-174,pad.y-120,348,248,White);
            Box(pad.x-78,pad.y-153,156,49,Base);
            for (int i=0;i<4;i++) Box(pad.x-86,pad.y-61+39*i,189-i*19,13,0x799EA0);
            for(int i=0;i<3;i++)
            {
                V tick = pad + new V(-132,-56+39*i);
                Bar(tick-new V(13,8),tick+new V(0,6),12,0x168765);
                Bar(tick+new V(0,6),tick+new V(21,-15),12,0x168765);
            }
            Bar(pen+new V(-90,-70),pen+new V(60,53),33,Ink);
            Bar(pen+new V(-90,-70),pen+new V(52,48),20,Gold);
            Fist(pen,-1);
            Fist(grip,1);
        }
    }
}
