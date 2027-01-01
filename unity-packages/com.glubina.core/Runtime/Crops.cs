using System;

namespace Glubina.Core
{
    /// <summary>What can be sown in a field. The number goes into saves and pictures: new kinds come at the end.</summary>
    public enum CropKind : byte { None, Carrot, Wheat, Tomato, Glowcap, MoonGrass }

    /// <summary>Each stage has a shape of its own. With the last one the harvest is ready.</summary>
    public enum CropStage : byte { Planted, Growing, Mature }

    public enum CropClass : byte { Root, Grain, Vegetable, Bean, Fibre, Ether }

    /// <summary>Roots are planted themselves and give four; all others give three and one or two seeds.</summary>
    public enum Harvest : byte { Root, Seeds }

    /// <summary>What a harvest will be good for when there are kitchens, looms and stills. Nothing asks for it yet.</summary>
    [Flags]
    public enum CropUse : byte { None = 0, Cooking = 1, Flour = 2, Cloth = 4, Dye = 8, Oil = 16, Alchemy = 32 }

    [Flags]
    public enum Seasons : byte { None = 0, Spring = 1, Summer = 2, Autumn = 4, Winter = 8, All = 15 }

    /// <summary>What a kind of crop is for the rules. A new kind is a row in <see cref="Crops"/> and its pictures, nothing else.</summary>
    public readonly struct CropInfo
    {
        public readonly CropClass Class;
        public readonly Harvest Harvest;
        public readonly Seasons Seasons;
        public readonly CropUse Use;
        /// <summary>Stays after the harvest and bears again.</summary>
        public readonly bool Regrows;
        /// <summary>Lives in the dark under the ground, where there are no seasons.</summary>
        public readonly bool Below;
        /// <summary>Takes mycelium as well as a field. Mycelium is always wet.</summary>
        public readonly bool OnMycelium;
        /// <summary>How much food one of its harvest gives, raw. Nothing for what cannot be eaten.</summary>
        public readonly float Food;

        public CropInfo(CropClass kind, Harvest harvest, Seasons seasons, CropUse use, float food, bool regrows = false, bool below = false, bool onMycelium = false)
        {
            Class = kind;
            Harvest = harvest;
            Seasons = seasons;
            Use = use;
            Food = food;
            Regrows = regrows;
            Below = below;
            OnMycelium = onMycelium;
        }
    }

    /// <summary>
    /// Crops: their kinds, their cells and what lies in the bag of them. In the world each is a cell <see cref="Block.Crop"/> over a
    /// field whose second byte holds the kind and the stage. How they grow: <see cref="Fields"/>.
    /// </summary>
    public static class Crops
    {
        public const int Roots = 4, Yield = 3, MostSeeds = 2;

        static readonly CropInfo[] Infos =
        {
            default,
            new CropInfo(CropClass.Root, Harvest.Root, Seasons.Spring | Seasons.Summer | Seasons.Autumn, CropUse.Cooking, 12f),                    // Carrot
            new CropInfo(CropClass.Grain, Harvest.Seeds, Seasons.Spring | Seasons.Summer, CropUse.Cooking | CropUse.Flour, 6f),                    // Wheat
            new CropInfo(CropClass.Vegetable, Harvest.Seeds, Seasons.Summer, CropUse.Cooking, 14f, regrows: true),                                 // Tomato
            new CropInfo(CropClass.Ether, Harvest.Seeds, Seasons.All, CropUse.Cooking | CropUse.Alchemy, 8f, below: true, onMycelium: true),       // Glowcap
            new CropInfo(CropClass.Ether, Harvest.Seeds, Seasons.All, CropUse.Alchemy, 0f, below: true)                                            // MoonGrass
        };

        /// <summary>How many kinds there are, None among them.</summary>
        public static int Count => Infos.Length;
        public static CropInfo Info(CropKind kind) => Infos[(int)kind < Infos.Length ? (int)kind : 0];

        // ---- In the second byte of a cell: the kind in six bits, the stage above them

        const int Most = 64;
        public static ushort Look(CropKind kind, CropStage stage) => (ushort)((int)kind | (int)stage * Most);
        public static CropKind KindOf(ushort look) => (CropKind)(look % Most);
        public static CropStage StageOf(ushort look) => (CropStage)Math.Min((int)CropStage.Mature, look / Most & 3);

        public static CropKind KindAt(World world, Cell c) => world.Get(c) == Block.Crop ? KindOf(world.Look(c)) : CropKind.None;
        public static CropStage StageAt(World world, Cell c) => StageOf(world.Look(c));
        public static bool IsRipe(World world, Cell c) => world.Get(c) == Block.Crop && StageAt(world, c) == CropStage.Mature;

        // ---- In the bag

        /// <summary>What is harvested.</summary>
        public static Block Fruit(CropKind kind) => kind == CropKind.None ? Block.Air : (Block)(Blocks.FirstCrop + (int)kind);
        /// <summary>What is sown: the seeds, or a root itself.</summary>
        public static Block Seed(CropKind kind) => kind == CropKind.None ? Block.Air : Info(kind).Harvest == Harvest.Root ? Fruit(kind) : (Block)(Blocks.FirstCrop + Most + (int)kind);

        /// <summary>What a thing of the bag is the harvest of.</summary>
        public static CropKind FruitOf(Block item) => Within((int)item - Blocks.FirstCrop);
        /// <summary>What grows out of a thing of the bag.</summary>
        public static CropKind Sown(Block item)
        {
            CropKind root = FruitOf(item);
            return root != CropKind.None ? Info(root).Harvest == Harvest.Root ? root : CropKind.None : SeedOf(item);
        }

        static CropKind SeedOf(Block item)
        {
            CropKind kind = Within((int)item - Blocks.FirstCrop - Most);
            return kind != CropKind.None && Info(kind).Harvest == Harvest.Seeds ? kind : CropKind.None;
        }

        static CropKind Within(int number) => number > 0 && number < Infos.Length ? (CropKind)number : CropKind.None;

        /// <summary>Whether a thing of the bag is anything of the fields: a harvest, seeds, a bucket or what feeds plants.</summary>
        public static bool IsItem(Block item) => FruitOf(item) != CropKind.None || Sown(item) != CropKind.None || item >= Block.Bucket && item <= Block.EtherFeed;

        /// <summary>How many seeds lie in a harvest. The place and what has been gathered before decide, so reloading a save cannot reroll it.</summary>
        internal static int SeedsFrom(Cell c, int gathered) => 1 + new Random(c.GetHashCode() * 31 + gathered).Next(MostSeeds);

        // ---- Where

        /// <summary>Whether a kind takes root in a block.</summary>
        public static bool Suits(CropKind kind, Block ground) => ground == Block.Tilled || ground == Block.Mycelium && Info(kind).OnMycelium;

        /// <summary>Whether a field has been watered.</summary>
        public static bool IsWet(World world, Cell soil)
        {
            Block ground = world.Get(soil);
            return ground == Block.Mycelium || ground == Block.Tilled && (world.Look(soil) & 1) != 0;
        }

        /// <summary>So much daylight at most falls on what grows below the ground.</summary>
        public const int Dusk = 3;

        /// <summary>A find in the earth, or Air: roots and seeds lie under wild grass, spores in mycelium, seeds of moon grass in the moss of dark halls. The place decides it.</summary>
        internal static Block Lost(Cell c, Block ground, bool dark)
        {
            var luck = new Random(c.GetHashCode() ^ 0x5EED);
            if (ground == Block.Mycelium) return luck.Next(6) == 0 ? Seed(CropKind.Glowcap) : Block.Air;
            if (ground == Block.Moss && dark) return luck.Next(6) == 0 ? Seed(CropKind.MoonGrass) : Block.Air;
            if (ground != Block.Grass || luck.Next(6) != 0) return Block.Air;
            return Seed((CropKind)(1 + luck.Next(3)));
        }
    }
}
