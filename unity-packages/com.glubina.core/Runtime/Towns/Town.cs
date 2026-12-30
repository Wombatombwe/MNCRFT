using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>A plot with a house on it, or one that is being built.</summary>
    public sealed class House
    {
        public readonly int Slot;
        public readonly HouseKind Kind;
        /// <summary>The level that stands, and above the lowest four bits the one that is being built. One number, so that land made on other threads never sees half of a change.</summary>
        internal volatile int Stage;
        /// <summary>How many steps of the plan have been done.</summary>
        internal volatile int Placed;
        /// <summary>The day the standing level was finished.</summary>
        internal float Dated;

        /// <summary>0 while the first level is not finished.</summary>
        public int Level => Stage & 15;
        /// <summary>The level being built, or 0.</summary>
        public int Target => Stage >> 4;
        /// <summary>The level the player has asked for and that waits for its turn, or 0.</summary>
        public int Ordered { get; internal set; }
        /// <summary>How much of the work on it is done, 0..1.</summary>
        public float Done { get; internal set; }

        internal House(int slot, HouseKind kind) => (Slot, Kind) = (slot, kind);
    }

    /// <summary>
    /// People of one race who live together, feed themselves and build: a hall, homes, places to work. It goes on whether
    /// anybody looks or not. Changes only on the main thread.
    /// </summary>
    public sealed partial class Town
    {
        /// <summary>The town thinks this often, in days.</summary>
        internal const float Beat = 1f / 96f;
        internal const float MostTrouble = 5f;
        const int First = 5, ColonyFrom = 26, Colonists = 7;

        public readonly TownSite Site;
        public readonly Race Race;
        /// <summary>Picks its name.</summary>
        public readonly int Number;
        public TownState State { get; internal set; }
        public int People { get; private set; } = First;
        /// <summary>How well they think of the player.</summary>
        public float Goodwill { get; internal set; }
        /// <summary>The player has been here.</summary>
        public bool Met { get; internal set; }
        /// <summary>What the next house waits for, or null.</summary>
        public Good? Lacks { get; private set; }
        /// <summary>From 1 for fresh land to 0 when fields, woods and veins are used up.</summary>
        public float Wealth { get; private set; }
        /// <summary>When it comes to <see cref="MostTrouble"/> they look for another place.</summary>
        public float Trouble { get; private set; }
        public bool Hungry => hunger > 0.25f;
        /// <summary>Days until they are gone, while they are leaving.</summary>
        internal float Going;
        internal float Colony;
        internal int Gifts;

        readonly float[] stock = new float[Peoples.Goods];
        volatile House[] houses = Array.Empty<House>();
        float growth, hunger, thought;
        uint luck;

        public IReadOnlyList<House> Houses => houses;
        public int Stock(Good good) => (int)stock[(int)good];
        /// <summary>The house being built, or null.</summary>
        public House Work => Array.Find(houses, h => h.Target > 0);
        public int Level => Math.Max(1, Best(HouseKind.Hall));
        public bool AtHome => Peoples.Likes(Race, Site.Biome);

        internal Town(TownSite site, Race race, int seed)
        {
            (Site, Race) = (site, race);
            Number = seed & 0xffff;
            luck = (uint)seed * 2654435761u + 12345u;
            Wealth = 0.55f + 0.45f * Chance();
            stock[(int)Good.Food] = 20f;
            stock[(int)Good.Wood] = 40f;
            stock[(int)Good.Stone] = 40f;
            stock[(int)Good.Metal] = race == Race.Machine ? 30f : 4f;
        }

        float Chance()
        {
            unchecked
            {
                luck += 2654435769u;
                uint h = (luck ^ luck >> 16) * 2246822507u;
                h = (h ^ h >> 13) * 3266489909u;
                return ((h ^ h >> 16) & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>A town that has been there before the player came: it has lived for some days, some of them for many.</summary>
        internal static Town Old(TownSite site, int seed, float age, float now)
        {
            var town = new Town(site, site.Native, seed);
            float days = 8f + age * 75f;
            for (float t = 0f; t < days; t += Beat) town.Live(0f, null);
            // Whatever has happened, on the first day they are all right.
            town.Trouble = 0f;
            foreach (House house in town.houses)
                house.Dated = 0f;
            // And then they have lived up to today, though nobody knew of them.
            for (float t = 0f; t < Math.Min(now, 400f); t += Beat) town.Live(t, null);
            return town;
        }

        /// <summary>A few people begin anew, with what they could carry.</summary>
        internal static Town New(TownSite site, Town from, int people, float share)
        {
            var town = new Town(site, from.Race, (int)(from.Chance() * 0x7fffffff)) { People = people };
            for (int i = 0; i < Peoples.Goods; i++)
            {
                town.stock[i] += from.stock[i] * share;
                from.stock[i] *= 1f - share;
            }
            return town;
        }

        public int Best(HouseKind kind)
        {
            int best = 0;
            foreach (House house in houses)
                if (house.Kind == kind) best = Math.Max(best, house.Level);
            return best;
        }

        int Count(HouseKind kind)
        {
            int count = 0;
            foreach (House house in houses)
                if (house.Kind == kind) count++;
            return count;
        }

        /// <summary>How many live here at the most.</summary>
        public int Room
        {
            get
            {
                int room = First;
                foreach (House house in houses)
                    room += house.Kind == HouseKind.Home ? 3 * house.Level : house.Kind == HouseKind.Hall ? 2 * house.Level : 0;
                return room;
            }
        }

        public int StoreRoom => (Own ? 150 : 90) + 110 * Sum(HouseKind.Store);

        int Sum(HouseKind kind)
        {
            int sum = 0;
            foreach (House house in houses)
                if (house.Kind == kind) sum += house.Level;
            return sum;
        }

        static readonly HouseKind[] ByNeed = { HouseKind.Farm, HouseKind.Woodyard, HouseKind.Mine, HouseKind.Yard, HouseKind.Forge, HouseKind.Barracks, HouseKind.Store, HouseKind.Tavern };

        /// <summary>How many of them work in houses of a kind.</summary>
        public int Workers(HouseKind kind) => Jobs()[(int)kind];

        int[] Jobs()
        {
            // One is always a builder. Everybody else takes the first free place, one after another; the player's people
            // first fill what is wanted most, and leave alone what is to rest.
            int left = People - 1;
            var at = new int[Peoples.Houses];
            for (int zeal = zeals == null ? 1 : 2; zeal > 0; zeal--)
            for (int round = 0; round < 9 && left > 0; round++)
                foreach (HouseKind each in ByNeed)
                {
                    if (left == 0 || round >= Sum(each) * (each == HouseKind.Farm ? 2 : 1) || zeals != null && zeals[(int)each] != zeal) continue;
                    at[(int)each]++;
                    left--;
                }
            at[(int)HouseKind.Yard]++;
            return at;
        }

        internal void Add(Good good, float amount) => stock[(int)good] = Math.Min(StoreRoom, Math.Max(0f, stock[(int)good] + amount));

        // ---- One beat

        internal enum News { None, Built, Hungry, Raided, Held, MustGo, Colony }

        /// <summary>Lives one beat on. Tells what is worth telling about it.</summary>
        internal News Live(float now, List<News> more)
        {
            const float days = Beat;
            var news = News.None;
            int[] jobs = Jobs();
            int farmers = jobs[(int)HouseKind.Farm], cutters = jobs[(int)HouseKind.Woodyard], miners = jobs[(int)HouseKind.Mine], smiths = jobs[(int)HouseKind.Forge], guards = jobs[(int)HouseKind.Barracks];
            // Where they do not belong they do not know the soil.
            float yield = (0.45f + 0.55f * Wealth) * (AtHome ? 1f : 0.75f);
            // Whoever has no work yet looks for food and picks up what lies about.
            int idle = Math.Max(0, People - farmers - cutters - miners - smiths - guards);
            Add(Good.Food, days * yield * (farmers * 4.4f + idle * 1.4f));
            // Everybody lends a hand with what the next house waits for.
            float More(Good good) => Lacks == good ? 1.8f : 1f;
            Add(Good.Wood, days * yield * More(Good.Wood) * (cutters * 9f + (idle > 0 ? 3f : 0f)));
            Add(Good.Stone, days * yield * More(Good.Stone) * (miners * 9f + (idle > 0 ? 3f : 0f)));
            Add(Good.Metal, days * yield * More(Good.Metal) * (miners * (Race == Race.Dwarf || Race == Race.Machine ? 2.6f : 1.6f) + (Race == Race.Machine ? 1f : 0.2f)));
            float forged = Math.Min(stock[(int)Good.Metal], days * smiths * 0.6f);
            if (stock[(int)Good.Tools] < 20f)
            {
                Add(Good.Metal, -forged);
                Add(Good.Tools, forged);
            }
            if (!Own) Wealth = Math.Max(0f, Wealth - days * People / 2600f);

            float eaten = days * People;
            if (stock[(int)Good.Food] >= eaten)
            {
                Add(Good.Food, -eaten);
                hunger = Math.Max(0f, hunger - 2f * days);
                Trouble = Math.Max(0f, Trouble - 0.15f * days);
            }
            else
            {
                bool before = Hungry;
                stock[(int)Good.Food] = 0f;
                hunger += days;
                Trouble += 0.6f * days;
                if (!before && Hungry) news = News.Hungry;
                if (hunger > 2f)
                {
                    hunger = 0.3f;
                    if (People > First) People--;
                }
            }
            if (People < Room && stock[(int)Good.Food] > People * 1.2f && hunger == 0f)
            {
                growth += days * (0.55f + 0.04f * People) * (1f + 0.15f * Best(HouseKind.Tavern));
                if (growth >= 1f)
                {
                    growth = 0f;
                    People++;
                }
            }
            if (Construct(days, now, jobs[(int)HouseKind.Yard])) news = News.Built;

            thought += days;
            if (thought >= 1f)
            {
                thought -= 1f;
                News night = Daily(guards);
                if (night != News.None)
                {
                    if (news != News.None) more?.Add(night);
                    else news = night;
                }
            }
            // The player's people stay whatever comes.
            if (Own) return news;
            if (news == News.None && Trouble >= MostTrouble) return News.MustGo;
            Colony += days;
            if (news == News.None && Colony > 20f && Level == Peoples.HighestLevel && People >= ColonyFrom && !Hungry)
            {
                Colony = 0f;
                return News.Colony;
            }
            return news;
        }

        /// <summary>Once a day chance has a word.</summary>
        News Daily(int guards)
        {
            // Nobody troubles himself about a few huts.
            if (Chance() > 0.07f || People < 9) return News.None;
            float foes = (0.6f + Chance()) * (2f + People * 0.22f), force = guards * (1f + 0.5f * Best(HouseKind.Barracks)) * (1f + 0.3f * Math.Min(1f, stock[(int)Good.Tools] / 5f)) + 1.5f;
            if (force >= foes)
            {
                Trouble = Math.Max(0f, Trouble - 0.4f);
                return News.Held;
            }
            People = Math.Max(3, People - 1 - (int)(Chance() * 2f));
            for (int i = 0; i < stock.Length; i++) stock[i] *= 0.65f;
            Trouble += 1.6f;
            return News.Raided;
        }

        /// <summary>Makes things worse for them, for tests.</summary>
        internal void Suffer(float trouble)
        {
            Trouble += trouble;
            Wealth = 0f;
        }

        internal int Colonize()
        {
            People -= Colonists;
            return Colonists;
        }

        // ---- Building

        /// <summary>True when a house has been finished.</summary>
        bool Construct(float days, float now, int builders)
        {
            House house = Work;
            if (house == null)
            {
                Lacks = null;
                if (Own) Obey();
                else Plan();
                return false;
            }
            bool tools = stock[(int)Good.Tools] > 0f;
            float speed = (0.65f + 0.35f * builders) * (tools ? 1.35f : 1f) * (Hungry ? 0.5f : 1f) * (Own ? OwnHaste : 1f);
            if (tools) Add(Good.Tools, -days * 0.8f);
            house.Done = Math.Min(1f, house.Done + days * speed / Peoples.Work(house.Kind, house.Target));
            if (house.Done < 1f) return false;
            Finished = house;
            house.Dated = now;
            house.Done = 0f;
            house.Stage = house.Target;
            house.Placed = 0;
            return true;
        }

        void Plan()
        {
            if (Wish(out House house, out HouseKind kind) is int level && level > 0)
            {
                var (wood, stone, metal) = Peoples.Price(Race, kind, level);
                Lacks = stock[(int)Good.Wood] < wood ? Good.Wood : stock[(int)Good.Stone] < stone ? Good.Stone : stock[(int)Good.Metal] < metal ? Good.Metal : (Good?)null;
                if (Lacks != null) return;
                Add(Good.Wood, -wood);
                Add(Good.Stone, -stone);
                Add(Good.Metal, -metal);
                if (house == null)
                {
                    house = new House(kind == HouseKind.Hall ? TownSite.Middle : FreeSlot(), kind);
                    var all = new House[houses.Length + 1];
                    houses.CopyTo(all, 0);
                    all[houses.Length] = house;
                    house.Stage = level << 4;
                    houses = all;
                }
                else house.Stage = house.Level | level << 4;
            }
        }

        int FreeSlot()
        {
            foreach (int slot in Site.Order)
                if (slot != TownSite.Middle && !Array.Exists(houses, h => h.Slot == slot)) return slot;
            return -1;
        }

        /// <summary>What they want next: the level, and the house for it or null for a new one. 0 when nothing is left to do.</summary>
        int Wish(out House house, out HouseKind kind)
        {
            house = null;
            kind = HouseKind.Hall;
            if (houses.Length == 0) return 1;
            if (FreeSlot() >= 0)
            {
                // First what feeds them and what they build with, then what is good to have.
                int homes = Count(HouseKind.Home), all = houses.Length;
                kind = Count(HouseKind.Farm) == 0 ? HouseKind.Farm : Count(HouseKind.Woodyard) == 0 ? HouseKind.Woodyard : homes == 0 ? HouseKind.Home : Count(HouseKind.Mine) == 0 ? HouseKind.Mine
                    : People > Farms * 6 ? HouseKind.Farm : People >= Room - 1 && homes < 7 ? HouseKind.Home
                    : Count(HouseKind.Store) == 0 && all > 5 ? HouseKind.Store : Count(HouseKind.Yard) == 0 && all > 6 ? HouseKind.Yard
                    : Count(HouseKind.Barracks) == 0 && all > 7 ? HouseKind.Barracks : Count(HouseKind.Forge) == 0 && all > 8 ? HouseKind.Forge
                    : Count(HouseKind.Tavern) == 0 && all > 9 ? HouseKind.Tavern : Count(HouseKind.Barracks) == 1 && all > 14 ? HouseKind.Barracks : HouseKind.Hall;
                if (kind != HouseKind.Hall) return 1;
            }
            // Then the least of all houses, but none may be better than the hall.
            House hall = houses[0];
            kind = HouseKind.Hall;
            foreach (House each in houses)
                if (each != hall && each.Level < hall.Level && (house == null || each.Level < house.Level || each.Level == house.Level && Weight(each.Kind) < Weight(house.Kind))) house = each;
            if (house == null && hall.Level < Peoples.HighestLevel && houses.Length >= 4 + 3 * hall.Level) house = hall;
            if (house == null) return 0;
            kind = house.Kind;
            return house.Level + 1;
        }

        int Farms => Sum(HouseKind.Farm) + (Work?.Kind == HouseKind.Farm ? 1 : 0);

        static int Weight(HouseKind kind) => kind == HouseKind.Farm ? 0 : kind == HouseKind.Home ? 1 : 2 + (int)kind;

        // ---- Saving

        internal void Write(BinaryWriter to)
        {
            to.Write(Site.GridX);
            to.Write(Site.GridZ);
            to.Write((byte)Race);
            to.Write(Number);
            to.Write((byte)State);
            to.Write(People);
            to.Write(Goodwill);
            to.Write(Gifts);
            to.Write(Met);
            to.Write(Wealth);
            to.Write(Trouble);
            to.Write(Going);
            to.Write(Colony);
            to.Write(growth);
            to.Write(hunger);
            to.Write(thought);
            to.Write(luck);
            foreach (float some in stock) to.Write(some);
            to.Write(houses.Length);
            foreach (House house in houses)
            {
                to.Write((byte)house.Slot);
                to.Write((byte)house.Kind);
                to.Write((byte)house.Level);
                to.Write((byte)house.Target);
                to.Write(house.Done);
                to.Write(house.Placed);
                to.Write(house.Dated);
            }
        }

        /// <summary>Null when the land has no place for it any more.</summary>
        internal static Town Read(BinaryReader from, Land land, TownSite own = null)
        {
            int gx = from.ReadInt32(), gz = from.ReadInt32();
            TownSite site = own ?? land.SiteIn(gx, gz);
            var race = (Race)from.ReadByte();
            if ((int)race >= Peoples.Count) throw new InvalidDataException("Unknown race.");
            var town = new Town(site, race, from.ReadInt32()) { State = (TownState)from.ReadByte(), People = from.ReadInt32(), Goodwill = from.ReadSingle(), Gifts = from.ReadInt32(), Met = from.ReadBoolean() };
            town.Wealth = from.ReadSingle();
            town.Trouble = from.ReadSingle();
            town.Going = from.ReadSingle();
            town.Colony = from.ReadSingle();
            town.growth = from.ReadSingle();
            town.hunger = from.ReadSingle();
            town.thought = from.ReadSingle();
            town.luck = from.ReadUInt32();
            for (int i = 0; i < Peoples.Goods; i++) town.stock[i] = from.ReadSingle();
            int count = from.ReadInt32();
            if (count < 0 || count > TownSite.Slots) throw new InvalidDataException("Bad town.");
            var houses = new House[count];
            for (int i = 0; i < count; i++)
            {
                int slot = from.ReadByte();
                var kind = (HouseKind)from.ReadByte();
                int level = from.ReadByte(), target = from.ReadByte();
                if (slot >= TownSite.Slots || (int)kind >= Peoples.Houses || level > Peoples.HighestLevel || target > Peoples.HighestLevel) throw new InvalidDataException("Bad house.");
                houses[i] = new House(slot, kind) { Stage = level | target << 4, Done = from.ReadSingle(), Placed = from.ReadInt32(), Dated = from.ReadSingle() };
                if (site != null && !site.Has(slot)) site = null;
            }
            town.houses = houses;
            return site == null ? null : town;
        }
    }
}
