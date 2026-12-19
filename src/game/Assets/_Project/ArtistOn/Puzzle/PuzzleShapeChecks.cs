#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        public static void ShapeChecks()
        {
            void Check(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException("Puzzle shapes: " + message);
            }

            Check(ShapeGroups.Select(g => g.Length).SequenceEqual(new[] { 1, 2, 7, 18 }), "size groups");
            Check(ShapesOf.Length == 28 && ShapeGroups.SelectMany(g => g).OrderBy(i => i)
                .SequenceEqual(Enumerable.Range(0, 28)), "every ID in exactly one group");
            var known = new HashSet<string>();
            for (int size = 2; size <= 5; size++)
            foreach (int id in ShapeGroups[size - 2])
            {
                var rotations = ShapesOf[id];
                Check(rotations.Length == 4 && rotations.All(r => r.Length == size), "rotations " + id);
                var shape=new PuzzleBlock{shape=id};
                var baseCells=rotations[0].Select(d=>FrameStart(shape,0)+d).ToArray();
                int width=baseCells.Max(i=>i%Step)-baseCells.Min(i=>i%Step)+1;
                int height=baseCells.Max(i=>i/Step)-baseCells.Min(i=>i/Step)+1;
                int axis=width%2==0 && height%2==0?5:4;
                for(int t=0;t<4;t++)
                {
                    int next=Rotate(t);
                    var nextCells=rotations[next].Select(d=>FrameStart(shape,next)+d).ToHashSet();
                    foreach(int offset in rotations[t])
                    {
                        int at=FrameStart(shape,t)+offset;
                        int x=at%Step,y=at/Step;
                        Check(x>=0 && x<5 && y>=0 && y<5,"outside frame "+id);
                        Check(nextCells.Contains(axis-y+Step*x),"unstable pivot "+id+"/"+t);
                    }
                    if(id==4)Check(nextCells.SetEquals(baseCells),"square wandered");
                }
                // An I or O shape can repeat its own footprint, but never a different ID's.
                foreach (string key in rotations.Select(r => string.Join(",", r)).Distinct())
                    Check(known.Add(key), "duplicate footprint " + id);
            }
            var agency = new Agency { seed = 20261219 };
            var drawn = new HashSet<int>();
            for (int i = 0; i < 4096; i++) drawn.Add(DrawShape(agency));
            Check(drawn.Count == 28, "unreachable shapes");

            for (int id = 0; id < OriginalShapes; id++)
            for (int turn = 0; turn < 8; turn++)
            {
                var block = new PuzzleBlock {
                    uid = 47, owner = 2, board = 1, locked = true, anchor = Origin + 5 * Step + 5,
                    shape = id, turn = turn
                };
                var save = new PuzzleState();
                save.blocks.Add(block);
                int[] expected = LegacyCells(id, turn);
                MigrateShapes(save);
                Check(block.turn >= 0 && block.turn < 4 && (turn >= 4 || block.shape == id), "rotation conversion");
                Check(block.uid == 47 && block.owner == 2 && block.board == 1 && block.locked &&
                    block.anchor == Origin + 5 * Step + 5, "placement identity");
                Check(expected.SequenceEqual(Shape(block, block.turn)), $"legacy cells {id}/{turn}");
                var converted = (block.shape, block.turn);
                MigrateShapes(save);
                Check(converted == (block.shape, block.turn), "repeat conversion");
            }
        }

        // Recover the old reflected footprint from an ordinary rotation. If the
        // piece was rotated 90° or 270°, the old reflection is now vertical.
        static int[] LegacyCells(int id, int turn)
        {
            var cells = (int[])ShapesOf[id][turn & 3].Clone();
            if (turn < 4) return cells;
            for (int i = 0; i < cells.Length; i++)
            {
                int y = (cells[i] + Step / 2) / Step;
                int x = cells[i] - y * Step;
                cells[i] = (turn & 1) == 0 ? y * Step - x : x - y * Step;
            }
            Array.Sort(cells);
            int origin = cells[0];
            for (int i = 0; i < cells.Length; i++) cells[i] -= origin;
            return cells;
        }
    }
}
#endif
