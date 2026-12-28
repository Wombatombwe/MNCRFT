using System.Collections.Generic;
using System.Linq;

namespace Glubina.Core.Tests
{
    /// <summary>Looks at all of a small world at once.</summary>
    static class Whole
    {
        public static List<Block> Blocks(this World world) => Enumerable.Range(0, world.CellCount).Select(i => world.Get(world.CellAt(i))).ToList();
        public static List<int> Damp(this World world) => Enumerable.Range(0, world.CellCount).Select(i => world.DampAt(world.CellAt(i))).ToList();

        public static void Dry(this World world)
        {
            foreach (Column column in world.Columns) System.Array.Clear(column.Damp, 0, column.Damp.Length);
        }
    }
}
