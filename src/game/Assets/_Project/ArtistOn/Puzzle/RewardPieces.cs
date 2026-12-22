using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static string PieceEffect(PuzzleBlock b)=>Effects[StandardTrait(b)];
        internal static void RewardPiece(RectTransform parent,PuzzleBlock block,float x,float y,float side)
        {
            Color color=StandardTrait(block) switch {0=>Theme.AmberTop,1=>Theme.Hex(0x7BE2C3),2=>Theme.Rnb,_=>Theme.Ballad};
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
