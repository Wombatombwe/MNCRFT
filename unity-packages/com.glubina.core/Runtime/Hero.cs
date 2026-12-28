using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    public enum Hero : byte { Warrior, Archer, Mage, Sapper }

    /// <summary>What the player may pick after a siege. Saved by number: add new ones at the end.</summary>
    public enum Perk : byte
    {
        Vigour, Armour, FirmHearth, Strength, Haste, Focus, Digger, ThriftyLamp,
        LongBlade, Bloodthirst, TwinArrows, Piercing, WideBlast, Frostbite,
        Powder, Quarry
    }

    public static class Perks
    {
        public const int Count = 16;
        public const int Offered = 3;

        /// <summary>The class a perk belongs to, or null when anyone may take it.</summary>
        public static Hero? For(Perk perk)
        {
            switch (perk)
            {
                case Perk.LongBlade:
                case Perk.Bloodthirst: return Hero.Warrior;
                case Perk.TwinArrows:
                case Perk.Piercing: return Hero.Archer;
                case Perk.WideBlast:
                case Perk.Frostbite: return Hero.Mage;
                case Perk.Powder:
                case Perk.Quarry: return Hero.Sapper;
                default: return null;
            }
        }

        /// <summary>How many times a perk can be taken.</summary>
        public static int Limit(Perk perk) => perk == Perk.Vigour || perk == Perk.Strength ? 99 : perk == Perk.Frostbite ? 1 : perk == Perk.Quarry ? 2 : 3;

        /// <summary>
        /// Three different perks. The same run at the same moment always gets the same ones, so loading a
        /// save cannot reroll them. One of them belongs to the class while any of its perks are left.
        /// </summary>
        public static List<Perk> Offer(Run run)
        {
            var own = new List<Perk>();
            var common = new List<Perk>();
            for (int i = 0; i < Count; i++)
            {
                var perk = (Perk)i;
                if (run.Has(perk) >= Limit(perk)) continue;
                Hero? hero = For(perk);
                if (hero == null) common.Add(perk);
                else if (hero == run.Hero) own.Add(perk);
            }
            var random = new Random(run.World.Heart.GetHashCode() * 31 + run.PerksTaken);
            var offer = new List<Perk>();
            if (own.Count > 0) offer.Add(own[random.Next(own.Count)]);
            while (offer.Count < Offered && common.Count > 0)
            {
                int i = random.Next(common.Count);
                offer.Add(common[i]);
                common.RemoveAt(i);
            }
            return offer;
        }
    }
}
