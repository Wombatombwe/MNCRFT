using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    public enum RunState { Playing, Won, Lost }
    public enum Recipe { Supports, Torches, LampOil, IronPick, CrystalPick, IronSword, CrystalSword }

    /// <summary>One descent: what the player carries, the lamp, health, and how it ends.</summary>
    public sealed class Run
    {
        public const float MaxHealth = 100f;
        public const float MaxOil = 180f;
        public const float OilPerCoal = 60f;
        public const int LampLight = 10;
        public const int DarkBelow = 4;
        public const float DarkGrace = 6f;
        public const float DarkDamage = 6f;
        public const float HitDamage = 30f;

        public readonly World World;
        public readonly LightMap Light;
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
        public int SwordTier { get; private set; }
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
            items[(int)Block.Support] = 6;
            items[(int)Block.Torch] = 8;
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
            to.Write(SwordTier);
            to.Write(InDark);
            CaveIn.Write(to);
        }

        internal static Run Read(BinaryReader from, World world)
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
            run.SwordTier = from.ReadInt32();
            run.InDark = from.ReadSingle();
            run.CaveIn.Read(from);
            return run;
        }

        public int Count(Block item) => items[(int)item];
        public bool CanMine(Block block) => Blocks.Info(block).Tier >= 0 && PickTier >= Blocks.Info(block).Tier;
        float MineTime(Block block) => Blocks.Info(block).Hardness / (1f + 0.6f * PickTier);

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
            if (State != RunState.Playing || !CanMine(block))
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
            World.Set(c, Block.Air);
            // A torch cannot hang in the air.
            if (World.Get(c.Up) == Block.Torch)
            {
                World.Set(c.Up, Block.Air);
                items[(int)Block.Torch]++;
            }
            if (block == Block.Chest) Loot(c);
            else if (block != Block.Leaves) items[(int)(block == Block.Grass ? Block.Dirt : block)]++;
            if (block == Block.Heart) State = RunState.Won;
            return true;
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
        }

        public void StopMining()
        {
            isMining = false;
            mined = 0f;
        }

        /// <summary>Places a carried block. The player's own two cells are never filled.</summary>
        public bool Place(Cell c, Block block, Cell feet)
        {
            if (State != RunState.Playing || block == Block.Air || block == Block.Heart) return false;
            if (!World.Contains(c) || World.Get(c) != Block.Air || Count(block) == 0) return false;
            if (Blocks.IsSolid(block) && (c.Equals(feet) || c.Equals(feet.Up))) return false;
            if (block == Block.Torch && !World.IsSolid(c.Down)) return false;
            if (!TouchesSolid(c)) return false;
            items[(int)block]--;
            World.Set(c, block);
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
                case Recipe.LampOil: return Has(Block.Coal, 1) && Oil < MaxOil;
                case Recipe.IronPick: return PickTier == 0 && Has(Block.Iron, 3) && Has(Block.Timber, 1);
                case Recipe.CrystalPick: return PickTier == 1 && Has(Block.Crystal, 3) && Has(Block.Timber, 1);
                case Recipe.IronSword: return SwordTier == 0 && Has(Block.Iron, 4) && Has(Block.Timber, 1);
                case Recipe.CrystalSword: return SwordTier == 1 && Has(Block.Crystal, 4) && Has(Block.Timber, 1);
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
                    Oil = Math.Min(MaxOil, Oil + OilPerCoal);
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
                case Recipe.IronSword:
                    items[(int)Block.Iron] -= 4;
                    items[(int)Block.Timber]--;
                    SwordTier = 1;
                    break;
                case Recipe.CrystalSword:
                    items[(int)Block.Crystal] -= 4;
                    items[(int)Block.Timber]--;
                    SwordTier = 2;
                    break;
            }
            return true;
        }

        bool Has(Block block, int count) => items[(int)block] >= count;

        /// <summary>Rest by the fire.</summary>
        public void Rest(float health, float oil)
        {
            if (State != RunState.Playing) return;
            Health = Math.Min(MaxHealth, Health + health);
            Oil = Math.Min(MaxOil, Oil + oil);
        }

        public void Lose()
        {
            if (State == RunState.Playing) State = RunState.Lost;
        }

        public void Damage(float amount)
        {
            if (State != RunState.Playing || amount <= 0f) return;
            Health = Math.Max(0f, Health - amount);
            if (Health <= 0f) State = RunState.Lost;
        }

        public void Tick(float seconds, Cell feet)
        {
            falls.Clear();
            if (State != RunState.Playing) return;

            CaveIn.Tick(seconds, falls);
            foreach (Fall fall in falls)
            {
                Cell head = feet.Up;
                bool sameColumn = fall.From.X == feet.X && fall.From.Z == feet.Z;
                if (sameColumn && fall.From.Y > feet.Y && fall.To.Y <= head.Y) Damage(HitDamage);
            }

            if (LampOn)
            {
                Oil = Math.Max(0f, Oil - seconds);
                if (Oil <= 0f) LampOn = false;
            }

            if (LightAt(feet) < DarkBelow)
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
