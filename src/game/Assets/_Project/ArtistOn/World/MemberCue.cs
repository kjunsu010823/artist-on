using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 두 사람의 동작은 같은 시각에서 얻으며 동료 참조를 저장하지 않는다. 방 이동, 휴식, 재배정 시 해당 프레임에서 다시 짝을 맞춘다.
    internal readonly struct MemberCue
    {
        internal readonly WorldPerformer Lead, Partner;
        internal readonly float Prompt, Reply, Travel, Chorus;
        internal readonly int Bond;

        MemberCue(WorldPerformer lead, WorldPerformer partner, float phase, int bond)
        {
            Lead = lead;
            Partner = partner;
            Bond = bond;
            Chorus = bond<1 ? 0 : SmoothStep(0,1,phase/1.1f)*SmoothStep(0,1,(4.1f-phase)/1.25f);
            Prompt = Envelope(phase);
            Reply = Envelope(phase-1.82f);
            Travel = SmoothStep(0,1,InverseLerp(.4f,2.5f,phase));
        }

        static float Envelope(float t) => SmoothStep(0,1,t/.87f) * SmoothStep(0,1,(2.28f-t)/1.14f);

        internal static MemberCue At(WorldPerformer[] group, int room, float beat, float now, bool playing, Agency agency=null)
        {
            if (room<0 || (!playing && (room==2 || room==3))) return default;
            float clock = room==2 || room==3 ? beat+2 : now*.91f;
            float phase = Repeat(clock,16);
            if (phase>=4.1f) return default;
            int members=0, first=-1, vocal=-1;
            for (int i=0;i<group.Length;i++)
            {
                var person = group[i];
                if (!person.OnStage || person.Room!=room) continue;
                if (first<0) first=i;
                if (person.Part==0) vocal=i;
                members++;
            }
            if (members<2) return default;
            int lead = vocal>=0 ? vocal : first;
            int order = FloorToInt(Max(0,clock)/16);
            int skip = order%(members-1);
            // 인접 좌석부터 시작해 네 마디마다 응답하는 멤버를 바꾼다.
            int direction = lead==group.Length-1 ? -1 : 1;
            for (int i=1;i<group.Length;i++)
            {
                var candidate=group[(lead+i*direction+group.Length)%group.Length];
                if (!candidate.OnStage || candidate.Room!=room || skip-- > 0) continue;
                int bond=agency?.Friendship(group[lead].ArtistId,candidate.ArtistId) ?? 0;
                return new MemberCue(group[lead],candidate,phase,bond);
            }
            return default;
        }

        internal void React(WorldPerformer person, ref float sway, ref float lift, ref float roll, ref float smile)
        {
            if (person!=Lead && person!=Partner) return;
            bool start = person==Lead;
            float amount = start ? Prompt : Reply;
            float listen = start ? Reply : Prompt;
            float side = Sign((start?Partner:Lead).SeatPosition.x-person.SeatPosition.x);
            float lean = amount+.38f*listen;
            sway += side*lean*48;
            roll -= side*lean*(person.Part==0 ? .071f : .114f);
            lift += (start ? 31 : -42)*amount - 9*listen;
            smile = Max(smile, .92f*lean);
            if (Bond==0) return;
            // 서로 익숙해지면 박자에 맞춰 응답하고 친밀할 때는 둘이 동시에 가까워져 어깨를 올렸다 내린다.
            float echo = start ? Reply : Prompt;
            float together = Bond==2 ? Chorus : echo*.58f;
            sway += side*64*together;
            roll -= side*.116f*together;
            lift += together*(Bond==2 ? 53*Cos(Travel*PI*2) : 48);
            smile = Max(smile,Chorus);
        }
    }
}
