using System;
using System.IO;

namespace Glubina.Core
{
    /// <summary>
    /// Everything carried, each kind in a place of its own: the first nine are the quick bar, one of them is in the hand.
    /// When all places are taken the bag grows by a row, so nothing is ever left behind for want of room.
    /// </summary>
    public sealed class Bag
    {
        public const int Quick = 9, Least = 54;
        // Before version 16 there was a row less.
        const int OldSize = 45;

        readonly int[] counts = new int[Blocks.Kinds];
        Block[] places = new Block[Least];
        /// <summary>Where a kind lay last. What was used up and is found again goes back there.</summary>
        readonly int[] homes = new int[Blocks.Kinds];
        int chosen;

        /// <summary>How many places there are now.</summary>
        public int Size => places.Length;

        /// <summary>Raised when something has come in: what, and how many.</summary>
        public event Action<Block, int> Gained;

        internal Bag()
        {
            for (int i = 0; i < homes.Length; i++) homes[i] = -1;
        }

        /// <summary>What lies in a place, or Air.</summary>
        public Block At(int place) => places[place];
        /// <summary>The place in the quick bar whose thing is in the hand.</summary>
        public int Chosen
        {
            get => chosen;
            set => chosen = (value % Quick + Quick) % Quick;
        }
        public Block Held => places[chosen];

        /// <summary>The place of a kind, or -1.</summary>
        public int Find(Block item) => item == Block.Air ? -1 : Array.IndexOf(places, item);

        internal int this[int item]
        {
            get => counts[item];
            set
            {
                int before = counts[item];
                counts[item] = value;
                if (before <= 0 && value > 0) Settle((Block)item);
                else if (before > 0 && value <= 0) places[Find((Block)item)] = Block.Air;
                if (value > before) Gained?.Invoke((Block)item, value - before);
            }
        }

        /// <summary>Takes back what was worn. That is no find, so nothing is raised.</summary>
        internal void Return(Block item)
        {
            if (counts[(int)item]++ <= 0) Settle(item);
        }

        void Settle(Block item)
        {
            int home = homes[(int)item];
            if (home < 0 || places[home] != Block.Air) home = Free(item);
            Put(item, home);
        }

        void Put(Block item, int place)
        {
            places[place] = item;
            if (item != Block.Air) homes[(int)item] = place;
        }

        // What one works with comes to the hand, what one works from goes below.
        int Free(Block item)
        {
            for (int i = IsStuff(item) ? Quick : 0; i < Size; i++)
                if (places[i] == Block.Air) return i;
            for (int i = 0; i < Quick; i++)
                if (places[i] == Block.Air) return i;
            Array.Resize(ref places, places.Length + Quick);
            return places.Length - Quick;
        }

        /// <summary>Raw stuff, which is rarely wanted in the hand.</summary>
        public static bool IsStuff(Block item)
        {
            switch (item)
            {
                case Block.Gravel:
                case Block.Rubble:
                case Block.Timber:
                case Block.Coal:
                case Block.Iron:
                case Block.Crystal:
                case Block.Slate:
                case Block.Basalt:
                case Block.Heart:
                case Block.Vault:
                case Block.Meat:
                case Block.Hide:
                case Block.Berries:
                case Block.CopperOre:
                case Block.GoldOre:
                case Block.Amethyst:
                case Block.Birch:
                case Block.Spruce:
                case Block.Cherry:
                case Block.Charwood:
                case Block.Stalk:
                case Block.Maple:
                case Block.Acacia:
                case Block.Palm:
                case Block.Redwood:
                case Block.Bamboo:
                case Block.SilverOre:
                case Block.RubyOre:
                case Block.EmeraldOre:
                case Block.Compost:
                case Block.EtherFeed:
                case Block.Branch:
                case Block.Bush: return true;
                default: return Blocks.IsArmour(item) || Crops.FruitOf(item) != CropKind.None;
            }
        }

        /// <summary>Lets two places change what they hold.</summary>
        public void Swap(int a, int b)
        {
            (Block first, Block second) = (places[a], places[b]);
            Put(first, b);
            Put(second, a);
        }

        /// <summary>From the quick bar to the first free place below, or the other way round.</summary>
        public bool Move(int from)
        {
            if (places[from] == Block.Air) return false;
            for (int i = from < Quick ? Quick : 0; i < (from < Quick ? Size : Quick); i++)
            {
                if (places[i] != Block.Air) continue;
                Swap(from, i);
                return true;
            }
            return false;
        }

        /// <summary>Puts everything under the quick bar in order.</summary>
        public void Sort()
        {
            var things = new System.Collections.Generic.List<Block>();
            for (int i = Quick; i < Size; i++)
                if (places[i] != Block.Air) things.Add(places[i]);
            things.Sort((a, b) => Order(a).CompareTo(Order(b)));
            for (int i = Quick; i < Size; i++) Put(i - Quick < things.Count ? things[i - Quick] : Block.Air, i);
        }

        static int Order(Block item) => (item == Block.Pick || item == Block.Weapon ? 0 : Run.Meal(item).food > 0f ? 1 : Blocks.IsArmour(item) || Blocks.IsArm(item) ? 0 : IsStuff(item) ? 2 : Blocks.IsTrap(item) || Blocks.IsMachine(item) || item == Block.Cart || item == Block.Pump ? 4 : 3) * 10000 + (int)item;

        internal void Write(BinaryWriter to)
        {
            to.Write(places.Length);
            foreach (Block item in places) to.Write((ushort)item);
            foreach (int home in homes) to.Write((short)home);
        }

        /// <summary>Reads where everything lies. How much there is has been read before.</summary>
        internal void Read(BinaryReader from, int known, int version)
        {
            int size = version < 16 ? OldSize : version < 17 ? Least : from.ReadInt32();
            if (size > Least)
            {
                if (size > Blocks.Kinds + Quick || size % Quick != 0) throw new InvalidDataException("Bad bag.");
                places = new Block[size];
            }
            else if (size < 0) throw new InvalidDataException("Bad bag.");
            for (int i = 0; i < size; i++) places[i] = (Block)(version < 17 ? from.ReadByte() : from.ReadUInt16());
            for (int i = 0; i < known; i++)
            {
                int home = version < 17 ? from.ReadSByte() : from.ReadInt16();
                homes[i] = home < Size ? home : -1;
            }
            var lies = new int[counts.Length];
            foreach (Block item in places)
            {
                if ((int)item >= counts.Length) throw new InvalidDataException("Unknown things in the bag.");
                lies[(int)item]++;
            }
            for (int i = 1; i < counts.Length; i++)
                if (lies[i] != (counts[i] > 0 ? 1 : 0)) throw new InvalidDataException("The bag is in disorder.");
        }
    }
}
