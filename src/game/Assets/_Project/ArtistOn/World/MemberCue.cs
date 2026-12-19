using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 双人动作来自同一个时间点，不储存队友引用。换房、休息或重排后当帧重新配对。
    internal readonly struct MemberCue
    {
        internal readonly WorldPerformer Lead, Partner;
        internal readonly float Prompt, Reply, Travel;

        MemberCue(WorldPerformer lead, WorldPerformer partner, float phase)
        {
            Lead = lead;
            Partner = partner;
            Prompt = Envelope(phase);
            Reply = Envelope(phase-1.82f);
            Travel = SmoothStep(0,1,InverseLerp(.4f,2.5f,phase));
        }

        static float Envelope(float t) => SmoothStep(0,1,t/.87f) * SmoothStep(0,1,(2.28f-t)/1.14f);

        internal static MemberCue At(WorldPerformer[] group, int room, float beat, float now, bool playing)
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
            // 从相邻座位开始，每四小节换一个回应者。
            int direction = lead==group.Length-1 ? -1 : 1;
            for (int i=1;i<group.Length;i++)
            {
                var candidate=group[(lead+i*direction+group.Length)%group.Length];
                if (!candidate.OnStage || candidate.Room!=room || skip-- > 0) continue;
                return new MemberCue(group[lead],candidate,phase);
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
        }
    }
}
