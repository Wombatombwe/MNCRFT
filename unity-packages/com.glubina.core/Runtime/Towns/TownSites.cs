using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// A place where a town can stand: plots in five rows of five without the corners, and roads between them. The seed
    /// decides it. Who lives there, if anybody, is up to <see cref="Town"/>.
    /// </summary>
    public sealed partial class TownSite
    {
        public const int Across = 5, Slots = Across * Across, Middle = Slots / 2;
        /// <summary>From the middle of a plot to the next, and from its middle to its edge.</summary>
        public const int Step = 20, Half = 7;
        /// <summary>From the middle of the town to the edge of what it changes.</summary>
        public const int Reach = 2 * Step + Half + Skirt;
        internal const int Skirt = 6;

        /// <summary>The place in the grid of towns.</summary>
        public readonly int GridX, GridZ;
        /// <summary>The middle of the middle plot, first free row.</summary>
        public readonly Cell Cell;
        public readonly Biome Biome;
        /// <summary>Whose land it is.</summary>
        public readonly Race Native;
        /// <summary>First free row of each plot, or 0 where the ground is too bad for one.</summary>
        internal readonly int[] Floors;
        /// <summary>Quarter turns of what stands on each plot: the front looks to a road.</summary>
        internal readonly int[] Turns = new int[Slots];
        /// <summary>Plots from the middle outwards.</summary>
        internal int[] Order { get; private set; }

        internal TownSite(int gridX, int gridZ, int x, int z, Biome biome, Race native, int[] floors)
        {
            (GridX, GridZ, Biome, Native, Floors) = (gridX, gridZ, biome, native, floors);
            Cell = new Cell(x, floors[Middle], z);
            var order = new List<int>();
            for (int i = 0; i < Slots; i++)
                if (Has(i)) order.Add(i);
            order.Sort((a, b) => Far(a) != Far(b) ? Far(a).CompareTo(Far(b)) : a.CompareTo(b));
            Order = order.ToArray();
            foreach (int slot in order) Turns[slot] = TurnOf(slot);
        }

        static int Far(int slot)
        {
            int i = slot % Across - 2, j = slot / Across - 2;
            return i * i + j * j;
        }

        internal bool Has(int slot) => Own ? spots[slot].Y != 0 : Floors[slot] != 0;

        internal bool Has(int i, int j) => i >= -2 && i <= 2 && j >= -2 && j <= 2 && Floors[i + 2 + (j + 2) * Across] != 0;

        // The front looks to -z, +x, +z, -x with 0 to 3 turns.
        static readonly (int x, int z)[] Fronts = { (0, -1), (1, 0), (0, 1), (-1, 0) };

        int TurnOf(int slot)
        {
            int i = slot % Across - 2, j = slot / Across - 2, best = 0, most = int.MinValue;
            for (int turn = 0; turn < 4; turn++)
            {
                var (x, z) = Fronts[turn];
                // There has to be a road, and best one that leads to the middle.
                int good = (Has(i + x, j + z) ? 10 : 0) - (Math.Abs(i + x) + Math.Abs(j + z));
                if (good > most) (most, best) = (good, turn);
            }
            return best;
        }

        /// <summary>The middle of a plot, first free row.</summary>
        public Cell Plot(int slot) => Own ? spots[slot] : new Cell(Cell.X + (slot % Across - 2) * Step, Floors[slot], Cell.Z + (slot / Across - 2) * Step);

        /// <summary>The road before the front of a plot.</summary>
        internal Cell Gate(int slot)
        {
            Cell c = Plot(slot);
            var (x, z) = Fronts[Turns[slot]];
            int away = Half + (Own ? 2 : 3), gx = c.X + x * away, gz = c.Z + z * away;
            if (Own) return new Cell(gx, c.Y, gz);
            return new Cell(gx, Ground(gx, gz, c.Y, out _, out _), gz);
        }

        /// <summary>The plot a place lies in, or -1.</summary>
        public int SlotAt(int x, int z)
        {
            if (Own) return Array.FindIndex(spots, c => c.Y != 0 && Math.Abs(x - c.X) <= Half && Math.Abs(z - c.Z) <= Half);
            int i = Land.Floor(x - Cell.X + Step / 2, Step), j = Land.Floor(z - Cell.Z + Step / 2, Step);
            if (!Has(i, j) || Math.Abs(x - Cell.X - i * Step) > Half || Math.Abs(z - Cell.Z - j * Step) > Half) return -1;
            return i + 2 + (j + 2) * Across;
        }

        public bool Near(int x, int z, int more = 0) => Math.Abs(x - Cell.X) <= (Own ? OwnReach : Reach) + more && Math.Abs(z - Cell.Z) <= (Own ? OwnReach : Reach) + more;

        /// <summary>
        /// How high the ground has to be at a place where the bare land reaches up to <paramref name="top"/>. Plots are
        /// flat, roads climb from one to the next, and around all of it the ground goes over into the land.
        /// </summary>
        internal int Ground(int x, int z, int top, out bool road, out bool inside)
        {
            road = inside = false;
            int dx = x - Cell.X, dz = z - Cell.Z, ci = Land.Floor(dx + Step / 2, Step), cj = Land.Floor(dz + Step / 2, Step);
            int low = int.MinValue, high = int.MaxValue, close = 0;
            float sum = 0f, weight = 0f;
            for (int j = cj - 1; j <= cj + 1; j++)
            for (int i = ci - 1; i <= ci + 1; i++)
            {
                if (!Has(i, j)) continue;
                int away = Math.Max(0, Math.Max(Math.Abs(dx - i * Step), Math.Abs(dz - j * Step)) - Half), floor = Floors[i + 2 + (j + 2) * Across];
                if (away == 0)
                {
                    inside = true;
                    return floor;
                }
                if (away <= 5)
                {
                    sum += floor / (float)away;
                    weight += 1f / away;
                    if (away <= 4) close++;
                }
                if (away > Skirt) continue;
                low = Math.Max(low, floor - away);
                high = Math.Min(high, floor + away);
            }
            if (close >= 2)
            {
                int u = Math.Abs(dx - ci * Step), v = Math.Abs(dz - cj * Step);
                road = u >= Half + 2 || v >= Half + 2;
                inside = true;
                return (int)Math.Round(sum / weight);
            }
            if (low == int.MinValue) return top;
            return low > high ? (low + high) / 2 : Math.Max(low, Math.Min(high, top));
        }
    }

    public sealed partial class Land
    {
        internal const int TownStep = 300;
        const int TownEdge = TownSite.Reach + 8, TownTries = 26, EnoughPlots = 13, FewestPlots = 9;
        const float TownsFromCamp = 105f, Peopled = 0.78f;

        readonly ConcurrentDictionary<(int x, int z), TownSite> townSites = new ConcurrentDictionary<(int, int), TownSite>();
        /// <summary>Who lives, or has lived, in each place. Null where nobody ever has.</summary>
        readonly ConcurrentDictionary<(int x, int z), Town> towns = new ConcurrentDictionary<(int, int), Town>();

        /// <summary>Parts of the land that had been changed before there were towns, in chunks. None may come there.</summary>
        internal readonly HashSet<(int x, int z)> Used = new HashSet<(int, int)>();
        /// <summary>Days since the beginning, for the dates of what is made. Only the world sets it.</summary>
        internal float Now;

        internal IEnumerable<Town> KnownTowns
        {
            get
            {
                foreach (var pair in towns)
                    if (pair.Value != null) yield return pair.Value;
            }
        }

        internal IEnumerable<TownSite> KnownSites
        {
            get
            {
                foreach (var pair in townSites)
                    if (pair.Value != null) yield return pair.Value;
            }
        }

        /// <summary>The place for a town in a square of the grid, or null.</summary>
        internal TownSite SiteIn(int gx, int gz) => townSites.GetOrAdd((gx, gz), key => FindTownSite(key.x, key.z));

        /// <summary>Who lives in a place, or null. Who has always lived there is known from the seed.</summary>
        internal Town TownIn(TownSite site) => towns.GetOrAdd((site.GridX, site.GridZ), key =>
            Luck(301, key.x, 0, key.z) > Peopled ? null : Town.Old(site, Bits(Seed + 302, key.x, key.z), Luck(303, key.x, 0, key.z), Now));

        internal void Settle(Town town) => towns[(town.Site.GridX, town.Site.GridZ)] = town;

        /// <summary>Places for towns that come so near to a place.</summary>
        internal IEnumerable<TownSite> SitesOfTowns(int x, int z, int reach)
        {
            int far = reach + TownSite.Reach;
            for (int gz = Floor(z - far, TownStep); gz <= Floor(z + far, TownStep); gz++)
            for (int gx = Floor(x - far, TownStep); gx <= Floor(x + far, TownStep); gx++)
            {
                TownSite site = SiteIn(gx, gz);
                if (site != null && site.Near(x, z, reach)) yield return site;
            }
        }

        TownSite FindTownSite(int gx, int gz)
        {
            TownSite best = null;
            int room = TownStep - 2 * TownEdge;
            for (int attempt = 0; attempt < TownTries; attempt++)
            {
                int x = gx * TownStep + TownEdge + (int)(Luck(304, gx, attempt, gz) * room), z = gz * TownStep + TownEdge + (int)(Luck(305, gx, attempt, gz) * room);
                float dx = x - Camp.X, dz = z - Camp.Z;
                if (dx * dx + dz * dz < TownsFromCamp * TownsFromCamp) continue;
                Place middle = Wild(x, z);
                if (middle.Top <= Sea + 1) continue;
                int[] floors = Plots(x, z, out int count);
                if (count < FewestPlots || best != null && count <= best.Order.Length) continue;
                best = new TownSite(gx, gz, x, z, middle.Biome, Peoples.Of(middle.Biome, Luck(306, gx, 0, gz)), floors);
                if (UsedAt(best)) best = null;
                else if (count >= EnoughPlots) break;
            }
            return best;
        }

        bool UsedAt(TownSite site)
        {
            if (Used.Count == 0) return false;
            const int reach = TownSite.Reach + GardenReach;
            for (int z = site.Cell.Z - reach >> 4; z <= site.Cell.Z + reach >> 4; z++)
            for (int x = site.Cell.X - reach >> 4; x <= site.Cell.X + reach >> 4; x++)
                if (Used.Contains((x, z))) return true;
            return false;
        }

        /// <summary>The first free row of each plot around a place, or 0. Each can be reached from the middle on foot.</summary>
        int[] Plots(int x, int z, out int count)
        {
            const int steepest = 4, dig = 4;
            var floors = new int[TownSite.Slots];
            var tried = new bool[TownSite.Slots];
            count = 0;
            var next = new Queue<(int slot, int from)>();
            next.Enqueue((TownSite.Middle, 0));
            tried[TownSite.Middle] = true;
            while (next.Count > 0)
            {
                var (slot, from) = next.Dequeue();
                int i = slot % TownSite.Across - 2, j = slot / TownSite.Across - 2, sum = 0, low = int.MaxValue, high = 0;
                bool wet = false;
                for (int b = -1; b <= 1 && !wet; b++)
                for (int a = -1; a <= 1; a++)
                {
                    int top = Wild(x + i * TownSite.Step + a * 6, z + j * TownSite.Step + b * 6).Top;
                    if (top <= Sea)
                    {
                        wet = true;
                        break;
                    }
                    sum += top;
                    low = Math.Min(low, top);
                    high = Math.Max(high, top);
                }
                if (wet || high - low > 9) continue;
                int floor = Math.Max(Sea + 2, (int)Math.Round(sum / 9f)), wish = from == 0 ? floor : Math.Max(from - steepest, Math.Min(from + steepest, floor));
                if (Math.Abs(wish - floor) > dig || !Fitting(floors, i, j, wish, steepest)) continue;
                floors[slot] = wish;
                count++;
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ni = i + dx, nj = j + dz;
                    if (Math.Abs(ni) > 2 || Math.Abs(nj) > 2 || Math.Abs(ni) == 2 && Math.Abs(nj) == 2) continue;
                    int side = ni + 2 + (nj + 2) * TownSite.Across;
                    if (tried[side]) continue;
                    tried[side] = true;
                    next.Enqueue((side, wish));
                }
            }
            return floors;
        }

        /// <summary>Whether roads to all plots around stay walkable.</summary>
        static bool Fitting(int[] floors, int i, int j, int wish, int steepest)
        {
            for (int b = Math.Max(-2, j - 1); b <= Math.Min(2, j + 1); b++)
            for (int a = Math.Max(-2, i - 1); a <= Math.Min(2, i + 1); a++)
            {
                int other = floors[a + 2 + (b + 2) * TownSite.Across];
                if (other != 0 && Math.Abs(other - wish) > steepest) return false;
            }
            return true;
        }

        /// <summary>Whether a tree or a bush would stand on a plot or a road of a town.</summary>
        static bool InTown(Draft draft, int x, int z)
        {
            foreach (Town town in draft.Towns)
            {
                if (!town.Site.Near(x, z)) continue;
                for (int dz = -3; dz <= 3; dz += 3)
                for (int dx = -3; dx <= 3; dx += 3)
                {
                    town.Site.Ground(x + dx, z + dz, 0, out _, out bool inside);
                    if (inside) return true;
                }
            }
            return false;
        }

        /// <summary>The ground, the roads and the houses of towns as they are today.</summary>
        void TownsHere(Draft draft)
        {
            foreach (Town town in draft.Towns)
            {
                TownSite site = town.Site;
                Style style = Style.Of(town.Race);
                for (int z = draft.Z; z < draft.Z + Size; z++)
                for (int x = draft.X; x < draft.X + Size; x++)
                {
                    if (!site.Near(x, z)) continue;
                    int top = draft.Places[x - draft.X + (z - draft.Z) * Size].Top, wish = site.Ground(x, z, top, out bool road, out bool inside);
                    if (top <= Sea) wish = inside ? wish : top;
                    if (wish == top && !inside) continue;
                    Block skin = draft.Get(x, top - 1, z), under = draft.Get(x, top - 3, z);
                    if (!Blocks.IsSolid(skin)) skin = Block.Dirt;
                    if (!Blocks.IsSolid(under)) under = Block.Stone;
                    for (int y = top - 1; y < wish; y++) draft.Put(x, y, z, y == wish - 1 ? skin : under);
                    for (int y = wish - 5; inside && y < wish; y++)
                        if (!draft.Solid(x, y, z)) draft.Put(x, y, z, under);
                    // Nothing hangs over the roofs.
                    int clear = inside ? Math.Max(top, wish + Plan.High) : top;
                    for (int y = wish; y < clear; y++) draft.Put(x, y, z, Block.Air);
                    if (wish < top) draft.Put(x, wish - 1, z, skin);
                    if (road) Road(draft, town, style, x, wish, z);
                }
                foreach (House house in town.Houses)
                {
                    Cell c = site.Plot(house.Slot);
                    if (!draft.Near(c.X, c.Z, TownSite.Half)) continue;
                    int stage = house.Stage, placed = house.Placed, level = stage & 15, target = stage >> 4;
                    for (int y = -1; y < Plan.High - 1; y++)
                    for (int z = Math.Max(draft.Z, c.Z - Plan.Half); z <= Math.Min(draft.Z + Size - 1, c.Z + Plan.Half); z++)
                    for (int x = Math.Max(draft.X, c.X - Plan.Half); x <= Math.Min(draft.X + Size - 1, c.X + Plan.Half); x++)
                    {
                        if (level == 0) continue;
                        Plan plan = PlanOf(town, house, level);
                        int at = Plan.At(x - c.X, y, z - c.Z);
                        if (plan.Blocks[at] == Plan.Leave) continue;
                        if (town.State == TownState.Left && plan.Blocks[at] != 0 && y >= 0 && Fallen(plan, at, x, c.Y + y, z, y)) continue;
                        draft.Put(x, c.Y + y, z, (Block)plan.Blocks[at], plan.Looks[at]);
                    }
                    if (target == 0) continue;
                    PlanStep[] steps = StepsOf(town, house, level, target);
                    for (int i = 0; i < Math.Min(placed, steps.Length); i++) draft.Put(c.X + steps[i].X, c.Y + steps[i].Y, c.Z + steps[i].Z, steps[i].Block, steps[i].Look);
                }
            }
        }

        /// <summary>Time takes a deserted house: first what is thin, then the roof.</summary>
        bool Fallen(Plan plan, int at, int x, int y, int z, int row)
        {
            var block = (Block)plan.Blocks[at];
            // Halves of doors and beds stay together.
            if (Blocks.IsDoor(block) || block == Block.Bed || block == Block.BedHead) return Luck(310, x >> 2, 0, z >> 2) < 0.6f;
            float gone = Blocks.IsShape(block) ? 0.3f + 0.03f * row : 0.02f + 0.035f * row;
            return Luck(311, x, y, z) < gone * (0.4f + 1.2f * Luck(312, x >> 2, y >> 2, z >> 2));
        }

        void Road(Draft draft, Town town, Style style, int x, int y, int z)
        {
            draft.Put(x, y - 1, z, Block.Air);
            float luck = Luck(313, x, 0, z);
            if (luck < 0.62f)
            {
                Block way = Blocks.Of(Block.Cube, style.Way);
                if (Blocks.IsThing(way)) draft.Put(x, y - 1, z, Block.Cube, Shapes.Look(style.Way));
                else draft.Put(x, y - 1, z, way);
            }
            else draft.Put(x, y - 1, z, luck < 0.9f ? Block.Gravel : Block.Dirt);
            // A light at every crossing.
            int u = Mod(x - town.Site.Cell.X, TownSite.Step), v = Mod(z - town.Site.Cell.Z, TownSite.Step);
            if (u != TownSite.Half + 2 || v != TownSite.Half + 2 || town.State == TownState.Left) return;
            draft.Put(x, y, z, style.Post, Shapes.Look(style.PostOf));
            draft.Put(x, y + 1, z, style.Post, Shapes.Look(style.PostOf));
            draft.Put(x, y + 2, z, Block.Lantern, Shapes.Look(style.Lamp));
        }

        static int Mod(int a, int b) => a - Floor(a, b) * b;
    }
}
