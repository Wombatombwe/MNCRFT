using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>Everything one digs or fights with. Saved by number: append only.</summary>
    public enum ArmKind : byte
    {
        Pick, Hatchet, Spade, Sledge, Drill, Sickle,
        Dagger, Sword, Sabre, Rapier, Greatsword, Battleaxe, Mace, Hammer, Flail, Spear, Halberd, Scythe, Claws, Whip,
        Bow, Longbow, Crossbow, Repeater, Sling, Knives, Javelin, Boomerang, Pistol, Revolver, Musket, Blunderbuss, Mortar, Flamer, Bomb, Staff, Wand,
        /// <summary>A tool, though it came after the weapons.</summary>
        Hoe
    }

    /// <summary>What the working part is made of. Saved by number: append only, eight at most.</summary>
    public enum Ore : byte { Stone, Copper, Gold, Iron, Crystal, Basalt }

    public enum ArmGroup : byte { Tool, Melee, Shot }

    /// <summary>What a block is to a tool.</summary>
    public enum Stock : byte { Rock, Wood, Soil, Leaf }

    public readonly struct ArmInfo
    {
        /// <summary>Of a stone one.</summary>
        public readonly float Damage;
        /// <summary>Seconds from blow to blow, and from the beginning of a movement to the blow itself.</summary>
        public readonly float Every, Wind;
        /// <summary>How far a blade reaches, or how fast a missile flies.</summary>
        public readonly float Reach;
        /// <summary>The cosine of half the angle that a blade covers, and how hard it throws back.</summary>
        public readonly float Least, Push;
        /// <summary>Shots before it has to be loaded, and how long that takes; 0 when that is a part of every shot.</summary>
        public readonly int Rounds;
        public readonly float Reload;
        /// <summary>How much of the ore it takes, and what else.</summary>
        internal readonly int Price, More;
        internal readonly Block With;

        internal ArmInfo(float damage, float every, float wind, float reach, float least, float push, int price, Block with, int more = 1, int rounds = 0, float reload = 0f)
        {
            (Damage, Every, Wind, Reach, Least, Push) = (damage, every, wind, reach, least, push);
            (Price, With, More, Rounds, Reload) = (price, with, more, rounds, reload);
        }
    }

    /// <summary>One tool or weapon: what it is and what it is made of.</summary>
    public readonly struct Arm : IEquatable<Arm>
    {
        public readonly ArmKind Kind;
        public readonly Ore Ore;
        /// <summary>The one the hero came with. It is made better instead of being replaced, and has no tricks of its ore.</summary>
        public readonly bool Own;

        public Arm(ArmKind kind, Ore ore, bool own = false) => (Kind, Ore, Own) = (kind, ore, own);
        public ArmInfo Info => Arms.Info(Kind);
        public ArmGroup Group => Arms.GroupOf(Kind);
        /// <summary>How it looks, whoever it belongs to.</summary>
        public Block Item => Arms.Of(Kind, Ore);
        public bool Equals(Arm other) => Kind == other.Kind && Ore == other.Ore && Own == other.Own;
        public override bool Equals(object other) => other is Arm arm && Equals(arm);
        public override int GetHashCode() => (int)Kind * 16 + (int)Ore * 2 + (Own ? 1 : 0);
    }

    /// <summary>Tools and weapons as things of the bag.</summary>
    public static class Arms
    {
        public const int Kinds = 38, Ores = 6;
        internal const int Stride = 8, Room = 48;
        /// <summary>With a weapon of the hero's own trade blows are so much stronger.</summary>
        public const float Trade = 1.2f;
        /// <summary>From behind, on the third blow in a row, on what is of stone, and on wood.</summary>
        public const float Behind = 2.5f, Third = 2f, Crush = 1.5f, Chop = 1.6f;
        /// <summary>Claws get better with every blow in a row, up to a point.</summary>
        public const float Frenzy = 0.08f, MostFrenzy = 0.64f;
        public const float Stagger = 1.3f, Drain = 1f;
        // What the ores do.
        public const float GoldPace = 1.3f, IronPush = 1.5f, ChillTime = 1.3f, BurnTime = 3f, BurnPart = 0.12f, JumpReach = 5f, JumpPart = 0.6f;
        public const int JumpEvery = 4;
        public const float FlameReach = 6f, FlameOil = 0.09f, DrillOil = 0.7f;

        static readonly ArmInfo[] infos =
        {
            // damage, every, wind, reach, angle, push, price, with
            new ArmInfo(5f, 0.5f, 0.14f, 2.6f, 0.85f, 4f, 3, Block.Timber),          // Pick
            new ArmInfo(8f, 0.55f, 0.14f, 2.6f, 0.8f, 4f, 3, Block.Timber),          // Hatchet
            new ArmInfo(6f, 0.5f, 0.14f, 2.7f, 0.8f, 7f, 2, Block.Timber),           // Spade
            new ArmInfo(12f, 0.95f, 0.26f, 2.7f, 0.75f, 9f, 6, Block.Timber),        // Sledge
            new ArmInfo(4f, 0.22f, 0.05f, 2.6f, 0.85f, 1f, 5, Block.Iron, 3),        // Drill
            new ArmInfo(7f, 0.4f, 0.1f, 2.6f, 0.6f, 2f, 2, Block.Timber),            // Sickle

            new ArmInfo(6.5f, 0.28f, 0.07f, 2.5f, 0.8f, 2f, 2, Block.Timber),        // Dagger
            new ArmInfo(10f, 0.45f, 0.1f, 3.1f, 0.62f, 5f, 4, Block.Timber),         // Sword
            new ArmInfo(7f, 0.36f, 0.09f, 3f, 0.55f, 4f, 4, Block.Timber),           // Sabre
            new ArmInfo(8f, 0.32f, 0.08f, 3.8f, 0.92f, 2f, 3, Block.Timber),         // Rapier
            new ArmInfo(19f, 0.95f, 0.28f, 3.8f, 0.2f, 8f, 7, Block.Timber),         // Greatsword
            new ArmInfo(15f, 0.75f, 0.2f, 3f, 0.6f, 6f, 5, Block.Timber),            // Battleaxe
            new ArmInfo(13f, 0.7f, 0.17f, 2.9f, 0.65f, 5f, 5, Block.Timber),         // Mace
            new ArmInfo(24f, 1.05f, 0.26f, 3.1f, 0.62f, 12f, 8, Block.Timber),       // Hammer
            new ArmInfo(16f, 0.85f, 0.3f, 3.4f, 0f, 6f, 5, Block.Timber),            // Flail
            new ArmInfo(12f, 0.6f, 0.13f, 4.7f, 0.93f, 4f, 3, Block.Timber, 2),      // Spear
            new ArmInfo(18f, 0.9f, 0.26f, 4.4f, 0.45f, 7f, 6, Block.Timber, 2),      // Halberd
            new ArmInfo(14f, 0.8f, 0.24f, 3.6f, -0.3f, 3f, 5, Block.Timber, 2),      // Scythe
            new ArmInfo(4.2f, 0.2f, 0.06f, 2.4f, 0.6f, 1f, 3, Block.Hide),           // Claws
            new ArmInfo(8f, 0.6f, 0.2f, 6.5f, 0.9f, -9f, 3, Block.Hide, 2),          // Whip

            new ArmInfo(12f, 0.7f, 0.24f, 34f, 0f, 2.5f, 2, Block.Timber, 2),        // Bow
            new ArmInfo(26f, 1.35f, 0.48f, 52f, 0f, 4f, 4, Block.Timber, 3),         // Longbow
            new ArmInfo(30f, 1.6f, 0.06f, 48f, 0f, 2.5f, 4, Block.Timber, 2),        // Crossbow
            new ArmInfo(9f, 0.28f, 0.04f, 42f, 0f, 1.5f, 6, Block.Timber, 2, 8, 2.2f), // Repeater
            new ArmInfo(11f, 0.8f, 0.36f, 30f, 0f, 5f, 2, Block.Hide),               // Sling
            new ArmInfo(8f, 0.3f, 0.09f, 30f, 0f, 1.5f, 3, Block.Timber),            // Knives
            new ArmInfo(24f, 1.1f, 0.24f, 30f, 0f, 5f, 3, Block.Timber, 2),          // Javelin
            new ArmInfo(11f, 0.35f, 0.16f, 17f, 0f, 2f, 3, Block.Timber),            // Boomerang
            new ArmInfo(24f, 1.5f, 0.04f, 90f, 0f, 5f, 4, Block.Coal, 2),            // Pistol
            new ArmInfo(13f, 0.34f, 0.03f, 90f, 0f, 3f, 7, Block.Coal, 3, 6, 2f),    // Revolver
            new ArmInfo(48f, 2.5f, 0.06f, 130f, 0f, 8f, 7, Block.Coal, 3),           // Musket
            new ArmInfo(6f, 1.9f, 0.05f, 60f, 0f, 3f, 6, Block.Coal, 3),             // Blunderbuss
            new ArmInfo(26f, 1.7f, 0.1f, 22f, 0f, 7f, 9, Block.Coal, 5),             // Mortar
            new ArmInfo(2.2f, 0.1f, 0.05f, FlameReach, 0.88f, 0.4f, 7, Block.Coal, 6), // Flamer
            new ArmInfo(16f, 1.05f, 0.18f, 19f, 0f, 6f, 3, Block.Coal, 3),           // Bomb
            new ArmInfo(11f, 0.56f, 0.12f, 20f, 0f, 2.5f, 4, Block.Timber, 2),       // Staff
            new ArmInfo(5f, 0.26f, 0.05f, 20f, 0f, 1f, 3, Block.Timber),             // Wand

            new ArmInfo(6f, 0.55f, 0.2f, 2.7f, 0.8f, 3f, 2, Block.Timber)            // Hoe
        };

        static readonly float[] might = { 1f, 1.3f, 1.3f, 1.7f, 2.7f, 3f }, pace = { 1f, 1.4f, 2.6f, 1.6f, 2.2f, 2.4f };
        static readonly int[] tiers = { 0, 0, 0, 1, 2, 2 };

        public static ArmInfo Info(ArmKind kind) => infos[(int)kind];
        public static ArmGroup GroupOf(ArmKind kind) => kind <= ArmKind.Sickle || kind == ArmKind.Hoe ? ArmGroup.Tool : kind <= ArmKind.Whip ? ArmGroup.Melee : ArmGroup.Shot;
        /// <summary>How much more harm an ore does than stone.</summary>
        public static float Might(Ore ore) => might[(int)ore];
        /// <summary>How much faster it digs than stone.</summary>
        public static float Pace(Ore ore) => pace[(int)ore];
        /// <summary>Which rock a pickaxe of it can take, see <see cref="BlockInfo.Tier"/>.</summary>
        public static int Tier(Ore ore) => tiers[(int)ore];
        /// <summary>The tools of the hero go from stone over iron to crystal.</summary>
        public static Ore OfTier(int tier) => tier <= 0 ? Ore.Stone : tier == 1 ? Ore.Iron : Ore.Crystal;

        public static Block Of(ArmKind kind, Ore ore) => (Block)(Blocks.FirstArm + (int)kind * Stride + (int)ore);
        public static ArmKind KindOf(Block item) => (ArmKind)(((int)item - Blocks.FirstArm) / Stride);
        public static Ore OreOf(Block item) => (Ore)(((int)item - Blocks.FirstArm) % Stride);
        public static bool IsWeapon(Block item) => item == Block.Weapon || (Blocks.IsArm(item) && GroupOf(KindOf(item)) != ArmGroup.Tool);
        /// <summary>Digs: the hero's own pickaxe or another tool.</summary>
        public static bool IsTool(Block item) => item == Block.Pick || (Blocks.IsArm(item) && GroupOf(KindOf(item)) == ArmGroup.Tool);
        /// <summary>Smells of powder: loud, and gas does not like it.</summary>
        public static bool IsGun(ArmKind kind) => kind >= ArmKind.Pistol && kind <= ArmKind.Mortar;

        /// <summary>Whether it can be made. No barrel is made of stone, and the pickaxe the hero has already stands in the other recipes.</summary>
        public static bool Fits(ArmKind kind, Ore ore) =>
            kind == ArmKind.Pick ? ore == Ore.Copper || ore == Ore.Gold || ore == Ore.Basalt : ore != Ore.Stone || !(IsGun(kind) || kind == ArmKind.Flamer || kind == ArmKind.Drill);

        /// <summary>The kind a hero begins with.</summary>
        public static ArmKind KindOf(Hero hero, bool second)
        {
            switch (hero)
            {
                case Hero.Archer: return second ? ArmKind.Crossbow : ArmKind.Bow;
                case Hero.Mage: return second ? ArmKind.Wand : ArmKind.Staff;
                case Hero.Sapper: return ArmKind.Bomb;
                default: return second ? ArmKind.Hammer : ArmKind.Sword;
            }
        }

        /// <summary>Whose trade it is: blades of the warrior, what flies of the archer, powder of the sapper, magic of the mage.</summary>
        public static Hero TradeOf(ArmKind kind) => kind <= ArmKind.Whip || kind == ArmKind.Hoe ? Hero.Warrior : kind <= ArmKind.Boomerang ? Hero.Archer : kind <= ArmKind.Bomb ? Hero.Sapper : Hero.Mage;

        static Block Raw(Ore ore)
        {
            switch (ore)
            {
                case Ore.Copper: return Block.CopperOre;
                case Ore.Gold: return Block.GoldOre;
                case Ore.Iron: return Block.Iron;
                case Ore.Crystal: return Block.Crystal;
                case Ore.Basalt: return Block.Basalt;
                default: return Block.Stone;
            }
        }

        public static IReadOnlyList<(Block item, int count)> Cost(Block item)
        {
            ArmInfo info = Info(KindOf(item));
            Block raw = Raw(OreOf(item));
            return raw == info.With ? new[] { (raw, info.Price + info.More) } : new[] { (raw, info.Price), (info.With, info.More) };
        }

        public static Stock StockOf(Block thing)
        {
            if (Blocks.IsThing(thing))
                switch (Stuffs.Info(Blocks.StuffOf(thing)).Kind)
                {
                    case StuffKind.Wood: return Stock.Wood;
                    case StuffKind.Straw:
                    case StuffKind.Cloth:
                    case StuffKind.Hedge: return Stock.Leaf;
                    default: return Stock.Rock;
                }
            if (Blocks.IsLeaves(thing) || Blocks.IsPlant(thing) || thing == Block.Sapling || thing == Block.Crop || Crops.Sown(thing) != CropKind.None || Blocks.IsSapling(thing)) return Stock.Leaf;
            if (Blocks.IsTrunk(thing) || Blocks.IsDoor(thing) || Blocks.IsHatch(thing)) return Stock.Wood;
            switch (thing)
            {
                case Block.Growth:
                case Block.Thatch:
                case Block.Cloth:
                case Block.RedCap:
                case Block.BlueCap:
                case Block.Lightfruit: return Stock.Leaf;
                case Block.Grass:
                case Block.Dirt:
                case Block.Tilled:
                case Block.Gravel:
                case Block.Rubble:
                case Block.Sand:
                case Block.Clay:
                case Block.Snow:
                case Block.Mud:
                case Block.Moss:
                case Block.Mycelium:
                case Block.RedSand:
                case Block.Ash: return Stock.Soil;
                case Block.Timber:
                case Block.Support:
                case Block.Planks:
                case Block.Chest:
                case Block.Keg:
                case Block.Turret:
                case Block.Rail:
                case Block.Birch:
                case Block.Spruce:
                case Block.Cherry:
                case Block.Cactus:
                case Block.Stalk:
                case Block.Charwood:
                case Block.Shelf:
                case Block.Crate:
                case Block.Torch: return Stock.Wood;
                default: return Stock.Rock;
            }
        }

        /// <summary>What someone may have left behind in a chest at this depth.</summary>
        internal static Block Find(Random luck, Layer layer)
        {
            int best = layer >= Layer.Ember ? 6 : layer >= Layer.Crystal ? 5 : 4;
            while (true)
            {
                var kind = (ArmKind)luck.Next(Kinds);
                var ore = (Ore)luck.Next(Math.Max(1, best - 3), best);
                if (Fits(kind, ore)) return Of(kind, ore);
            }
        }
    }

    public sealed partial class Run
    {
        /// <summary>The tool or weapon a thing is for this hero, or null.</summary>
        public Arm? ArmOf(Block item)
        {
            if (item == Block.Pick) return new Arm(ArmKind.Pick, Arms.OfTier(PickTier), true);
            if (item == Block.Weapon) return new Arm(Arms.KindOf(Hero, Second), Arms.OfTier(WeaponTier), true);
            return Blocks.IsArm(item) ? new Arm(Arms.KindOf(item), Arms.OreOf(item)) : (Arm?)null;
        }

        /// <summary>The tool or weapon in the hand, or null.</summary>
        public Arm? Arm => ArmOf(items.Held);

        public bool CanSmith(Block item)
        {
            if (State != RunState.Playing || !Blocks.IsArm(item) || !Arms.Fits(Arms.KindOf(item), Arms.OreOf(item))) return false;
            foreach (var (thing, count) in Arms.Cost(item))
                if (Have(thing) < count) return false;
            return true;
        }

        /// <summary>Makes a tool or a weapon.</summary>
        public bool Smith(Block item)
        {
            if (!CanSmith(item)) return false;
            foreach (var (thing, count) in Arms.Cost(item)) Pay(thing, count);
            items[(int)item]++;
            return true;
        }

        /// <summary>Whether the tool in the hand takes the rock itself, and which.</summary>
        int RockTier => Arm is Arm arm && (arm.Kind == ArmKind.Pick || arm.Kind == ArmKind.Sledge || arm.Kind == ArmKind.Drill) ? arm.Own ? PickTier : Arms.Tier(arm.Ore) : 0;

        /// <summary>How many times as fast as the bare stone pickaxe the thing in the hand digs a block, or null when it is no better than a hand.</summary>
        float? DigPace(Block thing)
        {
            if (!(Arm is Arm arm) || arm.Group != ArmGroup.Tool) return null;
            if (arm.Own) return 1f + 0.6f * PickTier;
            float pace = Arms.Pace(arm.Ore);
            switch (arm.Kind)
            {
                case ArmKind.Pick: return pace;
                case ArmKind.Sledge: return pace * 0.45f;
                case ArmKind.Drill: return pace * (Oil > 0f ? 1.8f : 0.5f);
                case ArmKind.Hatchet: return Arms.StockOf(thing) == Stock.Wood ? pace * 2.6f : (float?)null;
                case ArmKind.Spade: return Arms.StockOf(thing) == Stock.Soil ? pace * 2.6f : (float?)null;
                case ArmKind.Hoe: return Arms.StockOf(thing) == Stock.Soil ? pace : (float?)null;
                default: return Arms.StockOf(thing) == Stock.Leaf ? pace * 3f : (float?)null;
            }
        }

        /// <summary>A sledge takes the rock around the block as well, a sickle all that grows around.</summary>
        void Widely(Cell c, Block thing, float hardness, int side)
        {
            if (!(Arm is Arm arm) || (arm.Kind != ArmKind.Sledge && arm.Kind != ArmKind.Sickle)) return;
            bool sickle = arm.Kind == ArmKind.Sickle;
            if (sickle && Arms.StockOf(thing) != Stock.Leaf) return;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if ((x == 0 && y == 0 && z == 0) || (!sickle && (side < 2 ? x : side < 4 ? y : z) != 0)) continue;
                Cell near = c + new Cell(x, y, z);
                if (!World.Contains(near)) continue;
                Block block = World.Get(near);
                if (block == Block.Air || !CanBreak(block)) continue;
                Stock stock = Arms.StockOf(World.Thing(near));
                // Nothing that somebody has put there, and nothing much harder than what was aimed at.
                bool takes = sickle ? stock == Stock.Leaf : (stock == Stock.Rock || stock == Stock.Soil) && Blocks.IsOpaque(block) && !Blocks.HasStuff(block)
                    && block != Block.Heart && block != Block.Hearth && block != Block.Vault && World.Hardness(near) <= hardness * 1.6f;
                if (!takes) continue;
                Break(near, block);
                Broken?.Invoke(near, block, false);
            }
        }
    }
}
