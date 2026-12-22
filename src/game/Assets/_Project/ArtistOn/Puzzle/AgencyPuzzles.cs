namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        public PuzzleState puzzle = new PuzzleState();
        partial void Supply(int seconds,RewardLedger overflow,long at) => Puzzles.Advance(this,seconds,overflow,at);
        partial void Effect(Artist a,int key,ref double value) =>
            value = key==5 ? Puzzles.Base(this,a) : Puzzles.Bonus(this,a,key);
        partial void FirstBlocks() => Puzzles.Starter(this);
    }
}
