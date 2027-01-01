namespace Glubina.Core
{
    // Values are saved in worlds and, below 128, index the texture atlas: append only. A cell of the world keeps one byte
    // of this and one more with stuff and pose, see Shapes. From 256 on there are things for the bag: a shape made of a stuff.
    public enum Block : ushort
    {
        Air = 0,
        Grass = 1,
        Dirt = 2,
        Stone = 3,
        Gravel = 4,
        Rubble = 5,
        Timber = 6,
        Coal = 7,
        Iron = 8,
        Slate = 9,
        Crystal = 10,
        Basalt = 11,
        Heart = 12,
        Bedrock = 13,
        Support = 14,
        Torch = 15,
        Hearth = 16,
        Leaves = 17,
        Chest = 18,
        Vault = 19,
        /// <summary>Holds the place of a trader, a gnome or a cursed chest; drawn as a model.</summary>
        Site = 20,
        Spikes = 21,
        Keg = 22,
        Turret = 23,
        /// <summary>A bush without berries; they come again.</summary>
        Bush = 24,
        BerryBush = 25,
        Mushroom = 26,
        /// <summary>Carried, but not a thing to place. So is <see cref="Stew"/>.</summary>
        Berries = 27,
        Stew = 28,
        Planks = 29,
        /// <summary>What the deep heals its wounds with.</summary>
        Growth = 30,
        /// <summary>Drinks up water and gas around it, and hums.</summary>
        Pump = 31,
        /// <summary>A door is two blocks high. Only the lower half is ever carried.</summary>
        Door = 32,
        DoorTop = 33,
        OpenDoor = 34,
        OpenDoorTop = 35,
        /// <summary>A lid over a hole.</summary>
        Hatch = 36,
        OpenHatch = 37,
        Lever = 38,
        LeverOn = 39,
        /// <summary>Gives a signal while someone stands on it.</summary>
        Plate = 40,
        /// <summary>The same plate, set to mind enemies only.</summary>
        FoePlate = 41,
        /// <summary>Carries signals along the ground.</summary>
        Cord = 42,
        Rail = 43,
        /// <summary>Carried and put on a rail; there it is no block but a <see cref="Core.Cart"/>.</summary>
        Cart = 44,

        // What the land of an endless world is made of. In the bag most of it turns into something plainer: see Blocks.Item.
        Sand = 45,
        Sandstone = 46,
        Clay = 47,
        PaleClay = 48,
        Snow = 49,
        Ice = 50,
        Mud = 51,
        Moss = 52,
        Birch = 53,
        Spruce = 54,
        Cherry = 55,
        GoldLeaves = 56,
        Needles = 57,
        Blossom = 58,
        Cactus = 59,
        /// <summary>The floor of the mushroom woods.</summary>
        Mycelium = 60,
        // 61 to 63 are tiles of the atlas that are no blocks.
        RedCap = 64,
        BlueCap = 65,
        Stalk = 66,
        Amethyst = 67,
        /// <summary>Deep blue ice with a light of its own.</summary>
        Frost = 68,
        /// <summary>Burns whoever stands on it.</summary>
        Magma = 69,
        Ash = 70,
        Charwood = 71,
        /// <summary>A shining fruit of the deep gardens.</summary>
        Lightfruit = 72,
        MossStone = 73,
        /// <summary>Only in the bag: what a hunt brings.</summary>
        Meat = 74,
        /// <summary>The tool and the weapon are things in the bag too. How good they are the run knows.</summary>
        Pick = 75,
        Weapon = 76,
        // 77 to 79 are tiles of the atlas that are no blocks.

        // What buildings are made of. Some of it the player can make too.
        Bricks = 80,
        MossBricks = 81,
        Shingles = 82,
        /// <summary>A block of light in a frame.</summary>
        Lamp = 83,
        /// <summary>Stone with an old sign that still glows a little.</summary>
        Carved = 84,
        Shelf = 85,
        /// <summary>Holds something useful. It is never carried itself.</summary>
        Crate = 86,
        Thatch = 87,
        DarkBricks = 88,
        SandBricks = 89,
        Plaster = 90,
        Cloth = 91,

        CopperOre = 92,
        GoldOre = 93,
        /// <summary>A part of a greenhouse; which one and how it stands is in the second byte of the cell, see <see cref="Core.Glazing"/>.</summary>
        Glazing = 127,

        // 94 to 126 are tiles of the atlas that are no blocks.

        // Shapes. What they are made of and how they stand is in the second byte of the cell.
        /// <summary>A whole block of a stuff that has no block of its own.</summary>
        Cube = 128,
        /// <summary>A whole block one sees through.</summary>
        Clear = 129,
        Slab = 130,
        /// <summary>Half a block that stands upright.</summary>
        Panel = 131,
        Stairs = 132,
        Fence = 133,
        Wall = 134,
        Gate = 135,
        OpenGate = 136,
        Window = 137,
        Bars = 138,
        Ladder = 139,
        Pillar = 140,
        Beam = 141,
        Arch = 142,
        Table = 143,
        Chair = 144,
        Bench = 145,
        Rack = 146,
        /// <summary>A bed is two cells long. Only the foot is ever carried.</summary>
        Bed = 147,
        BedHead = 148,
        Carpet = 149,
        Lantern = 150,
        Chain = 151,
        Planter = 152,
        Banner = 153,
        Vase = 154,
        Brazier = 155,
        Barrel = 156,

        /// <summary>Only in the bag: what the larger animals leave, for armour. After it come the pieces of armour themselves, see <see cref="Armours"/>.</summary>
        Hide = 157,

        // 158 to 181 are pieces of armour. What a workshop makes, see Works. These have no tile of their own: they are put
        // together from parts in both looks, see tools/assets/solid.py. 192 to 220 are kept for shapes.
        RedBricks = 182,
        Gears = 183,
        Pipes = 184,
        Gauges = 185,
        SteelLamp = 186,
        Tiles = 187,
        Mosaic = 188,
        Boiler = 189,
        Fan = 190,
        Grate = 191,
        RustPlates = 221,
        /// <summary>Yellow and black: mind your head.</summary>
        Stripes = 222,
        Engine = 223,
        /// <summary>Copper that has turned green.</summary>
        Patina = 224,
        Coils = 225,
        // Trees, rocks and ores of far lands. The numbers left out between here and Coils, and those after EmeraldOre, belong to Blocks.Raise.
        Maple = 226,
        Acacia = 227,
        Palm = 228,
        Redwood = 229,
        /// <summary>Canes tied together. How they grow is a <see cref="Beam"/> in a pose of its own.</summary>
        Bamboo = 230,
        Granite = 231,
        Marble = 232,
        RedSandstone = 233,
        /// <summary>Where magma has met water.</summary>
        Obsidian = 234,
        Jade = 235,
        RedSand = 236,
        SilverOre = 237,
        RubyOre = 238,
        EmeraldOre = 239,
        /// <summary>Of the maple.</summary>
        RedLeaves = 246,
        AcaciaLeaves = 247,
        PalmLeaves = 248,

        // A tree that stands as one thing, see Trees.
        /// <summary>The foot of a tree; the kind is in the second byte of the cell.</summary>
        Tree = 249,
        /// <summary>The rest of its trunk; the second byte says where the foot is.</summary>
        Bole = 250,
        /// <summary>The same, below fruit that shines.</summary>
        ShiningBole = 251,
        /// <summary>What stays when the tree is felled.</summary>
        Stump = 252,
        /// <summary>A tree that has just been planted. In the bag every kind is a thing of its own, see <see cref="Trees.Seed"/>.</summary>
        Sapling = 253,
        /// <summary>Earth under the plough, see <see cref="Run.Till"/>. Dug out, it is plain earth again.</summary>
        Tilled = 254,
        /// <summary>Something sown in a field; the kind and the stage are in the second byte of the cell, see <see cref="Crops"/>.</summary>
        Crop = 255,

        /// <summary>Only in the bag: what young trees give, the same from every kind. After it come the saplings, in the order of <see cref="TreeKind"/>.</summary>
        Branch = Blocks.FirstBranch,
        // Harvests and seeds lie between, see Crops. Only for the bag as well:
        Bucket = Blocks.FirstCrop + 128,
        /// <summary>Brings a plant to its next stage, or to its last.</summary>
        Compost = Bucket + 1,
        EtherFeed = Bucket + 2
    }

    public readonly struct BlockInfo
    {
        public readonly bool Solid;
        /// <summary>Seconds to mine with a tool of the required tier.</summary>
        public readonly float Hardness;
        /// <summary>Lowest pickaxe tier that can mine it; -1 means never.</summary>
        public readonly int Tier;
        public readonly byte Light;

        public BlockInfo(bool solid, float hardness, int tier, byte light = 0)
        {
            Solid = solid;
            Hardness = hardness;
            Tier = tier;
            Light = light;
        }
    }

    public static class Blocks
    {
        /// <summary>Kinds a cell of the world can hold, from Air to the last shape. The works come later, see <see cref="IsWork"/>.</summary>
        public const int Count = 157;
        /// <summary>Kinds a bag can hold.</summary>
        public const int Kinds = FirstCrop + 128 + 32;
        internal const int FirstThing = 256, FirstArmour = (int)Block.Hide + 1, FirstArm = FirstThing + 32 * Stuffs.Row, FirstMore = FirstArm + Arms.Room * Arms.Stride, FirstBranch = FirstMore + 32 * Stuffs.Row;
        /// <summary>From here on are the things of the fields, see <see cref="Crops"/>.</summary>
        public const int FirstCrop = FirstBranch + 64;
        // Doors and hatches are older than the other shapes.
        const int DoorThing = 30, HatchThing = 31;

        static readonly BlockInfo[] Infos =
        {
            new BlockInfo(false, 0f, -1),        // Air
            new BlockInfo(true, 0.5f, 0),         // Grass
            new BlockInfo(true, 0.45f, 0),        // Dirt
            new BlockInfo(true, 1.0f, 0),         // Stone
            new BlockInfo(true, 0.4f, 0),         // Gravel
            new BlockInfo(true, 0.6f, 0),         // Rubble
            new BlockInfo(true, 0.7f, 0),         // Timber
            new BlockInfo(true, 1.1f, 0),         // Coal
            new BlockInfo(true, 1.4f, 0),         // Iron
            new BlockInfo(true, 1.5f, 1),         // Slate
            new BlockInfo(true, 1.8f, 1, 7),      // Crystal
            new BlockInfo(true, 2.2f, 2),         // Basalt
            new BlockInfo(true, 4.0f, 2, 12),    // Heart
            new BlockInfo(true, 0f, -1),         // Bedrock
            new BlockInfo(true, 0.4f, 0),        // Support
            new BlockInfo(false, 0.1f, 0, 14),   // Torch
            new BlockInfo(true, 1.2f, 0, 14),   // Hearth
            new BlockInfo(true, 0.15f, 0),       // Leaves
            new BlockInfo(true, 0.6f, 0, 5),     // Chest
            new BlockInfo(true, 2.2f, 2, 8),     // Vault
            new BlockInfo(true, 0f, -1, 6),      // Site
            new BlockInfo(false, 0.3f, 0),       // Spikes
            new BlockInfo(true, 0.5f, 0),        // Keg
            new BlockInfo(true, 1.2f, 0),        // Turret
            new BlockInfo(false, 0.3f, 0),       // Bush
            new BlockInfo(false, 0.3f, 0),       // BerryBush
            new BlockInfo(false, 0.1f, 0, 5),    // Mushroom
            new BlockInfo(false, 0f, -1),        // Berries
            new BlockInfo(false, 0f, -1),        // Stew
            new BlockInfo(true, 0.9f, 0),         // Planks
            new BlockInfo(true, 0.35f, 0, 4),    // Growth
            new BlockInfo(true, 0.8f, 0),        // Pump
            new BlockInfo(true, 1.0f, 0),        // Door
            new BlockInfo(true, 1.0f, 0),        // DoorTop
            new BlockInfo(false, 1.0f, 0),       // OpenDoor
            new BlockInfo(false, 1.0f, 0),       // OpenDoorTop
            new BlockInfo(true, 0.6f, 0),        // Hatch
            new BlockInfo(false, 0.6f, 0),       // OpenHatch
            new BlockInfo(false, 0.2f, 0),       // Lever
            new BlockInfo(false, 0.2f, 0),       // LeverOn
            new BlockInfo(false, 0.2f, 0),       // Plate
            new BlockInfo(false, 0.2f, 0),       // FoePlate
            new BlockInfo(false, 0.1f, 0),       // Cord
            new BlockInfo(false, 0.2f, 0),       // Rail
            new BlockInfo(false, 0f, -1),        // Cart
            new BlockInfo(true, 0.4f, 0),         // Sand
            new BlockInfo(true, 0.9f, 0),         // Sandstone
            new BlockInfo(true, 0.8f, 0),         // Clay
            new BlockInfo(true, 0.8f, 0),         // PaleClay
            new BlockInfo(true, 0.3f, 0),         // Snow
            new BlockInfo(true, 0.6f, 0),        // Ice
            new BlockInfo(true, 0.5f, 0),         // Mud
            new BlockInfo(true, 0.4f, 0),         // Moss
            new BlockInfo(true, 0.7f, 0),         // Birch
            new BlockInfo(true, 0.7f, 0),         // Spruce
            new BlockInfo(true, 0.7f, 0),         // Cherry
            new BlockInfo(true, 0.15f, 0),       // GoldLeaves
            new BlockInfo(true, 0.15f, 0),       // Needles
            new BlockInfo(true, 0.15f, 0),       // Blossom
            new BlockInfo(true, 0.3f, 0),        // Cactus
            new BlockInfo(true, 0.5f, 0),         // Mycelium
            new BlockInfo(true, 0f, -1),
            new BlockInfo(true, 0f, -1),
            new BlockInfo(true, 0f, -1),
            new BlockInfo(true, 0.25f, 0),       // RedCap
            new BlockInfo(true, 0.25f, 0, 9),    // BlueCap
            new BlockInfo(true, 0.5f, 0),        // Stalk
            new BlockInfo(true, 1.4f, 1, 8),     // Amethyst
            new BlockInfo(true, 0.9f, 0, 6),     // Frost
            new BlockInfo(true, 1.2f, 1, 12),    // Magma
            new BlockInfo(true, 0.35f, 0),        // Ash
            new BlockInfo(true, 0.7f, 0),        // Charwood
            new BlockInfo(true, 0.2f, 0, 13),    // Lightfruit
            new BlockInfo(true, 1.0f, 0),         // MossStone
            new BlockInfo(false, 0f, -1),            // Meat
            new BlockInfo(false, 0f, -1),            // Pick
            new BlockInfo(false, 0f, -1),            // Weapon
            new BlockInfo(true, 0f, -1),
            new BlockInfo(true, 0f, -1),
            new BlockInfo(true, 0f, -1),
            new BlockInfo(true, 1.2f, 0),        // Bricks
            new BlockInfo(true, 1.2f, 0),        // MossBricks
            new BlockInfo(true, 0.8f, 0),        // Shingles
            new BlockInfo(true, 0.4f, 0, 14),    // Lamp
            new BlockInfo(true, 1.4f, 0, 5),     // Carved
            new BlockInfo(true, 0.6f, 0),        // Shelf
            new BlockInfo(true, 0.35f, 0),       // Crate
            new BlockInfo(true, 0.3f, 0),        // Thatch
            new BlockInfo(true, 1.6f, 1),        // DarkBricks
            new BlockInfo(true, 1.1f, 0),        // SandBricks
            new BlockInfo(true, 0.8f, 0),        // Plaster
            new BlockInfo(true, 0.25f, 0),       // Cloth
            new BlockInfo(true, 1.3f, 0),        // CopperOre
            new BlockInfo(true, 1.6f, 1)         // GoldOre
        };

        static readonly BlockInfo[] ShapeInfos =
        {
            new BlockInfo(true, 1.0f, 0),        // Cube
            new BlockInfo(true, 0.5f, 0),        // Clear
            new BlockInfo(true, 0.6f, 0),        // Slab
            new BlockInfo(true, 0.6f, 0),        // Panel
            new BlockInfo(true, 0.8f, 0),        // Stairs
            new BlockInfo(true, 0.6f, 0),        // Fence
            new BlockInfo(true, 0.9f, 0),        // Wall
            new BlockInfo(true, 0.7f, 0),        // Gate
            new BlockInfo(false, 0.7f, 0),       // OpenGate
            new BlockInfo(true, 0.35f, 0),       // Window
            new BlockInfo(true, 0.7f, 0),        // Bars
            new BlockInfo(false, 0.3f, 0),       // Ladder
            new BlockInfo(true, 0.9f, 0),        // Pillar
            new BlockInfo(true, 0.6f, 0),        // Beam
            new BlockInfo(true, 0.7f, 0),        // Arch
            new BlockInfo(true, 0.5f, 0),        // Table
            new BlockInfo(true, 0.4f, 0),        // Chair
            new BlockInfo(true, 0.4f, 0),        // Bench
            new BlockInfo(false, 0.3f, 0),       // Rack
            new BlockInfo(true, 0.4f, 0),        // Bed
            new BlockInfo(true, 0.4f, 0),        // BedHead
            new BlockInfo(true, 0.2f, 0),        // Carpet
            new BlockInfo(false, 0.25f, 0, 14),  // Lantern
            new BlockInfo(false, 0.25f, 0),      // Chain
            new BlockInfo(true, 0.35f, 0),       // Planter
            new BlockInfo(false, 0.2f, 0),       // Banner
            new BlockInfo(true, 0.25f, 0),       // Vase
            new BlockInfo(true, 0.6f, 0, 13),    // Brazier
            new BlockInfo(true, 0.5f, 0)         // Barrel
        };

        // From RedBricks to Grate, then from RustPlates on.
        static readonly BlockInfo[] WorkInfos =
        {
            new BlockInfo(true, 1.2f, 0),        // RedBricks
            new BlockInfo(true, 1.4f, 0),        // Gears
            new BlockInfo(true, 1.2f, 0),        // Pipes
            new BlockInfo(true, 1.0f, 0, 4),     // Gauges
            new BlockInfo(true, 0.8f, 0, 15),    // SteelLamp
            new BlockInfo(true, 1.1f, 0),        // Tiles
            new BlockInfo(true, 0.9f, 0),        // Mosaic
            new BlockInfo(true, 1.5f, 0, 8),     // Boiler
            new BlockInfo(true, 1.1f, 0),        // Fan
            new BlockInfo(true, 1.0f, 0),        // Grate
            new BlockInfo(true, 1.2f, 0),        // RustPlates
            new BlockInfo(true, 1.4f, 0),        // Stripes
            new BlockInfo(true, 1.6f, 0),        // Engine
            new BlockInfo(true, 1.2f, 0),        // Patina
            new BlockInfo(true, 1.2f, 0, 5)      // Coils
        };

        // From Maple to EmeraldOre, then from RedLeaves on.
        static readonly BlockInfo[] NatureInfos =
        {
            new BlockInfo(true, 0.75f, 0),       // Maple
            new BlockInfo(true, 0.75f, 0),       // Acacia
            new BlockInfo(true, 0.6f, 0),        // Palm
            new BlockInfo(true, 0.8f, 0),        // Redwood
            new BlockInfo(true, 0.5f, 0),        // Bamboo
            new BlockInfo(true, 1.2f, 0),        // Granite
            new BlockInfo(true, 1.0f, 0),        // Marble
            new BlockInfo(true, 0.9f, 0),        // RedSandstone
            new BlockInfo(true, 2.8f, 2),        // Obsidian
            new BlockInfo(true, 1.3f, 1),        // Jade
            new BlockInfo(true, 0.4f, 0),        // RedSand
            new BlockInfo(true, 1.4f, 1),        // SilverOre
            new BlockInfo(true, 1.7f, 1, 4),     // RubyOre
            new BlockInfo(true, 1.7f, 1, 4),     // EmeraldOre
            new BlockInfo(true, 0.15f, 0),       // RedLeaves
            new BlockInfo(true, 0.15f, 0),       // AcaciaLeaves
            new BlockInfo(true, 0.15f, 0)        // PalmLeaves
        };

        // Tree, Bole, ShiningBole, Stump. How long they hold the kind of the tree tells.
        static readonly BlockInfo[] TreeInfos =
        {
            new BlockInfo(true, 1f, 0),
            new BlockInfo(true, 1f, 0),
            new BlockInfo(true, 1f, 0, 13),
            new BlockInfo(true, 1f, 0)
        };

        static readonly BlockInfo SaplingInfo = new BlockInfo(false, 0.1f, 0), TilledInfo = new BlockInfo(true, 0.45f, 0), CropInfo = new BlockInfo(false, 0.1f, 0), GlazingInfo = new BlockInfo(true, 0.35f, 0);

        public static BlockInfo Info(Block block)
        {
            if (block == Block.Sapling) return SaplingInfo;
            if (block == Block.Tilled) return TilledInfo;
            if (block == Block.Crop) return CropInfo;
            if (block == Block.Glazing) return GlazingInfo;
            if (IsTree(block)) return TreeInfos[block - Block.Tree];
            if (IsNature(block)) return NatureInfos[block <= Block.EmeraldOre ? block - Block.Maple : block - Block.RedLeaves + (Block.EmeraldOre - Block.Maple + 1)];
            if (IsWork(block)) return WorkInfos[block <= Block.Grate ? block - Block.RedBricks : block - Block.RustPlates + (Block.Grate - Block.RedBricks + 1)];
            int i = (int)Base(block);
            return i < Infos.Length ? Infos[i] : i >= (int)Block.Cube && i < Count ? ShapeInfos[i - (int)Block.Cube] : default;
        }

        /// <summary>Whether it stops who walks into it. For some shapes that depends on how they stand: ask the world.</summary>
        public static bool IsSolid(Block block) => Info(block).Solid;

        /// <summary>Made in a workshop, see <see cref="Works"/>.</summary>
        public static bool IsWork(Block block) => block >= Block.RedBricks && block <= Block.Grate || block >= Block.RustPlates && block <= Block.Coils;
        /// <summary>Whether a cell of the world may hold this number.</summary>
        public static bool IsKnown(byte value) => value < Count || IsWork((Block)value) || IsNature((Block)value) || IsTree((Block)value) || value == (int)Block.Sapling || value >= (int)Block.Tilled || IsRaised(value);
        /// <summary>Of the trees, rocks and ores that came later than the first.</summary>
        public static bool IsNature(Block block) => block >= Block.Maple && block <= Block.EmeraldOre || block >= Block.RedLeaves && block <= Block.PalmLeaves;

        /// <summary>Part of a tree that stands as one thing, or its stump.</summary>
        public static bool IsTree(Block block) => block >= Block.Tree && block <= Block.Stump;
        /// <summary>A sapling as it is carried. In the world all are <see cref="Block.Sapling"/>.</summary>
        public static bool IsSapling(Block item) => item > Block.Branch && (int)item < FirstCrop;
        /// <summary>A cell of a trunk that is not its foot.</summary>
        internal static bool IsBole(Block block) => block == Block.Bole || block == Block.ShiningBole;

        // A cell has five bits for the stuff of a shape. When it needs the sixth, the shape itself is kept as a higher number.
        const int ShapesUp = 64, DoorsUp = 240 - (int)Block.Door;
        internal static bool IsRaised(byte value) => value >= (int)Block.Cube + ShapesUp && value < Count + ShapesUp || value >= (int)Block.Door + DoorsUp && value <= (int)Block.OpenHatch + DoorsUp;
        internal static byte Raise(Block block) => (byte)((int)block + (IsShape(block) ? ShapesUp : IsDoor(block) || IsHatch(block) ? DoorsUp : 0));
        /// <summary>What the number in a cell stands for.</summary>
        internal static readonly Block[] Plain = Plains();

        static Block[] Plains()
        {
            var plain = new Block[256];
            for (int i = 0; i < 256; i++) plain[i] = (Block)(!IsRaised((byte)i) ? i : i >= (int)Block.Door + DoorsUp ? i - DoorsUp : i - ShapesUp);
            return plain;
        }

        /// <summary>One of the shapes that can be made of many stuffs, in a cell of the world.</summary>
        public static bool IsShape(Block block) => block >= Block.Cube && (int)block < Count;
        /// <summary>A shape of some stuff, as it is carried.</summary>
        public static bool IsThing(Block block) => (int)block >= FirstThing && (int)block < FirstArm || (int)block >= FirstMore && (int)block < FirstBranch;
        /// <summary>A tool or a weapon, but not those the hero came with.</summary>
        public static bool IsArm(Block block) => (int)block >= FirstArm && (int)block < FirstMore;
        /// <summary>Can be put on.</summary>
        public static bool IsArmour(Block block) => (int)block >= FirstArmour && (int)block < FirstArmour + Armours.Count;
        public static bool IsGate(Block block) => block == Block.Gate || block == Block.OpenGate;

        /// <summary>The block that stands in the world when a thing has been put down.</summary>
        public static Block Base(Block item)
        {
            int i = (int)item;
            if (IsSapling(item)) return Block.Sapling;
            if (i > FirstCrop && Crops.Sown(item) != CropKind.None) return Block.Crop;
            if (Glazing.IsItem(item)) return Block.Glazing;
            if (!IsThing(item)) return item;
            int shape = (i - (i >= FirstMore ? FirstMore : FirstThing)) / Stuffs.Row;
            return shape == DoorThing ? Block.Door : shape == HatchThing ? Block.Hatch : (Block)((int)Block.Cube + shape);
        }

        /// <summary>What a thing is made of, or None for plain blocks.</summary>
        public static Stuff StuffOf(Block item) => IsThing(item) ? (Stuff)((int)item % Stuffs.Row + ((int)item >= FirstMore ? Stuffs.Row : 0)) : Stuff.None;

        /// <summary>The thing for the bag: a shape made of a stuff. Many a whole block, and the door of oak, are plain blocks.</summary>
        public static Block Of(Block shape, Stuff stuff)
        {
            if (stuff == Stuff.None) return shape;
            if (shape == Block.Cube && Stuffs.Info(stuff).Whole != Block.Air) return Stuffs.Info(stuff).Whole;
            if (stuff == Stuff.Oak && (shape == Block.Door || shape == Block.Hatch)) return shape;
            int number = shape == Block.Door ? DoorThing : shape == Block.Hatch ? HatchThing : (int)shape - (int)Block.Cube;
            return (Block)((int)stuff < Stuffs.Row ? FirstThing + number * Stuffs.Row + (int)stuff : FirstMore + (number - 1) * Stuffs.Row + (int)stuff);
        }
        public static bool IsTrap(Block block) => block == Block.Spikes || block == Block.Keg || block == Block.Turret;
        public static bool IsPlant(Block block) => block == Block.Bush || block == Block.BerryBush || block == Block.Mushroom;
        /// <summary>Stands on the block below and comes off with it.</summary>
        public static bool NeedsFloor(Block block) => block == Block.Torch || block == Block.Spikes || IsPlant(block) || block == Block.Sapling || block == Block.Crop || block == Block.Door || block == Block.OpenDoor || (block >= Block.Lever && block <= Block.Rail);
        /// <summary>Only for the bag.</summary>
        public static bool IsItem(Block block) => block == Block.Branch || (int)block > FirstCrop || block == Block.Berries || block == Block.Stew || block == Block.Cart || block == Block.Coal || block == Block.Iron || block == Block.Crystal || block == Block.CopperOre || block == Block.GoldOre || block >= Block.SilverOre && block <= Block.EmeraldOre || (block >= Block.Meat && block <= Block.Weapon) || block == Block.Hide || IsArmour(block) || IsArm(block);
        public static bool IsMachine(Block block) => (block >= Block.Door && block <= Block.Rail) || IsGate(block);
        /// <summary>Opens and closes, by hand or by a signal.</summary>
        public static bool Opens(Block block) => IsDoor(block) || IsHatch(block) || IsGate(block);
        /// <summary>Whether what it is made of stands in the second byte of its cell.</summary>
        public static bool HasStuff(Block block) => IsShape(block) || IsDoor(block) || IsHatch(block);
        public static bool IsDoor(Block block) => block >= Block.Door && block <= Block.OpenDoorTop;
        public static bool IsHatch(Block block) => block == Block.Hatch || block == Block.OpenHatch;
        /// <summary>Comes down with the axe and leaves nothing.</summary>
        public static bool IsLeaves(Block block) => block == Block.Leaves || block >= Block.GoldLeaves && block <= Block.Blossom || block >= Block.RedLeaves && block <= Block.PalmLeaves;
        /// <summary>The wood of a tree as it grew.</summary>
        public static bool IsTrunk(Block block) => block == Block.Timber || block >= Block.Birch && block <= Block.Cherry || block == Block.Charwood || block == Block.Stalk || block >= Block.Maple && block <= Block.Bamboo || IsTree(block);

        /// <summary>What a block is in the bag. Of a shape this tells only the kind: what it is made of the world knows.</summary>
        public static Block Item(Block block)
        {
            if (IsDoor(block)) return Block.Door;
            if (IsHatch(block)) return Block.Hatch;
            switch (block)
            {
                case Block.LeverOn: return Block.Lever;
                case Block.FoePlate: return Block.Plate;
                case Block.OpenGate: return Block.Gate;
                case Block.BedHead: return Block.Bed;
                case Block.Grass:
                case Block.Tilled:
                case Block.Mud:
                case Block.Mycelium:
                case Block.Ash:
                case Block.Cactus: return Block.Dirt;
                case Block.RedCap:
                case Block.BlueCap: return Block.Mushroom;
                case Block.Magma: return Block.Coal;
                case Block.Lightfruit: return Block.Berries;
                default: return block;
            }
        }
        /// <summary>The lower half of the door a cell belongs to, or the cell itself.</summary>
        public static Cell LowerDoor(Cell c, Block block) => block == Block.DoorTop || block == Block.OpenDoorTop ? c.Down : c;
        /// <summary>Fills its cell, so that it hides what is behind it and stops light. Things drawn as models do not.</summary>
        public static bool IsOpaque(Block block) => IsSolid(block) && block != Block.Glazing && block != Block.Site && block != Block.Pump && !IsTrap(block) && !IsMachine(block) && !IsTree(block) && (!IsShape(block) || block == Block.Cube);
        /// <summary>Light falls on it but goes no further. Of the shapes only those a roof is made of do that.</summary>
        internal static bool Shades(Block block) => block == Block.Slab || block == Block.Stairs;
    }

    public readonly struct Cell : System.IEquatable<Cell>
    {
        public readonly int X, Y, Z;

        public Cell(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public Cell Up => new Cell(X, Y + 1, Z);
        public Cell Down => new Cell(X, Y - 1, Z);

        public static readonly Cell[] Neighbours =
        {
            new Cell(1, 0, 0), new Cell(-1, 0, 0), new Cell(0, 1, 0),
            new Cell(0, -1, 0), new Cell(0, 0, 1), new Cell(0, 0, -1)
        };

        public static readonly Cell[] Sideways =
        {
            new Cell(1, 0, 0), new Cell(-1, 0, 0), new Cell(0, 0, 1), new Cell(0, 0, -1)
        };

        public static Cell operator +(Cell a, Cell b) => new Cell(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public bool Equals(Cell o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Cell c && Equals(c);
        public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791);
        public override string ToString() => $"({X}, {Y}, {Z})";
    }
}
