using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>What others have built and left. Saved nowhere: the seed and the place decide it.</summary>
    public enum RuinKind : byte
    {
        Cottage, Mill, Tower, Stones, Cabin, Pagoda, Temple, Pyramid, CliffTown, WitchHut,
        RootShrine, Pier, MushroomHouses, MossTemple, Observatory, FrozenHall, Forge, BurntFort
    }

    /// <summary>What waits on the altar of a great building; each kind has its own. Saved: append only.</summary>
    public enum Relic : byte { Petal, StoneHeart, Scarab, Cauldron, OldRoot, GeodeEye, ColdFlame, Brand }

    public sealed class Ruin
    {
        public readonly RuinKind Kind;
        /// <summary>The middle, first free row above the floor.</summary>
        public readonly Cell Cell;
        /// <summary>Quarter turns; the front looks to -z without any.</summary>
        internal readonly int Turn;
        internal readonly int Storey;
        /// <summary>How far it reaches from its middle to any side, with its yard.</summary>
        public readonly int Reach;
        public Relic? Relic => RelicOf(Kind);
        public bool Great => Relic != null;

        internal Ruin(RuinKind kind, Cell cell, int turn, int storey)
        {
            Kind = kind;
            Cell = cell;
            Turn = turn;
            Storey = storey;
            var (x, z, _) = SizeOf(kind);
            Reach = Math.Max(x, z) + Yard;
        }

        /// <summary>Only a place and a turn, for what is drawn in the same way.</summary>
        internal Ruin(Cell cell, int turn) => (Cell, Turn) = (cell, turn);

        internal const int Yard = 4;

        public static Relic? RelicOf(RuinKind kind)
        {
            switch (kind)
            {
                case RuinKind.Pagoda: return Core.Relic.Petal;
                case RuinKind.Temple: return Core.Relic.StoneHeart;
                case RuinKind.Pyramid: return Core.Relic.Scarab;
                case RuinKind.WitchHut: return Core.Relic.Cauldron;
                case RuinKind.MossTemple: return Core.Relic.OldRoot;
                case RuinKind.Observatory: return Core.Relic.GeodeEye;
                case RuinKind.FrozenHall: return Core.Relic.ColdFlame;
                case RuinKind.Forge: return Core.Relic.Brand;
                default: return null;
            }
        }

        /// <summary>Half of the width and of the depth, and the height.</summary>
        internal static (int x, int z, int high) SizeOf(RuinKind kind)
        {
            switch (kind)
            {
                case RuinKind.Cottage: return (8, 8, 9);
                case RuinKind.Mill: return (7, 8, 17);
                case RuinKind.Tower: return (6, 6, 16);
                case RuinKind.Stones: return (8, 8, 6);
                case RuinKind.Cabin: return (7, 8, 8);
                case RuinKind.Pagoda: return (10, 11, 20);
                case RuinKind.Temple: return (8, 12, 15);
                case RuinKind.Pyramid: return (13, 13, 14);
                case RuinKind.CliffTown: return (9, 8, 11);
                case RuinKind.WitchHut: return (5, 5, 13);
                case RuinKind.RootShrine: return (7, 7, 7);
                case RuinKind.Pier: return (4, 8, 7);
                case RuinKind.MushroomHouses: return (11, 9, 9);
                case RuinKind.MossTemple: return (9, 9, 12);
                case RuinKind.Observatory: return (8, 8, 9);
                case RuinKind.FrozenHall: return (6, 10, 8);
                case RuinKind.Forge: return (8, 8, 8);
                default: return (10, 10, 7);
            }
        }
    }

    /// <summary>Where buildings stand. There is one at the most in each square of a grid, under the sky and in each storey of caverns.</summary>
    public sealed partial class Land
    {
        const int RuinStep = 84, DeepRuinStep = 60, RuinEdge = 17, RuinTries = 8, DeepRuinTries = 24, SkyStorey = 4;
        const int FarthestRuin = 13 + Ruin.Yard;
        const float RuinsFromCamp = 46f;

        readonly ConcurrentDictionary<(int x, int z, int storey), Ruin> ruins = new ConcurrentDictionary<(int, int, int), Ruin>();

        /// <summary>
        /// Parts of the land that had been changed before there were buildings, in chunks. None is put there: only a piece of it would come.
        /// Has to be known before any land is made.
        /// </summary>
        internal readonly HashSet<(int x, int z)> Lived = new HashSet<(int, int)>();

        internal (int x, int z)[] LivedIn()
        {
            var all = new (int x, int z)[Lived.Count];
            Lived.CopyTo(all);
            return all;
        }

        static readonly RuinKind[][] RuinsOf =
        {
            new[] { RuinKind.Cottage, RuinKind.Mill, RuinKind.Tower, RuinKind.Stones },
            new[] { RuinKind.Cottage, RuinKind.Tower, RuinKind.Cabin, RuinKind.Stones },
            new[] { RuinKind.Mill, RuinKind.Cottage, RuinKind.Tower },
            new[] { RuinKind.Pagoda, RuinKind.Pagoda, RuinKind.Stones, RuinKind.Cottage },
            new[] { RuinKind.Cabin, RuinKind.Cabin, RuinKind.Tower },
            new[] { RuinKind.Cabin, RuinKind.Tower, RuinKind.Stones },
            new[] { RuinKind.Temple },
            new[] { RuinKind.Pyramid, RuinKind.CliffTown },
            new[] { RuinKind.CliffTown },
            new[] { RuinKind.WitchHut },
            null,
            new[] { RuinKind.RootShrine },
            new[] { RuinKind.Pier },
            new[] { RuinKind.MushroomHouses },
            new[] { RuinKind.MossTemple },
            new[] { RuinKind.Observatory },
            new[] { RuinKind.FrozenHall },
            new[] { RuinKind.Forge },
            new[] { RuinKind.BurntFort }
        };

        Ruin RuinIn(int gx, int gz, int storey) => ruins.GetOrAdd((gx, gz, storey), key => FindRuin(key.x, key.z, key.storey));

        Ruin FindRuin(int gx, int gz, int storey)
        {
            int step = storey == SkyStorey ? RuinStep : DeepRuinStep, room = step - 2 * RuinEdge;
            if (Luck(191 + storey, gx, 0, gz) > 0.88f) return null;
            // Below ground the place with the least rock in it wins.
            Ruin best = null;
            int least = int.MaxValue;
            for (int attempt = 0; attempt < (storey == SkyStorey ? RuinTries : DeepRuinTries); attempt++)
            {
                int x = gx * step + RuinEdge + (int)(Luck(196 + storey, gx, attempt, gz) * room), z = gz * step + RuinEdge + (int)(Luck(201 + storey, gx, attempt, gz) * room);
                Biome biome;
                if (storey == SkyStorey)
                {
                    float dx = x - Camp.X, dz = z - Camp.Z;
                    if (dx * dx + dz * dz < RuinsFromCamp * RuinsFromCamp) continue;
                    biome = Wild(x, z).Biome;
                }
                else
                {
                    // The cheap noise first.
                    if (Cloud(20 + storey, x, z, storey == 0 ? 90f : 125f, 3) < Edge + 0.05f) continue;
                    Cave cave = CaveAt(storey, x, z, storey == 0 ? Top(x, z).Top : Height);
                    if (!cave.There) continue;
                    biome = cave.Biome;
                }
                RuinKind[] kinds = RuinsOf[(int)biome];
                RuinKind kind = kinds[(int)(Luck(206 + storey, gx, attempt, gz) * 0.999f * kinds.Length)];
                int turn = (int)(Luck(211 + storey, gx, attempt, gz) * 3.99f);
                if (storey != SkyStorey)
                {
                    int blind = 0;
                    while (blind < 4 && !Ahead(kind, x, z, turn, storey))
                    {
                        turn = (turn + 1) % 4;
                        blind++;
                    }
                    if (blind == 4) continue;
                }
                if (!Level(kind, biome, x, z, turn, storey, out int floor, out int rock) || rock >= least) continue;
                var ruin = new Ruin(kind, new Cell(x, floor, z), turn, storey);
                if (storey != SkyStorey && floor + Ruin.SizeOf(kind).high >= Lid(storey, x, z)) continue;
                if (storey != SkyStorey)
                {
                    if (Bad(ruin)) continue;
                    best = ruin;
                    least = rock;
                    if (rock == 0) return best;
                    continue;
                }
                return Bad(ruin) ? null : ruin;
            }
            return best;
        }

        bool Bad(Ruin ruin) => IsLived(ruin) || ruin.Storey == SkyStorey && ByTown(ruin) || Busy(ruin.Cell.X, ruin.Cell.Y, ruin.Cell.Z, ruin.Reach + 3) || FromHeart(ruin.Cell.X, ruin.Cell.Y, ruin.Cell.Z) < Generator.HallRadius + ruin.Reach + 8;

        /// <summary>Towns have the first choice, even where nobody has come yet.</summary>
        bool ByTown(Ruin ruin)
        {
            foreach (TownSite _ in SitesOfTowns(ruin.Cell.X, ruin.Cell.Z, ruin.Reach + 4)) return true;
            return false;
        }

        /// <summary>Whether a building looks into the cavern and not at a wall.</summary>
        bool Ahead(RuinKind kind, int x, int z, int turn, int storey)
        {
            int deep = Ruin.SizeOf(kind).z;
            foreach (int far in new[] { deep + 2, deep + 6 })
            {
                int px = x + (turn == 1 ? far : turn == 3 ? -far : 0), pz = z + (turn == 0 ? -far : turn == 2 ? far : 0);
                Cave cave = CaveAt(storey, px, pz, storey == 0 ? Top(px, pz).Top : Height);
                if (!cave.There || cave.Roof < cave.Floor + 4) return false;
            }
            return true;
        }

        /// <summary>How high one may dig in a storey without coming out in the next one.</summary>
        int Lid(int storey, int x, int z) => storey == 0 ? Top(x, z).Top - 5 : Middles[storey - 1] - Downs[storey - 1] - 4;

        bool IsLived(Ruin ruin)
        {
            if (Lived.Count == 0) return false;
            int reach = ruin.Reach + GardenReach;
            for (int z = ruin.Cell.Z - reach >> 4; z <= ruin.Cell.Z + reach >> 4; z++)
            for (int x = ruin.Cell.X - reach >> 4; x <= ruin.Cell.X + reach >> 4; x++)
                if (Lived.Contains((x, z))) return true;
            return false;
        }

        /// <summary>Whether the ground is good enough for a building, and how high its floor has to lie.</summary>
        bool Level(RuinKind kind, Biome biome, int x, int z, int turn, int storey, out int floor, out int rock)
        {
            floor = rock = 0;
            var (rx, rz, high) = Ruin.SizeOf(kind);
            if (turn % 2 == 1) (rx, rz) = (rz, rx);
            const int parts = 2;
            Span<int> heights = stackalloc int[25];
            int low = int.MaxValue, top = 0, sum = 0, count = 0, wet = 0;
            for (int j = -parts; j <= parts; j++)
            for (int i = -parts; i <= parts; i++)
            {
                int px = x + i * (rx + 2) / parts, pz = z + j * (rz + 2) / parts, here;
                if (storey == SkyStorey)
                {
                    Place place = Top(px, pz);
                    // The bank of another land may be close, but not in the middle of the house.
                    if (Math.Abs(i) + Math.Abs(j) < 2 && place.Biome != biome) return false;
                    here = place.Top;
                    if (here <= Sea) wet++;
                }
                else
                {
                    Cave cave = CaveAt(storey, px, pz, storey == 0 ? Top(px, pz).Top : Height);
                    // The builders have cut into the rock where the cavern was too narrow for them.
                    if (!cave.There || cave.Roof < cave.Floor + 3)
                    {
                        if (Math.Abs(i) < parts && Math.Abs(j) < parts || ++rock > 6) return false;
                        continue;
                    }
                    if (i == 0 && j == 0 && cave.Roof < cave.Floor + Math.Min(high, 12) - 5) return false;
                    here = cave.Floor;
                    if (here <= Lakes[storey]) wet++;
                }
                heights[count] = here;
                low = Math.Min(low, here);
                top = Math.Max(top, here);
                sum += here;
                count++;
            }
            floor = (int)Math.Round(sum / (float)count);
            if (storey != SkyStorey && kind != RuinKind.Pier)
            {
                // What stands on the floors of caverns is cut away, so only most of the ground has to be even.
                for (int i = 1; i < count; i++)
                    for (int k = i; k > 0 && heights[k] < heights[k - 1]; k--) (heights[k], heights[k - 1]) = (heights[k - 1], heights[k]);
                floor = Math.Max(heights[count / 2], Lakes[storey] + 1);
                int even = 0;
                for (int i = 0; i < count; i++)
                    if (Math.Abs(heights[i] - floor) <= 4) even++;
                return wet < 5 && even * 10 >= count * 7;
            }
            if (kind == RuinKind.Pier)
            {
                floor = Lakes[storey] + 1;
                return wet * 2 > count && top < floor + 3;
            }
            if (kind == RuinKind.WitchHut)
            {
                floor = Math.Max(Sea + 2, floor + 1);
                return low > Sea - 6 && top < floor + 3;
            }
            if (wet > 0) return false;
            floor = Math.Max(floor, Sea + 2);
            return top - low <= (kind == RuinKind.Temple ? 11 : kind == RuinKind.CliffTown ? 9 : 6);
        }

        /// <summary>All buildings whose yards come so near to a place, under the sky and far below.</summary>
        internal IEnumerable<Ruin> RuinsNear(int x, int z, int reach)
        {
            int far = reach + FarthestRuin;
            for (int storey = 0; storey <= SkyStorey; storey++)
            {
                int step = storey == SkyStorey ? RuinStep : DeepRuinStep;
                for (int gz = Floor(z - far, step); gz <= Floor(z + far, step); gz++)
                for (int gx = Floor(x - far, step); gx <= Floor(x + far, step); gx++)
                {
                    Ruin ruin = RuinIn(gx, gz, storey);
                    if (ruin != null && Math.Abs(ruin.Cell.X - x) <= reach + ruin.Reach && Math.Abs(ruin.Cell.Z - z) <= reach + ruin.Reach) yield return ruin;
                }
            }
        }

        /// <summary>The building a cell lies in or right beside, or null.</summary>
        public Ruin RuinAt(Cell c)
        {
            foreach (Ruin ruin in RuinsNear(c.X, c.Z, 0))
                if (c.Y >= ruin.Cell.Y - 4 && c.Y <= ruin.Cell.Y + Ruin.SizeOf(ruin.Kind).high + 2) return ruin;
            return null;
        }

        /// <summary>The nearest building that meets a wish, looking no further than so many squares of the grid, or null.</summary>
        public Ruin NearestRuin(Cell from, Func<Ruin, bool> wish, int squares = 14)
        {
            Ruin best = null;
            float least = float.MaxValue;
            for (int storey = 0; storey <= SkyStorey; storey++)
            {
                int step = storey == SkyStorey ? RuinStep : DeepRuinStep, mx = Floor(from.X, step), mz = Floor(from.Z, step);
                for (int ring = 0; ring <= squares && (ring - 1) * step < least; ring++)
                for (int gz = mz - ring; gz <= mz + ring; gz++)
                for (int gx = mx - ring; gx <= mx + ring; gx += Math.Abs(gz - mz) == ring || ring == 0 ? 1 : 2 * ring)
                {
                    Ruin ruin = RuinIn(gx, gz, storey);
                    if (ruin == null || !wish(ruin)) continue;
                    float away = Generator.Between(ruin.Cell, from);
                    if (away >= least) continue;
                    least = away;
                    best = ruin;
                }
            }
            return best;
        }
    }
}
