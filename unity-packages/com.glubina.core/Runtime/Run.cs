using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public enum RunState { Playing, Won, Lost }
    public enum Recipe { Supports, Torches, LampOil, IronPick, CrystalPick, IronWeapon, CrystalWeapon, Spikes, Kegs, Turret, Planks, Stew, Pump, Door, Hatches, Lever, Plates, Cord, Rails, Cart }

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
        public const float HitDamage = 30f;
        /// <summary>What it costs each second to stand on magma.</summary>
        public const float MagmaDamage = 9f;

        public readonly World World;
        public readonly LightMap Light;
        public readonly Fluids Fluids;
        public readonly CaveIn CaveIn;

        readonly int[] items = new int[Blocks.Count];
        readonly List<Fall> falls = new List<Fall>();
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
        public float Exposed => (Hero == Hero.Warrior ? 0.75f : 1f) * Less(Perk.Armour, 0.15f) * Harshness;
        /// <summary>The player's own setting. It may change at any moment and is not saved with the run.</summary>
        public Difficulty Difficulty { get; set; } = Difficulty.Usual;
        /// <summary>How hard enemies hit the player.</summary>
        internal float Harshness => Difficulty == Difficulty.Easy ? 0.5f : Difficulty == Difficulty.Hard ? 1.5f : 1f;
        /// <summary>How much more it takes to bring an enemy down.</summary>
        internal float Sturdiness => Difficulty == Difficulty.Easy ? 0.6f : Difficulty == Difficulty.Hard ? 1.4f : 1f;
        /// <summary>Seconds spent without enough light.</summary>
        public float InDark { get; private set; }
        /// <summary>Blocks that fell during the last tick.</summary>
        public IReadOnlyList<Fall> Falls => falls;
        /// <summary>0..1 progress on the block being mined.</summary>
        public float MiningProgress => isMining ? Math.Min(1f, mined / MineTime(World.Get(mining))) : 0f;

        public Run(World world)
        {
            World = world;
            Light = new LightMap(world);
            CaveIn = new CaveIn(world);
            Fluids = new Fluids(world, Light);
            items[(int)Block.Support] = 6;
            items[(int)Block.Torch] = 8;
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
            to.Write(items.Length);
            foreach (int count in items) to.Write(count);
            to.Write((byte)State);
            to.Write(Health);
            to.Write(Oil);
            to.Write(LampOn);
            to.Write(PickTier);
            to.Write(WeaponTier);
            to.Write(InDark);
            CaveIn.Write(to);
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
        }

        internal static Run Read(BinaryReader from, World world, int version)
        {
            var run = new Run(world);
            int known = from.ReadInt32();
            if (known < 0 || known > run.items.Length) throw new InvalidDataException("Unknown items.");
            for (int i = 0; i < run.items.Length; i++) run.items[i] = i < known ? from.ReadInt32() : 0;
            run.State = (RunState)from.ReadByte();
            run.Health = from.ReadSingle();
            run.Oil = from.ReadSingle();
            run.LampOn = from.ReadBoolean();
            run.PickTier = from.ReadInt32();
            run.WeaponTier = from.ReadInt32();
            run.InDark = from.ReadSingle();
            run.CaveIn.Read(from);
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
            return run;
        }

        public int Count(Block item) => items[(int)item];
        public bool CanMine(Block block) => Blocks.Info(block).Tier >= 0 && PickTier >= Blocks.Info(block).Tier;
        float MineTime(Block block) => Blocks.Info(block).Hardness / ((1f + 0.6f * PickTier) * More(Perk.Digger, 0.3f));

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
            if (State != RunState.Playing || !CanMine(block) || (block == Block.Heart && !HeartFree))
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
            if (State != RunState.Playing || block == Block.Air || block == Block.Heart || Blocks.IsItem(block)) return false;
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

        public bool CanCraft(Recipe recipe)
        {
            if (State != RunState.Playing) return false;
            switch (recipe)
            {
                case Recipe.Supports: return Has(Block.Timber, 1);
                case Recipe.Torches: return Has(Block.Timber, 1) && Has(Block.Coal, 1);
                case Recipe.LampOil: return Has(Block.Coal, 1) && Oil < OilLimit;
                case Recipe.IronPick: return PickTier == 0 && Has(Block.Iron, 3) && Has(Block.Timber, 1);
                case Recipe.CrystalPick: return PickTier == 1 && Has(Block.Crystal, 3) && Has(Block.Timber, 1);
                case Recipe.IronWeapon: return WeaponTier == 0 && Has(Block.Iron, 4) && Has(Block.Timber, 1);
                case Recipe.CrystalWeapon: return WeaponTier == 1 && Has(Block.Crystal, 4) && Has(Block.Timber, 1);
                case Recipe.Spikes: return Has(Block.Iron, 1) && Has(Block.Timber, 1);
                case Recipe.Kegs: return Has(Block.Coal, 3) && Has(Block.Timber, 1);
                case Recipe.Turret: return Has(Block.Iron, 4) && Has(Block.Timber, 2);
                case Recipe.Planks: return Has(Block.Timber, 1);
                case Recipe.Stew: return ByFire && Has(Block.Mushroom, 2) && Has(Block.Berries, 2);
                case Recipe.Pump: return Has(Block.Iron, 3) && Has(Block.Timber, 2);
                case Recipe.Door: return Has(Block.Timber, 2);
                case Recipe.Hatches: return Has(Block.Timber, 2) && Has(Block.Iron, 1);
                case Recipe.Lever: return Has(Block.Timber, 1) && Has(Block.Stone, 1);
                case Recipe.Plates: return Has(Block.Stone, 2) && Has(Block.Iron, 1);
                case Recipe.Cord: return Has(Block.Iron, 1);
                case Recipe.Rails: return Has(Block.Iron, 2) && Has(Block.Timber, 1);
                case Recipe.Cart: return Has(Block.Iron, 4) && Has(Block.Timber, 1);
                default: return false;
            }
        }

        public bool Craft(Recipe recipe)
        {
            if (!CanCraft(recipe)) return false;
            switch (recipe)
            {
                case Recipe.Supports:
                    items[(int)Block.Timber]--;
                    items[(int)Block.Support] += 3;
                    break;
                case Recipe.Torches:
                    items[(int)Block.Timber]--;
                    items[(int)Block.Coal]--;
                    items[(int)Block.Torch] += 4;
                    break;
                case Recipe.LampOil:
                    items[(int)Block.Coal]--;
                    Oil = Math.Min(OilLimit, Oil + OilPerCoal);
                    break;
                case Recipe.IronPick:
                    items[(int)Block.Iron] -= 3;
                    items[(int)Block.Timber]--;
                    PickTier = 1;
                    break;
                case Recipe.CrystalPick:
                    items[(int)Block.Crystal] -= 3;
                    items[(int)Block.Timber]--;
                    PickTier = 2;
                    break;
                case Recipe.IronWeapon:
                    items[(int)Block.Iron] -= 4;
                    items[(int)Block.Timber]--;
                    WeaponTier = 1;
                    break;
                case Recipe.CrystalWeapon:
                    items[(int)Block.Crystal] -= 4;
                    items[(int)Block.Timber]--;
                    WeaponTier = 2;
                    break;
                case Recipe.Spikes:
                    items[(int)Block.Iron]--;
                    items[(int)Block.Timber]--;
                    items[(int)Block.Spikes] += 3;
                    break;
                case Recipe.Kegs:
                    items[(int)Block.Coal] -= 3;
                    items[(int)Block.Timber]--;
                    items[(int)Block.Keg] += 2;
                    break;
                case Recipe.Turret:
                    items[(int)Block.Iron] -= 4;
                    items[(int)Block.Timber] -= 2;
                    items[(int)Block.Turret]++;
                    break;
                case Recipe.Planks:
                    items[(int)Block.Timber]--;
                    items[(int)Block.Planks] += 4;
                    break;
                case Recipe.Stew:
                    items[(int)Block.Mushroom] -= 2;
                    items[(int)Block.Berries] -= 2;
                    items[(int)Block.Stew]++;
                    break;
                case Recipe.Pump:
                    items[(int)Block.Iron] -= 3;
                    items[(int)Block.Timber] -= 2;
                    items[(int)Block.Pump]++;
                    break;
                case Recipe.Door:
                    Pay(Block.Timber, 2, Block.Air, 0, Block.Door, 1);
                    break;
                case Recipe.Hatches:
                    Pay(Block.Timber, 2, Block.Iron, 1, Block.Hatch, 2);
                    break;
                case Recipe.Lever:
                    Pay(Block.Timber, 1, Block.Stone, 1, Block.Lever, 1);
                    break;
                case Recipe.Plates:
                    Pay(Block.Stone, 2, Block.Iron, 1, Block.Plate, 2);
                    break;
                case Recipe.Cord:
                    Pay(Block.Iron, 1, Block.Air, 0, Block.Cord, 12);
                    break;
                case Recipe.Rails:
                    Pay(Block.Iron, 2, Block.Timber, 1, Block.Rail, 16);
                    break;
                case Recipe.Cart:
                    Pay(Block.Iron, 4, Block.Timber, 1, Block.Cart, 1);
                    break;
            }
            return true;
        }

        void Pay(Block first, int firstCount, Block second, int secondCount, Block made, int count)
        {
            items[(int)first] -= firstCount;
            items[(int)second] -= secondCount;
            items[(int)made] += count;
        }

        bool Has(Block block, int count) => items[(int)block] >= count;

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
            falls.Clear();
            if (State != RunState.Playing) return;

            Live(seconds);
            CaveIn.Tick(seconds, falls);
            Fluids.Tick(seconds);
            foreach (Fall fall in falls)
            {
                Cell head = feet.Up;
                bool sameColumn = fall.From.X == feet.X && fall.From.Z == feet.Z;
                if (sameColumn && fall.From.Y > feet.Y && fall.To.Y <= head.Y) Damage(HitDamage);
            }

            if (LampOn)
            {
                Oil = Math.Max(0f, Oil - seconds * Less(Perk.ThriftyLamp, 0.25f));
                if (Oil <= 0f) LampOn = false;
            }

            if (World.Get(feet.Down) == Block.Magma) Damage(MagmaDamage * seconds);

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
