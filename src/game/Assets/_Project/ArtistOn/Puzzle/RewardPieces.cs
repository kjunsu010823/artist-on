using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static string PieceEffect(PuzzleBlock b)=>Effects[b.trait];
        internal static void RewardPiece(RectTransform parent,PuzzleBlock block,float x,float y,float side)
        {
            Color color=block.trait switch {0=>Theme.AmberTop,1=>Theme.Hex(0x7BE2C3),2=>Theme.Rnb,3=>Theme.Ballad,_=>Theme.Coral};
            float unit=side/FrameSide;
            int start=FrameStart(block,0);
            foreach(int offset in Shape(block,0))
            {
                int k=start+offset;
                Ui.Place(Ui.Shape(parent,"Piece",Shapes.Fill(2),color).rectTransform,
                    x+k%Step*unit,y+k/Step*unit,unit-1,unit-1);
            }
        }
    }
}
