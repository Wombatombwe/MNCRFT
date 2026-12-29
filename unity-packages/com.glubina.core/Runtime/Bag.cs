using System;
using System.IO;

namespace Glubina.Core
{
    /// <summary>
    /// Everything carried, each kind in a place of its own: the first nine are the quick bar, one of them is in the hand.
    /// There is a place for every kind, so nothing is ever left behind for want of room.
    /// </summary>
    public sealed class Bag
    {
        public const int Quick = 9, Size = 54;
        // Before version 16 there was a row less.
        const int OldSize = 45;

        readonly int[] counts = new int[Blocks.Count];
        readonly Block[] places = new Block[Size];
        /// <summary>Where a kind lay last. What was used up and is found again goes back there.</summary>
        readonly int[] homes = new int[Blocks.Count];
        int chosen;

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
            throw new InvalidOperationException("There are more kinds of things than places.");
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
                case Block.Berries:
                case Block.Bush: return true;
                default: return false;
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

        static int Order(Block item) => (item == Block.Pick || item == Block.Weapon ? 0 : Run.Meal(item).food > 0f ? 1 : IsStuff(item) ? 2 : Blocks.IsTrap(item) || Blocks.IsMachine(item) || item == Block.Cart || item == Block.Pump ? 4 : 3) * 1000 + (int)item;

        internal void Write(BinaryWriter to)
        {
            foreach (Block item in places) to.Write((byte)item);
            foreach (int home in homes) to.Write((sbyte)home);
        }

        /// <summary>Reads where everything lies. How much there is has been read before.</summary>
        internal void Read(BinaryReader from, int known, int version)
        {
            for (int i = 0; i < (version < 16 ? OldSize : Size); i++) places[i] = (Block)from.ReadByte();
            for (int i = 0; i < known; i++)
            {
                int home = from.ReadSByte();
                homes[i] = home < Size ? home : -1;
            }
            for (int i = 1; i < counts.Length; i++)
                if (Array.FindAll(places, p => p == (Block)i).Length != (counts[i] > 0 ? 1 : 0)) throw new InvalidDataException("The bag is in disorder.");
            foreach (Block item in places)
                if ((int)item >= counts.Length) throw new InvalidDataException("Unknown things in the bag.");
        }
    }
}
