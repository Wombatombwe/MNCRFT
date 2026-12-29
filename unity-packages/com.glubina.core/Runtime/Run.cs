using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public enum RunState { Playing, Won, Lost }
    public enum Recipe { Supports, Torches, LampOil, IronPick, CrystalPick, IronWeapon, CrystalWeapon, Spikes, Kegs, Turret, Planks, Stew, Pump, Door, Hatches, Lever, Plates, Cord, Rails, Cart, Bricks, Shingles, Lamps }

    public enum Difficulty { Easy, Usual, Hard }

    /// <summary>One life in one world: what the player carries, the lamp, health and food.</summary>
    public sealed partial class Run
    {
        public const float MaxHealth = 100f;
        public const float MaxOil = 180f;
        public const float OilPerCoal = 60f;
        public const int LampLight = 10;
        public const int DarkBelow = 4;
        public const float DarkGrace = 6f;
        public const float DarkDamage = 6f;
        /// <summary>What it costs each second to stand on magma.</summary>
        public const float MagmaDamage = 9f;

        public readonly World World;
        public readonly LightMap Light;
        public readonly Fluids Fluids;

        readonly Bag items = new Bag();
        Cell mining;
        bool isMining;
        float mined;

        public RunState State { get; private set; } = RunState.Playing;
        public float Health { get; private set; } = MaxHealth;
        public float Oil { get; private set; } = MaxOil;
        public bool LampOn { get; private set; } = true;
        public int PickTier { get; private set; }
        public int WeaponTier { get; private set; }
        public Hero Hero { get; private set; }
        public int PerksTaken { get; private set; }
        /// <summary>The Heart cannot be taken while its Keeper lives.</summary>
        public bool HeartFree { get; private set; }
        /// <summary>Perks bought or found, on top of those for sieges.</summary>
        internal int Bonus { get; private set; }
        /// <summary>Shards found in the mine. They are paid when the run ends.</summary>
        public int Found { get; private set; }
        internal void GiveBonus() => Bonus++;
        internal void Find(int shards) => Found += shards;
        internal void Give(Block item, int count) => items[(int)item] += count;
        internal void FreeHeart() => HeartFree = true;
        readonly int[] perks = new int[Perks.Count];
        readonly int[] unlocks = new int[Legacy.Count];
        /// <summary>Whether the second weapon of the class is used: hammer, crossbow or wand.</summary>
        public bool Second { get; private set; }
        internal int Has(Unlock unlock) => unlocks[(int)unlock];
        public float HealthLimit => MaxHealth + 25f * Has(Perk.Vigour) + 10f * Has(Unlock.Toughness);
        public float OilLimit => MaxOil + 30f * Has(Unlock.DeepLamp);
        /// <summary>Part of an attacker's damage that gets through.</summary>
        public float Exposed => (Hero == Hero.Warrior ? 0.75f : 1f) * Less(Perk.Armour, 0.15f) * (Has(Relic.StoneHeart) ? Relics.Guard : 1f) * Harshness;
        /// <summary>The player's own setting. It may change at any moment and is not saved with the run.</summary>
        public Difficulty Difficulty { get; set; } = Difficulty.Usual;
        /// <summary>How hard enemies hit the player.</summary>
        internal float Harshness => Difficulty == Difficulty.Easy ? 0.5f : Difficulty == Difficulty.Hard ? 1.5f : 1f;
        /// <summary>How much more it takes to bring an enemy down.</summary>
        internal float Sturdiness => Difficulty == Difficulty.Easy ? 0.6f : Difficulty == Difficulty.Hard ? 1.4f : 1f;
        /// <summary>Seconds spent without enough light.</summary>
        public float InDark { get; private set; }
        /// <summary>Everything carried, and what is in the hand.</summary>
        public Bag Bag => items;
        /// <summary>0..1 progress on the block being mined.</summary>
        public float MiningProgress => isMining ? Math.Min(1f, mined / MineTime(World.Get(mining))) : 0f;

        public Run(World world)
        {
            World = world;
            Light = new LightMap(world);
            Fluids = new Fluids(world, Light);
            items[(int)Block.Weapon] = 1;
            items[(int)Block.Pick] = 1;
            items[(int)Block.Torch] = 8;
            items[(int)Block.Support] = 6;
            items.Chosen = 1;
        }

        /// <summary>Picks the class. Meant for the very start of a run.</summary>
        public void Become(Hero hero) => Hero = hero;

        /// <summary>Starts a run with everything bought so far. The run keeps its own copy, so later purchases do not change it.</summary>
        public bool Begin(Hero hero, bool second, Legacy legacy)
        {
            if (!legacy.Open(hero) || (second && !legacy.HasSecond(hero))) return false;
            Hero = hero;
            Second = second;
            for (int i = 0; i < unlocks.Length; i++) unlocks[i] = legacy.Level((Unlock)i);
            Health = HealthLimit;
            Oil = OilLimit;
            PickTier = Has(Unlock.IronPick);
            WeaponTier = Has(Unlock.IronWeapon);
            items[(int)Block.Support] += 3 * Has(Unlock.Satchel);
            items[(int)Block.Torch] += 4 * Has(Unlock.Satchel);
            items[(int)Block.Stew] += 2 * Has(Unlock.Pantry);
            return true;
        }

        public int Has(Perk perk) => perks[(int)perk];
        internal float Less(Perk perk, float each) => (float)Math.Pow(1f - each, Has(perk));
        internal float More(Perk perk, float each) => 1f + each * Has(perk);

        public bool Take(Perk perk)
        {
            Hero? hero = Perks.For(perk);
            if (State != RunState.Playing || Has(perk) >= Perks.Limit(perk) || (hero != null && hero != Hero)) return false;
            perks[(int)perk]++;
            PerksTaken++;
            if (perk == Perk.Vigour) Health += 25f;
            return true;
        }

        /// <summary>Spends lamp oil on a spell. False when there is not enough.</summary>
        internal bool Burn(float oil)
        {
            if (Oil < oil) return false;
            Oil -= oil;
            return true;
        }

        internal void Write(BinaryWriter to)
        {
            to.Write(Blocks.Count);
            for (int i = 0; i < Blocks.Count; i++) to.Write(items[i]);
            items.Write(to);
            to.Write((byte)State);
            to.Write(Health);
            to.Write(Oil);
            to.Write(LampOn);
            to.Write(PickTier);
            to.Write(WeaponTier);
            to.Write(InDark);
            to.Write((byte)Hero);
            to.Write(perks.Length);
            foreach (int count in perks) to.Write(count);
            to.Write(HeartFree);
            to.Write(Second);
            to.Write(unlocks.Length);
            foreach (int level in unlocks) to.Write(level);
            to.Write(Bonus);
            to.Write(Found);
            to.Write(Food);
            to.Write(Paid);
            to.Write(Pack.HasValue);
            to.Write(Pack ?? default);
            foreach (int count in packed) to.Write(count);
            WriteRelics(to);
        }

        internal static Run Read(BinaryReader from, World world, int version)
        {
            var run = new Run(world);
            int known = from.ReadInt32();
            if (known < 0 || known > Blocks.Count) throw new InvalidDataException("Unknown items.");
            for (int i = 0; i < known; i++) run.items[i] = from.ReadInt32();
            if (version >= 15) run.items.Read(from, known, version);
            run.State = (RunState)from.ReadByte();
            run.Health = from.ReadSingle();
            run.Oil = from.ReadSingle();
            run.LampOn = from.ReadBoolean();
            run.PickTier = from.ReadInt32();
            run.WeaponTier = from.ReadInt32();
            run.InDark = from.ReadSingle();
            // Until version 15 ceilings could fall in, and those about to were kept here: four numbers each.
            if (version < 15)
                for (int left = 4 * from.ReadInt32(); left > 0; left--) from.ReadInt32();
            // Before version 3 everyone was a warrior without perks.
            if (version < 3) return run;
            byte hero = from.ReadByte();
            int perks = from.ReadInt32();
            if (hero > (byte)Hero.Sapper || perks < 0 || perks > run.perks.Length) throw new InvalidDataException("Unknown hero.");
            run.Hero = (Hero)hero;
            for (int i = 0; i < perks; i++) run.PerksTaken += run.perks[i] = from.ReadInt32();
            run.HeartFree = version >= 4 && from.ReadBoolean();
            if (version < 5) return run;
            run.Second = from.ReadBoolean();
            Legacy.ReadLevels(from, run.unlocks);
            if (version < 6) return run;
            run.Bonus = from.ReadInt32();
            run.Found = from.ReadInt32();
            if (version < 8) return run;
            run.Food = from.ReadSingle();
            run.Paid = from.ReadInt32();
            bool pack = from.ReadBoolean();
            Cell at = from.ReadPlace(world, version);
            if (pack) run.Pack = at;
            for (int i = 0; i < known; i++) run.packed[i] = from.ReadInt32();
            if (version >= 16) run.ReadRelics(from);
            return run;
        }

        public int Count(Block item) => items[(int)item];
        public bool CanMine(Block block) => Blocks.Info(block).Tier >= 0 && PickTier >= Blocks.Info(block).Tier;
        /// <summary>Whether the thing in the hand can break a block. Without the pickaxe only what is soft enough for the first one gives way.</summary>
        public bool CanBreak(Block block) => CanMine(block) && (items.Held == Block.Pick || Blocks.Info(block).Tier == 0);
        const float ByHand = 2.5f, Soft = 0.3f;
        float MineTime(Block block)
        {
            float hardness = Blocks.Info(block).Hardness;
            return hardness * (items.Held == Block.Pick ? 1f / (1f + 0.6f * PickTier) : hardness > Soft ? ByHand : 1f) / More(Perk.Digger, 0.3f);
        }

        public int LightAt(Cell feet)
        {
            int level = Math.Max(Light.Level(feet), Light.Level(feet.Up));
            return LampOn ? Math.Max(level, LampLight) : level;
        }

        public void ToggleLamp() => LampOn = !LampOn && Oil > 0f;

        /// <summary>Call every frame the player keeps hitting a block. True when it breaks.</summary>
        public bool Mine(Cell c, float seconds)
        {
            Block block = World.Get(c);
            if (State != RunState.Playing || !CanBreak(block) || (block == Block.Heart && !HeartFree))
            {
                StopMining();
                return false;
            }
            if (!isMining || !mining.Equals(c))
            {
                mining = c;
                isMining = true;
                mined = 0f;
            }
            mined += seconds;
            if (mined < MineTime(block)) return false;

            StopMining();
            Break(c, block);
            Broken?.Invoke(c, block, false);
            return true;
        }

        /// <summary>Raised when the player has broken a block, by hand or with a blast.</summary>
        internal event Action<Cell, Block, bool> Broken;

        /// <summary>Breaks a block with an explosion. Only rock and earth the pickaxe could take, never what holds or lights a mine.</summary>
        internal bool Blast(Cell c)
        {
            Block block = World.Get(c);
            if (State != RunState.Playing || !World.Contains(c) || !CanMine(block)) return false;
            if (block == Block.Heart || block == Block.Hearth || block == Block.Vault || block == Block.Support || block == Block.Torch || block == Block.Chest || block == Block.Pump || Blocks.IsTrap(block) || Blocks.IsMachine(block)) return false;
            Break(c, block);
            Broken?.Invoke(c, block, true);
            return true;
        }

        /// <summary>Raised before the player takes a block that comes back to the bag.</summary>
        internal event Action<Cell> Taking;

        void Break(Cell c, Block block)
        {
            // The first pull takes only the berries.
            if (Pick(c)) return;
            Taking?.Invoke(c);
            World.Set(c, Block.Air);
            if (Blocks.IsDoor(block))
            {
                Cell half = block == Block.DoorTop || block == Block.OpenDoorTop ? c.Down : c.Up;
                if (Blocks.IsDoor(World.Get(half))) World.Set(half, Block.Air);
            }
            // Nothing that needs a floor can hang in the air.
            Block above = World.Get(c.Up);
            if (Blocks.NeedsFloor(above))
            {
                if (Pick(c.Up)) above = Block.Bush;
                Taking?.Invoke(c.Up);
                World.Set(c.Up, Block.Air);
                if (Blocks.IsDoor(above) && Blocks.IsDoor(World.Get(c.Up.Up))) World.Set(c.Up.Up, Block.Air);
                items[(int)Blocks.Item(above)]++;
            }
            if (block == Block.Chest) Loot(c);
            else if (block == Block.Crate) Unpack(c);
            else if (block == Block.Growth)
            {
                // Some of it is good wood.
                if ((c.GetHashCode() & 3) == 0) items[(int)Block.Timber]++;
            }
            else if (!Blocks.IsLeaves(block)) items[(int)Blocks.Item(block)]++;
            if (block == Block.Heart) State = RunState.Won;
        }

        // The place decides the find, so reloading a save cannot reroll it.
        void Loot(Cell c)
        {
            var luck = new Random(c.GetHashCode());
            items[(int)Block.Torch] += luck.Next(2, 5);
            items[(int)Block.Coal] += luck.Next(2, 5);
            items[(int)Block.Support] += luck.Next(2, 5);
            Layer layer = Generator.LayerAt(World, c.Y);
            items[(int)Block.Iron] += luck.Next(1, 4);
            if (layer >= Layer.Crystal) items[(int)Block.Crystal] += luck.Next(1, 4);
            // Whoever builds a house has more to hide.
            if (World.Endless && World.Land.RuinAt(c) != null)
            {
                items[(int)Block.Iron] += 2;
                items[(int)Block.Crystal] += luck.Next(1, 3);
                Find(1);
            }
            // At the end of old rails stands what once ran on them.
            foreach (Cell side in Cell.Sideways)
                if (World.Get(c + side) == Block.Rail)
                {
                    items[(int)Block.Cart]++;
                    break;
                }
        }

        public void StopMining()
        {
            isMining = false;
            mined = 0f;
        }

        /// <summary>Places a carried block. The player's own two cells are never filled.</summary>
        public bool Place(Cell c, Block block, Cell feet)
        {
            if (State != RunState.Playing || block == Block.Air || block == Block.Heart || block == Block.Vault || Blocks.IsItem(block)) return false;
            if (!World.Contains(c) || World.Get(c) != Block.Air || Count(block) == 0) return false;
            if (Blocks.IsSolid(block) && (c.Equals(feet) || c.Equals(feet.Up))) return false;
            // Aimed at the wall, a door still stands on the ground.
            if (block == Block.Door && !World.IsSolid(c.Down)) c = c.Down;
            if (block == Block.Door && (!World.Contains(c.Up) || World.Get(c) != Block.Air || World.Get(c.Up) != Block.Air || c.Up.Equals(feet) || c.Equals(feet) || c.Equals(feet.Up))) return false;
            if (Blocks.NeedsFloor(block) && Blocks.IsMachine(World.Get(c.Down))) return false;
            if (Blocks.NeedsFloor(block) && (!World.IsSolid(c.Down) || World.Water(c) > 1)) return false;
            if (Blocks.IsPlant(block) && !Generator.IsSoil(World.Get(c.Down))) return false;
            if (!TouchesSolid(c)) return false;
            items[(int)block]--;
            if (block == Block.Hearth) World.Hearth = c;
            World.Set(c, block);
            if (block == Block.Door) World.Set(c.Up, Block.DoorTop);
            return true;
        }

        bool TouchesSolid(Cell c)
        {
            foreach (Cell step in Cell.Neighbours)
                if (World.IsSolid(c + step)) return true;
            return false;
        }

        static (Block, int)[] Of(params (Block, int)[] things) => things;

        /// <summary>What a recipe takes, what comes of it and how many. Oil and better tools leave no new thing, so there made is 0.</summary>
        static readonly ((Block item, int count)[] cost, Block thing, int made)[] Recipes =
        {
            (Of((Block.Timber, 1)), Block.Support, 3),
            (Of((Block.Timber, 1), (Block.Coal, 1)), Block.Torch, 4),
            (Of((Block.Coal, 1)), Block.Air, 0),
            (Of((Block.Iron, 3), (Block.Timber, 1)), Block.Pick, 0),
            (Of((Block.Crystal, 3), (Block.Timber, 1)), Block.Pick, 0),
            (Of((Block.Iron, 4), (Block.Timber, 1)), Block.Weapon, 0),
            (Of((Block.Crystal, 4), (Block.Timber, 1)), Block.Weapon, 0),
            (Of((Block.Iron, 1), (Block.Timber, 1)), Block.Spikes, 3),
            (Of((Block.Coal, 3), (Block.Timber, 1)), Block.Keg, 2),
            (Of((Block.Iron, 4), (Block.Timber, 2)), Block.Turret, 1),
            (Of((Block.Timber, 1)), Block.Planks, 4),
            (Of((Block.Mushroom, 2), (Block.Berries, 2)), Block.Stew, 1),
            (Of((Block.Iron, 3), (Block.Timber, 2)), Block.Pump, 1),
            (Of((Block.Timber, 2)), Block.Door, 1),
            (Of((Block.Timber, 2), (Block.Iron, 1)), Block.Hatch, 2),
            (Of((Block.Timber, 1), (Block.Stone, 1)), Block.Lever, 1),
            (Of((Block.Stone, 2), (Block.Iron, 1)), Block.Plate, 2),
            (Of((Block.Iron, 1)), Block.Cord, 12),
            (Of((Block.Iron, 2), (Block.Timber, 1)), Block.Rail, 16),
            (Of((Block.Iron, 4), (Block.Timber, 1)), Block.Cart, 1),
            (Of((Block.Stone, 4)), Block.Bricks, 4),
            (Of((Block.Slate, 2)), Block.Shingles, 4),
            (Of((Block.Iron, 1), (Block.Coal, 1)), Block.Lamp, 2)
        };

        public static IReadOnlyList<(Block item, int count)> Cost(Recipe recipe) => Recipes[(int)recipe].cost;
        public static (Block thing, int made) Made(Recipe recipe) => (Recipes[(int)recipe].thing, Recipes[(int)recipe].made);

        /// <summary>Whether a recipe makes sense now, apart from what it takes.</summary>
        public bool Useful(Recipe recipe)
        {
            switch (recipe)
            {
                case Recipe.LampOil: return Oil < OilLimit;
                case Recipe.IronPick: return PickTier == 0;
                case Recipe.CrystalPick: return PickTier == 1;
                case Recipe.IronWeapon: return WeaponTier == 0;
                case Recipe.CrystalWeapon: return WeaponTier == 1;
                case Recipe.Stew: return ByFire;
                default: return true;
            }
        }

        public bool CanCraft(Recipe recipe)
        {
            if (State != RunState.Playing || !Useful(recipe)) return false;
            foreach (var (item, count) in Recipes[(int)recipe].cost)
                if (Count(item) < count) return false;
            return true;
        }

        public bool Craft(Recipe recipe)
        {
            if (!CanCraft(recipe)) return false;
            var (cost, thing, made) = Recipes[(int)recipe];
            foreach (var (item, count) in cost) items[(int)item] -= count;
            if (made > 0) items[(int)thing] += made;
            else if (recipe == Recipe.LampOil) Oil = Math.Min(OilLimit, Oil + OilPerCoal);
            else if (thing == Block.Pick) PickTier++;
            else WeaponTier++;
            return true;
        }

        /// <summary>Rest by the fire.</summary>
        public void Rest(float health, float oil)
        {
            if (State != RunState.Playing) return;
            Health = Math.Min(HealthLimit, Health + health);
            Oil = Math.Min(OilLimit, Oil + oil);
        }

        public void Lose()
        {
            if (State == RunState.Playing) State = RunState.Lost;
        }

        public void Damage(float amount)
        {
            if (State != RunState.Playing || amount <= 0f) return;
            Health = Math.Max(0f, Health - amount);
            unhurt = 0f;
            if (Health <= 0f) State = RunState.Lost;
        }

        public void Tick(float seconds, Cell feet)
        {
            if (State != RunState.Playing) return;

            Live(seconds);
            Fluids.Tick(seconds);

            if (LampOn)
            {
                Oil = Math.Max(0f, Oil - seconds * Less(Perk.ThriftyLamp, 0.25f) * (Has(Relic.GeodeEye) ? Relics.Thrift : 1f));
                if (Oil <= 0f) LampOn = false;
            }

            if (World.Get(feet.Down) == Block.Magma && !Has(Relic.ColdFlame)) Damage(MagmaDamage * seconds);

            // The great caverns have a light of their own.
            if (LightAt(feet) < DarkBelow && !(World.Endless && World.Land.DeepAt(feet) != Biome.Rock))
            {
                InDark += seconds;
                if (InDark > DarkGrace) Damage(DarkDamage * seconds);
            }
            else
            {
                InDark = 0f;
            }
        }
    }
}
