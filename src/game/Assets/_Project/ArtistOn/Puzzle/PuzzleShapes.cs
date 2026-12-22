using System;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        // Border padding makes the four adjacency checks branch free. Offsets are relative
        // to the first occupied square on the top row for every rotation.
        const int Step = 24, Origin = Step + 1, Size = Step * 18;
#if UNITY_EDITOR
        internal const int OriginForReview=Origin;
#endif

        internal sealed class Map
        {
            internal string name;
            internal int w, h;
            internal int[] cells, zone = new int[Size], weight = new int[Size], max = new int[4];
            internal int Multiplier(int slot,int trait) => weight[slot]*(zone[slot]==trait?2:1);
            internal bool LuckBonus(int slot,int trait) => trait==4 && weight[slot]==2;
            internal Map(string name, string pattern)
            {
                this.name = name;
                var rows = pattern.Split('/');
                w = rows[0].Length; h = rows.Length;
                var valid = new List<int>();
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var ch = rows[y][x];
                    if (ch == '.') continue;
                    int i = Origin + y * Step + x;
                    zone[i] = (ch - '1') % 4;
                    weight[i] = ch > '4' ? 2 : 1;
                    max[zone[i]] += 2 * weight[i];
                    valid.Add(i);
                }
                cells = valid.ToArray();
            }
        }

        // 1..4 are ordinary cells, 5..8 the corresponding starred cells.
        // v0.4 templates, with v0.12's one-cell correction on the level meter.
        static readonly Map[] Maps = {
            new Map("연습실", "22211/26151/22144/37384/33344"),
            new Map("음표", "...22../...2111/...6251/...22.1/.3344../37384../.344..."),
            new Map("볼륨", "......1/.....51/.222111/2262334/.337348/.....44/......4"),
            new Map("레벨 미터", "...22../...62../...22.1/33.4415/73.84.1/3344411"),
            new Map("재생 버튼", "2......./222...../26111.../2215111./22114444/3334484./37344.../333...../3......."),
            new Map("겹음표", "......1111/..22222151/..26....11/..22....41/..23....44/..33..448./3373..4444/.333......"),
            new Map("헤드폰", "...2211.../..222111../.26....51./.2......1./22......11/33......44/373....484/333....444/.33....44."),
            new Map("마이크", "....21..../...2211.../...2651.../...2211.../.3.2211.4./.3..21..4./.33....44./..733484../....34..../...3344..."),
            new Map("팬 하트", ".222..111./2222..1111/2262211511/2222111144/3333334444/.33734484./..333444../...3344.../....34...."),
            new Map("카세트", "222222115111/26..2111..11/22..2211..11/222333144444/3333....4844/337......444/.3333334444."),
            new Map("일렉 기타", ".........111/.........111/........111./.......215../...22.221.../..2262211.../.2222..11.../.223..4444../333344444.../3373448...../333344....../.33344......"),
            new Map("그랜드 피아노", "..222......./.222211...../.262211111../.2221115111./.22......11./.33......44./333333444444/337333444844/.3........4./.3........4."),
            new Map("LP 레코드", "....2211..../..22621511../.2222211111./.2222211111./22222..11111/2222....1111/3333....4444/33333..44444/.3733344484./.3333344444./..33334444../....3344...."),
            new Map("왕관", "......21....../.2...2211...1./.22..2211..11./.222222111111./.226222111511./.22222..11111./.3333....4444./.33333..44444./..3733344484../..3333344444../.333333444444."),
            new Map("트로피", "...22221111.../22222221111111/22.62221151.11/.2.22211111.1./.22.221144.44./..3333334444../....333344..../.....3348...../.....3744...../.....3344...../.....3344...../....333444..../...33334444..."),
            new Map("스타", "......21....../......21....../.....2211...../.....2211...../....222115..../22226211111111/22222211111111/.222233344444./...33333444.../...33334444.../..3373..4484../.3333....4444./.333......444./.33........44."),
        };
        static Map Layout(int id, int rank) => Maps[4 * rank + (id & 3)];
        // Shape IDs are persisted. Preserve 0..19 and append only the eight
        // reflections that cannot be obtained by rotating one of those pieces.
        const int OriginalShapes = 20;
        static readonly int[] ReflectedSources = { 3, 7, 8, 10, 11, 12, 18, 19 };
        static readonly int[][] ShapeGroups = {
            new[] { 0 },
            new[] { 1, 2 },
            new[] { 3, 20, 4, 5, 6, 7, 21 },
            new[] { 8, 22, 9, 10, 23, 11, 24, 12, 25, 13, 14, 15, 16, 17, 18, 26, 19, 27 }
        };

        static int DrawShape(Agency a)
        {
            // Keep equal odds for each cell count, then choose a shape within it.
            var group = ShapeGroups[a.Roll(ShapeGroups.Length)];
            return group[a.Roll(group.Length)];
        }

        // The 5x5 frame is never cropped during rotation. A saved anchor still
        // points to the first occupied cell, so old saves require no new version.
        const int FrameSide=5;
        static readonly int[,] FrameStarts=new int[OriginalShapes+ReflectedSources.Length,4];
        static int FrameStart(PuzzleBlock block,int orientation) => FrameStarts[block.shape,orientation&3];

        static int[][][] Variants() {
            string[] templates = {
                "##", "##/#.", "###", "###/#..", "##/##", "###/.#.", "####", "##./.##",
                ".##/##./.#.", "#####", "#./#./#./##", "##/##/#.", "##../.###", "###/.#./.#.",
                "#.#/###", "#../#../###", "#../##./.##", ".#./###/.#.", "####/.#..", "##./.#./.##"
            };
            var result = new int[OriginalShapes + ReflectedSources.Length][][];
            for (int i = 0; i < result.Length; i++) {
                bool reflected = i >= OriginalShapes;
                int source = reflected ? ReflectedSources[i - OriginalShapes] : i;
                result[i] = new int[4][];
                var rows = templates[source].Split('/');
                int width=rows[0].Length,height=rows.Length;
                var cells=new bool[FrameSide,FrameSide];
                int left=(FrameSide-width+1)/2, top=(FrameSide-height+1)/2;
                for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                    cells[top+y,left+x]=rows[y][reflected?width-1-x:x]=='#';

                // An even-by-even block pivots between cells. This keeps the
                // square stationary and the 4-by-2 pieces on their own centre.
                int axis=FrameSide-1+(((width|height)&1)==0?1:0);
                for(int t=0;t<4;t++)
                {
                    var next=new bool[FrameSide,FrameSide];
                    var offsets=new List<int>(5);
                    for(int y=0;y<FrameSide;y++)
                    for(int x=0;x<FrameSide;x++)
                    {
                        if(!cells[y,x])continue;
                        int cell=x+Step*y;
                        if(offsets.Count==0)FrameStarts[i,t]=cell;
                        offsets.Add(cell-FrameStarts[i,t]);
                        next[x,axis-y]=true;
                    }
                    result[i][t]=offsets.ToArray();
                    cells=next;
                }
            }
            return result;
        }
        static readonly int[][][] ShapesOf = Variants();
        static int[] Shape(PuzzleBlock p, int turn) => ShapesOf[p.shape][turn & 3];
        static int Count(PuzzleBlock p) => Shape(p,0).Length;
        static int Rotate(int t) => (t + 1) & 3;

        // Before separate shape IDs, turns 4..7 meant reflect, then rotate.
        // Non-chiral pieces 1, 15 and 16 need a quarter turn to retain the
        // exact set of cells at the same anchor. All others have zero offset.
        static void MigrateShapes(PuzzleState s)
        {
            foreach (var block in s.blocks)
            {
                if (block.turn < 4 || block.turn > 7) continue;
                int pair = Array.IndexOf(ReflectedSources, block.shape);
                int shift = block.shape switch { 1 => 1, 15 or 16 => 3, _ => 0 };
                if (pair >= 0) block.shape = OriginalShapes + pair;
                block.turn = (block.turn + shift) & 3;
            }
        }
    }
}
