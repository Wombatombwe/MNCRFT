using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>One of the people of a town, while the player is near enough to see them. Saved nowhere.</summary>
    public sealed class Dweller
    {
        public readonly Town Town;
        /// <summary>Tells the people of a town apart: the same number is always the same person.</summary>
        public readonly int Number;
        public Calling Calling { get; internal set; }
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float Z { get; internal set; }
        public float FaceX { get; internal set; }
        public float FaceZ { get; internal set; } = -1f;
        public float Speed { get; internal set; }
        /// <summary>Busy with the hands.</summary>
        public bool Working { get; internal set; }
        /// <summary>Behind a door: nobody sees them.</summary>
        public bool Indoors { get; internal set; }
        /// <summary>Seconds until the next arrow of a guard.</summary>
        public float Rest { get; internal set; }

        internal Cell At;
        internal bool Sheltering;
        internal float Wait, Along;
        internal readonly Queue<Cell> Route = new Queue<Cell>();

        internal Dweller(Town town, int number) => (Town, Number) = (town, number);

        internal void Stand(Cell c)
        {
            At = c;
            X = c.X + 0.5f;
            Y = c.Y;
            Z = c.Z + 0.5f;
            Along = 0f;
        }
    }

    public sealed partial class Towns
    {
        /// <summary>People are out and about when the player is so near to the middle of their town.</summary>
        public const float FolkReach = 105f;
        public const int MostFolk = 16;
        const int WayPlaces = 5000, PlacesAtOnce = 250;
        const float Pace = 2.1f, Alarm = 14f;

        readonly List<Dweller> folk = new List<Dweller>();
        readonly Random random = new Random(7);
        readonly Dictionary<Cell, (Cell before, int far)> visited = new Dictionary<Cell, (Cell, int)>();
        readonly List<(int cost, Cell cell)> heap = new List<(int, Cell)>();
        Town shown;
        int turn;
        /// <summary>While a path is laid: the town whose yards it had better not cross.</summary>
        TownSite around;
        /// <summary>Who looks for a way just now, to where, and what they are up to there.</summary>
        Dweller seeker;
        Cell seekFrom, seekTo;
        bool seekWork, seekHide;

        /// <summary>Everybody who is on the streets, or behind a door, of the nearest town.</summary>
        public IReadOnlyList<Dweller> Folk => folk;

        void Walk(float seconds, Body player, Siege siege)
        {
            Town near = Nearest(player.Feet, t => t.State != TownState.Left && Flat(t.Site.Cell, player.Feet) < FolkReach && world.Has(t.Site.Cell.X >> 4, t.Site.Cell.Z >> 4));
            if (near != shown)
            {
                folk.Clear();
                seeker = null;
                shown = near;
            }
            if (near == null) return;
            // Somebody is born or comes, somebody goes.
            while (folk.Count > Math.Min(MostFolk, near.People)) folk.RemoveAt(folk.Count - 1);
            if (near.State == TownState.Living)
                while (folk.Count < Math.Min(MostFolk, near.People))
                {
                    var one = new Dweller(near, folk.Count);
                    if (!Place(one)) break;
                    folk.Add(one);
                }
            Employ(near);
            if (folk.Count == 0) return;
            // Only one at a time looks for a way, and a bit at a time: that is the only thing that takes long.
            if (seeker != null) Seek();
            turn = (turn + 1) % folk.Count;
            bool attacked = siege != null && siege.Attacked;
            for (int i = 0; i < folk.Count; i++) Live(folk[i], seconds, i == turn && seeker == null, siege, attacked);
            if (near.State == TownState.Leaving) folk.RemoveAll(d => d.Indoors);
        }

        /// <summary>What the first sixteen do stands for what all of them do.</summary>
        void Employ(Town town)
        {
            int next = 0;
            foreach (HouseKind kind in Work)
            {
                int some = town.Workers(kind);
                // Everybody who is needed is seen, but no crowd of one kind.
                for (int i = 0; i < Math.Min(some, 3) && next < folk.Count; i++) folk[next++].Calling = Peoples.CallingAt(kind).Value;
            }
            for (int i = 0; next < folk.Count; next++, i++) folk[next].Calling = i % 2 == 0 ? Calling.Carrier : Calling.Farmer;
        }

        static readonly HouseKind[] Work = { HouseKind.Yard, HouseKind.Farm, HouseKind.Mine, HouseKind.Barracks, HouseKind.Woodyard, HouseKind.Forge, HouseKind.Store, HouseKind.Tavern };

        bool Place(Dweller one)
        {
            Town town = one.Town;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Cell? c = Spot(town, random.Next(3) == 0 || town.Houses.Count == 0 ? -1 : town.Houses[random.Next(town.Houses.Count)].Slot);
                if (c == null) continue;
                one.Stand(c.Value);
                one.Wait = (float)random.NextDouble() * 5f;
                return true;
            }
            return false;
        }

        /// <summary>A free place in the yard of a house, or on a road.</summary>
        Cell? Spot(Town town, int slot)
        {
            TownSite site = town.Site;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                int near = slot >= 0 ? slot : site.Order[random.Next(site.Order.Length)];
                Cell c = slot >= 0 ? site.Plot(slot) + new Cell(random.Next(-7, 8), 0, random.Next(-7, 8)) : site.Gate(near) + new Cell(random.Next(-2, 3), 0, random.Next(-2, 3));
                // Not into somebody's room.
                if (Stands(c) is Cell free && (slot < 0 || world.Open(free))) return free;
            }
            return null;
        }

        /// <summary>The floor at a place or a few rows from it, or null.</summary>
        Cell? Stands(Cell c)
        {
            if (!world.Has(c.X >> 4, c.Z >> 4)) return null;
            for (int y = 3; y >= -4; y--)
            {
                Cell at = c + new Cell(0, y, 0);
                if (Free(at) && Free(at.Up) && world.Bears(at) && world.Water(at) == 0) return at;
            }
            return null;
        }

        bool Free(Cell c) => !world.IsSolid(c) || Blocks.IsDoor(world.Get(c)) || Blocks.IsGate(world.Get(c));

        void Live(Dweller one, float seconds, bool mayThink, Siege siege, bool attacked)
        {
            one.Rest = Math.Max(0f, one.Rest - seconds);
            one.Speed = 0f;
            bool danger = siege != null && siege.FoeNear(one.X, one.Y, one.Z, Alarm);
            if (danger && one.Calling == Calling.Guard)
            {
                one.Working = false;
                if (one.Rest <= 0f && siege.GuardShoots(one.X, one.Y + 1.4f, one.Z, out float x, out float z))
                {
                    (one.FaceX, one.FaceZ) = (x, z);
                    one.Rest = Siege.HelperEvery;
                }
                if (one.Rest > 0f) return;
            }
            bool leaving = one.Town.State == TownState.Leaving, hide = !leaving && one.Calling != Calling.Guard && (danger || attacked || siege != null && siege.Night);
            if (one.Indoors)
            {
                if (hide || leaving || (one.Wait -= seconds) > 0f) return;
                one.Indoors = false;
            }
            if (hide != one.Sheltering)
            {
                // Whatever they were at has to wait.
                one.Sheltering = hide;
                one.Wait = danger ? 0f : (float)random.NextDouble() * 4f;
                one.Route.Clear();
                one.Stand(one.At);
            }
            if (one.Route.Count > 0)
            {
                Step(one, seconds * (danger ? 1.9f : leaving ? 1.3f : 1f));
                return;
            }
            if ((one.Wait -= seconds) > 0f || !mayThink) return;
            one.Working = false;
            Think(one, hide, leaving);
        }

        void Think(Dweller one, bool hide, bool leaving)
        {
            Town town = one.Town;
            one.Wait = 1f + (float)random.NextDouble() * 2f;
            Cell? goal;
            bool work = false;
            if (leaving)
            {
                // Out of the town, the way every one of them has come.
                Cell middle = town.Site.Cell;
                float dx = one.At.X - middle.X, dz = one.At.Z - middle.Z, far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dz * dz));
                if (far > TownSite.Reach - 6)
                {
                    one.Indoors = true;
                    return;
                }
                goal = Stands(one.At + new Cell((int)(dx / far * 14f) + random.Next(-3, 4), 0, (int)(dz / far * 14f) + random.Next(-3, 4)));
            }
            else if (hide)
            {
                House home = Home(one);
                Cell door = home == null ? one.At : Before(town, home);
                if (Math.Abs(door.X - one.At.X) + Math.Abs(door.Z - one.At.Z) <= 2 || one.At.Equals(door))
                {
                    one.Indoors = true;
                    one.Wait = 3f + (float)random.NextDouble() * 12f;
                    return;
                }
                goal = Stands(door);
            }
            else
            {
                double luck = random.NextDouble();
                House at = Place(town, one);
                // Most of the time at work; now and then on an errand, to the hall, or for a talk on the road.
                if (at != null && luck < (one.Calling == Calling.Carrier || one.Calling == Calling.Guard ? 0.35 : 0.75))
                {
                    goal = Spot(town, at.Slot);
                    work = true;
                }
                else goal = Spot(town, luck < 0.88 && town.Houses.Count > 0 ? town.Houses[random.Next(town.Houses.Count)].Slot : -1);
            }
            if (goal == null) return;
            (seeker, seekFrom, seekTo, seekWork, seekHide) = (one, one.At, goal.Value, work, hide);
            one.Route.Clear();
            Begin(seekFrom, seekTo);
        }

        void Seek()
        {
            Dweller one = seeker;
            bool? found = Search(seekFrom, seekTo, PlacesAtOnce, one.Route);
            if (found == null) return;
            seeker = null;
            // Meanwhile something else may have come up.
            if (!folk.Contains(one) || !one.At.Equals(seekFrom) || one.Sheltering != seekHide)
            {
                one.Route.Clear();
                return;
            }
            bool hide = seekHide, work = seekWork;
            if (!found.Value)
            {
                // Walled in, or the ground has gone from under the feet: back to the street.
                if (hide) one.Indoors = true;
                else if (!world.Bears(one.At) || random.Next(6) == 0) Place(one);
                return;
            }
            one.Working = work;
            one.Wait = work ? 5f + (float)random.NextDouble() * 9f : 2f + (float)random.NextDouble() * 5f;
        }

        /// <summary>Where someone works now: builders at the house that grows.</summary>
        House Place(Town town, Dweller one)
        {
            if (one.Calling == Calling.Builder && town.Work is House growing) return growing;
            House best = null;
            int number = one.Number;
            foreach (House house in town.Houses)
                if (Peoples.CallingAt(house.Kind) == one.Calling && (best == null || (house.Slot + number) % 3 == 0)) best = house;
            return best;
        }

        static House Home(Dweller one)
        {
            House best = null;
            int left = one.Number;
            for (int round = 0; round < 2; round++)
                foreach (House house in one.Town.Houses)
                {
                    if (house.Level == 0 || house.Kind != HouseKind.Home && house.Kind != HouseKind.Hall) continue;
                    best = house;
                    if ((left -= 3) < 0) return best;
                }
            return best;
        }

        /// <summary>The place before the door of a house.</summary>
        internal Cell Before(Town town, House house)
        {
            Cell plot = town.Site.Plot(house.Slot), gate = town.Site.Gate(house.Slot);
            int x = Math.Sign(gate.X - plot.X), z = Math.Sign(gate.Z - plot.Z);
            for (int far = 2; far < TownSite.Half; far++)
            {
                Cell c = plot + new Cell(x * far, 0, z * far);
                if (Blocks.IsDoor(world.Get(c))) return c + new Cell(x * 2, 0, z * 2);
            }
            return plot + new Cell(x * 5, 0, z * 5);
        }

        void Step(Dweller one, float seconds)
        {
            Cell next = one.Route.Peek(), from = one.At;
            if (!Free(next) || !Free(next.Up) || !world.Bears(next))
            {
                one.Route.Clear();
                one.Working = false;
                one.Stand(from);
                return;
            }
            int dx = next.X - from.X, dz = next.Z - from.Z, rise = next.Y - from.Y;
            float length = dx != 0 && dz != 0 ? 1.414f : 1f;
            (one.FaceX, one.FaceZ) = (dx / length, dz / length);
            one.Speed = Pace;
            one.Along += seconds * Pace / length;
            if (one.Along >= 1f)
            {
                one.Route.Dequeue();
                one.Stand(next);
                return;
            }
            float part = one.Along, climb = rise > 0 ? part * 2.2f : part * 2.2f - 1.2f;
            one.X = from.X + 0.5f + dx * part;
            one.Z = from.Z + 0.5f + dz * part;
            one.Y = from.Y + rise * Math.Max(0f, Math.Min(1f, climb));
        }

        // ---- Ways

        static int Guess(Cell a, Cell b)
        {
            int x = Math.Abs(a.X - b.X), z = Math.Abs(a.Z - b.Z);
            return 10 * Math.Max(x, z) + 4 * Math.Min(x, z) + 4 * Math.Abs(a.Y - b.Y);
        }

        internal bool FindWay(Cell from, Cell to, Queue<Cell> way)
        {
            Begin(from, to);
            return Search(from, to, int.MaxValue, way).Value;
        }

        void Begin(Cell from, Cell to)
        {
            visited.Clear();
            heap.Clear();
            visited[from] = (from, 0);
            Push(Guess(from, to), from);
        }

        /// <summary>Looks at some more places. Null while it is not known yet.</summary>
        bool? Search(Cell from, Cell to, int places, Queue<Cell> way)
        {
            way.Clear();
            while (heap.Count > 0 && visited.Count < WayPlaces)
            {
                if (places-- <= 0) return null;
                Cell c = Pop();
                if (c.Equals(to))
                {
                    var back = new List<Cell>();
                    for (; !c.Equals(from); c = visited[c].before) back.Add(c);
                    for (int i = back.Count - 1; i >= 0; i--) way.Enqueue(back[i]);
                    return true;
                }
                int far = visited[c].far;
                for (int side = 0; side < 8; side++)
                {
                    int dx = side < 4 ? side == 0 ? 1 : side == 1 ? -1 : 0 : (side & 1) * 2 - 1, dz = side < 4 ? side == 2 ? 1 : side == 3 ? -1 : 0 : (side & 2) - 1;
                    Cell n = c + new Cell(dx, 0, dz);
                    if (side >= 4)
                    {
                        // Across a corner only over even ground, and past no edge.
                        if (!Open(n) || !Open(c + new Cell(dx, 0, 0)) || !Open(c + new Cell(0, 0, dz))) continue;
                        Visit(n, 14);
                        continue;
                    }
                    if (Open(n)) Visit(n, 10);
                    else if (Free(n) && Free(n.Up) && Open(n.Down)) Visit(n.Down, 14);
                    else if (!Free(n) && Free(c.Up.Up) && Open(n.Up)) Visit(n.Up, 16);
                }

                void Visit(Cell n, int cost)
                {
                    if (around != null && around.SlotAt(n.X, n.Z) >= 0) cost += 60;
                    if (visited.TryGetValue(n, out var old) && old.far <= far + cost) return;
                    visited[n] = (c, far + cost);
                    Push(far + cost + Guess(n, to), n);
                }
            }
            return false;
        }

        bool Open(Cell c) => Free(c) && Free(c.Up) && world.Bears(c) && world.Water(c) < 3 && world.Get(c.Down) != Block.Magma;

        void Push(int cost, Cell cell)
        {
            heap.Add((cost, cell));
            int i = heap.Count - 1;
            while (i > 0 && heap[(i - 1) / 2].cost > heap[i].cost)
            {
                (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]);
                i = (i - 1) / 2;
            }
        }

        Cell Pop()
        {
            Cell top = heap[0].cell;
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int least = i, left = 2 * i + 1;
                if (left < last && heap[left].cost < heap[least].cost) least = left;
                if (left + 1 < last && heap[left + 1].cost < heap[least].cost) least = left + 1;
                if (least == i) return top;
                (heap[i], heap[least]) = (heap[least], heap[i]);
                i = least;
            }
        }

        /// <summary>Who someone looks at from close by, or null.</summary>
        public Dweller Ahead(float x, float y, float z, float dx, float dy, float dz)
        {
            Dweller best = null;
            float least = 0.9f;
            foreach (Dweller one in folk)
            {
                if (one.Indoors) continue;
                float hx = one.X - x, hy = one.Y + 1.1f - y, hz = one.Z - z, away = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                if (away > 3.6f || away < 0.01f) continue;
                float straight = (hx * dx + hy * dy + hz * dz) / away;
                if (straight > least) (least, best) = (straight, one);
            }
            return best;
        }

        /// <summary>Whoever is spoken to stands still and looks at the player.</summary>
        public void Greet(Dweller one, Body player)
        {
            if (seeker == one) seeker = null;
            one.Route.Clear();
            one.Stand(one.At);
            one.Working = false;
            one.Wait = 4f;
            float x = player.X - one.X, z = player.Z - one.Z, far = Math.Max(0.01f, (float)Math.Sqrt(x * x + z * z));
            (one.FaceX, one.FaceZ) = (x / far, z / far);
        }
    }

    public sealed partial class Siege
    {
        internal bool FoeNear(float x, float y, float z, float reach)
        {
            foreach (Enemy enemy in enemies)
            {
                if (enemy.Asleep || enemy == Keeper) continue;
                float dx = enemy.Body.X - x, dy = enemy.Body.Y - y, dz = enemy.Body.Z - z;
                if (dx * dx + dy * dy + dz * dz < reach * reach) return true;
            }
            return false;
        }

        internal bool GuardShoots(float x, float y, float z, out float faceX, out float faceZ)
        {
            if (!Snipe(x, y, z, 0.4f, HelperReach, HelperDamage, false, out faceX, out faceZ)) return false;
            Note(SiegeEvent.HelperShoots, x, y, z);
            return true;
        }
    }
}
