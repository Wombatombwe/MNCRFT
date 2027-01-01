using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>The buildings themselves, block by block. The front looks to -z, and row 0 is the first above the floor.</summary>
    public sealed partial class Land
    {
        /// <summary>Puts blocks into a column as seen from a building, however that is turned.</summary>
        sealed class Stamp
        {
            readonly Land land;
            readonly Draft draft;
            public readonly Ruin Ruin;

            public Stamp(Land land, Draft draft, Ruin ruin)
            {
                this.land = land;
                this.draft = draft;
                Ruin = ruin;
            }

            Cell At(int x, int y, int z)
            {
                Cell c = Ruin.Cell;
                switch (Ruin.Turn)
                {
                    case 0: return new Cell(c.X + x, c.Y + y, c.Z + z);
                    case 1: return new Cell(c.X - z, c.Y + y, c.Z + x);
                    case 2: return new Cell(c.X - x, c.Y + y, c.Z - z);
                    default: return new Cell(c.X + z, c.Y + y, c.Z - x);
                }
            }

            public float Luck(int number, int x, int y, int z)
            {
                Cell c = At(x, y, z);
                return land.Luck(220 + number, c.X, c.Y, c.Z);
            }

            /// <summary>Chance for the building as a whole.</summary>
            public float Chance(int number) => land.Luck(240 + number, Ruin.Cell.X, Ruin.Cell.Y, Ruin.Cell.Z);

            public void Put(int x, int y, int z, Block block)
            {
                Cell c = At(x, y, z);
                draft.Put(c.X, c.Y, c.Z, block);
            }

            /// <summary>A tree as it grows everywhere, see <see cref="Trees"/>.</summary>
            public void Stand(int x, int y, int z, TreeKind kind)
            {
                Cell c = At(x, y, z);
                Land.Stand(draft, c.X, c.Y, c.Z, kind);
            }

            public void Box(int x0, int y0, int z0, int x1, int y1, int z1, Block block)
            {
                for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++) Put(x, y, z, block);
            }

            /// <summary>A side as it lies after the building has been turned.</summary>
            int Side(int side)
            {
                switch (Ruin.Turn)
                {
                    case 0: return side;
                    case 1: return side == 0 ? 2 : side == 1 ? 3 : side == 2 ? 1 : 0;
                    case 2: return Shapes.Behind(side);
                    default: return side == 0 ? 3 : side == 1 ? 2 : side == 2 ? 0 : 1;
                }
            }

            /// <summary>A shape made of a stuff. Sides are 0 for +x, 1 for -x, 2 for +z and 3 for -z.</summary>
            public void Set(int x, int y, int z, Block shape, Stuff stuff, int pose = 0)
            {
                if (shape == Block.Beam) pose = pose == 0 || Ruin.Turn % 2 == 0 ? pose : 3 - pose;
                else if (shape == Block.Lantern) pose = pose < 4 ? pose : 4 + Side(pose - 4);
                else if (shape != Block.Slab) pose = Side(pose & 3) + (pose & 4);
                Cell c = At(x, y, z);
                Block thing = Blocks.Of(shape, stuff);
                if (Blocks.IsThing(thing)) draft.Put(c.X, c.Y, c.Z, shape, Shapes.Look(stuff, pose));
                else draft.Put(c.X, c.Y, c.Z, thing);
            }

            public void Row(int x0, int y0, int z0, int x1, int y1, int z1, Block shape, Stuff stuff, int pose = 0, float gone = 0f)
            {
                for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (gone == 0f || Luck(30, x, y, z) >= gone) Set(x, y, z, shape, stuff, pose);
            }

            /// <summary>Around a yard, with a gate in the middle of the front. Time has taken pieces of it.</summary>
            public void Around(int x0, int z0, int x1, int z1, Block shape, Stuff stuff, Stuff gate, float gone)
            {
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (x != x0 && x != x1 && z != z0 && z != z1) continue;
                    if (z == z0 && Math.Abs(x) <= 1)
                    {
                        if (gate != Stuff.None) Set(x, 0, z, Block.OpenGate, gate, 2);
                    }
                    else if (z == z0 && Math.Abs(x) == 2 || Luck(31, x, 0, z) >= gone) Set(x, 0, z, shape, stuff);
                }
            }

            /// <summary>A trodden way.</summary>
            public void Path(int x0, int z0, int x1, int z1, Stuff stuff, Block between = Block.Gravel)
            {
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (Luck(32, x, 0, z) < 0.7f) Set(x, -1, z, Block.Cube, stuff);
                    else Put(x, -1, z, between);
            }

            public void Light(int x, int z, Block post, Stuff of, Stuff lamp, int high = 2, int y = 0)
            {
                Row(x, y, z, x, y + high - 1, z, post, of);
                Set(x, y + high, z, Block.Lantern, lamp);
            }

            /// <summary>A light on a chain. What holds it has to be there.</summary>
            public void Hang(int x, int y, int z, Stuff stuff, int chain = 0)
            {
                for (int k = 0; k < chain; k++) Set(x, y - k, z, Block.Chain, stuff == Stuff.Gold || stuff == Stuff.Copper ? stuff : Stuff.Iron);
                Set(x, y - chain, z, Block.Lantern, stuff, 1);
            }

            public void Bed(int x, int y, int z, Stuff stuff, int head)
            {
                Set(x, y, z, Block.Bed, stuff, head);
                Cell to = Cell.Sideways[head];
                Set(x + to.X, y, z + to.Z, Block.BedHead, stuff, head);
            }

            /// <summary>A roof of stairs with its ridge along x or along z. The rows of blocks go up by one with each step inwards.</summary>
            public void Pitch(int x0, int z0, int x1, int z1, int y, Stuff roof, bool alongX, Func<int, int, bool> gone = null)
            {
                int from = alongX ? z0 : x0, to = alongX ? z1 : x1;
                for (int i = 0; from + i <= to - i; i++)
                    for (int k = alongX ? x0 : z0; k <= (alongX ? x1 : z1); k++)
                    foreach (bool far in new[] { false, true })
                    {
                        int at = far ? to - i : from + i, x = alongX ? k : at, z = alongX ? at : k;
                        bool ridge = from + i == to - i;
                        if (ridge && far || gone != null && gone(x, z)) continue;
                        if (ridge) Set(x, y + i, z, Block.Slab, roof);
                        else Set(x, y + i, z, Block.Stairs, roof, (alongX ? 2 : 0) + (far ? 1 : 0));
                    }
            }

            /// <summary>One ring of a roof that rises from all sides.</summary>
            public void Eaves(int x0, int z0, int x1, int z1, int y, Stuff roof)
            {
                Row(x0, y, z0, x1, y, z0, Block.Stairs, roof, 2);
                Row(x0, y, z1, x1, y, z1, Block.Stairs, roof, 3);
                Row(x0, y, z0 + 1, x0, y, z1 - 1, Block.Stairs, roof, 0);
                Row(x1, y, z0 + 1, x1, y, z1 - 1, Block.Stairs, roof, 1);
            }

            public void Clear(int x0, int y0, int z0, int x1, int y1, int z1) => Box(x0, y0, z0, x1, y1, z1, Block.Air);

            /// <summary>Only where a wall has not fallen: the higher, the more is gone.</summary>
            public void Old(int x, int y, int z, Block block, Block grown, int from, float gone)
            {
                if (y >= from && Luck(1, x, y, z) < gone * (y - from + 1)) return;
                Put(x, y, z, Luck(2, x, y, z) < 0.3f ? grown : block);
            }

            /// <summary>Four walls around a room.</summary>
            public void Walls(int x0, int y0, int z0, int x1, int y1, int z1, Block block)
            {
                for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (x == x0 || x == x1 || z == z0 || z == z1) Put(x, y, z, block);
            }

            public void Corners(int x0, int y0, int z0, int x1, int y1, int z1, Block block)
            {
                foreach (int x in new[] { x0, x1 })
                foreach (int z in new[] { z0, z1 }) Box(x, y0, z, x, y1, z, block);
            }

            /// <summary>Goes down from a floor until there is ground.</summary>
            public void Post(int x, int z, Block block, int from = -2)
            {
                Cell c = At(x, from, z);
                for (int left = 20; left > 0 && c.Y > 1 && draft.Holds(c.X, c.Y, c.Z) && !draft.Solid(c.X, c.Y, c.Z); left--, c = c.Down) draft.Put(c.X, c.Y, c.Z, block);
            }

            /// <summary>A floor that rests on the ground.</summary>
            public void Floor(int x0, int z0, int x1, int z1, Block block, Block below)
            {
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    Put(x, -1, z, block);
                    Post(x, z, below);
                }
            }

            public void Door(int x, int y, int z, Stuff stuff = Stuff.Oak)
            {
                Cell c = At(x, y, z);
                ushort look = stuff == Stuff.Oak ? (ushort)0 : Shapes.Look(stuff);
                draft.Put(c.X, c.Y, c.Z, Block.Door, look);
                draft.Put(c.X, c.Y + 1, c.Z, Block.DoorTop, look);
            }

            /// <summary>A roof with its ridge along z. The ends below it are closed with the stuff of the walls.</summary>
            public void Gable(int x0, int z0, int x1, int z1, int y, Block roof, Block wall, int over = 1, float gone = 0f)
            {
                for (int i = 0; x0 - 1 + i <= x1 + 1 - i; i++)
                    for (int z = z0 - over; z <= z1 + over; z++)
                    {
                        if (z == z0 || z == z1)
                            for (int x = x0 + i; x <= x1 - i; x++) Put(x, y + i, z, wall);
                        if (Luck(3, x0 + i, y, z) >= gone) Put(x0 - 1 + i, y + i, z, roof);
                        if (Luck(3, x1 - i, y, z) >= gone) Put(x1 + 1 - i, y + i, z, roof);
                    }
            }

            /// <summary>A roof that rises from all four sides.</summary>
            public void Hip(int x0, int z0, int x1, int z1, int y, Stuff roof)
            {
                for (; x0 <= x1 && z0 <= z1; x0++, z0++, x1--, z1--, y++)
                    if (x1 - x0 < 1 || z1 - z0 < 1) Row(x0, y, z0, x1, y, z1, Block.Slab, roof);
                    else Eaves(x0, z0, x1, z1, y, roof);
            }

            /// <summary>Everything within a circle in one row, or only its rim.</summary>
            public void Round(int cx, int y, int cz, float reach, Block block, bool rim = false)
            {
                int far = (int)Math.Ceiling(reach);
                for (int z = -far; z <= far; z++)
                for (int x = -far; x <= far; x++)
                {
                    float away = x * x + z * z;
                    if (away <= reach * reach + 0.4f && (!rim || away > (reach - 1f) * (reach - 1f) + 0.4f)) Put(cx + x, y, cz + z, block);
                }
            }

            /// <summary>Stairs along the walls of a room five wide, one up with each.</summary>
            public void Winding(int high, Stuff stuff)
            {
                for (int k = 0; k < high; k++)
                {
                    var (x, z) = Spiral(k);
                    var (nx, nz) = Spiral(k + 1);
                    Set(x, k, z, Block.Stairs, stuff, nx > x ? 0 : nx < x ? 1 : nz > z ? 2 : 3);
                }
            }

            /// <summary>A floor over a winding stair, open above its last steps.</summary>
            public void Landing(int y, Block block)
            {
                for (int z = -2; z <= 2; z++)
                for (int x = -2; x <= 2; x++) Put(x, y, z, block);
                for (int k = Math.Max(0, y - 4); k < y; k++)
                {
                    var (x, z) = Spiral(k);
                    Put(x, y, z, Block.Air);
                }
            }

            static (int x, int z) Spiral(int k)
            {
                k = (k + 2) % 16;
                return k < 4 ? (2, -2 + k) : k < 8 ? (2 - (k - 4), 2) : k < 12 ? (-2, 2 - (k - 8)) : (-2 + (k - 12), -2);
            }

            public void Altar(int x, int y, int z) => Meet(SiteKind.Altar, x, y, z);

            public void Meet(SiteKind kind, int x, int y, int z)
            {
                Cell c = At(x, y, z);
                draft.Put(c.X, c.Y, c.Z, Block.Site);
                if (!draft.Holds(c.X, c.Y, c.Z)) return;
                draft.Column.Sites ??= new List<Site>();
                draft.Column.Sites.Add(new Site(kind, c));
            }

            /// <summary>Some boxes and a chest here and there.</summary>
            public void Crates(params (int x, int y, int z)[] places)
            {
                foreach (var (x, y, z) in places)
                    if (Luck(4, x, y, z) < 0.75f) Put(x, y, z, Block.Crate);
            }
        }

        void Buildings(Draft draft)
        {
            foreach (Ruin ruin in draft.Ruins)
            {
                var stamp = new Stamp(this, draft, ruin);
                if (ruin.Kind != RuinKind.Pier && ruin.Kind != RuinKind.WitchHut) Plot(draft, ruin);
                switch (ruin.Kind)
                {
                    case RuinKind.Cottage: Cottage(stamp); break;
                    case RuinKind.Mill: Mill(stamp); break;
                    case RuinKind.Tower: Tower(stamp); break;
                    case RuinKind.Stones: Stones(stamp); break;
                    case RuinKind.Cabin: Cabin(stamp); break;
                    case RuinKind.Pagoda: Pagoda(stamp); break;
                    case RuinKind.Temple: Temple(stamp); break;
                    case RuinKind.Pyramid: Pyramid(stamp); break;
                    case RuinKind.CliffTown: CliffTown(stamp); break;
                    case RuinKind.WitchHut: WitchHut(stamp); break;
                    case RuinKind.RootShrine: RootShrine(stamp); break;
                    case RuinKind.Pier: Pier(stamp); break;
                    case RuinKind.MushroomHouses: MushroomHouses(stamp); break;
                    case RuinKind.MossTemple: MossTemple(stamp); break;
                    case RuinKind.Observatory: Observatory(stamp); break;
                    case RuinKind.FrozenHall: FrozenHall(stamp); break;
                    case RuinKind.Forge: Forge(stamp); break;
                    case RuinKind.BurntFort: BurntFort(stamp); break;
                }
                Furnish(stamp);
            }
        }

        /// <summary>Whether something that grows would stand in a building.</summary>
        static bool Built(Draft draft, int x, int z, int storey, int more)
        {
            foreach (Ruin ruin in draft.Ruins)
                if (ruin.Storey == storey && Math.Abs(x - ruin.Cell.X) < ruin.Reach + more && Math.Abs(z - ruin.Cell.Z) < ruin.Reach + more) return true;
            return false;
        }

        /// <summary>Whether a hollow in the rock would come too near to a building.</summary>
        static bool Beside(Draft draft, int x, int y, int z)
        {
            foreach (Ruin ruin in draft.Ruins)
                if (Math.Abs(x - ruin.Cell.X) < ruin.Reach + 8 && Math.Abs(z - ruin.Cell.Z) < ruin.Reach + 8 && y > ruin.Cell.Y - 26 && y < ruin.Cell.Y + Ruin.SizeOf(ruin.Kind).high + 8) return true;
            return false;
        }

        /// <summary>Makes the ground even below a building and lets it go over into the land around, one row for each step.</summary>
        void Plot(Draft draft, Ruin ruin)
        {
            var (rx, rz, high) = Ruin.SizeOf(ruin.Kind);
            if (ruin.Turn % 2 == 1) (rx, rz) = (rz, rx);
            for (int z = Math.Max(draft.Z, ruin.Cell.Z - rz - 6); z <= Math.Min(draft.Z + Size - 1, ruin.Cell.Z + rz + 6); z++)
            for (int x = Math.Max(draft.X, ruin.Cell.X - rx - 6); x <= Math.Min(draft.X + Size - 1, ruin.Cell.X + rx + 6); x++)
            {
                int away = Math.Max(0, Math.Max(Math.Abs(x - ruin.Cell.X) - rx, Math.Abs(z - ruin.Cell.Z) - rz)), at = x - draft.X + (z - draft.Z) * Size, top;
                if (ruin.Storey == SkyStorey) top = draft.Places[at].Top;
                else
                {
                    ref Cave cave = ref draft.Caves[at * Storeys + ruin.Storey];
                    if (away > 0 && (!cave.There || cave.Pillar(cave.Floor + 1))) continue;
                    top = cave.There ? cave.Floor : ruin.Cell.Y;
                    if (away > 0 && top <= Lakes[ruin.Storey]) continue;
                }
                int floor = ruin.Cell.Y, wish = Math.Max(floor - away, Math.Min(floor + away, top));
                wish = Math.Max(wish, ruin.Storey == SkyStorey ? Math.Min(top, Sea + 1) : Lakes[ruin.Storey] + 1);
                Block skin = draft.Get(x, top - 1, z), under = draft.Get(x, top - 3, z);
                if (!Blocks.IsSolid(skin)) skin = Plain(top);
                if (!Blocks.IsSolid(under)) under = Plain(top);
                for (int y = top - 1; y < wish; y++) draft.Put(x, y, z, y == wish - 1 ? skin : under);
                // No hollow is left right under the yard.
                for (int y = wish - 5; away == 0 && y < Math.Min(top - 1, wish); y++)
                    if (!draft.Solid(x, y, z)) draft.Put(x, y, z, under);
                int clear = away == 0 ? Math.Max(top, floor + high) : top;
                for (int y = wish; y < clear; y++) draft.Put(x, y, z, Block.Air);
                if (wish < top) draft.Put(x, wish - 1, z, skin);
            }
        }

        static void Cottage(Stamp s)
        {
            s.Floor(-4, -3, 4, 3, Block.Planks, Block.Bricks);
            s.Walls(-4, 0, -3, 4, 0, 3, Block.Bricks);
            s.Walls(-4, 1, -3, 4, 3, 3, Block.Plaster);
            s.Corners(-4, 0, -3, 4, 3, 3, Block.Timber);
            s.Box(-1, 0, -3, -1, 3, -3, Block.Timber);
            s.Box(1, 0, -3, 1, 3, -3, Block.Timber);
            s.Walls(-4, 3, -3, 4, 3, 3, Block.Timber);
            // The roof lies across, so that a gable looks to each side.
            for (int i = 0; i <= 4; i++)
                for (int x = -5; x <= 5; x++)
                {
                    if (Math.Abs(x) == 4)
                        for (int z = -3 + i; z <= 3 - i; z++) s.Put(x, 4 + i, z, Block.Plaster);
                }
            s.Pitch(-5, -4, 5, 4, 4, Stuff.Thatch, true, (x, z) => s.Luck(5, x, 0, z) <= (x > 1 && z > 0 ? 0.4f : 0.02f));
            s.Door(0, 0, -3);
            foreach (int x in new[] { -3, 2, 3 }) s.Clear(x, 1, -3, x, 2, -3);
            s.Clear(-4, 1, 0, -4, 2, 1);
            s.Clear(4, 1, -1, 4, 2, 0);
            // The hearth and its chimney.
            s.Box(-1, 0, 3, 1, 2, 3, Block.Bricks);
            s.Box(0, 0, 4, 0, 9, 4, Block.Bricks);
            s.Put(0, 0, 3, Block.Air);
            s.Put(0, 0, 4, Block.Bricks);
            s.Box(-3, 0, 2, -3, 1, 2, Block.Shelf);
            s.Put(3, 0, 2, Block.Chest);
            s.Put(-3, 0, -2, Block.Lamp);
            s.Crates((2, 0, 2), (3, 1, 2), (3, 0, 1));
            s.Box(-3, 0, 0, -2, 0, 0, Block.Cloth);
            // In some of them a trader has found a home.
            if (s.Chance(5) < 0.35f) s.Meet(SiteKind.Trader, -1, 0, 1);
            // A bed of berries by the wall.
            for (int x = -4; x <= -2; x++)
            {
                s.Put(x, -1, -5, Block.Dirt);
                s.Put(x, 0, -5, s.Luck(6, x, 0, 0) < 0.7f ? Block.BerryBush : Block.Bush);
            }
        }

        static void Mill(Stamp s)
        {
            s.Round(0, -1, 0, 4.2f, Block.Planks);
            for (int z = -4; z <= 4; z++)
            for (int x = -4; x <= 4; x++)
                if (x * x + z * z <= 18) s.Post(x, z, Block.Bricks);
            for (int y = 0; y < 12; y++)
            {
                float reach = y < 10 ? 4.2f : 3.7f;
                s.Round(0, y, 0, reach, Block.Air);
                s.Round(0, y, 0, reach, y < 3 ? s.Chance(1) < 0.5f ? Block.MossBricks : Block.Bricks : y == 7 ? Block.Timber : Block.Plaster, true);
            }
            for (int i = 0; i < 5; i++) s.Round(0, 12 + i, 0, 4.4f - i, Block.Thatch, i < 4);
            // The way up runs along the wall.
            s.Winding(8, Stuff.Oak);
            s.Round(0, 8, 0, 3f, Block.Planks);
            s.Landing(8, Block.Planks);
            foreach (int y in new[] { 4, 10 })
            {
                s.Clear(-4, y, 0, -3, y + 1, 0);
                s.Clear(3, y, 0, 4, y + 1, 0);
                s.Clear(0, y, 3, 0, y + 1, 4);
            }
            s.Clear(0, 0, -4, 0, 1, -3);
            s.Door(0, 0, -4);
            s.Box(-1, 0, -4, -1, 2, -4, Block.Timber);
            s.Box(1, 0, -4, 1, 2, -4, Block.Timber);
            s.Put(0, 2, -4, Block.Timber);
            // Four sails; one has lost its cloth.
            s.Box(0, 10, -6, 0, 10, -2, Block.Timber);
            for (int k = 1; k <= 6; k++)
            for (int way = 0; way < 4; way++)
            {
                int dx = way == 0 ? 1 : way == 1 ? -1 : 0, dy = way == 2 ? 1 : way == 3 ? -1 : 0;
                s.Set(dx * k, 10 + dy * k, -6, Block.Beam, Stuff.Oak, dx != 0 ? 1 : 0);
                for (int wide = 1; wide <= 2 && k > 1; wide++)
                    if (s.Luck(7, dx * k, dy * k, wide) > (way == 1 ? 0.6f : 0.05f * wide))
                        s.Set(dx * k - dy * wide, 10 + dy * k + dx * wide, -6, Block.Panel, k % 3 == 0 ? Stuff.Red : Stuff.White, 2);
            }
            // Millstones and sacks below, the find above.
            s.Box(-1, 0, 0, 0, 0, 1, Block.Bricks);
            s.Put(0, 1, 0, Block.Timber);
            s.Put(1, 9, 0, Block.Chest);
            s.Put(-1, 9, 1, Block.Lamp);
            s.Crates((-1, 9, -1), (0, 9, 1), (1, 0, 1));
        }

        static void Tower(Stamp s)
        {
            const int high = 12;
            s.Floor(-3, -3, 3, 3, Block.Bricks, Block.Bricks);
            s.Clear(-2, 0, -2, 2, high + 3, 2);
            for (int y = 0; y <= high + 2; y++)
            for (int z = -3; z <= 3; z++)
            for (int x = -3; x <= 3; x++)
            {
                if (Math.Abs(x) != 3 && Math.Abs(z) != 3) continue;
                // Teeth on the top, and one corner has come down.
                if (y == high + 2 && (x + z & 1) == 0) continue;
                bool broken = x > 0 && z > 0;
                s.Old(x, y, z, Block.Bricks, Block.MossBricks, broken ? 7 : high, broken ? 0.13f : 0.06f);
            }
            for (int x = -4; x <= 4; x++)
            for (int z = -4; z <= 4; z++)
                if ((Math.Abs(x) == 4 ^ Math.Abs(z) == 4) && s.Luck(1, x, high, z) > (x > 0 && z > 0 ? 0.6f : 0.05f))
                    s.Set(x, high, z, Block.Stairs, Stuff.Stone, 4 + (x == 4 ? 1 : x == -4 ? 0 : z == 4 ? 3 : 2));
            s.Winding(high, Stuff.Oak);
            s.Landing(high, Block.Planks);
            foreach (int y in new[] { 4, 8 })
            {
                s.Clear(0, y, -3, 0, y + 1, -3);
                s.Clear(-3, y, 0, -3, y + 1, 0);
            }
            s.Clear(0, 0, -3, 0, 2, -3);
            s.Door(0, 0, -3);
            s.Put(0, high + 1, 0, Block.Chest);
            s.Put(-1, high + 1, -1, Block.Lamp);
            s.Put(0, 0, 1, Block.Lamp);
            s.Crates((1, 0, 1), (-1, 0, 1), (-1, high + 1, 1), (1, 0, 0));
        }

        static void Stones(Stamp s)
        {
            for (int i = 0; i < 8; i++)
            {
                double turn = i * Math.PI / 4;
                int x = (int)Math.Round(Math.Cos(turn) * 7), z = (int)Math.Round(Math.Sin(turn) * 7), high = 3 + (int)(s.Luck(8, x, 0, z) * 2.4f);
                if (s.Luck(9, x, 0, z) < 0.15f) high = 1;
                for (int y = 0; y < high; y++) s.Put(x, y, z, y == 1 && i % 2 == 0 ? Block.Carved : s.Luck(2, x, y, z) < 0.6f ? Block.MossStone : Block.Stone);
                s.Post(x, z, Block.Stone, -1);
            }
            // Two pairs still carry their beams.
            foreach (int side in new[] { -1, 1 })
            {
                s.Box(side * 7, 0, -2, side * 7, 3, -2, Block.MossStone);
                s.Box(side * 7, 0, 2, side * 7, 3, 2, Block.Stone);
                s.Box(side * 7, 4, -3, side * 7, 4, 3, Block.Stone);
            }
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (Math.Abs(x) + Math.Abs(z) < 4) s.Put(x, -1, z, x == 0 && z == 0 ? Block.Carved : Block.MossBricks);
            // Whoever wonders about the sign in the middle finds what lies below.
            s.Put(0, -2, 0, Block.Chest);
            s.Box(-1, -3, -1, 1, -3, 1, Block.Bricks);
        }

        static void Cabin(Stamp s)
        {
            s.Floor(-4, -3, 4, 3, Block.Planks, Block.Stone);
            s.Clear(-3, 0, -2, 3, 5, 2);
            s.Walls(-4, 0, -3, 4, 2, 3, Block.Spruce);
            // Ends of the logs stand out at the corners.
            foreach (int x in new[] { -5, 5 })
            foreach (int z in new[] { -3, 3 }) s.Put(x, 1, z, Block.Spruce);
            for (int i = 0; i <= 4; i++)
                for (int x = -5; x <= 5; x++)
                {
                    if (Math.Abs(x) == 4)
                        for (int z = -3 + i; z <= 3 - i; z++) s.Put(x, 3 + i, z, Block.Spruce);
                }
            s.Clear(-3, 3, -2, 3, 5, 2);
            s.Pitch(-5, -4, 5, 4, 3, Stuff.Slate, true);
            s.Door(1, 0, -3);
            s.Clear(-2, 1, -3, -1, 1, -3);
            s.Put(4, 1, 0, Block.Air);
            s.Box(-4, 0, -1, -4, 2, 1, Block.Bricks);
            s.Box(-5, 0, 0, -5, 7, 0, Block.Bricks);
            s.Put(-4, 0, 0, Block.Lamp);
            s.Box(2, 0, 2, 3, 0, 2, Block.Cloth);
            s.Put(-3, 0, 2, Block.Chest);
            s.Box(-1, 0, 2, 0, 1, 2, Block.Shelf);
            s.Crates((3, 0, -2), (3, 1, -2), (2, 0, -2));
            // Firewood by the wall.
            s.Box(-3, 0, 4, 1, 0, 4, Block.Timber);
            s.Box(-2, 1, 4, 0, 1, 4, Block.Timber);
        }

        static void Pagoda(Stamp s)
        {
            s.Floor(-8, -8, 8, 8, Block.Bricks, Block.Bricks);
            s.Box(-3, 0, -8, 3, 0, -8, Block.Air);
            int y = 0;
            for (int storey = 0; storey < 3; storey++, y += 5)
            {
                int h = 6 - storey;
                s.Clear(-h, y, -h, h, y + 3, h);
                s.Walls(-h, y, -h, h, y + 3, h, Block.Plaster);
                for (int k = -h; k <= h; k += h)
                    foreach (int side in new[] { -h, h })
                    {
                        s.Box(k, y, side, k, y + 3, side, Block.Cherry);
                        s.Box(side, y, k, side, y + 3, k, Block.Cherry);
                    }
                s.Walls(-h, y + 3, -h, h, y + 3, h, Block.Cherry);
                // Wide openings, on the ground from three sides, above from all.
                foreach (int side in new[] { -h, h })
                {
                    int low = storey == 0 ? 0 : 1;
                    if (storey > 0 || side < 0)
                    {
                        s.Clear(-2, y + low, side, 2, y + 2, side);
                        if (storey == 0) s.Clear(0, y, side, 0, y + 2, side);
                    }
                    s.Clear(side, y + low, -2, side, y + 2, 2);
                }
                // A roof with corners that look up.
                s.Eaves(-h - 2, -h - 2, h + 2, h + 2, y + 4, Stuff.Slate);
                s.Walls(-h - 1, y + 4, -h - 1, h + 1, y + 4, h + 1, Block.Shingles);
                s.Box(-h, y + 4, -h, h, y + 4, h, Block.Planks);
                foreach (int x in new[] { -h - 2, h + 2 })
                foreach (int z in new[] { -h - 2, h + 2 })
                {
                    s.Set(x, y + 4, z, Block.Cube, Stuff.Slate);
                    s.Set(x, y + 5, z, Block.Slab, Stuff.Gold);
                    s.Hang(x, y + 3, z, Stuff.Gold);
                }
                if (storey == 2) break;
                s.Walls(-h, y + 5, -h, h, y + 5, h, Block.Shingles);
            }
            // Stairs along the back, then along the front of the next one.
            for (int storey = 0; storey < 2; storey++)
            {
                int from = storey * 5, way = storey == 0 ? 1 : -1, z = storey == 0 ? 4 : -3;
                for (int k = 0; k < 5; k++)
                {
                    s.Clear(way * (k - 2), from + 4, z, way * (k - 2), from + 4, z);
                }
                for (int k = 0; k < 5; k++)
                {
                    s.Box(way * (k - 2), from, z, way * (k - 2), from + k, z, Block.Planks);
                    s.Set(way * (k - 2), from + k, z, Block.Stairs, Stuff.Cherry, way > 0 ? 0 : 1);
                }
            }
            s.Hip(-5, -5, 5, 5, 15, Stuff.Slate);
            s.Box(0, 20, 0, 0, 21, 0, Block.Lamp);
            s.Altar(0, 10, 1);
            s.Box(-1, 9, 0, 1, 9, 2, Block.Carved);
            s.Put(-4, 0, 1, Block.Chest);
            s.Box(-5, 0, 4, -5, 1, 5, Block.Shelf);
            s.Put(3, 5, 3, Block.Shelf);
            s.Put(3, 6, 3, Block.Lamp);
            s.Crates((5, 0, 5), (4, 0, 5), (5, 1, 5), (-3, 5, 3));
            s.Put(-3, 10, 3, Block.Chest);
            foreach (int x in new[] { -2, 2 }) s.Box(x, 0, -8, x, 1, -8, Block.Lamp);
        }

        static void Temple(Stamp s)
        {
            s.Floor(-7, -10, 7, 10, Block.Bricks, Block.Stone);
            s.Clear(-7, 0, -10, 7, 12, 10);
            // A raised hall with two broad steps before it.
            s.Box(-6, 0, -7, 6, 0, 9, Block.Bricks);
            s.Box(-5, 1, -5, 5, 1, 9, Block.Bricks);
            s.Box(-5, 0, -7, 5, 0, -7, Block.Bricks);
            for (int y = 2; y <= 7; y++)
            {
                foreach (int x in new[] { -5, 5 })
                    for (int z = -5; z <= 9; z += 2)
                        if (y < 5 || x < 0 || s.Luck(1, x, 0, z) > 0.2f) s.Set(x, y, z, Block.Pillar, Stuff.Stone);
                for (int x = -5; x <= 5; x++) s.Put(x, y, 9, Block.Bricks);
                for (int z = 3; z <= 9; z++) foreach (int x in new[] { -5, 5 }) s.Put(x, y, z, Block.Bricks);
            }
            for (int i = 0; i <= 6; i++)
                for (int z = -6; z <= 10; z++)
                {
                    if (z == -5 || z == 9)
                        for (int x = -5 + i; x <= 5 - i; x++) s.Put(x, 8 + i, z, i == 1 && x == 0 ? Block.Carved : Block.Bricks);
                }
            s.Pitch(-6, -6, 6, 10, 8, Stuff.Slate, false, (x, z) => s.Luck(11, x, 0, z) < (x > 2 && z < 2 ? 0.4f : 0.06f));
            // The stone guard behind the altar.
            s.Box(-2, 2, 8, 2, 2, 8, Block.Carved);
            s.Box(-1, 3, 8, -1, 4, 8, Block.Stone);
            s.Box(1, 3, 8, 1, 4, 8, Block.Stone);
            s.Box(-1, 5, 8, 1, 6, 8, Block.Stone);
            s.Box(-2, 4, 8, -2, 6, 7, Block.MossStone);
            s.Box(2, 4, 8, 2, 6, 7, Block.MossStone);
            s.Put(0, 7, 8, Block.Carved);
            s.Box(-1, 1, 4, 1, 1, 6, Block.Carved);
            s.Altar(0, 2, 5);
            foreach (int x in new[] { -4, 4 })
            {
                s.Put(x, 2, 8, Block.Chest);
                s.Box(x, 2, 0, x, 3, 0, Block.Lamp);
                s.Box(x, 1, -6, x, 2, -6, Block.Bricks);
                s.Put(x, 3, -6, Block.Lamp);
            }
            s.Crates((-4, 2, 7), (4, 2, 6), (4, 2, 7));
        }

        static void Pyramid(Stamp s)
        {
            s.Floor(-13, -13, 13, 13, Block.SandBricks, Block.Sandstone);
            for (int y = 0; y <= 13; y++)
            {
                int h = 13 - y;
                for (int z = -h; z <= h; z++)
                for (int x = -h; x <= h; x++)
                {
                    bool rim = Math.Abs(x) == h || Math.Abs(z) == h;
                    // Sand has taken an edge here and there.
                    if (rim && Math.Abs(x) == Math.Abs(z) && s.Luck(13, x, y, z) < 0.25f) continue;
                    if (rim && y < 13) s.Set(x, y, z, Block.Stairs, Stuff.SandBricks, z == -h ? 2 : z == h ? 3 : x == -h ? 0 : 1);
                    else s.Put(x, y, z, y == 13 ? Block.Carved : Block.SandBricks);
                }
            }
            // A gate between two pillars, and a way straight to the middle.
            s.Box(-3, 0, -13, 3, 4, -11, Block.SandBricks);
            s.Box(-3, 5, -13, 3, 5, -12, Block.Carved);
            s.Clear(-1, 0, -13, 1, 2, -5);
            s.Put(-2, 3, -13, Block.Lamp);
            s.Put(2, 3, -13, Block.Lamp);
            foreach (int z in new[] { -9, -6 })
            {
                // Whoever walks in the middle wakes the powder; along the wall it is safe.
                s.Put(0, 0, z, Block.Plate);
                s.Put(-1, 0, z, Block.Cord);
                s.Put(1, 0, z, Block.Cord);
                s.Box(-2, 1, z, 2, 2, z, Block.Air);
                s.Put(z == -9 ? -2 : 2, 0, z, Block.Keg);
                s.Put(z == -9 ? 2 : -2, 0, z, Block.Carved);
            }
            s.Clear(-5, 0, -5, 5, 5, 5);
            for (int i = 1; i <= 3; i++) s.Clear(-5 + i, 5 + i, -5 + i, 5 - i, 5 + i, 5 - i);
            foreach (int x in new[] { -3, 3 })
            foreach (int z in new[] { -3, 3 })
            {
                s.Box(x, 0, z, x, 5, z, Block.SandBricks);
                s.Put(x, 2, z, Block.Carved);
                s.Put(x, 1, z, Block.Lamp);
            }
            s.Box(-1, -1, 0, 1, -1, 2, Block.Carved);
            s.Altar(0, 0, 1);
            // Two small rooms behind doors.
            foreach (int side in new[] { -1, 1 })
            {
                s.Clear(Math.Min(side * 7, side * 8), 0, -1, Math.Max(side * 7, side * 8), 2, 1);
                s.Door(side * 6, 0, 0);
                s.Put(side * 8, 0, 0, Block.Chest);
                s.Put(side * 8, 0, 1, Block.Crate);
                s.Put(side * 8, 0, -1, side > 0 ? Block.Crate : Block.Lamp);
            }
            s.Put(0, 0, 5, Block.Chest);
            s.Crates((-4, 0, 5), (4, 0, 5), (-5, 0, 4));
        }

        static void CliffTown(Stamp s)
        {
            void House(int x0, int y, int z0, int x1, int z1, int high, Block wall, bool base_)
            {
                if (base_) s.Floor(x0, z0, x1, z1, Block.Clay, Block.Clay);
                else s.Box(x0, y - 1, z0, x1, y - 1, z1, Block.Planks);
                s.Clear(x0, y, z0, x1, y + high - 1, z1);
                s.Walls(x0, y, z0, x1, y + high - 1, z1, wall);
                s.Box(x0, y + high, z0, x1, y + high, z1, Block.Planks);
                s.Walls(x0, y + high, z0, x1, y + high, z1, wall);
                // Beams that stand out below the roof.
                for (int x = x0 + 1; x < x1; x += 2) s.Put(x, y + high - 1, z0 - 1, Block.Timber);
            }

            House(-7, 0, -3, -1, 4, 4, Block.SandBricks, true);
            House(1, 0, -2, 7, 5, 3, Block.PaleClay, true);
            House(-6, 5, 0, -1, 5, 3, Block.Clay, false);
            foreach (int x in new[] { -6, -1 }) s.Post(x, 5, Block.Timber, 4);
            s.Clear(-4, 0, -3, -4, 1, -3);
            s.Door(-4, 0, -3);
            s.Clear(4, 0, -2, 4, 1, -2);
            s.Clear(-3, 5, 0, -3, 6, 0);
            s.Put(-6, 2, -3, Block.Air);
            s.Put(-2, 2, -3, Block.Air);
            s.Put(2, 1, -2, Block.Air);
            s.Put(6, 1, -2, Block.Air);
            s.Put(7, 1, 2, Block.Air);
            s.Put(-5, 6, 0, Block.Air);
            // Steps between the two houses, up to both roofs.
            for (int k = 0; k < 5; k++)
            {
                s.Box(0, 0, -4 + k, 0, k, -4 + k, Block.SandBricks);
                s.Set(0, k, -4 + k, Block.Stairs, Stuff.SandBricks, 2);
            }
            s.Box(0, 0, 1, 0, 3, 5, Block.SandBricks);
            for (int k = 0; k < 2; k++) s.Clear(-1, 5, -2 + k, -1, 6, -2 + k);
            s.Put(-6, 0, 3, Block.Chest);
            s.Put(-6, 0, 2, Block.Lamp);
            s.Put(-5, 5, 4, Block.Chest);
            s.Put(-2, 5, 4, Block.Lamp);
            s.Put(6, 0, 4, Block.Lamp);
            s.Box(2, 0, 4, 3, 0, 4, Block.Cloth);
            s.Put(-2, 0, 3, Block.Shelf);
            if (s.Chance(5) < 0.35f) s.Meet(SiteKind.Trader, 4, 0, 2);
            s.Crates((-2, 0, -2), (6, 0, 3), (5, 0, 4), (6, 1, 4), (-4, 5, 4), (2, 0, -1));
        }

        static void WitchHut(Stamp s)
        {
            s.Clear(-5, 0, -5, 5, 4, 5);
            s.Box(-4, -1, -4, 4, -1, 4, Block.Planks);
            foreach (int x in new[] { -4, 0, 4 })
            foreach (int z in new[] { -4, 0, 4 }) s.Post(x, z, Block.Spruce);
            s.Walls(-3, 0, -2, 3, 3, 4, Block.Spruce);
            s.Walls(-3, 1, -2, 3, 2, 4, Block.Planks);
            s.Corners(-3, 0, -2, 3, 3, 4, Block.Spruce);
            // A hat of straw, tall and bent.
            for (int i = 0; i < 9; i++)
            {
                int h = i < 1 ? 5 : i < 2 ? 4 : i < 3 ? 3 : i < 5 ? 2 : i < 7 ? 1 : 0, lean = i < 5 ? 0 : i < 7 ? 1 : 2;
                if (h > 1) s.Walls(-h, 4 + i, 1 - h, h, 4 + i, 1 + h, Block.Thatch);
                else s.Box(lean - h, 4 + i, 1 - h, lean + h, 4 + i, 1 + h, Block.Thatch);
                if (i == 0) s.Walls(-4, 4, -3, 4, 4, 5, Block.Thatch);
                if (i == 1) s.Walls(-3, 5, -2, 3, 5, 4, Block.Thatch);
            }
            s.Clear(0, 0, -2, 0, 1, -2);
            s.Door(0, 0, -2);
            s.Clear(-3, 1, 1, -3, 2, 2);
            s.Put(3, 1, 0, Block.Air);
            s.Put(-4, 0, -4, Block.Support);
            s.Put(-4, 1, -4, Block.Lightfruit);
            s.Put(4, 0, -4, Block.Support);
            s.Put(4, 1, -4, Block.Lamp);
            // Down to the water.
            for (int k = 1; k <= 3; k++)
            {
                s.Set(0, -1 - k, -4 - k, Block.Stairs, Stuff.Spruce, 2);
                s.Post(0, -4 - k, Block.Spruce, -2 - k);
            }
            s.Altar(0, 0, 2);
            s.Box(-2, 0, 3, -2, 2, 3, Block.Shelf);
            s.Put(2, 0, 3, Block.Chest);
            s.Put(-2, 0, -1, Block.Lamp);
            s.Put(2, 0, 0, Block.Mushroom);
            s.Crates((2, 0, -1), (2, 1, 3), (-4, 0, 3));
        }

        static void RootShrine(Stamp s)
        {
            s.Round(0, -1, 0, 5f, Block.MossBricks);
            s.Round(0, -1, 0, 2f, Block.Carved);
            for (int k = 0; k < 8; k++)
            {
                // Eight roots grow together over the stone.
                double turn = (k + 0.5) * Math.PI / 4;
                for (int y = 0; y < 6; y++)
                {
                    double reach = 5 * Math.Sqrt(1 - y * y / 36.0);
                    s.Put((int)Math.Round(Math.Cos(turn) * reach), y, (int)Math.Round(Math.Sin(turn) * reach), Block.Timber);
                }
            }
            s.Round(0, 5, 0, 3f, Block.Leaves);
            s.Round(0, 6, 0, 1.5f, Block.Leaves);
            foreach (int x in new[] { -2, 2 })
            foreach (int z in new[] { -2, 2 }) s.Put(x, 4, z, Block.Lightfruit);
            s.Box(-1, 0, 1, 1, 0, 1, Block.MossBricks);
            s.Put(0, 1, 1, Block.Chest);
            s.Put(-1, 1, 1, Block.Lamp);
            s.Crates((3, 0, 1), (-3, 0, 1), (2, 0, 2));
        }

        static void Pier(Stamp s)
        {
            s.Clear(-4, 0, -8, 4, 5, 8);
            s.Box(-1, -1, -8, 1, -1, 2, Block.Planks);
            s.Box(-4, -1, 2, 4, -1, 8, Block.Planks);
            foreach (int z in new[] { -8, -3, 2 })
                foreach (int x in new[] { -1, 1 }) s.Post(x, z, Block.Spruce);
            foreach (int x in new[] { -4, 4 })
            foreach (int z in new[] { 2, 8 }) s.Post(x, z, Block.Spruce);
            s.Walls(-3, 0, 3, 3, 2, 7, Block.Planks);
            s.Corners(-3, 0, 3, 3, 2, 7, Block.Spruce);
            for (int i = 0; i <= 4; i++)
                for (int z = 2; z <= 8; z++)
                {
                    if (z == 3 || z == 7)
                        for (int x = -3 + i; x <= 3 - i; x++) s.Put(x, 3 + i, z, Block.Planks);
                }
            s.Pitch(-4, 2, 4, 8, 3, Stuff.Slate, false, (x, z) => s.Luck(14, x, 0, z) < 0.08f);
            s.Door(0, 0, 3);
            s.Clear(-3, 1, 5, -3, 1, 5);
            s.Clear(3, 1, 5, 3, 1, 5);
            foreach (int z in new[] { -8, -3 })
            {
                s.Light(z == -8 ? -1 : 1, z, Block.Fence, Stuff.Spruce, Stuff.Copper);
            }
            // A boat that never left.
            s.Box(3, -1, -6, 4, -1, -3, Block.Planks);
            s.Put(2, 0, -5, Block.Planks);
            s.Box(2, -1, -6, 2, 0, -3, Block.Timber);
            s.Box(5, -1, -6, 5, 0, -3, Block.Timber);
            s.Box(3, 0, -7, 4, 0, -7, Block.Timber);
            s.Box(3, 0, -2, 4, 0, -2, Block.Timber);
            s.Put(3, 0, -5, Block.Crate);
            s.Put(2, 0, 6, Block.Chest);
            s.Put(-2, 0, 6, Block.Lamp);
            s.Box(-2, 0, 4, -2, 0, 5, Block.Cloth);
            s.Crates((2, 0, 5), (1, 0, 6), (-4, 0, 8), (2, 1, 6), (-1, 0, 0));
        }

        static void MushroomHouses(Stamp s)
        {
            void House(int cx, int cz, float reach, int high, Block cap, int kind)
            {
                int r = (int)reach;
                for (int z = -r; z <= r; z++)
                for (int x = -r; x <= r; x++)
                    if (x * x + z * z <= reach * reach + 0.4f)
                    {
                        s.Put(cx + x, -1, cz + z, Block.Planks);
                        s.Post(cx + x, cz + z, Block.Stalk);
                    }
                for (int y = 0; y < high; y++)
                {
                    s.Round(cx, y, cz, reach, Block.Air);
                    s.Round(cx, y, cz, reach, Block.Stalk, true);
                }
                for (int i = 0; i < 4; i++) s.Round(cx, high + i, cz, reach + 2.2f - i * i * 0.45f - i * 0.3f, cap);
                s.Clear(cx, 0, cz - r, cx, 1, cz - r);
                s.Door(cx, 0, cz - r);
                s.Put(cx - r, 1, cz, Block.Air);
                s.Put(cx + r, 1, cz, Block.Air);
                s.Put(cx - 1, 0, cz + r - 1, Block.Lamp);
                s.Put(cx, 0, cz + r - 1, kind == 0 ? Block.Chest : Block.Shelf);
                s.Crates((cx + 1, 0, cz + r - 1));
            }

            House(0, 4, 4.2f, 5, Block.RedCap, 0);
            House(-7, -4, 3.2f, 4, Block.BlueCap, 1);
            House(7, -3, 3.2f, 4, Block.RedCap, 2);
            s.Box(-2, 0, 6, -2, 1, 6, Block.Shelf);
            s.Box(1, 0, 3, 2, 0, 3, Block.Cloth);
            // A path between them, and a lamp in the middle.
            for (int k = -6; k <= 6; k++) s.Put(k, -1, -8 + Math.Abs(k) / 6, Block.Bricks);
            for (int z = -7; z <= -1; z++) s.Put(0, -1, z, Block.Bricks);
            s.Box(1, 0, -5, 1, 2, -5, Block.Stalk);
            s.Put(1, 3, -5, Block.Lamp);
            s.Crates((-2, 0, -6), (-3, 0, -7));
        }

        static void MossTemple(Stamp s)
        {
            s.Floor(-9, -9, 9, 9, Block.MossBricks, Block.MossStone);
            for (int y = 0; y < 6; y++)
            {
                int h = 9 - y / 2 * 2 - (y >= 4 ? 0 : 0);
                for (int z = -h; z <= h; z++)
                for (int x = -h; x <= h; x++)
                {
                    bool rim = Math.Abs(x) == h || Math.Abs(z) == h;
                    s.Put(x, y, z, rim && y % 2 == 1 && s.Luck(16, x, y, z) < 0.25f ? Block.Moss : rim && y % 2 == 0 && (x + z) % 4 == 0 ? Block.Carved : s.Luck(2, x, y, z) < 0.6f ? Block.MossBricks : Block.Bricks);
                }
            }
            // Broad stairs up the front.
            for (int k = 0; k < 6; k++)
            {
                s.Clear(-2, k, -10 + k, 2, 6, -10 + k);
                s.Box(-2, 0, -9 + k, 2, k, -9 + k, Block.Bricks);
                s.Row(-2, k, -9 + k, 2, k, -9 + k, Block.Stairs, Stuff.MossBricks, 2);
                foreach (int x in new[] { -3, 3 }) s.Box(x, 0, -9 + k, x, k, -9 + k, Block.MossBricks);
            }
            foreach (int x in new[] { -3, 3 }) s.Put(x, 1, -9, Block.Lamp);
            s.Clear(-5, 6, -5, 5, 11, 5);
            // The open shrine on top.
            foreach (int x in new[] { -3, 3 })
                foreach (int z in new[] { -2, 4 })
                {
                    s.Row(x, 6, z, x, 9, z, Block.Pillar, Stuff.MossBricks);
                }
            s.Box(-4, 10, -3, 4, 10, 5, Block.MossBricks);
            s.Walls(-4, 10, -3, 4, 10, 5, Block.Carved);
            s.Hip(-3, -2, 3, 4, 11, Stuff.MossBricks);
            foreach (int x in new[] { -4, 4 })
                for (int down = 9; down > 9 - (int)(1 + s.Luck(17, x, 0, 0) * 3); down--) s.Put(x, down, 5, Block.Leaves);
            s.Box(-1, 5, 0, 1, 5, 2, Block.Carved);
            s.Altar(0, 6, 1);
            s.Put(-3, 6, 1, Block.Lamp);
            s.Put(3, 6, 1, Block.Lamp);
            // A chamber below, with a low way in at the back.
            s.Clear(-3, 0, -1, 3, 2, 5);
            s.Clear(0, 0, 6, 0, 1, 9);
            s.Door(0, 0, 8);
            s.Put(-3, 0, 5, Block.Lamp);
            s.Put(3, 0, -1, Block.Lamp);
            s.Put(-3, 0, -1, Block.Chest);
            s.Put(3, 0, 5, Block.Chest);
            s.Crates((-3, 0, 0), (-2, 0, -1), (2, 0, 5), (3, 0, 4));
        }

        static void Observatory(Stamp s)
        {
            s.Round(0, -1, 0, 8f, Block.DarkBricks);
            for (int z = -8; z <= 8; z++)
            for (int x = -8; x <= 8; x++)
                if (x * x + z * z <= 64) s.Post(x, z, Block.Slate);
            for (int y = 0; y < 5; y++)
            {
                s.Round(0, y, 0, 7.2f, Block.Air);
                s.Round(0, y, 0, 7.2f, y == 3 ? Block.Carved : Block.DarkBricks, true);
            }
            // Ribs of crystal instead of a roof: here one looks at stars of stone.
            for (int k = 0; k < 8; k++)
            {
                double turn = k * Math.PI / 4;
                for (int i = 0; i <= 10; i++)
                {
                    double part = i / 10.0 * Math.PI / 2;
                    int y = 5 + (int)Math.Round(Math.Sin(part) * 4), reach = (int)Math.Round(Math.Cos(part) * 7);
                    s.Put((int)Math.Round(Math.Cos(turn) * reach), y, (int)Math.Round(Math.Sin(turn) * reach), Block.Amethyst);
                }
            }
            foreach (int way in new[] { -7, 7 })
            {
                s.Clear(-1, 0, way, 1, 2, way);
                s.Clear(way, 1, -1, way, 2, 1);
            }
            s.Round(0, -1, 0, 3f, Block.Carved);
            s.Round(0, -1, 0, 2f, Block.DarkBricks);
            s.Altar(0, 0, 0);
            foreach (int x in new[] { -4, 4 })
            foreach (int z in new[] { -4, 4 })
            {
                s.Box(x, 0, z, x, 1, z, Block.Shelf);
                s.Put(x, 2, z, Block.Lamp);
            }
            // A long glass on its stand.
            s.Box(4, 0, 0, 4, 1, 0, Block.Support);
            for (int i = 0; i < 3; i++) s.Set(4 + i - 1, 2 + i, 0, Block.Beam, i == 2 ? Stuff.Gold : Stuff.Copper, 1);
            s.Put(-5, 0, 0, Block.Chest);
            s.Put(0, 0, 5, Block.Chest);
            s.Crates((-5, 0, 1), (1, 0, 5), (5, 0, -2));
        }

        static void FrozenHall(Stamp s)
        {
            s.Floor(-6, -10, 6, 10, Block.Bricks, Block.Slate);
            s.Box(-1, -1, -10, 1, -1, 7, Block.Ice);
            for (int y = 0; y <= 6; y++)
            for (int z = -9; z <= 10; z++)
                foreach (int x in new[] { -6, 6 })
                    if (z % 3 == 0) s.Put(x, y, z, y == 3 ? Block.Frost : Block.Bricks);
                    else if (y < 3 || z > 4) s.Old(x, y, z, Block.Bricks, Block.Ice, 2, 0.12f);
            for (int y = 0; y <= 7; y++)
            for (int x = -6; x <= 6; x++)
            {
                s.Put(x, y, 10, Block.Bricks);
                if (Math.Abs(x) > 2 || y > 4) s.Old(x, y, -9, Block.Bricks, Block.Ice, 5, 0.1f);
            }
            foreach (int x in new[] { -3, 3 })
                for (int z = -6; z <= 6; z += 4)
                {
                    s.Row(x, 0, z, x, 6, z, Block.Pillar, Stuff.Ice);
                }
            for (int z = -9; z <= 10; z++)
            for (int x = -6; x <= 6; x++)
                if (s.Luck(18, x, 0, z) > (z < 0 ? 0.45f : 0.12f)) s.Put(x, 7, z, s.Luck(19, x, 0, z) < 0.5f ? Block.Snow : Block.Bricks);
            // The seat of a king of ice.
            s.Box(-2, 0, 8, 2, 0, 9, Block.Bricks);
            s.Box(-1, 1, 9, 1, 4, 9, Block.Frost);
            s.Put(0, 5, 9, Block.Crystal);
            s.Put(-1, 1, 8, Block.Frost);
            s.Put(1, 1, 8, Block.Frost);
            s.Put(0, 1, 8, Block.Ice);
            s.Box(-1, -1, 4, 1, -1, 6, Block.Carved);
            s.Altar(0, 0, 5);
            foreach (int x in new[] { -5, 5 })
            {
                s.Put(x, 0, 9, Block.Chest);
                s.Put(x, 0, -8, Block.Lamp);
                s.Put(x, 0, 1, Block.Lamp);
            }
            s.Crates((-5, 0, 8), (5, 0, 8), (5, 0, 7), (-5, 0, -4));
        }

        static void Forge(Stamp s)
        {
            s.Floor(-8, -8, 8, 8, Block.DarkBricks, Block.Basalt);
            for (int y = 0; y <= 6; y++)
            for (int z = -7; z <= 7; z++)
            for (int x = -7; x <= 7; x++)
            {
                if (Math.Abs(x) != 7 && Math.Abs(z) != 7) continue;
                bool post = Math.Abs(x) % 7 == 0 && Math.Abs(z) % 7 == 0 || Math.Abs(x) == 7 && z % 4 == 0 || Math.Abs(z) == 7 && Math.Abs(x) == 3;
                if (post) s.Put(x, y, z, y == 4 ? Block.Carved : Block.Basalt);
                else s.Old(x, y, z, Block.DarkBricks, Block.Basalt, 4, 0.14f);
            }
            s.Clear(-2, 0, -7, 2, 3, -7);
            s.Box(-3, 4, -7, 3, 4, -7, Block.Carved);
            // Two channels of fire run beside the way to the furnace. Bricks hold them on all sides.
            foreach (int x in new[] { -4, 4 }) s.Box(x, -1, -5, x, -1, 4, Block.Magma);
            s.Box(-3, 0, 5, 3, 5, 6, Block.DarkBricks);
            s.Box(-1, 0, 5, 1, 1, 5, Block.Magma);
            s.Box(-1, 2, 5, 1, 2, 5, Block.Carved);
            s.Box(-2, 6, 5, 2, 8, 6, Block.DarkBricks);
            s.Put(-3, 3, 5, Block.Lamp);
            s.Put(3, 3, 5, Block.Lamp);
            s.Box(-1, -1, 0, 1, -1, 2, Block.Carved);
            s.Altar(0, 0, 1);
            s.Put(-6, 0, 6, Block.Chest);
            s.Put(6, 0, 6, Block.Chest);
            s.Put(-6, 0, -6, Block.Lamp);
            s.Put(6, 0, -6, Block.Lamp);
            // Work left on the benches.
            s.Box(-6, 0, -2, -6, 0, 0, Block.Iron);
            s.Put(-6, 1, -1, Block.Iron);
            s.Box(6, 0, 0, 6, 0, 1, Block.Coal);
            s.Put(6, 1, 0, Block.Coal);
            s.Crates((-6, 0, 5), (6, 0, 5), (-6, 0, 3), (6, 0, -3));
        }

        static void BurntFort(Stamp s)
        {
            s.Floor(-10, -10, 10, 10, Block.Ash, Block.Basalt);
            for (int y = 0; y <= 5; y++)
            for (int z = -9; z <= 9; z++)
            for (int x = -9; x <= 9; x++)
            {
                if (Math.Abs(x) != 9 && Math.Abs(z) != 9) continue;
                if (y == 5 && (x + z & 1) == 0) continue;
                s.Old(x, y, z, Block.DarkBricks, Block.Basalt, x > 0 ? 2 : 4, x > 0 && z < 4 ? 0.16f : 0.05f);
            }
            // Towers at the corners, one of them down.
            foreach (int cx in new[] { -8, 8 })
            foreach (int cz in new[] { -8, 8 })
            {
                int high = cx > 0 && cz < 0 ? 2 : 6;
                s.Box(cx - 1, 0, cz - 1, cx + 1, high, cz + 1, Block.DarkBricks);
                if (high > 2) s.Corners(cx - 2, high, cz - 2, cx + 2, high, cz + 2, Block.Charwood);
                s.Put(cx, high + 1, cz, high > 2 ? Block.Lamp : Block.Magma);
            }
            s.Clear(-1, 0, -9, 1, 3, -9);
            s.Box(-2, 0, -9, -2, 4, -9, Block.Charwood);
            s.Box(2, 0, -9, 2, 4, -9, Block.Charwood);
            // The house inside is black beams and half a floor.
            s.Box(-4, -1, 0, 4, -1, 6, Block.Planks);
            s.Corners(-4, 0, 0, 4, 3, 6, Block.Charwood);
            for (int y = 0; y <= 3; y++)
            for (int z = 0; z <= 6; z++)
            for (int x = -4; x <= 4; x++)
                if ((Math.Abs(x) == 4 || z == 0 || z == 6) && !(z == 0 && Math.Abs(x) < 2) && s.Luck(20, x, y, z) > 0.2f + y * 0.2f) s.Put(x, y, z, Block.Charwood);
            for (int x = -4; x <= 4; x += 2)
                for (int z = 0; z <= 6; z++)
                    if (s.Luck(21, x, 0, z) > 0.25f) s.Put(x, 4, z, Block.Charwood);
            s.Put(0, 0, 5, Block.Chest);
            s.Put(-3, 0, 5, Block.Shelf);
            s.Put(3, 0, 5, Block.Magma);
            s.Put(-3, 0, 1, Block.Lamp);
            // Powder that has waited all these years.
            foreach (var (x, z) in new[] { (6, 2), (6, 4), (-6, 3) })
                if (s.Luck(22, x, 0, z) < 0.8f) s.Put(x, 0, z, Block.Keg);
            s.Crates((-6, 0, 5), (-6, 0, 6), (-6, 1, 6), (6, 0, 6), (2, 0, 5), (-6, 0, -5));
        }
    }
}
