using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Glubina.Core
{
    public static class Relics
    {
        public const int Count = 8;
        public const float Guard = 0.8f, Edge = 1.25f, Fast = 0.5f, Thrift = 0.5f;
        /// <summary>How far the Scarab feels buildings nobody has seen.</summary>
        public const float ScarabReach = 150f;
    }

    public sealed partial class Run
    {
        int relics;

        /// <summary>A relic works for the whole life from the moment it is taken.</summary>
        public bool Has(Relic relic) => (relics & 1 << (int)relic) != 0;
        public int RelicsTaken { get; private set; }

        internal void Take(Relic relic)
        {
            if (Has(relic)) return;
            relics |= 1 << (int)relic;
            RelicsTaken++;
        }

        /// <summary>Harm from a fall.</summary>
        public void Land(float harm)
        {
            if (!Has(Relic.Petal)) Damage(harm);
        }

        void WriteRelics(BinaryWriter to) => to.Write(relics);

        void ReadRelics(BinaryReader from)
        {
            int all = from.ReadInt32();
            if (all < 0 || all >= 1 << Relics.Count) throw new InvalidDataException("Unknown relics.");
            for (int i = 0; i < Relics.Count; i++)
                if ((all & 1 << i) != 0) Take((Relic)i);
        }

        /// <summary>A crate holds a little of one thing. The place decides of what.</summary>
        void Unpack(Cell c)
        {
            var luck = new Random(c.GetHashCode() ^ 0x5bd1e9);
            int what = luck.Next(100);
            if (what < 22) items[(int)Block.Coal] += luck.Next(2, 5);
            else if (what < 42) items[(int)Block.Iron] += luck.Next(1, 4);
            else if (what < 58) items[(int)Block.Torch] += luck.Next(3, 7);
            else if (what < 72) items[(int)Block.Berries] += luck.Next(3, 7);
            else if (what < 80) items[(int)Block.Stew]++;
            else if (what < 88) items[(int)Block.Spikes] += luck.Next(2, 4);
            else if (what < 94) items[(int)Block.Keg]++;
            else items[(int)Block.Crystal] += luck.Next(1, 3);
        }
    }

    /// <summary>
    /// Finding buildings. Whoever enters one for the first time gets shards, chests in the small ones hold a map to a great one,
    /// and the altar of a great one gives its relic to whoever beats its guards.
    /// </summary>
    public sealed partial class Siege
    {
        public const int RuinShards = 2, GreatRuinShards = 5, MostGuards = 9;

        readonly HashSet<Cell> seen = new HashSet<Cell>();
        float lookAround;
        /// <summary>Looking far takes a moment, so it is done beside the game.</summary>
        Task<Ruin> reading, feeling;
        Cell map;

        /// <summary>The building the player is in, or null.</summary>
        public Ruin Visited { get; private set; }
        /// <summary>The great building a map leads to, or null.</summary>
        public Ruin Trail { get; private set; }
        /// <summary>What the Scarab feels: the nearest building nobody has entered, or null.</summary>
        public Ruin Felt { get; private set; }
        /// <summary>What the last altar gave, or null when that relic was taken already.</summary>
        public Relic? Given { get; private set; }
        public int RuinsSeen => seen.Count;

        void FindRuins()
        {
            if (!world.Endless) return;
            run.Broken += (c, block, blast) =>
            {
                if (block != Block.Chest || Trail != null || reading != null) return;
                Ruin ruin = world.Land.RuinAt(c);
                if (ruin == null || ruin.Great) return;
                var had = new bool[Relics.Count];
                for (int i = 0; i < had.Length; i++) had[i] = run.Has((Relic)i);
                Land land = world.Land;
                map = c;
                reading = Task.Run(() => land.NearestRuin(c, r => r.Great && !had[(int)r.Relic.Value]));
            };
        }

        void ReadMap()
        {
            Trail = reading.Result;
            reading = null;
            if (Trail != null) Note(SiegeEvent.MapFound, map);
        }

        void WatchRuins(Body player, float seconds)
        {
            if (reading != null && reading.IsCompleted) ReadMap();
            if (!world.Endless || (lookAround -= seconds) > 0f) return;
            lookAround = 0.5f;
            Visited = world.Land.RuinAt(player.Feet);
            if (run.Has(Relic.Scarab))
            {
                if (feeling != null && feeling.IsCompleted)
                {
                    Felt = feeling.Result;
                    feeling = null;
                    if (Felt != null && (seen.Contains(Felt.Cell) || Generator.Between(Felt.Cell, player.Feet) > Relics.ScarabReach)) Felt = null;
                }
                if (feeling == null)
                {
                    var known = new HashSet<Cell>(seen);
                    Land land = world.Land;
                    Cell feet = player.Feet;
                    feeling = Task.Run(() => land.NearestRuin(feet, r => !known.Contains(r.Cell), 2));
                }
            }
            if (Visited == null || !seen.Add(Visited.Cell)) return;
            run.Find(Visited.Great ? GreatRuinShards : RuinShards);
            Note(SiegeEvent.RuinFound, Visited.Cell);
        }

        /// <summary>The relic on an altar, or null when it is something else.</summary>
        public Relic? RelicOn(Site site) => site.Kind == SiteKind.Altar && world.Endless ? world.Land.RuinAt(site.Cell)?.Relic : null;

        /// <summary>Who guards an altar. The same place always has the same.</summary>
        public List<EnemyKind> Guardians(Site site)
        {
            Cell c = site.Cell;
            var layer = (Layer)Math.Max((int)Layer.Stone, (int)Generator.LayerAt(world, c.Y));
            List<EnemyKind> guests = Guests(layer);
            Biome deep = world.Land.DeepAt(c);
            Join(guests, deep != Biome.Rock ? deep : world.Land.BiomeAt(c.X, c.Z), 2, new Random(c.GetHashCode()));
            // However deep it is, they have to find room around one altar.
            while (guests.Count > MostGuards) guests.RemoveAt(0);
            return guests;
        }

        void Reward(Site site)
        {
            Relic? relic = RelicOn(site);
            // A second altar of the same kind has nothing new, but is worth the fight.
            Given = relic is Relic one && !run.Has(one) ? relic : null;
            if (Given is Relic now) run.Take(now);
            else run.Give(Block.Crystal, 8);
            run.Find(12);
            if (Trail != null && Trail.Relic is Relic led && run.Has(led)) Trail = null;
            Note(SiegeEvent.RelicTaken, site.Cell);
        }

        void WriteRuins(BinaryWriter to)
        {
            if (reading != null) ReadMap();
            to.Write(seen.Count);
            foreach (Cell c in seen) to.Write(c);
            to.Write(Trail != null);
            to.Write(Trail?.Cell ?? default);
        }

        void ReadRuins(BinaryReader from)
        {
            int count = from.ReadInt32();
            if (count < 0 || count > MostSaved) throw new InvalidDataException("Bad ruins.");
            for (int i = 0; i < count; i++) seen.Add(from.ReadCell());
            bool led = from.ReadBoolean();
            Cell to = from.ReadCell();
            if (led && world.Endless) Trail = world.Land.NearestRuin(to, r => r.Cell.Equals(to), 1);
        }
    }
}
