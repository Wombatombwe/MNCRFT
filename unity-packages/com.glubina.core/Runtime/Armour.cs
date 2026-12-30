using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>What armour is made of. Each kind worn whole does something of its own, see <see cref="Run.Suited"/>.</summary>
    public enum Mail : byte { Hide, Copper, Gold, Iron, Crystal, Basalt }

    /// <summary>Where a piece of armour is worn.</summary>
    public enum Slot : byte { Helm, Chest, Legs, Boots }

    /// <summary>The pieces of armour: things of the bag that can be put on.</summary>
    public static class Armours
    {
        public const int Mails = 6, Slots = 4, Count = Mails * Slots;
        /// <summary>The noise of digging in hide, blasts in basalt, and spores in copper are so many times as strong.</summary>
        public const float Quiet = 0.5f, Blunt = 0.5f, Filter = 0.4f;
        /// <summary>Crystal gives back this part of a blow.</summary>
        public const float Thorns = 0.5f;

        // By Mail and by Slot.
        static readonly int[,] guards = { { 2, 4, 3, 1 }, { 3, 6, 4, 3 }, { 3, 6, 4, 3 }, { 5, 10, 6, 4 }, { 6, 13, 8, 5 }, { 8, 16, 10, 6 } };
        static readonly int[,] prices = { { 2, 4, 3, 2 }, { 4, 6, 5, 3 }, { 4, 6, 5, 3 }, { 3, 5, 4, 2 }, { 4, 6, 5, 3 }, { 10, 16, 12, 8 } };

        public static Block Of(Mail mail, Slot slot) => (Block)((int)Blocks.FirstArmour + (int)mail * Slots + (int)slot);
        public static Mail MailOf(Block piece) => (Mail)(((int)piece - Blocks.FirstArmour) / Slots);
        public static Slot SlotOf(Block piece) => (Slot)(((int)piece - Blocks.FirstArmour) % Slots);

        /// <summary>Of a hundred points of a blow so many are kept off.</summary>
        public static int Guard(Block piece) => Blocks.IsArmour(piece) ? guards[(int)MailOf(piece), (int)SlotOf(piece)] : 0;

        static Block Raw(Mail mail)
        {
            switch (mail)
            {
                case Mail.Hide: return Block.Hide;
                case Mail.Copper: return Block.CopperOre;
                case Mail.Gold: return Block.GoldOre;
                case Mail.Iron: return Block.Iron;
                case Mail.Crystal: return Block.Crystal;
                default: return Block.Basalt;
            }
        }

        /// <summary>What a piece takes: the stuff itself and something to line or bind it with.</summary>
        public static IReadOnlyList<(Block item, int count)> Cost(Block piece)
        {
            Mail mail = MailOf(piece);
            var main = (Raw(mail), prices[(int)mail, (int)SlotOf(piece)]);
            return mail == Mail.Hide ? new[] { main } : new[] { main, mail == Mail.Basalt ? (Block.Iron, 2) : (Block.Hide, 1) };
        }

        /// <summary>What someone may have left behind in a chest at this depth.</summary>
        internal static Block Find(Random luck, Layer layer)
        {
            int best = layer >= Layer.Ember ? 6 : layer >= Layer.Crystal ? 5 : layer >= Layer.Stone ? 4 : 3;
            return Of((Mail)luck.Next(Math.Max(0, best - 3), best), (Slot)luck.Next(Slots));
        }
    }

    public sealed partial class Run
    {
        readonly Block[] worn = new Block[Armours.Slots];

        /// <summary>The piece worn there, or Air. It lies in no place of the bag, and stays on after death.</summary>
        public Block Worn(Slot slot) => worn[(int)slot];
        /// <summary>Grows whenever something is put on or taken off.</summary>
        public int Changes { get; private set; }

        /// <summary>Of a hundred points of a blow the armour keeps off so many.</summary>
        public int Guard
        {
            get
            {
                int all = 0;
                foreach (Block piece in worn) all += Armours.Guard(piece);
                return all;
            }
        }

        static bool IsRich(Block block) => block == Block.Coal || block == Block.Iron || block == Block.Crystal || block == Block.CopperOre || block == Block.GoldOre || block >= Block.SilverOre && block <= Block.EmeraldOre;

        /// <summary>Whether all four pieces are of this kind: only then it does what is its own.</summary>
        public bool Suited(Mail mail)
        {
            for (int i = 0; i < worn.Length; i++)
                if (worn[i] != Armours.Of(mail, (Slot)i)) return false;
            return true;
        }

        /// <summary>Puts on a piece out of the bag. What was worn there goes into the bag.</summary>
        public bool Wear(Block piece)
        {
            if (State != RunState.Playing || !Blocks.IsArmour(piece) || Count(piece) == 0) return false;
            int slot = (int)Armours.SlotOf(piece);
            Block before = worn[slot];
            if (before == piece) return false;
            items[(int)piece]--;
            worn[slot] = piece;
            if (before != Block.Air) items.Return(before);
            Changes++;
            return true;
        }

        public bool TakeOff(Slot slot)
        {
            Block piece = Worn(slot);
            if (State != RunState.Playing || piece == Block.Air) return false;
            worn[(int)slot] = Block.Air;
            items.Return(piece);
            Changes++;
            return true;
        }

        public bool CanForge(Block piece)
        {
            if (State != RunState.Playing || !Blocks.IsArmour(piece)) return false;
            foreach (var (item, count) in Armours.Cost(piece))
                if (Count(item) < count) return false;
            return true;
        }

        public bool Forge(Block piece)
        {
            if (!CanForge(piece)) return false;
            foreach (var (item, count) in Armours.Cost(piece)) items[(int)item] -= count;
            items[(int)piece]++;
            return true;
        }

        void WriteWorn(BinaryWriter to)
        {
            foreach (Block piece in worn) to.Write((ushort)piece);
        }

        void ReadWorn(BinaryReader from)
        {
            for (int i = 0; i < worn.Length; i++)
            {
                worn[i] = (Block)from.ReadUInt16();
                if (worn[i] != Block.Air && (!Blocks.IsArmour(worn[i]) || (int)Armours.SlotOf(worn[i]) != i)) throw new InvalidDataException("Unknown armour.");
            }
        }
    }
}
