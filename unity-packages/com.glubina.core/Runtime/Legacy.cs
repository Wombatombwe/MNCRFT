using System;
using System.IO;

namespace Glubina.Core
{
    /// <summary>What shards buy between runs. Saved by number: add new ones at the end.</summary>
    public enum Unlock : byte
    {
        Sapper, Hammer, Crossbow, Wand, Toughness, Satchel, DeepLamp, Pantry, IronPick, IronWeapon, Gift
    }

    /// <summary>What stays with the player from run to run: shards and what they have bought.</summary>
    public sealed class Legacy
    {
        public const int Count = 11;
        const uint Magic = 0x474C4C47; // "GLLG"
        const int Version = 1;

        static readonly int[][] Prices =
        {
            new[] { 60 }, new[] { 40 }, new[] { 40 }, new[] { 40 }, new[] { 20, 40, 60 }, new[] { 15, 30 },
            new[] { 15, 30 }, new[] { 25, 50 }, new[] { 50 }, new[] { 70 }, new[] { 100 }
        };

        readonly int[] levels = new int[Count];

        public int Shards { get; private set; }
        public int Runs { get; private set; }
        public int Wins { get; private set; }

        public int Level(Unlock unlock) => levels[(int)unlock];
        public static int Limit(Unlock unlock) => Prices[(int)unlock].Length;
        /// <summary>Price of the next level, or null when there is nothing left to buy.</summary>
        public int? Price(Unlock unlock) => Level(unlock) < Limit(unlock) ? Prices[(int)unlock][Level(unlock)] : (int?)null;
        public bool CanBuy(Unlock unlock) => Price(unlock) is int price && price <= Shards;

        public bool Buy(Unlock unlock)
        {
            if (!CanBuy(unlock)) return false;
            Shards -= Price(unlock).Value;
            levels[(int)unlock]++;
            return true;
        }

        public bool Open(Hero hero) => hero != Hero.Sapper || Level(Unlock.Sapper) > 0;

        /// <summary>The second weapon of a class, or null when it has none.</summary>
        public static Unlock? Second(Hero hero)
        {
            switch (hero)
            {
                case Hero.Warrior: return Unlock.Hammer;
                case Hero.Archer: return Unlock.Crossbow;
                case Hero.Mage: return Unlock.Wand;
                default: return null;
            }
        }

        public bool HasSecond(Hero hero) => Second(hero) is Unlock weapon && Level(weapon) > 0;

        /// <summary>
        /// Shards everything done in a world is worth: each horde more than the one before,
        /// one for every ten metres down, and a lot for the Keeper and the Heart.
        /// </summary>
        public static int Worth(int beaten, float depth, bool keeperBeaten, bool won)
        {
            int shards = Math.Max(0, (int)(depth / 10f)) + (keeperBeaten ? 40 : 0) + (won ? 40 : 0);
            for (int i = 1; i <= beaten; i++) shards += 8 + 2 * Math.Min(i, 6);
            return shards;
        }

        /// <summary>Keeps shards earned in a world that goes on.</summary>
        public void Earn(int shards) => Shards += shards;

        /// <summary>Counts a world that is left and keeps its last shards.</summary>
        public void Finish(int shards, bool won)
        {
            Shards += shards;
            Runs++;
            if (won) Wins++;
        }

        public byte[] ToBytes()
        {
            var content = new MemoryStream();
            using (var to = new BinaryWriter(content))
            {
                to.Write(Shards);
                to.Write(Runs);
                to.Write(Wins);
                to.Write(levels.Length);
                foreach (int level in levels) to.Write(level);
            }
            return Sealed.Pack(Magic, Version, content.ToArray());
        }

        /// <summary>Throws <see cref="InvalidDataException"/> when the file is damaged or from a newer game.</summary>
        public static Legacy FromBytes(byte[] file)
        {
            byte[] content = Sealed.Unpack(Magic, 1, Version, file, out _);
            try
            {
                using var from = new BinaryReader(new MemoryStream(content));
                var legacy = new Legacy { Shards = from.ReadInt32(), Runs = from.ReadInt32(), Wins = from.ReadInt32() };
                ReadLevels(from, legacy.levels);
                if (legacy.Shards < 0) throw new InvalidDataException("Bad shards.");
                return legacy;
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("The file is cut short.", e);
            }
        }

        internal static void ReadLevels(BinaryReader from, int[] levels)
        {
            int known = from.ReadInt32();
            if (known < 0 || known > levels.Length) throw new InvalidDataException("Unknown unlocks.");
            for (int i = 0; i < known; i++)
            {
                levels[i] = from.ReadInt32();
                if (levels[i] < 0 || levels[i] > Prices[i].Length) throw new InvalidDataException("Bad unlock.");
            }
        }
    }
}
