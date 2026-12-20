using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Track 0 is always available. Tracks 1..3 are ballads and 4..6 are R&B.
    [Serializable]
    public class MusicState
    {
        public long[] unlocked = new long[6], recent = new long[6];
        public long endingAt;
        public int current, releases, genre, repeat;
        public bool paused, shuffle;
        public float volume = .8f;
        public int[] lineup = { -1,-1,-1,-1, -1,-1,-1,-1 };
        public int[] arrangedFor = { -1, -1 };
        // Remember the room roster per genre so reopening the same session keeps manual edits.
        public int[] studioRoster = new int[2];

        public int Count
        {
            get
            {
                int n = 0;
                if (unlocked != null) foreach (long at in unlocked) if (at > 0) n++;
                return n;
            }
        }

        public bool Available(int track) => track == 0 ||
            (track > 0 && track <= 6 && unlocked != null && unlocked.Length >= track && unlocked[track-1] > 0);

        public void Validate()
        {
            if (unlocked == null || unlocked.Length != 6) Array.Resize(ref unlocked, 6);
            if (recent == null || recent.Length != 6) Array.Resize(ref recent, 6);
            if (lineup == null || lineup.Length != 8)
            {
                lineup = new[] { -1,-1,-1,-1, -1,-1,-1,-1 };
                arrangedFor = new[] { -1,-1 };
            }
            if (arrangedFor == null || arrangedFor.Length != 2) arrangedFor = new[] { -1, -1 };
            if (studioRoster == null || studioRoster.Length != 2) studioRoster = new int[2];
            if (!Available(current)) current = 0;
            genre = Mathf.Clamp(genre, 0, 1);
            repeat = Mathf.Clamp(repeat, 0, 2);
            volume = Mathf.Clamp01(volume);
        }

        internal int Target(int style)
        {
            for (int i = style*3 + 1; i <= style*3+3; i++)
                if (!Available(i)) return i;
            return style*3+3;
        }

        internal int Penalty(int style, long now, out int wait)
        {
            wait = 0;
            int n = 0;
            for (int i = style*3; i < style*3+3; i++)
            {
                long at = recent[i];
                if (at <= 0 || at <= now-1200) continue;
                int left = (int)Math.Min(1200L, at+1200-now);
                if (wait == 0 || wait > left) wait = left;
                n++;
            }
            return 10*n;
        }

        // Kept separate from cash payouts, which scale with the contract price.
        internal static int Index(int score, int rank, int producer, int penalty) =>
            score * 10 * (100 + Mathf.Clamp(rank,0,3)*5 + Agency.ProducerPercent(Mathf.Clamp(producer,0,3))) * (100-penalty) / 10000;

        internal static readonly int[] RequiredScore = { 66,78,90 };
        internal static readonly int[] RequiredIndex = { 650,900,1050 };
        internal static bool Qualifies(int target, int parts, int score, int index) =>
            parts == 4 && score >= RequiredScore[(target-1)%3] && index >= RequiredIndex[(target-1)%3];

        // All releases affect the genre cooldown. Only a complete band can unlock a track.
        internal bool Commit(int style, int parts, int score, int index, long now)
        {
            if(parts<1 || parts>4)return false;
            int n = style*3, id = Target(style);
            recent[n+2] = recent[n+1];
            recent[n+1] = recent[n];
            recent[n] = now;
            releases++;
            if (Available(id) || !Qualifies(id,parts,score,index)) return false;
            unlocked[id-1] = now;
            if (Count == 6 && endingAt == 0) endingAt = now;
            return true;
        }
    }
}
