using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>What shapes are made of. Values are saved in worlds: append only, and never more than 63.</summary>
    public enum Stuff : byte
    {
        None,
        Oak, Birch, Spruce, Cherry, Charwood, Stalk,
        Stone, Bricks, MossBricks, DarkBricks, SandBricks, Slate, Basalt, Clay, Plaster,
        Thatch,
        Crystal, Amethyst, Ice, Glass,
        Iron, Copper, Gold,
        Red, Blue, Green, White,
        Hedge,
        Maple, Acacia, Palm, Redwood, Bamboo,
        Granite, Marble, RedSandstone, Obsidian, Jade,
        Silver, Ruby, Emerald
    }

    public enum StuffKind : byte { None, Wood, Stone, Straw, Crystal, Glass, Metal, Cloth, Hedge }

    public readonly struct StuffInfo
    {
        public readonly StuffKind Kind;
        /// <summary>Tiles of the atlas for the sides and for top and bottom.</summary>
        public readonly int Side, Top;
        /// <summary>The plain block that is all of this stuff, or Air when that is a <see cref="Block.Cube"/>.</summary>
        public readonly Block Whole;
        /// <summary>What it is made from, and how many whole blocks come of one.</summary>
        public readonly Block Raw;
        public readonly int Worth;
        /// <summary>How much longer than wood it holds.</summary>
        public readonly float Hard;

        public StuffInfo(StuffKind kind, int side, Block whole, Block raw, int worth, float hard, int top = 0)
        {
            Kind = kind;
            Side = side;
            Top = top == 0 ? side : top;
            Whole = whole;
            Raw = raw;
            Worth = worth;
            Hard = hard;
        }
    }

    public static class Stuffs
    {
        /// <summary>Kinds of stuff there is room for.</summary>
        public const int Most = 64;
        /// <summary>So many of them lie side by side in the numbers of the bag. The rest came later and has numbers of its own.</summary>
        internal const int Row = 32;
        public const int Count = 42;

        // Tiles of the atlas that are no blocks.
        internal const int BirchPlanks = 94, SprucePlanks = 95, CherryPlanks = 96, CharPlanks = 97, StalkPlanks = 98,
            IronPlates = 99, CopperPlates = 100, GoldPlates = 101, CrystalBricks = 102, AmethystBricks = 103,
            BlueCloth = 104, GreenCloth = 105, WhiteCloth = 106, HewnStone = 107, GlassPane = 108,
            // Of the nature set, in the order of the stuffs, then its leaves and a living cane.
            FirstNature = 109, RedLeaf = 122, AcaciaLeaf = 123, PalmLeaf = 124, Cane = 125;

        static readonly StuffInfo[] Infos =
        {
            default,
            new StuffInfo(StuffKind.Wood, (int)Block.Planks, Block.Planks, Block.Timber, 4, 1f),
            new StuffInfo(StuffKind.Wood, BirchPlanks, Block.Air, Block.Birch, 4, 1f),
            new StuffInfo(StuffKind.Wood, SprucePlanks, Block.Air, Block.Spruce, 4, 1f),
            new StuffInfo(StuffKind.Wood, CherryPlanks, Block.Air, Block.Cherry, 4, 1f),
            new StuffInfo(StuffKind.Wood, CharPlanks, Block.Air, Block.Charwood, 4, 1f),
            new StuffInfo(StuffKind.Wood, StalkPlanks, Block.Air, Block.Stalk, 4, 0.9f),
            new StuffInfo(StuffKind.Stone, HewnStone, Block.Air, Block.Stone, 1, 1.5f),
            new StuffInfo(StuffKind.Stone, (int)Block.Bricks, Block.Bricks, Block.Stone, 1, 1.6f),
            new StuffInfo(StuffKind.Stone, (int)Block.MossBricks, Block.MossBricks, Block.MossStone, 1, 1.6f),
            new StuffInfo(StuffKind.Stone, (int)Block.DarkBricks, Block.DarkBricks, Block.Basalt, 2, 2.1f),
            new StuffInfo(StuffKind.Stone, (int)Block.SandBricks, Block.SandBricks, Block.Sandstone, 1, 1.5f),
            new StuffInfo(StuffKind.Stone, (int)Block.Shingles, Block.Shingles, Block.Slate, 2, 1.4f),
            new StuffInfo(StuffKind.Stone, (int)Block.Basalt, Block.Basalt, Block.Basalt, 1, 2.2f),
            new StuffInfo(StuffKind.Stone, (int)Block.Clay, Block.Clay, Block.Clay, 1, 1.2f, 77),
            new StuffInfo(StuffKind.Stone, (int)Block.Plaster, Block.Plaster, Block.PaleClay, 2, 1.1f),
            new StuffInfo(StuffKind.Straw, (int)Block.Thatch, Block.Thatch, Block.Bush, 4, 0.5f),
            new StuffInfo(StuffKind.Crystal, CrystalBricks, Block.Air, Block.Crystal, 2, 1.8f),
            new StuffInfo(StuffKind.Crystal, AmethystBricks, Block.Air, Block.Amethyst, 2, 1.7f),
            new StuffInfo(StuffKind.Crystal, (int)Block.Ice, Block.Ice, Block.Ice, 1, 0.9f),
            new StuffInfo(StuffKind.Glass, GlassPane, Block.Air, Block.Sand, 1, 0.6f),
            new StuffInfo(StuffKind.Metal, IronPlates, Block.Air, Block.Iron, 4, 2.6f),
            new StuffInfo(StuffKind.Metal, CopperPlates, Block.Air, Block.CopperOre, 4, 2.2f),
            new StuffInfo(StuffKind.Metal, GoldPlates, Block.Air, Block.GoldOre, 4, 2f),
            new StuffInfo(StuffKind.Cloth, (int)Block.Cloth, Block.Cloth, Block.Bush, 4, 0.4f),
            new StuffInfo(StuffKind.Cloth, BlueCloth, Block.Air, Block.Bush, 4, 0.4f),
            new StuffInfo(StuffKind.Cloth, GreenCloth, Block.Air, Block.Bush, 4, 0.4f),
            new StuffInfo(StuffKind.Cloth, WhiteCloth, Block.Air, Block.Bush, 4, 0.4f),
            new StuffInfo(StuffKind.Hedge, (int)Block.Leaves, Block.Air, Block.Bush, 4, 0.3f),
            Wild(StuffKind.Wood, 0, Block.Maple, 4, 1.1f),
            Wild(StuffKind.Wood, 1, Block.Acacia, 4, 1.1f),
            Wild(StuffKind.Wood, 2, Block.Palm, 4, 0.9f),
            Wild(StuffKind.Wood, 3, Block.Redwood, 4, 1.2f),
            Wild(StuffKind.Wood, 4, Block.Bamboo, 4, 0.8f),
            Wild(StuffKind.Stone, 5, Block.Granite, 1, 1.8f),
            Wild(StuffKind.Stone, 6, Block.Marble, 1, 1.5f),
            Wild(StuffKind.Stone, 7, Block.RedSandstone, 1, 1.5f),
            Wild(StuffKind.Stone, 8, Block.Obsidian, 2, 2.6f),
            Wild(StuffKind.Stone, 9, Block.Jade, 2, 1.7f),
            Wild(StuffKind.Metal, 10, Block.SilverOre, 4, 2.1f),
            Wild(StuffKind.Crystal, 11, Block.RubyOre, 2, 2f),
            Wild(StuffKind.Crystal, 12, Block.EmeraldOre, 2, 2f)
        };

        static StuffInfo Wild(StuffKind kind, int tile, Block raw, int worth, float hard) => new StuffInfo(kind, FirstNature + tile, Block.Air, raw, worth, hard);

        public static StuffInfo Info(Stuff stuff) => (int)stuff < Count ? Infos[(int)stuff] : default;

        const StuffKind W = StuffKind.Wood, S = StuffKind.Stone, T = StuffKind.Straw, C = StuffKind.Crystal, G = StuffKind.Glass, M = StuffKind.Metal, F = StuffKind.Cloth, H = StuffKind.Hedge;

        /// <summary>Everything that can be built: the shape, how many come of one whole block, and what it can be made of.</summary>
        static readonly (Block shape, int times, StuffKind[] of)[] Shapes =
        {
            (Block.Cube, 1, new[] { W, S, T, C, M, F, H }),
            (Block.Clear, 1, new[] { C, G }),
            (Block.Slab, 2, new[] { W, S, T, C, M, H }),
            (Block.Stairs, 1, new[] { W, S, T, C, M, H }),
            (Block.Panel, 2, new[] { W, S, T, C, M, F, H }),
            (Block.Arch, 1, new[] { W, S, C, M }),
            (Block.Pillar, 1, new[] { W, S, C, M }),
            (Block.Beam, 2, new[] { W, S, C, M }),
            (Block.Fence, 2, new[] { W, S, C, M }),
            (Block.Wall, 1, new[] { S, C, H }),
            (Block.Gate, 1, new[] { W, S, C, M }),
            (Block.Door, 0, new[] { W, S, C, M }),
            (Block.Hatch, 1, new[] { W, S, C, M }),
            (Block.Window, 2, new[] { W, S, C, M }),
            (Block.Bars, 2, new[] { W, C, M }),
            (Block.Ladder, 2, new[] { W, M }),
            (Block.Chain, 4, new[] { M }),
            (Block.Table, 0, new[] { W, S, C, M }),
            (Block.Chair, 1, new[] { W, S, C, M }),
            (Block.Bench, 1, new[] { W, S, C, M }),
            (Block.Rack, 1, new[] { W, S, C, M }),
            (Block.Bed, 0, new[] { W, S, C, M }),
            (Block.Barrel, 0, new[] { W }),
            (Block.Carpet, 8, new[] { W, S, T, C, M, F, H }),
            (Block.Lantern, 0, new[] { W, S, C, M }),
            (Block.Brazier, 0, new[] { S, C, M }),
            (Block.Planter, 1, new[] { W, S, C, M }),
            (Block.Vase, 1, new[] { S, C, M }),
            (Block.Banner, 1, new[] { F })
        };

        static readonly bool[] possible = new bool[Blocks.Kinds];
        static readonly Block[] order = new Block[Shapes.Length];

        static Stuffs()
        {
            for (int i = 0; i < Shapes.Length; i++)
            {
                order[i] = Shapes[i].shape;
                for (int s = 1; s < Count; s++)
                    if (System.Array.IndexOf(Shapes[i].of, Infos[s].Kind) >= 0) possible[(int)Blocks.Of(Shapes[i].shape, (Stuff)s)] = true;
            }
            // These are dug out as they are.
            possible[(int)Block.Basalt] = possible[(int)Block.Clay] = possible[(int)Block.Ice] = false;
        }

        /// <summary>All shapes in the order they are offered.</summary>
        public static IReadOnlyList<Block> All => order;

        /// <summary>Whether a shape can be made of a stuff.</summary>
        public static bool Fits(Block shape, Stuff stuff) => stuff != Stuff.None && possible[(int)Blocks.Of(shape, stuff)];

        /// <summary>What it takes to build a thing, and how many come of it.</summary>
        public static (Block item, int count, Block more, int made) Price(Block shape, Stuff stuff)
        {
            StuffInfo info = Info(stuff);
            int times = 0;
            foreach (var one in Shapes)
                if (one.shape == shape) times = one.times;
            // Colour comes from what grows in the light and in the dark, light from coal, and glass has to be melted.
            Block more = shape == Block.Lantern || shape == Block.Brazier || shape == Block.Window ? Block.Coal
                : stuff == Stuff.Red ? Block.Berries : stuff == Stuff.Blue ? Block.Mushroom : stuff == Stuff.Green ? Block.Timber
                : stuff == Stuff.Glass ? Block.Coal : Block.Air;
            int made = times == 0 ? shape == Block.Lantern ? 2 : 1 : times * info.Worth;
            int count = shape == Block.Door && info.Worth < 3 ? 2 : 1;
            return (info.Raw, count, more, stuff == Stuff.Glass ? made * 2 : made);
        }
    }
}
