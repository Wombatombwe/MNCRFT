using System;

namespace Glubina.Core
{
    /// <summary>What a workshop makes: whole blocks of brick, tile and metal from the age of oil and steam.</summary>
    public static class Works
    {
        static readonly (Block block, Block item, int count, Block more, int moreCount, int made)[] all =
        {
            (Block.RedBricks, Block.Clay, 2, Block.Coal, 1, 4),
            (Block.Tiles, Block.Slate, 2, Block.Clay, 1, 4),
            (Block.Mosaic, Block.Clay, 2, Block.Crystal, 1, 6),
            (Block.Patina, Block.CopperOre, 2, Block.Air, 0, 4),
            (Block.RustPlates, Block.Iron, 1, Block.Dirt, 1, 3),
            (Block.Stripes, Block.Iron, 1, Block.Coal, 1, 3),
            (Block.Grate, Block.Iron, 1, Block.Air, 0, 3),
            (Block.SteelLamp, Block.Iron, 2, Block.Coal, 1, 2),
            (Block.Gears, Block.Iron, 2, Block.CopperOre, 1, 2),
            (Block.Pipes, Block.CopperOre, 2, Block.Iron, 1, 2),
            (Block.Fan, Block.Iron, 1, Block.CopperOre, 1, 2),
            (Block.Coils, Block.CopperOre, 2, Block.Iron, 1, 2),
            (Block.Gauges, Block.Iron, 1, Block.Crystal, 1, 2),
            (Block.Boiler, Block.CopperOre, 2, Block.Iron, 2, 2),
            (Block.Engine, Block.Iron, 3, Block.CopperOre, 1, 2)
        };

        /// <summary>In the order they are shown.</summary>
        public static readonly Block[] All = Array.ConvertAll(all, work => work.block);

        /// <summary>One or two things it takes, and how many blocks come of it. More is Air when one is enough.</summary>
        public static (Block item, int count, Block more, int moreCount, int made) Price(Block work)
        {
            var (_, item, count, more, moreCount, made) = all[Array.IndexOf(All, work)];
            return (item, count, more, moreCount, made);
        }
    }

    public sealed partial class Run
    {
        public bool CanBuild(Block work)
        {
            if (State != RunState.Playing || !Blocks.IsWork(work)) return false;
            var (item, count, more, moreCount, _) = Works.Price(work);
            return Count(item) >= count && (more == Block.Air || Count(more) >= moreCount);
        }

        public bool Build(Block work)
        {
            if (!CanBuild(work)) return false;
            var (item, count, more, moreCount, made) = Works.Price(work);
            items[(int)item] -= count;
            if (more != Block.Air) items[(int)more] -= moreCount;
            items[(int)work] += made;
            return true;
        }
    }
}
