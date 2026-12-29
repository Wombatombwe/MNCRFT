namespace Glubina.Core
{
    // Values are saved in worlds and index the texture atlas: append only.
    public enum Block : byte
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
        Cloth = 91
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
        public const int Count = 92;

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
            new BlockInfo(true, 0.25f, 0)        // Cloth
        };

        public static BlockInfo Info(Block block) => Infos[(int)block];
        public static bool IsSolid(Block block) => Infos[(int)block].Solid;
        public static bool IsTrap(Block block) => block == Block.Spikes || block == Block.Keg || block == Block.Turret;
        public static bool IsPlant(Block block) => block == Block.Bush || block == Block.BerryBush || block == Block.Mushroom;
        /// <summary>Stands on the block below and comes off with it.</summary>
        public static bool NeedsFloor(Block block) => block == Block.Torch || block == Block.Spikes || IsPlant(block) || block == Block.Door || block == Block.OpenDoor || (block >= Block.Lever && block <= Block.Rail);
        /// <summary>Only for the bag.</summary>
        public static bool IsItem(Block block) => block == Block.Berries || block == Block.Stew || block == Block.Cart || block == Block.Coal || block == Block.Iron || block == Block.Crystal || (block >= Block.Meat && block <= Block.Weapon);
        public static bool IsMachine(Block block) => block >= Block.Door && block <= Block.Rail;
        public static bool IsDoor(Block block) => block >= Block.Door && block <= Block.OpenDoorTop;
        public static bool IsHatch(Block block) => block == Block.Hatch || block == Block.OpenHatch;
        /// <summary>Comes down with the axe and leaves nothing.</summary>
        public static bool IsLeaves(Block block) => block == Block.Leaves || (block >= Block.GoldLeaves && block <= Block.Blossom);

        /// <summary>What a block is in the bag. The land of the biomes comes down to a few plain things to build with.</summary>
        public static Block Item(Block block)
        {
            if (IsDoor(block)) return Block.Door;
            if (IsHatch(block)) return Block.Hatch;
            switch (block)
            {
                case Block.LeverOn: return Block.Lever;
                case Block.FoePlate: return Block.Plate;
                case Block.Grass:
                case Block.Sand:
                case Block.Snow:
                case Block.Mud:
                case Block.Moss:
                case Block.Mycelium:
                case Block.Ash:
                case Block.Cactus: return Block.Dirt;
                case Block.Sandstone:
                case Block.Clay:
                case Block.PaleClay:
                case Block.Ice:
                case Block.Frost:
                case Block.Amethyst:
                case Block.MossStone: return Block.Stone;
                case Block.MossBricks: return Block.Bricks;
                case Block.Birch:
                case Block.Spruce:
                case Block.Cherry:
                case Block.Stalk:
                case Block.Charwood: return Block.Timber;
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
        public static bool IsOpaque(Block block) => IsSolid(block) && block != Block.Site && block != Block.Pump && !IsTrap(block) && !IsMachine(block);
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
