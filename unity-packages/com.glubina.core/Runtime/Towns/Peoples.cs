namespace Glubina.Core
{
    // All of these are saved: append only.

    /// <summary>Who lives in a town. The machines run on diesel, steam and rivets.</summary>
    public enum Race : byte { Human, Elf, Dwarf, Orc, Machine }

    /// <summary>What a town keeps in its store. The food of machines is fuel.</summary>
    public enum Good : byte { Food, Wood, Stone, Metal, Tools }

    public enum HouseKind : byte { Hall, Home, Farm, Woodyard, Mine, Store, Yard, Forge, Barracks, Tavern }

    /// <summary>What a townsman does by day.</summary>
    public enum Calling : byte { Builder, Farmer, Woodcutter, Miner, Carrier, Smith, Guard, Host }

    public enum TownState : byte
    {
        Living,
        /// <summary>They have packed and are on their way out.</summary>
        Leaving,
        /// <summary>Nobody lives here any more; the houses fall to pieces.</summary>
        Left
    }

    public static class Peoples
    {
        public const int Count = 5, Goods = 5, Houses = 10, Callings = 8;
        public const int HighestLevel = 3;

        /// <summary>Whose land this is. The desert belongs to two peoples; chance decides.</summary>
        internal static Race Of(Biome biome, float chance)
        {
            switch (biome)
            {
                case Biome.Forest:
                case Biome.Blossom: return Race.Elf;
                case Biome.Taiga:
                case Biome.Snow:
                case Biome.Peaks: return Race.Dwarf;
                case Biome.Swamp: return Race.Orc;
                case Biome.Desert: return chance < 0.65f ? Race.Orc : Race.Machine;
                case Biome.Canyon: return Race.Machine;
                default: return Race.Human;
            }
        }

        /// <summary>Whether a people feels at home in a land.</summary>
        public static bool Likes(Race race, Biome biome) => race == Of(biome, 0f) || race == Of(biome, 1f);

        /// <summary>Wood, stone and metal for a level of a house.</summary>
        internal static (int wood, int stone, int metal) Price(Race race, HouseKind kind, int level)
        {
            int size = kind == HouseKind.Hall ? 3 : kind == HouseKind.Barracks || kind == HouseKind.Tavern || kind == HouseKind.Forge ? 2 : 1;
            int wood = (8 + 6 * size) * level, stone = (4 + 6 * size) * level, metal = level > 1 ? 2 * size * (level - 1) : 0;
            switch (race)
            {
                case Race.Elf: return (wood + stone / 2, stone / 2, metal);
                case Race.Dwarf: return (wood / 2, stone + wood / 2, metal);
                case Race.Orc: return (wood + stone * 2 / 3, stone / 3, metal);
                case Race.Machine: return (wood / 3, stone * 2 / 3, metal + 4 * size * level);
                default: return (wood, stone, metal);
            }
        }

        /// <summary>Days one builder needs for a level of a house.</summary>
        internal static float Work(HouseKind kind, int level) => (kind == HouseKind.Hall ? 1.6f : kind == HouseKind.Barracks || kind == HouseKind.Tavern ? 1.2f : 0.9f) * (0.6f + 0.4f * level);

        internal static Calling? CallingAt(HouseKind kind)
        {
            switch (kind)
            {
                case HouseKind.Farm: return Calling.Farmer;
                case HouseKind.Woodyard: return Calling.Woodcutter;
                case HouseKind.Mine: return Calling.Miner;
                case HouseKind.Store: return Calling.Carrier;
                case HouseKind.Yard: return Calling.Builder;
                case HouseKind.Forge: return Calling.Smith;
                case HouseKind.Barracks: return Calling.Guard;
                case HouseKind.Tavern: return Calling.Host;
                default: return null;
            }
        }

        /// <summary>What a thing from the bag is to a town, or null when it has no use for it.</summary>
        public static Good? GoodOf(Race race, Block item)
        {
            switch (item)
            {
                case Block.Coal: return race == Race.Machine ? Good.Food : (Good?)null;
                case Block.Berries:
                case Block.Mushroom:
                case Block.Lightfruit:
                case Block.Meat:
                case Block.Stew: return race == Race.Machine ? (Good?)null : Good.Food;
                case Block.Timber:
                case Block.Birch:
                case Block.Spruce:
                case Block.Cherry:
                case Block.Charwood:
                case Block.Stalk:
                case Block.Maple:
                case Block.Acacia:
                case Block.Palm:
                case Block.Redwood:
                case Block.Bamboo: return Good.Wood;
                case Block.Stone:
                case Block.Slate:
                case Block.Basalt:
                case Block.Sandstone:
                case Block.Clay:
                case Block.PaleClay:
                case Block.Rubble:
                case Block.Granite:
                case Block.Marble:
                case Block.RedSandstone:
                case Block.Obsidian:
                case Block.Jade: return Good.Stone;
                case Block.Iron:
                case Block.CopperOre:
                case Block.GoldOre:
                case Block.SilverOre: return Good.Metal;
                default: return null;
            }
        }
    }
}
