using System;
using System.Collections.Generic;
using System.Linq;

namespace MusicTycoon.ArtistOn
{
    [Serializable]
    public sealed class PuzzleMail
    {
        public PuzzleBlock block;
        public long receivedAt;
        public bool claimed;
    }

    public sealed partial class Agency
    {
        public List<PuzzleMail> puzzleMail = new();
        public int deletedLetters;
        public int PendingPuzzleMail => puzzleMail?.Count(m=>!m.claimed)??0;

        internal void RestorePuzzleMail()
        {
            puzzleMail??=new List<PuzzleMail>();
            Puzzles.Init(this);
            foreach(var mail in puzzleMail)
                puzzle.nextId=Math.Max(puzzle.nextId,mail.block.uid+1);
        }

        internal void MailPuzzle(PuzzleBlock block,long receivedAt)
        {
            Puzzles.NormalizeBlockTrait(block);
            puzzleMail.Add(new PuzzleMail{block=block,receivedAt=receivedAt});
        }

        public int ClaimPuzzleMail(int uid=0)
        {
            var (count,capacity)=Puzzles.Storage(this);
            int available=Math.Max(0,capacity-count), claimed=0;
            foreach(var mail in puzzleMail)
            {
                if(available==0)break;
                if(mail.claimed || (uid!=0 && mail.block.uid!=uid))continue;
                // Preserve the original piece identity and geometry; the mail keeps
                // an independent receipt so inventory edits cannot change its display.
                var block=mail.block;
                Puzzles.NormalizeBlockTrait(block);
                puzzle.blocks.Add(new PuzzleBlock{uid=block.uid,grade=block.grade,session=block.session,
                    shape=block.shape,trait=block.trait});
                mail.claimed=true;
                available--;
                claimed++;
                if(uid!=0)break;
            }
            if(claimed>0)puzzle.revision++;
            return claimed;
        }

        public int DeleteReadMail(int letterMask)
        {
            int read=openedLetters&letterMask&~deletedLetters, count=0;
            for(int bits=read;bits>0;bits>>=1)count+=bits&1;
            deletedLetters|=read;
            return count+puzzleMail.RemoveAll(m=>m.claimed);
        }
    }
}
