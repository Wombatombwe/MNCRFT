using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>What a people builds with.</summary>
    internal sealed class Style
    {
        public Stuff Way, PostOf, Lamp, Base, Wall, Trim, Floor, Wood, Door, Window, Roof, Fence, Cloth;
        public Block Post = Block.Fence, Frame, Log, Round = Block.Fence, Pane = Block.Window;

        static readonly Style[] all =
        {
            new Style
            {
                Way = Stuff.Stone, PostOf = Stuff.Oak, Lamp = Stuff.Iron, Base = Stuff.Bricks, Wall = Stuff.Plaster, Trim = Stuff.Oak, Floor = Stuff.Oak, Wood = Stuff.Oak, Door = Stuff.Oak,
                Window = Stuff.Oak, Roof = Stuff.Slate, Fence = Stuff.Oak, Cloth = Stuff.Blue, Frame = Block.Timber, Log = Block.Timber
            },
            new Style
            {
                Way = Stuff.MossBricks, PostOf = Stuff.Birch, Lamp = Stuff.Gold, Base = Stuff.MossBricks, Wall = Stuff.Birch, Trim = Stuff.Cherry, Floor = Stuff.Birch, Wood = Stuff.Cherry, Door = Stuff.Cherry,
                Window = Stuff.Birch, Roof = Stuff.Cherry, Fence = Stuff.Hedge, Round = Block.Wall, Cloth = Stuff.Green, Frame = Block.Cherry, Log = Block.Birch
            },
            new Style
            {
                Way = Stuff.Slate, PostOf = Stuff.DarkBricks, Post = Block.Wall, Lamp = Stuff.Copper, Base = Stuff.DarkBricks, Wall = Stuff.Bricks, Trim = Stuff.Copper, Floor = Stuff.Stone, Wood = Stuff.Spruce, Door = Stuff.Iron,
                Window = Stuff.Iron, Pane = Block.Bars, Roof = Stuff.Slate, Fence = Stuff.Bricks, Round = Block.Wall, Cloth = Stuff.Red, Frame = Block.DarkBricks, Log = Block.Spruce
            },
            new Style
            {
                Way = Stuff.Clay, PostOf = Stuff.Charwood, Lamp = Stuff.Iron, Base = Stuff.Stone, Wall = Stuff.Charwood, Trim = Stuff.Red, Floor = Stuff.Spruce, Wood = Stuff.Charwood, Door = Stuff.Charwood,
                Window = Stuff.Charwood, Pane = Block.Bars, Roof = Stuff.Thatch, Fence = Stuff.Charwood, Cloth = Stuff.Red, Frame = Block.Charwood, Log = Block.Charwood
            },
            new Style
            {
                Way = Stuff.DarkBricks, PostOf = Stuff.Iron, Post = Block.Fence, Lamp = Stuff.Copper, Base = Stuff.DarkBricks, Wall = Stuff.Iron, Trim = Stuff.Copper, Floor = Stuff.Iron, Wood = Stuff.Iron, Door = Stuff.Iron,
                Window = Stuff.Copper, Roof = Stuff.Copper, Fence = Stuff.Iron, Cloth = Stuff.Red, Frame = Block.DarkBricks, Log = Block.Timber
            }
        };

        public static Style Of(Race race) => all[(int)race];
    }

    /// <summary>One block that a builder sets or takes away, seen from the middle of the plot.</summary>
    internal readonly struct PlanStep
    {
        public readonly sbyte X, Y, Z;
        public readonly Block Block;
        public readonly ushort Look;

        public PlanStep(int x, int y, int z, Block block, ushort look) => (X, Y, Z, Block, Look) = ((sbyte)x, (sbyte)y, (sbyte)z, block, look);
    }

    /// <summary>A whole plot with a house on it, turned as it stands in the world. Row -1 is the ground.</summary>
    internal sealed class Plan
    {
        public const int Half = TownSite.Half, Wide = 2 * Half + 1, High = 21;
        /// <summary>The ground stays what it is.</summary>
        public const byte Leave = 255;

        public readonly byte[] Blocks = new byte[Wide * Wide * High];
        public readonly ushort[] Looks = new ushort[Wide * Wide * High];

        /// <summary>Where smoke comes out of stacks and chimneys.</summary>
        public Cell[] Smokes = Array.Empty<Cell>();

        internal void FindSmokes(bool stacks)
        {
            var found = new List<Cell>();
            for (int y = 5; y < High - 1; y++)
            for (int z = -Half; z <= Half; z++)
            for (int x = -Half; x <= Half; x++)
            {
                var top = (Block)Blocks[At(x, y, z)];
                var under = (Block)Blocks[At(x, y - 1, z)];
                if (stacks ? top == Block.Brazier : top == Block.Slab && (under == Block.RedBricks || under == Block.DarkBricks)) found.Add(new Cell(x, y + 1, z));
            }
            Smokes = found.ToArray();
        }

        public Plan()
        {
            for (int i = 0; i < Wide * Wide; i++) Blocks[i] = Leave;
        }

        public static int At(int x, int y, int z) => x + Half + (z + Half) * Wide + (y + 1) * Wide * Wide;

        public void Put(int x, int y, int z, Block block, ushort look)
        {
            if (Math.Abs(x) > Half || Math.Abs(z) > Half || y < -1 || y >= High - 1) return;
            int at = At(x, y, z);
            Blocks[at] = (byte)block;
            Looks[at] = look;
        }
    }

    public sealed partial class Land
    {
        const int MostPlans = 400;
        readonly ConcurrentDictionary<int, Plan> plans = new ConcurrentDictionary<int, Plan>();
        readonly ConcurrentDictionary<int, PlanStep[]> planSteps = new ConcurrentDictionary<int, PlanStep[]>();

        // A house in a plot looks the same in every town of a people but for its turn and one of four ways.
        static int PlanKey(Town town, House house, int level) =>
            (int)house.Kind | (int)town.Race << 4 | level << 8 | town.Site.Turns[house.Slot] << 12 | (house.Slot * 7 + town.Number & 3) << 14;

        internal Plan PlanOf(Town town, House house, int level) => plans.GetOrAdd(PlanKey(town, house, level), key => DrawPlan((HouseKind)(key & 15), (Race)(key >> 4 & 15), key >> 8 & 15, key >> 12 & 3, key >> 14 & 3));

        /// <summary>What has to be done to turn one level of a house into another, in this order.</summary>
        internal PlanStep[] StepsOf(Town town, House house, int from, int to) => planSteps.GetOrAdd(PlanKey(town, house, to) | from << 20, _ =>
        {
            Plan before = from == 0 ? null : PlanOf(town, house, from), after = PlanOf(town, house, to);
            var steps = new List<PlanStep>();
            var late = new List<PlanStep>();
            for (int pass = 0; pass < 2; pass++)
            for (int row = 0; row < Plan.High; row++)
            {
                // First the old goes, from the top; then the new grows from the ground.
                int y = pass == 0 ? Plan.High - 2 - row : row - 1;
                for (int z = -Plan.Half; z <= Plan.Half; z++)
                for (int k = -Plan.Half; k <= Plan.Half; k++)
                {
                    int x = (z & 1) == 0 ? k : -k, at = Plan.At(x, y, z);
                    byte was = before == null ? y < 0 ? Plan.Leave : (byte)0 : before.Blocks[at], now = after.Blocks[at];
                    if (now == Plan.Leave || was == now && (before == null || before.Looks[at] == after.Looks[at])) continue;
                    if ((now == 0) != (pass == 0)) continue;
                    var step = new PlanStep(x, y, z, (Block)now, after.Looks[at]);
                    (pass == 1 && Blocks.IsShape(step.Block) || Blocks.IsDoor(step.Block) ? late : steps).Add(step);
                }
                // What hangs or stands on something comes when its row is done.
                if (row % 4 != 3 && row != Plan.High - 1) continue;
                steps.AddRange(late);
                late.Clear();
            }
            return steps.ToArray();
        });

        internal Plan DrawPlan(HouseKind kind, Race race, int level, int turn, int way)
        {
            var plan = new Plan();
            var spot = new Ruin(new Cell(0, 0, 0), turn);
            var s = new Stamp(this, new Draft(plan.Put), spot);
            new HousePainter(s, race, level, way).Draw(kind);
            plan.FindSmokes(race == Race.Machine);
            return plan;
        }

        /// <summary>Draws the houses of all peoples. The front looks to -z; before the house is its yard.</summary>
        sealed class HousePainter
        {
            readonly Stamp s;
            readonly Style t;
            readonly Race race;
            readonly int level, way;
            /// <summary>The walls: from -wide to wide, and from front to back. Eaves is the first row above them.</summary>
            int wide, front = -2, back, eaves, middle;

            public HousePainter(Stamp s, Race race, int level, int way)
            {
                (this.s, this.race, this.level, this.way) = (s, race, level, way);
                t = Style.Of(race);
            }

            void Fill(int x0, int y0, int z0, int x1, int y1, int z1, Stuff stuff) => s.Row(x0, y0, z0, x1, y1, z1, Block.Cube, stuff);

            void Disc(int y, float reach, Stuff stuff, bool rim)
            {
                int far = (int)Math.Ceiling(reach);
                for (int z = -far; z <= far; z++)
                for (int x = -far; x <= far; x++)
                {
                    float away = x * x + z * z;
                    if (away <= reach * reach + 0.4f && (!rim || away > (reach - 1f) * (reach - 1f) + 0.4f)) s.Set(x, y, middle + z, Block.Cube, stuff);
                }
            }

            public void Draw(HouseKind kind)
            {
                bool hall = kind == HouseKind.Hall;
                if (kind == HouseKind.Barracks) Keep();
                else
                {
                    wide = hall ? Math.Min(5, 3 + level) : level < 3 ? 3 : 4;
                    back = hall ? Math.Min(5, 3 + level) : level == 1 ? 3 : level == 2 ? 4 : 5;
                    middle = (front + back) / 2;
                    House(hall ? Math.Min(2, level) : level < 3 ? 1 : 2, hall);
                }
                Room(kind);
                Yard(kind);
            }

            // ---- The house itself

            void House(int storeys, bool great)
            {
                eaves = 3 * storeys + (race == Race.Dwarf ? 0 : 1);
                switch (race)
                {
                    case Race.Elf: RoundHouse(storeys, great); break;
                    default: SquareHouse(storeys, great); break;
                }
                if (storeys == 2)
                {
                    // Up the ladder there is another room.
                    if (race == Race.Elf) Disc(3, wide - 0.8f, t.Floor, false);
                    else Fill(-wide + 1, 3, front + 1, wide - 1, 3, back - 1, t.Floor);
                    s.Row(0, 0, back - 1, 0, 3, back - 1, Block.Ladder, t.Wood, 2);
                }
            }

            void SquareHouse(int storeys, bool great)
            {
                Fill(-wide, -1, front, wide, -1, back, t.Floor);
                // Halls have a floor to be proud of.
                if (great && race == Race.Human) s.Box(-wide + 1, -1, front + 1, wide - 1, -1, back - 1, Block.Tiles);
                if (race == Race.Machine) s.Box(-wide + 1, -1, front + 1, wide - 1, -1, back - 1, great ? Block.Stripes : Block.Grate);
                for (int y = 0; y < eaves; y++)
                    foreach (int x in new[] { -wide, wide }) Fill(x, y, front, x, y, back, Course(y));
                for (int y = 0; y < eaves; y++)
                    foreach (int z in new[] { front, back }) Fill(-wide, y, z, wide, y, z, Course(y));
                s.Corners(-wide, 0, front, wide, eaves - 1, back, t.Frame);
                switch (race)
                {
                    case Race.Human:
                        // A timbered house: beams between the storeys and beside the door.
                        for (int y = 3; y < eaves; y += 3) s.Walls(-wide, y, front, wide, y, back, Block.Timber);
                        foreach (int x in new[] { -1, 1 }) s.Box(x, 0, front, x, eaves - 1, front, Block.Timber);
                        s.Pitch(-wide - 1, front - 1, wide + 1, back + 1, eaves, great ? Stuff.Clay : t.Roof, true);
                        for (int i = 0; front + i <= back - i; i++)
                            foreach (int x in new[] { -wide, wide }) Fill(x, eaves + i, front + i, x, eaves + i, back - i, t.Wall);
                        Chimney(wide - 1, back, Block.RedBricks, eaves + 4);
                        if (great && level == 3) Turret();
                        break;
                    case Race.Dwarf:
                        // Low and heavy: a band of copper, walls that grow wider to the ground, a roof cut like a stone.
                        s.Walls(-wide, eaves - 1, front, wide, eaves - 1, back, Block.DarkBricks);
                        for (int x = -wide; x <= wide; x += 2) s.Set(x, eaves - 1, front, Block.Cube, t.Trim);
                        s.Row(-wide - 1, 0, front, -wide - 1, 0, back, Block.Stairs, Stuff.DarkBricks, 0);
                        s.Row(wide + 1, 0, front, wide + 1, 0, back, Block.Stairs, Stuff.DarkBricks, 1);
                        int a = -wide - 1, b = front - 1, c = wide + 1, d = back + 1, row = eaves;
                        for (; row < eaves + 2 + (great ? 1 : 0); row++, a++, b++, c--, d--) s.Eaves(a, b, c, d, row, t.Roof);
                        Fill(a, row - 1, b, c, row - 1, d, Stuff.DarkBricks);
                        s.Row(a, row, b, c, row, d, Block.Slab, great ? Stuff.Copper : Stuff.Slate);
                        foreach (int x in new[] { -1, 1 })
                        {
                            s.Row(x, 0, front - 1, x, 1, front - 1, Block.Pillar, great ? Stuff.Copper : Stuff.DarkBricks);
                            s.Set(x, 2, front - 1, Block.Cube, Stuff.DarkBricks);
                        }
                        s.Set(0, 2, front - 1, Block.Slab, Stuff.DarkBricks, 1);
                        Chimney(wide - 1, back, Block.DarkBricks, eaves + 4);
                        break;
                    case Race.Orc:
                        // Logs with sharp ends, and a roof of straw that comes down from very high.
                        for (int x = -wide; x <= wide; x += 2)
                            foreach (int z in new[] { front, back }) s.Box(x, 0, z, x, eaves - 1, z, Block.Charwood);
                        for (int i = 0; i <= wide + 1; i++)
                        {
                            int up = eaves + i + i / 2;
                            for (int z = front - 1; z <= back + 1; z++)
                                foreach (int x in new[] { -wide - 1 + i, wide + 1 - i })
                                {
                                    s.Set(x, up, z, i == wide + 1 ? Block.Cube : Block.Stairs, t.Roof, x < 0 ? 0 : 1);
                                    if (i % 2 == 1) s.Set(x, up - 1, z, Block.Cube, t.Roof);
                                }
                            foreach (int z in new[] { front, back })
                                if (wide - i >= 0) Fill(-wide + i, up, z, wide - i, Math.Max(up, eaves + i + 1 + (i + 1) / 2 - 1), z, i % 3 == 1 ? Stuff.Red : Stuff.Charwood);
                        }
                        int ridge = eaves + wide + 1 + (wide + 1) / 2;
                        foreach (int z in new[] { front - 1, back + 1 }) s.Row(0, ridge + 1, z, 0, ridge + 2, z, Block.Fence, Stuff.Charwood);
                        foreach (int x in new[] { -wide, wide }) s.Row(x, 0, front - 1, x, eaves, front - 1, Block.Fence, Stuff.Charwood);
                        break;
                    default:
                        // Plates and rivets, a hull for a roof, pipes outside and tall smoking stacks.
                        s.Walls(-wide, eaves - 1, front, wide, eaves - 1, back, Block.DarkBricks);
                        for (int x = -wide; x <= wide; x += wide) s.Box(x, 1, back, x, eaves - 1, back, x == 0 ? Block.Gears : Block.Pipes);
                        s.Row(-wide, eaves, front, wide, eaves, front, Block.Stairs, t.Roof, 2);
                        s.Row(-wide, eaves, back, wide, eaves, back, Block.Stairs, t.Roof, 3);
                        Fill(-wide, eaves, front + 1, wide, eaves, back - 1, Stuff.Iron);
                        s.Row(-wide, eaves + 1, front + 1, wide, eaves + 1, front + 1, Block.Stairs, t.Roof, 2);
                        s.Row(-wide, eaves + 1, back - 1, wide, eaves + 1, back - 1, Block.Stairs, t.Roof, 3);
                        s.Row(-wide, eaves + 1, front + 2, wide, eaves + 1, back - 2, Block.Slab, Stuff.Iron);
                        s.Box(-wide, eaves + 1, middle, wide, eaves + 1, middle, Block.Patina);
                        s.Put(0, eaves + 1, middle, Block.Fan);
                        // The front shows what the house can do.
                        foreach (int x in new[] { -wide, wide }) s.Put(x, 0, front, Block.Boiler);
                        foreach (int x in new[] { -1, 1 }) s.Put(x, eaves - 1, front, great ? Block.Gauges : Block.Gears);
                        s.Put(0, eaves - 1, front, Block.SteelLamp);
                        foreach (int x in level > 1 || great ? new[] { -wide + 1, wide - 1 } : new[] { wide - 1 }) Stack(x, back + 1, eaves + 4 + level + (x < 0 ? 2 : 0));
                        // A pipe climbs the wall and goes in under the roof.
                        s.Row(wide + 1, 0, middle, wide + 1, eaves - 1, middle, Block.Pillar, t.Trim);
                        s.Put(wide + 1, eaves, middle, Block.Pipes);
                        s.Row(-wide - 1, 1, front + 1, -wide - 1, 1, back - 1, Block.Beam, t.Trim, 2);
                        s.Set(-wide - 1, 0, middle, Block.Barrel, t.Trim);
                        break;
                }
                Openings(storeys);
            }

            /// <summary>What a wall is made of in each row.</summary>
            Stuff Course(int y)
            {
                if (y == 0) return t.Base;
                if (race == Race.Machine && y % 3 == 0) return t.Trim;
                return t.Wall;
            }

            void Openings(int storeys)
            {
                for (int floor = 0; floor < storeys; floor++)
                {
                    int y = 1 + floor * 3, tall = race == Race.Dwarf || race == Race.Orc ? 0 : 1;
                    if (floor > 0) y++;
                    if (floor > 0) tall = 0;
                    foreach (int x in new[] { -wide, wide })
                    {
                        s.Row(x, y, front + 2, x, y + tall, front + 2, t.Pane, t.Window);
                        s.Row(x, y, back - 2, x, y + tall, back - 2, t.Pane, t.Window);
                    }
                    foreach (int x in new[] { -wide + 1, wide - 1 })
                        if (Math.Abs(x) > 1) s.Row(x, y, front, x, y + tall, front, t.Pane, t.Window, 2);
                    if (floor > 0) s.Row(0, y, front, 0, y + tall, front, t.Pane, t.Window, 2);
                }
                Entrance();
            }

            void Entrance()
            {
                if (race == Race.Orc)
                {
                    s.Clear(0, 0, front, 0, 1, front);
                    foreach (int x in new[] { -1, 1 }) s.Row(x, 0, front - 1, x, 1, front - 1, Block.Panel, Stuff.Red, 2);
                    return;
                }
                s.Door(0, 0, front, t.Door);
                // Its step lies in the ground: one that stood on it would lift the head against the lintel.
                if (race != Race.Dwarf) s.Set(0, -1, front - 1, Block.Cube, t.Base);
            }

            void Chimney(int x, int z, Block block, int high)
            {
                s.Box(x, 0, z, x, high, z, block);
                s.Set(x, high + 1, z, Block.Slab, block == Block.RedBricks ? Stuff.Clay : Stuff.DarkBricks);
            }

            /// <summary>A smoking stack with rings of copper.</summary>
            void Stack(int x, int z, int high)
            {
                for (int y = 0; y <= high; y++)
                    if (y % 4 == 3) s.Put(x, y, z, Block.Patina);
                    else s.Set(x, y, z, Block.Pillar, Stuff.DarkBricks);
                s.Set(x, high + 1, z, Block.Brazier, Stuff.Iron);
            }

            /// <summary>A little tower with a bell of gold on the ridge.</summary>
            void Turret()
            {
                int y = eaves + 3;
                Fill(-1, y, middle - 1, 1, y + 2, middle + 1, Stuff.Plaster);
                s.Corners(-1, y, middle - 1, 1, y + 4, middle + 1, Block.Timber);
                s.Set(0, y + 3, middle, Block.Cube, Stuff.Gold);
                s.Hip(-2, middle - 2, 2, middle + 2, y + 5, Stuff.Clay);
            }

            void RoundHouse(int storeys, bool great)
            {
                float reach = wide + 0.25f;
                Disc(-1, reach, t.Floor, false);
                if (great) s.Box(-1, -1, middle - 1, 1, -1, middle + 1, Block.Mosaic);
                for (int y = 0; y < eaves; y++) Disc(y, reach, y == 0 ? t.Base : y % 3 == 0 ? t.Trim : t.Wall, true);
                // Living trunks between the walls.
                int side = (int)Math.Round(reach * 0.7f);
                foreach (int x in new[] { -side, side })
                foreach (int z in new[] { -side, side }) s.Box(x, 0, middle + z, x, eaves, middle + z, t.Frame);
                // A pointed roof of petals and leaves.
                float at = reach + 1.2f;
                int row = eaves;
                for (; at > 0.7f; row++, at -= row % 3 == 0 ? 0.5f : 0.95f) Disc(row, at, row == eaves ? Stuff.Hedge : great ? Stuff.Amethyst : row % 3 == 1 ? Stuff.Birch : t.Roof, true);
                s.Row(0, row, middle, 0, row + 1, middle, Block.Fence, Stuff.Birch);
                s.Set(0, row + 2, middle, Block.Lantern, t.Lamp);
                front = middle - (int)Math.Round(reach);
                back = middle + (int)Math.Round(reach);
                int z0 = front, x0 = (int)Math.Round(reach);
                for (int floor = 0; floor < storeys; floor++)
                {
                    int y = 1 + floor * 3 + (floor > 0 ? 1 : 0);
                    foreach (int x in new[] { -x0, x0 }) s.Row(x, y, middle - 1, x, y + 1 - floor, middle + 1, Block.Window, t.Window);
                    if (floor > 0) s.Row(-1, y, z0, 1, y, z0, Block.Window, t.Window, 2);
                }
                s.Door(0, 0, z0, t.Door);
                // A bower before the door.
                foreach (int x in new[] { -1, 1 }) s.Row(x, 0, z0 - 1, x, 1, z0 - 1, Block.Pillar, Stuff.Birch);
                s.Row(-1, 2, z0 - 1, 1, 2, z0 - 1, Block.Cube, Stuff.Hedge);
                if (great) foreach (int x in new[] { -1, 1 }) s.Set(x, 3, z0 - 1, Block.Lantern, Stuff.Gold);
            }

            /// <summary>The tower of the guards. It grows with every level.</summary>
            void Keep()
            {
                wide = 2;
                front = 0;
                back = 4;
                middle = 2;
                int high = 3 + 3 * level;
                eaves = high;
                if (race == Race.Elf)
                {
                    RoundHouse(1, false);
                    // Only the walls are taller, the roof goes up with them.
                    return;
                }
                Fill(-2, -1, 0, 2, -1, 4, t.Floor);
                for (int y = 0; y < high; y++)
                {
                    Stuff stuff = race == Race.Human ? Stuff.Bricks : Course(y);
                    foreach (int x in new[] { -2, 2 }) Fill(x, y, 0, x, y, 4, stuff);
                    foreach (int z in new[] { 0, 4 }) Fill(-2, y, z, 2, y, z, stuff);
                }
                s.Corners(-2, 0, 0, 2, high, 4, t.Frame);
                // A platform that is wider than the tower, with teeth.
                Fill(-3, high, -1, 3, high, 5, t.Floor == Stuff.Oak ? Stuff.Oak : t.Base);
                for (int z = -1; z <= 5; z++)
                for (int x = -3; x <= 3; x++)
                    if ((Math.Abs(x) == 3 || z == -1 || z == 5) && (x + z & 1) == 1) s.Set(x, high + 1, z, Block.Cube, race == Race.Human ? Stuff.Bricks : t.Base);
                s.Set(0, high + 1, 2, Block.Brazier, t.Lamp);
                s.Row(0, 0, 3, 0, high - 1, 3, Block.Ladder, t.Wood, 2);
                s.Set(0, high, 3, Block.Air, Stuff.Oak);
                for (int y = 2; y < high - 1; y += 3)
                {
                    foreach (int x in new[] { -2, 2 }) s.Set(x, y, 2, Block.Bars, Stuff.Iron);
                    if (y > 2) s.Set(0, y, 0, Block.Bars, Stuff.Iron, 2);
                }
                if (race == Race.Machine) Stack(-1, 5, high + 4);
                if (race == Race.Orc)
                    foreach (int x in new[] { -3, 3 }) s.Row(x, 0, -1, x, high - 1, -1, Block.Fence, Stuff.Charwood);
                foreach (int x in new[] { -1, 1 }) s.Set(x, Math.Min(high - 1, 4), -1, Block.Banner, t.Cloth, 2);
                Entrance();
            }

            // ---- What is inside

            void Room(HouseKind kind)
            {
                int z = back - 1;
                s.Hang(0, 2, middle, t.Lamp);
                if (kind == HouseKind.Barracks)
                {
                    s.Set(-1, 0, 3, Block.Rack, t.Wood, 0);
                    return;
                }
                bool homely = kind == HouseKind.Home || kind == HouseKind.Hall || kind == HouseKind.Farm;
                int upper = eaves > 4 ? 4 : 0, side = race == Race.Elf ? wide - 1 : wide - 1;
                if (homely)
                {
                    s.Bed(-side, 0, middle, t.Cloth, 2);
                    if (kind == HouseKind.Home) s.Bed(side, 0, middle, t.Cloth, 2);
                    if (upper > 0)
                    {
                        s.Bed(-side, upper, middle, t.Cloth, 2);
                        s.Bed(side, upper, middle, t.Cloth, 2);
                    }
                }
                switch (kind)
                {
                    case HouseKind.Hall:
                        s.Row(0, 0, middle - 1, 0, 0, middle + 1, Block.Carpet, t.Cloth);
                        s.Row(-1, 0, middle, -1, 0, middle + 1, Block.Table, t.Wood);
                        s.Set(1, 0, middle + 1, Block.Chair, t.Wood, 3);
                        s.Set(side, 0, middle, Block.Shelf, Stuff.Oak);
                        s.Put(side, 0, middle, Block.Shelf);
                        s.Put(side, 1, middle, Block.Shelf);
                        break;
                    case HouseKind.Tavern:
                        s.Row(-side, 0, middle, -1, 0, middle, Block.Table, t.Wood);
                        s.Set(-side, 1, middle, Block.Vase, Stuff.Clay);
                        s.Row(side, 0, middle, side, 0, z, Block.Barrel, t.Wood);
                        s.Set(side, 1, z, Block.Barrel, t.Wood);
                        break;
                    case HouseKind.Store:
                        for (int k = middle - 1; k <= z; k++)
                        {
                            if (race == Race.Elf && k == z) break;
                            s.Set(side, 0, k, Block.Barrel, t.Wood);
                            if (k > middle - 1 || level > 1) s.Set(side, 1, k, Block.Barrel, t.Wood);
                            s.Set(-side, 0, k, Block.Barrel, race == Race.Machine ? Stuff.Copper : t.Wood);
                        }
                        break;
                    case HouseKind.Forge:
                        s.Set(-side, 0, middle, Block.Brazier, Stuff.Iron);
                        s.Set(side, 0, middle, Block.Rack, t.Wood, 1);
                        s.Set(-side, 0, middle - 1, Block.Table, Stuff.Iron);
                        break;
                    case HouseKind.Home:
                        s.Set(1, 0, front + 1, Block.Table, t.Wood);
                        s.Set(1, 1, front + 1, Block.Vase, Stuff.Clay);
                        break;
                    default:
                        s.Set(-side, 0, middle - 1, Block.Table, t.Wood);
                        s.Set(side, 0, middle, Block.Barrel, t.Wood);
                        break;
                }
            }

            // ---- What is before it

            void Yard(HouseKind kind)
            {
                int near = front - 1;
                for (int z = -Plan.Half; z < near + (race == Race.Elf || race == Race.Dwarf ? 0 : 1); z++) s.Set(0, -1, z, Block.Cube, t.Way);
                if (level > 1 || kind == HouseKind.Hall) Rim();
                if (level > 1 || kind == HouseKind.Hall)
                    foreach (int x in new[] { -2, 2 })
                    {
                        s.Set(x, 0, -7, t.Post, t.PostOf);
                        s.Set(x, 1, -7, Block.Lantern, t.Lamp);
                    }
                switch (kind)
                {
                    case HouseKind.Hall: HallYard(near); break;
                    case HouseKind.Farm: Field(); break;
                    case HouseKind.Woodyard: Logs(); break;
                    case HouseKind.Mine: Shaft(); break;
                    case HouseKind.Store: Goods(); break;
                    case HouseKind.Yard: Scaffold(); break;
                    case HouseKind.Forge: Anvil(); break;
                    case HouseKind.Tavern: Tables(); break;
                    case HouseKind.Barracks: Training(); break;
                    default: Garden(); break;
                }
            }

            /// <summary>A fence along the edge of the plot, open to the road.</summary>
            void Rim()
            {
                bool all = level > 2;
                for (int k = -7; k <= 7; k++)
                {
                    // A second row of stakes makes the fence of the orcs look like teeth.
                    int high = race == Race.Orc && (k & 1) == 0 ? 1 : 0;
                    foreach (int x in new[] { -7, 7 })
                        if (all || k < 0) s.Row(x, 0, k, x, high, k, t.Round, t.Fence);
                    if (Math.Abs(k) > 1) s.Row(k, 0, -7, k, high, -7, t.Round, t.Fence);
                    if (all && k != 0) s.Row(k, 0, 7, k, high, 7, t.Round, t.Fence);
                }
            }

            void HallYard(int near)
            {
                foreach (int x in new[] { -3, 3 })
                {
                    s.Row(x, 0, -5, x, 2, -5, t.Post, t.PostOf);
                    if (race == Race.Machine) s.Put(x, 3, -5, Block.SteelLamp);
                    else s.Set(x, 3, -5, Block.Cube, t.Trim);
                    s.Set(x, 2, -6, Block.Banner, t.Cloth, 2);
                    if (level > 1) s.Set(x, 4, -5, Block.Brazier, t.Lamp);
                }
                foreach (int x in new[] { -5, 5 })
                {
                    s.Set(x, 0, -4, Block.Bench, t.Wood, x < 0 ? 0 : 1);
                    s.Set(x, 0, -5, Block.Planter, t.Base);
                    if (level > 2) s.Set(x, 0, -3, Block.Planter, t.Base);
                }
                Fill(-1, -1, -7, 1, -1, near - 1, t.Way);
            }

            void Garden()
            {
                s.Set(way < 2 ? 3 : -3, 0, front - 1, Block.Bench, t.Wood, 3);
                if (race == Race.Machine)
                {
                    s.Row(-5, 0, -5, -4, 0, -5, Block.Barrel, Stuff.Copper);
                    s.Put(5, 0, -5, Block.Boiler);
                    s.Set(5, 1, -5, Block.Pillar, Stuff.Copper);
                    s.Set(5, 2, -5, Block.Lantern, Stuff.Copper);
                    return;
                }
                foreach (int x in new[] { -5, -4, 4, 5 })
                    if ((x + way & 1) == 0 || level > 1) s.Set(x, 0, -5, Block.Planter, race == Race.Elf ? Stuff.Birch : race == Race.Human ? Stuff.Clay : t.Base);
                if (race == Race.Elf || race == Race.Human && level > 2) LittleTree(way < 2 ? -5 : 5, 5);
                if (race == Race.Orc) s.Set(-4, 0, -4, Block.Brazier, Stuff.Stone);
            }

            void LittleTree(int x, int z)
            {
                Block leaves = race == Race.Elf ? Block.Blossom : Block.Leaves;
                s.Box(x, 0, z, x, 3, z, race == Race.Elf ? Block.Cherry : Block.Timber);
                s.Box(x - 1, 3, z - 1, x + 1, 4, z + 1, leaves);
                s.Put(x, 3, z, race == Race.Elf ? Block.Cherry : Block.Timber);
                s.Put(x, 5, z, leaves);
            }

            void Field()
            {
                if (race == Race.Machine)
                {
                    Derrick();
                    return;
                }
                for (int z = -6; z <= -4; z++)
                for (int x = -6; x <= 6; x++)
                {
                    if (Math.Abs(x) < 2 || x > 0 && level < 2) continue;
                    if (z == -5 && race != Race.Dwarf)
                    {
                        // A row between the beds to walk on.
                        s.Set(x, -1, z, Block.Cube, t.Way);
                        continue;
                    }
                    s.Put(x, -1, z, race == Race.Dwarf ? Block.Mycelium : Block.Dirt);
                    float luck = s.Luck(40 + way, x, 0, z);
                    if (race == Race.Dwarf) { if (luck < 0.7f) s.Put(x, 0, z, Block.Mushroom); }
                    else s.Put(x, 0, z, luck < 0.55f ? Block.BerryBush : Block.Bush);
                }
                // Straw for the winter.
                for (int z = 0; z <= (level > 1 ? 3 : 1); z++) s.Put(6, 0, z, Block.Thatch);
                if (level > 1) s.Put(6, 1, 1, Block.Thatch);
                s.Set(-6, 0, 1, Block.Barrel, t.Wood);
            }

            /// <summary>Machines live on oil: a tower that drills for it, with a flame on top.</summary>
            void Derrick()
            {
                int high = 5 + 2 * level;
                foreach (int x in new[] { 3, 6 })
                foreach (int z in new[] { -6, -4 }) s.Row(x, 0, z, x, high - 2, z, Block.Fence, Stuff.Iron);
                for (int y = 2; y < high - 1; y += 3)
                {
                    s.Row(3, y, -6, 6, y, -6, Block.Beam, Stuff.Iron, 1);
                    s.Row(3, y, -4, 6, y, -4, Block.Beam, Stuff.Iron, 1);
                }
                s.Row(3, high - 1, -6, 6, high - 1, -4, Block.Slab, Stuff.Iron);
                s.Row(4, 0, -5, 4, high, -5, Block.Pillar, Stuff.Copper);
                s.Set(4, high + 1, -5, Block.Brazier, Stuff.Iron);
                for (int k = 0; k < level + 1; k++)
                {
                    s.Row(-6 + 2 * k, 0, -5, -6 + 2 * k, 1, -5, Block.Barrel, k % 2 == 0 ? Stuff.Copper : Stuff.Iron);
                    if (-6 + 2 * k > -3) break;
                }
                s.Row(-6, 0, -4, -3, 0, -4, Block.Beam, Stuff.Copper, 1);
            }

            void Logs()
            {
                for (int x = -6; x <= -3; x++)
                    for (int y = 0; y < Math.Min(3, level + 1); y++)
                        for (int z = -6; z <= -4 - y; z++) s.Put(x, y, z, t.Log);
                // A block to chop on, and what has been sawn.
                s.Put(4, 0, -5, t.Log);
                Stuff planks = race == Race.Machine ? Stuff.Oak : t.Floor == Stuff.Stone ? Stuff.Spruce : t.Floor;
                s.Row(6, 0, -6, 6, 0, -3, Block.Slab, planks);
                if (level > 1) s.Row(6, 0, -6, 6, 0, -4, Block.Cube, planks);
                if (race == Race.Machine) s.Put(4, 0, -4, Block.Engine);
            }

            void Shaft()
            {
                Stuff post = race == Race.Machine ? Stuff.Iron : t.PostOf;
                Fill(2, -1, -7, 6, -1, -3, t.Base);
                s.Box(3, -1, -6, 5, -1, -4, Block.Coal);
                foreach (int x in new[] { 2, 6 })
                foreach (int z in new[] { -6, -4 }) s.Row(x, 0, z, x, 3, z, t.Post, post);
                s.Row(2, 4, -6, 6, 4, -4, Block.Slab, race == Race.Machine ? Stuff.Iron : t.Floor);
                s.Row(4, 3, -5, 4, 2, -5, Block.Chain, Stuff.Iron);
                s.Row(4, 2, -5, 4, 3, -5, Block.Chain, Stuff.Iron);
                s.Set(4, 1, -5, Block.Barrel, race == Race.Machine ? Stuff.Copper : Stuff.Iron);
                // Heaps of what has been brought up.
                s.Box(-6, 0, -6, -5, 0, -4, Block.Stone);
                s.Put(-6, 1, -5, Block.Stone);
                s.Put(-4, 0, -5, Block.Rubble);
                if (level > 1) s.Box(-6, 1, -6, -5, 1, -5, Block.Slate);
                if (level > 2) s.Put(-4, 0, -6, Block.Coal);
                s.Set(-3, 0, -6, t.Post, t.PostOf);
                s.Set(-3, 1, -6, Block.Lantern, t.Lamp);
            }

            void Goods()
            {
                for (int x = 3; x <= 6; x++)
                {
                    s.Set(x, 0, -5, Block.Barrel, race == Race.Machine && x % 2 == 0 ? Stuff.Copper : t.Wood);
                    if (level > 1 && x > 3) s.Set(x, 1, -5, Block.Barrel, t.Wood);
                    if (level > 2) s.Set(x, 0, -4, Block.Barrel, t.Wood);
                }
                s.Box(-6, 0, -5, -4, 0, -4, race == Race.Machine ? Block.Coal : Block.Thatch);
                if (level > 1 && race == Race.Machine) s.Put(-5, 1, -5, Block.RustPlates);
                else if (level > 1) s.Set(-5, 1, -5, Block.Cube, t.Floor);
                foreach (int x in new[] { -6, -3 }) s.Row(x, 0, -6, x, 2, -6, t.Post, t.PostOf);
                s.Row(-6, 3, -6, -3, 3, -3, Block.Slab, t.Cloth);
            }

            void Scaffold()
            {
                foreach (int x in new[] { 3, 6 })
                foreach (int z in new[] { -6, -4 }) s.Row(x, 0, z, x, 1 + level, z, t.Post, t.PostOf);
                for (int y = 2; y <= 1 + level; y += 2) s.Row(3, y, -6, 6, y, -4, Block.Slab, Stuff.Oak);
                s.Row(4, 0, -5, 5, 0, -5, Block.Cube, t.Base);
                Fill(-6, 0, -6, -5, Math.Min(1, level - 1), -5, t.Wall == Stuff.Charwood ? Stuff.Stone : t.Base);
                s.Row(-6, 0, -4, -4, 0, -4, Block.Slab, t.Floor);
                s.Set(-3, 0, -5, Block.Table, t.Wood);
            }

            void Anvil()
            {
                // A roof over the fire, open on all sides.
                foreach (int x in new[] { -6, -3 })
                foreach (int z in new[] { -6, -4 }) s.Row(x, 0, z, x, 2, z, t.Post, t.PostOf);
                s.Row(-6, 3, -6, -3, 3, -4, Block.Slab, t.Roof);
                s.Set(-5, 0, -5, Block.Brazier, Stuff.Iron);
                if (race == Race.Machine) s.Put(-4, 0, -5, Block.Engine);
                else s.Set(-4, 0, -5, Block.Cube, Stuff.Iron);
                s.Set(4, 0, -5, Block.Barrel, t.Wood);
                s.Set(5, 0, -5, Block.Barrel, Stuff.Iron);
                s.Put(6, 0, -4, Block.Coal);
                if (level > 1) s.Set(4, 0, -4, Block.Rack, t.Wood, 2);
                if (level > 2 && race == Race.Machine) s.Box(5, 0, -4, 5, 1, -4, Block.Coils);
                else if (level > 2) s.Row(5, 0, -4, 5, 1, -4, Block.Cube, Stuff.Copper);
            }

            void Tables()
            {
                foreach (int x in level > 1 ? new[] { -5, 4 } : new[] { -5 })
                {
                    s.Row(x, 0, -5, x + 1, 0, -5, Block.Table, t.Wood);
                    s.Row(x, 0, -6, x + 1, 0, -6, Block.Bench, t.Wood, 2);
                    s.Row(x, 0, -4, x + 1, 0, -4, Block.Bench, t.Wood, 3);
                    s.Set(x, 1, -5, Block.Lantern, t.Lamp);
                }
                s.Set(2, 2, front - 1, Block.Banner, t.Cloth, 2);
            }

            void Training()
            {
                foreach (int x in level > 1 ? new[] { -5, 5 } : new[] { -5 })
                {
                    s.Set(x, 0, -3, t.Post, t.PostOf);
                    s.Put(x, 1, -3, Block.Thatch);
                }
                s.Set(4, 0, -5, Block.Rack, t.Wood, 2);
                s.Set(-3, 0, -5, Block.Bench, t.Wood, 2);
            }
        }
    }
}
