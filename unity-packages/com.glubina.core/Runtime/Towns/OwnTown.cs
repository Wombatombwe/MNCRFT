using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>Why a house cannot stand somewhere.</summary>
    public enum Obstacle : byte { None, Water, Steep, House, Thing, Neighbours, Far, Edge, Many }

    /// <summary>What can be done with a house of one's own.</summary>
    public enum Repair : byte { Done, Whole, NoStock, Away }

    public sealed partial class TownSite
    {
        /// <summary>Where the door of a house looks after so many turns.</summary>
        public static (int x, int z) Front(int turn) => Fronts[turn & 3];

        /// <summary>So far from its hall reaches a town of the player.</summary>
        public const int OwnReach = 80;

        /// <summary>A place of the player: every plot lies where they have put it.</summary>
        public readonly bool Own;
        // Where each plot is. Free ones are at row 0.
        readonly Cell[] spots;

        internal TownSite(Cell cell, Biome biome)
        {
            (Own, Cell, Biome, GridX, GridZ) = (true, cell, biome, int.MinValue, int.MinValue);
            spots = new Cell[Slots];
            Order = Array.Empty<int>();
        }

        internal void Mark(int slot, Cell cell, int turn)
        {
            spots[slot] = cell;
            Turns[slot] = turn;
            var used = new List<int>();
            for (int i = 0; i < Slots; i++)
                if (Has(i)) used.Add(i);
            Order = used.ToArray();
        }

        internal int FreeSpot() => Array.FindIndex(spots, c => c.Y == 0);
    }

    // The player's own people do what they are told, and nothing else.
    public sealed partial class Town
    {
        /// <summary>The player has an eye on it, and that helps.</summary>
        const float OwnHaste = 1.8f;

        /// <summary>For every kind of house: 0 rests, 1 as usual, 2 before all others. Null when it is not a town of the player.</summary>
        byte[] zeals;

        public bool Own => Site.Own;
        /// <summary>The house that was finished last.</summary>
        public House Finished { get; private set; }

        /// <summary>So many houses the hall can look after.</summary>
        public int MostHouses => Math.Min(TownSite.Slots, 2 + 7 * Level + (Level == Peoples.HighestLevel ? 2 : 0));

        internal static Town Of(Race race, Cell hall, int turn, Biome biome, int seed)
        {
            var site = new TownSite(hall, biome);
            site.Mark(0, hall, turn);
            var town = new Town(site, race, seed) { Met = true, Wealth = 1f };
            town.Free();
            // The first one is paid with what the settlers were given.
            town.houses = new[] { new House(0, HouseKind.Hall) { Stage = 1 << 4 } };
            return town;
        }

        void Free()
        {
            zeals = new byte[Peoples.Houses];
            for (int i = 0; i < zeals.Length; i++) zeals[i] = 1;
        }

        public int Zeal(HouseKind kind) => zeals?[(int)kind] ?? 1;

        /// <summary>More, less or no work in a kind of house.</summary>
        public void SetZeal(HouseKind kind, int zeal)
        {
            if (zeals != null) zeals[(int)kind] = (byte)Math.Max(0, Math.Min(2, zeal));
        }

        /// <summary>Places to work in a kind of house.</summary>
        public int Jobs(HouseKind kind) => Peoples.CallingAt(kind) == null ? 0 : Sum(kind) * (kind == HouseKind.Farm ? 2 : 1) + (kind == HouseKind.Yard ? 1 : 0);

        internal House Order(HouseKind kind, Cell plot, int turn)
        {
            int slot = Site.FreeSpot();
            Site.Mark(slot, plot, turn);
            var house = new House(slot, kind) { Ordered = 1 };
            var all = new House[houses.Length + 1];
            houses.CopyTo(all, 0);
            all[houses.Length] = house;
            houses = all;
            return house;
        }

        /// <summary>Whether a house could be made better now. None may be better than the hall.</summary>
        public bool CanGrow(House house) => house.Level > 0 && house.Target == 0 && house.Ordered == 0 && house.Level < Peoples.HighestLevel && (house.Kind == HouseKind.Hall || house.Level < Level);

        public bool Grow(House house)
        {
            if (!CanGrow(house)) return false;
            house.Ordered = house.Level + 1;
            return true;
        }

        internal void Remove(House house)
        {
            houses = Array.FindAll(houses, h => h != house);
            Site.Mark(house.Slot, default, 0);
            if (Finished == house) Finished = null;
        }

        /// <summary>Begins the first order there is enough for.</summary>
        void Obey()
        {
            foreach (House house in houses)
            {
                if (house.Ordered <= house.Level) continue;
                if (LackFor(house.Kind, house.Ordered) is Good lack)
                {
                    Lacks ??= lack;
                    continue;
                }
                Lacks = null;
                var (wood, stone, metal) = Price(house.Kind, house.Ordered);
                Add(Good.Wood, -wood);
                Add(Good.Stone, -stone);
                Add(Good.Metal, -metal);
                house.Stage = house.Level | house.Ordered << 4;
                house.Ordered = 0;
                return;
            }
        }

        /// <summary>What there is too little of for a level of a house, or null.</summary>
        public Good? LackFor(HouseKind kind, int level)
        {
            var (wood, stone, metal) = Price(kind, level);
            return Stock(Good.Wood) < wood ? Good.Wood : Stock(Good.Stone) < stone ? Good.Stone : Stock(Good.Metal) < metal ? Good.Metal : (Good?)null;
        }

        /// <summary>Wood, stone and metal for a level of a house here.</summary>
        public (int wood, int stone, int metal) Price(HouseKind kind, int level) => Peoples.Price(Race, kind, level);

        internal void WriteOwn(BinaryWriter to)
        {
            to.Write(Site.Cell.X);
            to.Write(Site.Cell.Y);
            to.Write(Site.Cell.Z);
            to.Write((byte)Site.Biome);
            for (int slot = 0; slot < TownSite.Slots; slot++)
            {
                Cell c = Site.Plot(slot);
                to.Write(c.X);
                to.Write(c.Y);
                to.Write(c.Z);
                to.Write((byte)Site.Turns[slot]);
            }
            Write(to);
            foreach (House house in houses) to.Write((byte)house.Ordered);
            to.Write(zeals);
        }

        internal static Town ReadOwn(BinaryReader from, Land land)
        {
            var site = new TownSite(new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32()), (Biome)from.ReadByte());
            for (int slot = 0; slot < TownSite.Slots; slot++) site.Mark(slot, new Cell(from.ReadInt32(), from.ReadInt32(), from.ReadInt32()), from.ReadByte() & 3);
            Town town = Read(from, land, site) ?? throw new InvalidDataException("Bad own town.");
            foreach (House house in town.houses) house.Ordered = Math.Min(from.ReadByte(), (byte)Peoples.HighestLevel);
            town.zeals = from.ReadBytes(Peoples.Houses);
            if (town.zeals.Length != Peoples.Houses) throw new InvalidDataException("Bad own town.");
            return town;
        }
    }

    public sealed partial class Towns
    {
        /// <summary>What the first settlers want to take with them.</summary>
        public static readonly (Good good, int count)[] Dowry = { (Good.Wood, 24), (Good.Stone, 24), (Good.Food, 8) };
        const int Slope = 4, MostHeight = 10;

        /// <summary>The town of the player, or null.</summary>
        public Town Own { get; private set; }

        /// <summary>People come only from those the player has met; humans have heard of everybody.</summary>
        public bool WouldCome(Race race) => race == Race.Human || all.Exists(t => t.Race == race && t.Met);

        public bool CanFound(Run run, Race race)
        {
            if (Own != null || !WouldCome(race)) return false;
            foreach (var (good, count) in Dowry)
                if (Bring(run, race, good) < count) return false;
            return true;
        }

        /// <summary>How much of a good the player has with them for a people.</summary>
        public int Bring(Run run, Race race, Good good)
        {
            int count = 0;
            foreach (Block item in Givable)
                if (Peoples.GoodOf(race, item) == good) count += run.Count(item);
            return count;
        }

        /// <summary>Whether a house could stand around a place, and where exactly: on the ground there, first free row.</summary>
        public Obstacle Look(int x, int z, out Cell plot)
        {
            plot = new Cell(x, 0, z);
            if (Own != null)
            {
                if (Own.Houses.Count >= Own.MostHouses) return Obstacle.Many;
                if (Math.Abs(x - Own.Site.Cell.X) > TownSite.OwnReach - 12 || Math.Abs(z - Own.Site.Cell.Z) > TownSite.OwnReach - 12) return Obstacle.Far;
            }
            const int edge = TownSite.Half + Slope;
            foreach (int dz in new[] { -edge, edge })
            foreach (int dx in new[] { -edge, edge })
                if (!world.Has(x + dx >> 4, z + dz >> 4)) return Obstacle.Edge;
            var tops = new List<int>();
            bool wet = false, thing = false;
            for (int dz = -TownSite.Half; dz <= TownSite.Half; dz++)
            for (int dx = -TownSite.Half; dx <= TownSite.Half; dx++)
            {
                int top = GroundAt(x + dx, z + dz);
                tops.Add(top);
                wet |= world.Water(new Cell(x + dx, top, z + dz)) > 0;
            }
            tops.Sort();
            int floor = tops[tops.Count / 2];
            plot = new Cell(x, floor, z);
            if (Own != null)
                foreach (House house in Own.Houses)
                {
                    // Between two houses there is always room to walk.
                    Cell c = Own.Site.Plot(house.Slot);
                    if (Math.Max(Math.Abs(c.X - x), Math.Abs(c.Z - z)) < 2 * TownSite.Half + 3) return Obstacle.House;
                }
            if (wet) return Obstacle.Water;
            // A few single stones or holes do not matter.
            if (tops[tops.Count * 97 / 100] - tops[tops.Count * 3 / 100] > MostHeight) return Obstacle.Steep;
            if (floor < 2 || floor + Plan.High >= world.SizeY) return Obstacle.Steep;
            int far = TownSite.Half + 1;
            for (int dz = -far; dz <= far && !thing; dz++)
            for (int dx = -far; dx <= far && !thing; dx++)
            for (int y = 0; y < Plan.High && !thing; y++) thing = IsPrecious(new Cell(x + dx, floor + y, z + dz));
            if (thing) return Obstacle.Thing;
            int near = Own != null ? TownSite.Half + 4 : TownSite.OwnReach;
            foreach (Town town in all)
                if (!town.Own && town.State != TownState.Left && town.Site.Near(x, z, near)) return Obstacle.Neighbours;
            return Obstacle.None;
        }

        /// <summary>Whatever somebody has made and would miss.</summary>
        static bool Precious(Block block) => block == Block.Hearth || block == Block.Chest || block == Block.Site || block == Block.Crate || block == Block.Pump || block == Block.Heart || block == Block.Vault
            || Blocks.IsTrap(block) || Blocks.IsMachine(block) || Blocks.IsShape(block);

        bool IsPrecious(Cell c) => Precious(world.Get(c)) && !IsPath(c) && !world.IsCane(c);

        /// <summary>A stone of the paths they have laid themselves. A new house may stand on it.</summary>
        bool IsPath(Cell c) => Own != null && world.Get(c) == Block.Cube && world.Look(c) == Shapes.Look(Style.Of(Own.Race).Way) && !world.IsSolid(c.Up) && !Blocks.IsShape(world.Get(c.Down));

        static bool Wild(Block block) => Blocks.IsLeaves(block) || Blocks.IsPlant(block) || Blocks.IsTrunk(block);

        /// <summary>First free row above the ground; trees and houses of wood are not the ground.</summary>
        int GroundAt(int x, int z)
        {
            for (int y = world.Top(x, z) - 1; y > 0; y--)
            {
                Block block = world.Get(new Cell(x, y, z));
                if (Blocks.IsSolid(block) && !Wild(block) && (!Blocks.IsShape(block) || IsPath(new Cell(x, y, z)))) return y + 1;
            }
            return 0;
        }

        /// <summary>The first settlers come and begin with their hall. Null when it cannot be.</summary>
        public Town Found(Run run, Race race, Cell plot, int turn)
        {
            if (!CanFound(run, race) || Look(plot.X, plot.Z, out plot) != Obstacle.None) return null;
            foreach (var (good, count) in Dowry)
            {
                int left = count;
                foreach (Block item in Givable)
                {
                    int some = Peoples.GoodOf(race, item) == good ? Math.Min(left, run.Count(item)) : 0;
                    if (some <= 0) continue;
                    run.Give(item, -some);
                    left -= some;
                }
            }
            Town town = Town.Of(race, plot, turn & 3, land.BiomeAt(plot.X, plot.Z), land.Seed * 31 + plot.X * 7 + plot.Z * 13);
            town.Add(Good.Wood, Prepare(town, plot));
            Take(town);
            return town;
        }

        void Take(Town town)
        {
            Own = town;
            known.Add(town);
            all.Add(town);
        }

        /// <summary>Has a house built. It waits until its turn comes and there is enough for it.</summary>
        public House Order(HouseKind kind, Cell plot, int turn)
        {
            if (Own == null || kind == HouseKind.Hall || Look(plot.X, plot.Z, out plot) != Obstacle.None) return null;
            House house = Own.Order(kind, plot, turn & 3);
            Own.Add(Good.Wood, Prepare(Own, plot));
            return house;
        }

        /// <summary>Levels the ground for a plot and lets it go over into the land around. Returns how much wood was cut for it.</summary>
        int Prepare(Town town, Cell c)
        {
            int cut = 0;
            const int half = TownSite.Half, far = half + Slope;
            for (int dz = -far; dz <= far; dz++)
            for (int dx = -far; dx <= far; dx++)
            {
                int x = c.X + dx, z = c.Z + dz, away = Math.Max(0, Math.Max(Math.Abs(dx), Math.Abs(dz)) - half), top = GroundAt(x, z);
                if (away > 0 && town.Site.SlotAt(x, z) >= 0) continue;
                int wish = Math.Max(c.Y - away, Math.Min(c.Y + away, top));
                bool precious = false;
                for (int y = Math.Min(top, wish) - 1; y < c.Y + Plan.High && away > 0 && !precious; y++) precious = IsPrecious(new Cell(x, y, z));
                if (precious || away > 1 && world.Water(new Cell(x, top, z)) > 0) continue;
                Block skin = world.Get(new Cell(x, top - 1, z));
                if (Blocks.IsShape(skin) || Blocks.IsTrunk(skin) || !Blocks.IsSolid(skin) || skin == Block.Tilled) skin = Block.Dirt;
                for (int y = Math.Max(world.Top(x, z), c.Y + Plan.High); y >= wish; y--)
                {
                    var at = new Cell(x, y, z);
                    Block old = world.Get(at);
                    // Trees go all the way up, but only near the house.
                    // A whole tree needs more room, and none stays where the ground goes up or down.
                    if (old == Block.Air || Wild(old) && away > 2 && !(Blocks.IsTree(old) && (away <= 4 || wish != top)) || y >= c.Y + Plan.High && !Wild(old)) continue;
                    // The trunk comes down with its foot.
                    if (Blocks.IsBole(old) && !Trees.Foot(world, at).Equals(at)) continue;
                    if (old == Block.Tree || old == Block.Stump) cut += Trees.Info(world.Look(at)).Logs / (old == Block.Tree ? 1 : 3);
                    else if (Blocks.IsTrunk(old) && !Blocks.IsTree(old)) cut++;
                    world.Set(at, Block.Air);
                }
                for (int y = top; y < wish; y++) world.Set(new Cell(x, y, z), y == wish - 1 ? skin : Block.Dirt);
                if (wish < top) world.Set(new Cell(x, wish - 1, z), skin);
                // A house does not stand on a hole.
                for (int y = wish - 4; away == 0 && y < wish - 1; y++)
                    if (!world.IsSolid(new Cell(x, y, z))) world.Set(new Cell(x, y, z), Block.Dirt);
            }
            // From now on this land is kept as it is, and what is built while it is away is done when it comes back.
            for (int z = c.Z - half >> 4; z <= c.Z + half >> 4; z++)
            for (int x = c.X - half >> 4; x <= c.X + half >> 4; x++)
                if (world.ColumnAt(x, z) is Column column) (column.Changed, column.Packed) = (true, null);
            return cut / 2;
        }

        /// <summary>A path from the door of a new house to the hall, wherever one can walk.</summary>
        void Pave(Town town, House house)
        {
            Style style = Style.Of(town.Race);
            Cell gate = town.Site.Gate(house.Slot), hall = town.Site.Gate(town.Houses[0].Slot);
            if (Stands(gate) is Cell from) Way(from);
            if (house.Kind == HouseKind.Hall || !(Stands(gate) is Cell start) || !(Stands(hall) is Cell end)) return;
            seeker = null;
            var way = new Queue<Cell>();
            // Paths go around the yards.
            around = town.Site;
            bool found = FindWay(start, end, way);
            around = null;
            if (!found) return;
            foreach (Cell c in way)
            {
                Way(c);
                Way(c + new Cell(1, 0, 0));
                Way(c + new Cell(0, 0, 1));
            }

            void Way(Cell c)
            {
                Block ground = world.Get(c.Down);
                if (town.Site.SlotAt(c.X, c.Z) >= 0 || world.IsSolid(c) || !Earthen(ground)) return;
                if (Blocks.IsPlant(world.Get(c))) world.Set(c, Block.Air);
                Block paved = Blocks.Of(Block.Cube, style.Way);
                if ((c.X * 7 + c.Z * 13 & 7) < 3) world.Set(c.Down, Block.Gravel);
                else if (Blocks.IsThing(paved)) world.Set(c.Down, Block.Cube, Shapes.Look(style.Way));
                else world.Set(c.Down, paved);
            }
        }

        /// <summary>Whether there is a way from one house to another.</summary>
        public bool CanWalk(House a, House b)
        {
            seeker = null;
            return Stands(Own.Site.Gate(a.Slot)) is Cell from && Stands(Own.Site.Gate(b.Slot)) is Cell to && FindWay(from, to, new Queue<Cell>());
        }

        bool Earthen(Block block) => Blocks.IsSolid(block) && !Wild(block) && !Precious(block);

        /// <summary>Whether all of a house is there to work on.</summary>
        bool Whole(Cell c)
        {
            foreach (int z in new[] { -Plan.Half, Plan.Half })
            foreach (int x in new[] { -Plan.Half, Plan.Half })
                if (!world.Has(c.X + x >> 4, c.Z + z >> 4)) return false;
            return true;
        }

        /// <summary>Takes a house down, or an order back. Half of what it was made of is saved.</summary>
        public bool Remove(House house)
        {
            if (Own == null || house.Kind == HouseKind.Hall) return false;
            Cell c = Own.Site.Plot(house.Slot);
            if (!Whole(c)) return false;
            for (int y = Plan.High - 2; y >= 0; y--)
            for (int z = -Plan.Half; z <= Plan.Half; z++)
            for (int x = -Plan.Half; x <= Plan.Half; x++)
            {
                Cell at = c + new Cell(x, y, z);
                Block there = world.Get(at);
                // What the player has added stays.
                if (there == Block.Air || !Theirs(house, x, y, z, there)) continue;
                world.Set(at, Block.Air);
            }
            for (int level = 1; level <= house.Level; level++) Refund(house.Kind, level);
            if (house.Target > 0) Refund(house.Kind, house.Target);
            Own.Remove(house);
            return true;
        }

        void Refund(HouseKind kind, int level)
        {
            var (wood, stone, metal) = Own.Price(kind, level);
            Own.Add(Good.Wood, wood / 2);
            Own.Add(Good.Stone, stone / 2);
            Own.Add(Good.Metal, metal / 2);
        }

        bool Theirs(House house, int x, int y, int z, Block there)
        {
            int at = Plan.At(x, y, z);
            return Is(house.Level) || Is(house.Target);
            bool Is(int level)
            {
                if (level == 0) return false;
                var planned = (Block)land.PlanOf(Own, house, level).Blocks[at];
                // Houses from before there were works have something plainer in these places.
                return planned == there || Blocks.IsMachine(there) && Blocks.IsMachine(planned) || Blocks.IsWork(planned) && (there == Block.Bricks || there == Block.DarkBricks || there == Block.Cube);
            }
        }

        /// <summary>How many blocks of a finished house are missing.</summary>
        public int Missing(House house)
        {
            if (Own == null || house.Level == 0 || house.Target > 0 || !Whole(Own.Site.Plot(house.Slot))) return 0;
            int count = 0;
            foreach (var _ in Holes(house)) count++;
            return count;
        }

        IEnumerable<PlanStep> Holes(House house)
        {
            Plan plan = land.PlanOf(Own, house, house.Level);
            Cell c = Own.Site.Plot(house.Slot);
            for (int y = -1; y < Plan.High - 1; y++)
            for (int z = -Plan.Half; z <= Plan.Half; z++)
            for (int x = -Plan.Half; x <= Plan.Half; x++)
            {
                int at = Plan.At(x, y, z);
                var wanted = (Block)plan.Blocks[at];
                if (wanted == Block.Air || plan.Blocks[at] == Plan.Leave || Blocks.IsPlant(wanted) || Blocks.IsTree(wanted)) continue;
                Block there = world.Get(c + new Cell(x, y, z));
                if (there == Block.Air || there == Block.Growth) yield return new PlanStep(x, y, z, wanted, plan.Looks[at]);
            }
        }

        /// <summary>Wood and stone for so many missing blocks, of each.</summary>
        public static int RepairPrice(int missing) => (missing + 7) / 8;

        /// <summary>Puts back what enemies have broken out of a house.</summary>
        public Repair Mend(House house)
        {
            Cell c = Own.Site.Plot(house.Slot);
            if (!Whole(c)) return Repair.Away;
            var holes = new List<PlanStep>(Holes(house));
            if (house.Level == 0 || house.Target > 0 || holes.Count == 0) return Repair.Whole;
            int price = RepairPrice(holes.Count);
            if (Own.Stock(Good.Wood) < price || Own.Stock(Good.Stone) < price) return Repair.NoStock;
            Own.Add(Good.Wood, -price);
            Own.Add(Good.Stone, -price);
            foreach (PlanStep step in holes) Do(c, step);
            return Repair.Done;
        }

        /// <summary>The thing a good is handed out as.</summary>
        public static Block ThingOf(Race race, Good good) => good == Good.Food ? race == Race.Machine ? Block.Coal : Block.Berries : good == Good.Wood ? Block.Timber : good == Good.Stone ? Block.Stone : Block.Iron;

        /// <summary>The player takes up to <see cref="GiveAtOnce"/> of a good out of their own store. Returns how many.</summary>
        public int Draw(Run run, Good good)
        {
            int some = Own == null || good == Good.Tools ? 0 : Math.Min(GiveAtOnce, Own.Stock(good));
            if (some == 0) return 0;
            Own.Add(good, -some);
            run.Give(ThingOf(Own.Race, good), some);
            return some;
        }

        /// <summary>The outer blocks of a house, seen from the middle of its plot, to show it before it is there.</summary>
        public List<Cell> Sketch(Race race, HouseKind kind, int turn)
        {
            Plan plan = land.DrawPlan(kind, race, 1, turn & 3, Own != null ? Own.Site.FreeSpot() * 7 + Own.Number & 3 : 0);
            var shape = new List<Cell>();
            for (int y = 0; y < Plan.High - 1; y++)
            for (int z = -Plan.Half; z <= Plan.Half; z++)
            for (int x = -Plan.Half; x <= Plan.Half; x++)
                if (plan.Blocks[Plan.At(x, y, z)] != 0) shape.Add(new Cell(x, y, z));
            return shape;
        }

        void WriteOwn(BinaryWriter to)
        {
            to.Write(Own != null);
            Own?.WriteOwn(to);
        }

        void ReadOwn(BinaryReader from)
        {
            if (from.ReadBoolean()) Take(Town.ReadOwn(from, land));
        }
    }
}
