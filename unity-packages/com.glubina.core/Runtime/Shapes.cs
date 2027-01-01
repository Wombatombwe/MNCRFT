using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>A box in a cell, in sixteenths of a block, and how it is painted.</summary>
    public struct Box
    {
        public float X0, Y0, Z0, X1, Y1, Z1;
        /// <summary>Tiles for the sides and for top and bottom.</summary>
        public int Side, Top;
        /// <summary>Too small for hollows, seen through, or with the grain along its longest side.</summary>
        public bool Fine, Glass, Along;

        public Box(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            X0 = x0;
            Y0 = y0;
            Z0 = z0;
            X1 = x1;
            Y1 = y1;
            Z1 = z1;
            Side = Top = 0;
            Fine = Glass = Along = false;
        }
    }

    /// <summary>
    /// How shapes stand and what they look like. A look holds the stuff in its low five bits, the pose in the next three, and
    /// above them one more bit of the stuff, for which there is no room in the second byte of a cell: see <see cref="Blocks.Raise"/>. Sides are numbered as in <see cref="Cell.Sideways"/>. Everything is drawn as if it stood against
    /// the side +x and then turned.
    /// </summary>
    public static class Shapes
    {
        public static ushort Look(Stuff stuff, int pose = 0) => (ushort)((int)stuff & 31 | pose << 5 | ((int)stuff >> 5) << 8);
        /// <summary>The look of a <see cref="Block.Beam"/> that is no beam but a living cane.</summary>
        public static readonly ushort Cane = Look(Stuff.Bamboo, 3);
        public static Stuff StuffOf(ushort look) => (Stuff)(look & 31 | look >> 8 << 5);
        public static int Pose(ushort look) => look >> 5 & 7;
        /// <summary>The side opposite to a side.</summary>
        public static int Behind(int side) => side ^ 1;

        internal static bool IsUpper(Block block, ushort look) => block == Block.Slab ? (Pose(look) & 1) == 1 : block == Block.Stairs && Pose(look) >= 4;

        /// <summary>One walks over it as if the cell were free, only a little higher.</summary>
        internal static bool IsLow(Block block, ushort look)
        {
            switch (block)
            {
                case Block.Slab:
                case Block.Stairs: return !IsUpper(block, look);
                case Block.Carpet:
                case Block.Chair:
                case Block.Bench:
                case Block.Bed:
                case Block.BedHead: return true;
                default: return false;
            }
        }

        /// <summary>Lies against the edges of the blocks around it, so that these may not be round there. The others stand clear of them.</summary>
        internal static bool Reaches(Block block)
        {
            if (!Blocks.IsShape(block)) return false;
            switch (block)
            {
                case Block.Cube:
                case Block.Fence:
                case Block.Chair:
                case Block.Chain:
                case Block.Vase:
                case Block.Brazier:
                case Block.Barrel: return false;
                default: return true;
            }
        }

        /// <summary>Lets water and gas through although nobody can walk there.</summary>
        internal static bool IsLoose(Block block)
        {
            switch (block)
            {
                case Block.Cube:
                case Block.Clear:
                case Block.Window:
                case Block.Gate:
                case Block.Slab:
                case Block.Stairs:
                case Block.Panel:
                case Block.Wall: return false;
                default: return Blocks.IsShape(block) || Blocks.IsTree(block);
            }
        }

        /// <summary>The boxes nobody can pass, in the world and not in sixteenths. Returns false when there are none.</summary>
        internal static void Walls(World world, Cell c, Block block, List<Box> all)
        {
            if (Blocks.IsTree(block))
            {
                all.Add(Trees.Wall(world, c));
                return;
            }
            ushort look = world.Look(c);
            int from = all.Count, pose = Pose(look);
            if (block == Block.Glazing)
            {
                Panes(world, c, all);
                Place();
                return;
            }
            switch (block)
            {
                case Block.Slab: Add(0, pose == 1 ? 8 : 0, 0, 16, pose == 1 ? 16 : 8, 16); break;
                case Block.Stairs: Steps(world, c, look, all); break;
                case Block.Panel: Boards(world, c, all); break;
                case Block.Carpet: Add(0, 0, 0, 16, 1, 16); break;
                case Block.Chair:
                case Block.Bench: Add(1, 0, 1, 15, 8, 15); break;
                case Block.Bed:
                case Block.BedHead: Add(0, 0, 0, 16, 8, 16); break;
                case Block.Planter: Add(0, 0, 0, 16, 8, 16); break;
                case Block.Vase: Add(3, 0, 3, 13, 14, 13); break;
                case Block.Brazier: Add(2, 0, 2, 14, 11, 14); break;
                case Block.Barrel: Add(2, 0, 2, 14, 16, 14); break;
                case Block.Pillar: Add(2, 0, 2, 14, 16, 14); break;
                case Block.Window:
                case Block.Bars:
                    int arms = Arms(world, c, block, look);
                    if (arms == 3) Add(0, 0, 6.5f, 16, 16, 9.5f);
                    else if (arms == 12) Add(6.5f, 0, 0, 9.5f, 16, 16);
                    else
                    {
                        Add(6.5f, 0, 6.5f, 9.5f, 16, 9.5f);
                        for (int side = 0; side < 4; side++)
                        {
                            if ((arms & 1 << side) == 0) continue;
                            int first = all.Count;
                            Add(9.5f, 0, 6.5f, 16, 16, 9.5f);
                            Turn(all, first, side);
                        }
                    }
                    break;
                case Block.Gate: Add(6, 0, 0, 10, 16, 16); break;
                case Block.Beam:
                    if (pose == 1) Add(0, 5, 5, 16, 11, 11);
                    else if (pose == 2) Add(5, 5, 0, 11, 11, 16);
                    else Add(5, 0, 5, 11, 16, 11);
                    break;
                case Block.Arch:
                    Bow(all);
                    if (pose >= 4) Flip(all, from);
                    break;
                case Block.Fence:
                case Block.Wall:
                    int joins = Joins(world, c), thin = block == Block.Fence ? 6 : 5;
                    Add(thin, 0, thin, 16 - thin, 16, 16 - thin);
                    for (int side = 0; side < 4; side++)
                    {
                        if ((joins & 1 << side) == 0) continue;
                        int first = all.Count;
                        Add(16 - thin, 0, thin, 16, 16, 16 - thin);
                        Turn(all, first, side);
                    }
                    break;
                default: Add(0, 0, 0, 16, 16, 16); break;
            }
            if (Turns(block)) Turn(all, from, pose & 3);
            Settle(world, c, block, all, from);
            Place();

            void Place()
            {
                for (int i = from; i < all.Count; i++)
                {
                    Box b = all[i];
                    all[i] = new Box(c.X + b.X0 / 16f, c.Y + b.Y0 / 16f, c.Z + b.Z0 / 16f, c.X + b.X1 / 16f, c.Y + b.Y1 / 16f, c.Z + b.Z1 / 16f);
                }
            }

            void Add(float x0, float y0, float z0, float x1, float y1, float z1) => all.Add(new Box(x0, y0, z0, x1, y1, z1));
        }

        static bool Turns(Block block)
        {
            switch (block)
            {
                case Block.Gate:
                case Block.OpenGate:
                case Block.Ladder:
                case Block.Arch:
                case Block.Chair:
                case Block.Bench:
                case Block.Rack:
                case Block.Bed:
                case Block.BedHead:
                case Block.Banner: return true;
                default: return false;
            }
        }

        /// <summary>The part of a greenhouse in a cell, in sixteenths.</summary>
        internal static void Panes(World world, Cell c, List<Box> all)
        {
            ushort look = world.Look(c);
            int from = all.Count, corner = Glazing.Corner(world, c);
            Glazing.Walls(look, all);
            Turn(all, from, Glazing.SideOf(look));
            if (corner < 0) return;
            from = all.Count;
            Glazing.Walls(look, all);
            Turn(all, from, corner);
        }

        static void Turn(List<Box> all, int from, int side)
        {
            if (side == 0) return;
            for (int i = from; i < all.Count; i++)
            {
                Box b = all[i];
                (float x0, float x1, float z0, float z1) = (b.X0, b.X1, b.Z0, b.Z1);
                if (side == 1) (b.X0, b.X1, b.Z0, b.Z1) = (16 - x1, 16 - x0, 16 - z1, 16 - z0);
                else if (side == 2) (b.X0, b.X1, b.Z0, b.Z1) = (16 - z1, 16 - z0, x0, x1);
                else (b.X0, b.X1, b.Z0, b.Z1) = (z0, z1, 16 - x1, 16 - x0);
                all[i] = b;
            }
        }

        static void Flip(List<Box> all, int from)
        {
            for (int i = from; i < all.Count; i++)
            {
                Box b = all[i];
                (b.Y0, b.Y1) = (16 - b.Y1, 16 - b.Y0);
                all[i] = b;
            }
        }

        static void Bow(List<Box> all)
        {
            all.Add(new Box(13, 0, 0, 16, 16, 16));
            all.Add(new Box(11, 5, 0, 13, 16, 16));
            all.Add(new Box(8, 9, 0, 11, 16, 16));
            all.Add(new Box(4, 12, 0, 8, 16, 16));
            all.Add(new Box(0, 14, 0, 4, 16, 16));
        }

        /// <summary>Things that stand in a line in the middle of their cells and go on in the next.</summary>
        static bool IsPane(Block block) => block == Block.Window || block == Block.Bars;
        static bool IsLine(Block block) => IsPane(block) || block == Block.Fence || block == Block.Wall || Blocks.IsGate(block);

        /// <summary>Whether what stands with this pose runs along a side. A pose names the side one looks at through it.</summary>
        static bool Runs(ushort look, int side) => (Pose(look) & 3) >> 1 != side >> 1;

        /// <summary>A door stands across the way: between walls, or in line with other doors. True when it lies along z.</summary>
        public static bool DoorAlongZ(World world, Cell c)
        {
            Block door = world.Get(c);
            if (door == Block.DoorTop || door == Block.OpenDoorTop) c = c.Down;
            return Weight(2) + Weight(3) > Weight(0) + Weight(1);

            int Weight(int side)
            {
                Block next = world.Get(c + Cell.Sideways[side]);
                return Blocks.IsDoor(next) ? 3 : Blocks.IsOpaque(next) ? 2 : Blocks.IsSolid(next) || Blocks.IsGate(next) ? 1 : 0;
            }
        }

        /// <summary>
        /// How far beyond the edge of a cell the thing beside it begins, in sixteenths, or less than 0 when there is nothing
        /// to hold on to at that side. Whoever reaches for it grows that much longer.
        /// </summary>
        static float Gap(World world, Cell c, int side)
        {
            Cell n = c + Cell.Sideways[side];
            Block next = world.Get(n);
            if (Blocks.IsOpaque(next) || next == Block.Clear || next == Block.Fence || next == Block.Wall || next == Block.Bars) return 0;
            if (Blocks.IsDoor(next)) return DoorAlongZ(world, n) == side >= 2 ? 0 : -1;
            ushort look = world.Look(n);
            int pose = Pose(look);
            switch (next)
            {
                case Block.Window: return Runs(look, side) ? 0 : 6.4f;
                case Block.Gate:
                case Block.OpenGate: return Runs(look, side) ? 0 : -1;
                case Block.Pillar: return 3;
                case Block.Beam: return pose == 0 ? 5 : pose - 1 == side >> 1 ? 0 : 5;
                case Block.Panel: return (pose & 3) == side ? 8 : 0;
                case Block.Stairs:
                case Block.Arch: return (pose & 3) == Behind(side) ? 0 : -1;
                default: return -1;
            }
        }

        /// <summary>Whether a fence or a wall goes on into the cells beside it, one bit for each side.</summary>
        static int Joins(World world, Cell c)
        {
            int joins = 0;
            for (int side = 0; side < 4; side++)
                if (Gap(world, c, side) >= 0) joins |= 1 << side;
            return joins;
        }

        /// <summary>
        /// The sides a window or a lattice reaches to. By itself it runs straight on; what comes to it from the side makes it
        /// a corner, a branch or a cross, and an end that leads nowhere goes away then.
        /// </summary>
        static int Arms(World world, Cell c, Block block, ushort look)
        {
            int own = 0, held = 0, across = 0;
            for (int side = 0; side < 4; side++)
            {
                if (Runs(look, side))
                {
                    own |= 1 << side;
                    if (Gap(world, c, side) >= 0) held |= 1 << side;
                    continue;
                }
                Cell n = c + Cell.Sideways[side];
                Block next = world.Get(n);
                if (IsPane(next) ? Runs(world.Look(n), side) : block == Block.Bars && (next == Block.Fence || next == Block.Wall || Blocks.IsGate(next) && Runs(world.Look(n), side))) across |= 1 << side;
            }
            if (across == 0) return own;
            return held != 0 ? held | across : (across & across - 1) != 0 ? across : own | across;
        }

        /// <summary>What a thing in a line needs to go on in it: the pose for a new window, lattice or gate among what is there.</summary>
        internal static int Fit(World world, Cell c, Block block, int pose)
        {
            if (!IsPane(block) && block != Block.Gate) return pose;
            int along = 0, across = 0, like = -1;
            for (int side = 0; side < 4; side++)
            {
                Cell n = c + Cell.Sideways[side];
                Block next = world.Get(n);
                ushort look = world.Look(n);
                int weight = Blocks.IsOpaque(next) || next == Block.Clear ? 1 : Gap(world, c, side) < 0 ? 0 : IsPane(next) && !Runs(look, side) ? 1 : 3;
                if (next == block && Runs(look, side)) like = Pose(look);
                if (side < 2) along += weight;
                else across += weight;
            }
            int line = along > across && along > 1 ? 2 : across > along && across > 1 ? 0 : pose & 2;
            return like >= 0 && (like & 2) == line ? like : line | pose & 1;
        }

        /// <summary>How far above a cell what hangs or lies there begins.</summary>
        static float GapAbove(World world, Cell c)
        {
            Block above = world.Get(c.Up);
            ushort look = world.Look(c.Up);
            return above == Block.Beam && Pose(look) != 0 ? 5 : IsUpper(above, look) ? 8 : 0;
        }

        static float GapBelow(World world, Cell c)
        {
            Block below = world.Get(c.Down);
            ushort look = world.Look(c.Down);
            return below == Block.Slab && !IsUpper(below, look) ? 8 : below == Block.Beam && Pose(look) != 0 ? 5 : 0;
        }

        static bool IsFurniture(Block block, int pose)
        {
            switch (block)
            {
                case Block.Table:
                case Block.Chair:
                case Block.Bench:
                case Block.Bed:
                case Block.BedHead:
                case Block.Carpet:
                case Block.Planter:
                case Block.Vase:
                case Block.Brazier:
                case Block.Barrel: return true;
                case Block.Lantern: return pose == 0;
                default: return false;
            }
        }

        /// <summary>Closes what is left open above and below: posts grow up to a beam and down to half a block, furniture sinks onto it.</summary>
        internal static void Settle(World world, Cell c, Block block, List<Box> all, int from)
        {
            int pose = Pose(world.Look(c));
            bool line = IsLine(block) || block == Block.Pillar || block == Block.Beam && pose == 0 || block == Block.Panel;
            float below = GapBelow(world, c), above = line || block == Block.Chain || block == Block.Lantern && pose == 1 ? GapAbove(world, c) : 0;
            if (IsFurniture(block, pose))
            {
                if (below != 8) return;
                for (int i = from; i < all.Count; i++)
                {
                    Box b = all[i];
                    b.Y0 -= below;
                    b.Y1 -= below;
                    all[i] = b;
                }
                return;
            }
            if (!line && block != Block.Chain) below = 0;
            if (below == 0 && above == 0) return;
            for (int i = from; i < all.Count; i++)
            {
                Box b = all[i];
                if (b.Y0 == 0) b.Y0 -= below;
                if (b.Y1 == 16) b.Y1 += above;
                all[i] = b;
            }
        }

        /// <summary>Draws out whatever ends at a side of the cell.</summary>
        static void Stretch(List<Box> all, int from, int side, float far)
        {
            if (far <= 0) return;
            for (int i = from; i < all.Count; i++)
            {
                Box b = all[i];
                if (side == 0 && b.X1 == 16) b.X1 += far;
                else if (side == 1 && b.X0 == 0) b.X0 -= far;
                else if (side == 2 && b.Z1 == 16) b.Z1 += far;
                else if (side == 3 && b.Z0 == 0) b.Z0 -= far;
                all[i] = b;
            }
        }

        /// <summary>Whether something of the same kind comes to the open side of what stands against a wall, from the wall beside it.</summary>
        static bool Corner(World world, Cell c, Block block, out int other)
        {
            int side = Pose(world.Look(c)) & 3;
            Cell n = c + Cell.Sideways[Behind(side)];
            other = Pose(world.Look(n)) & 3;
            return world.Get(n) == block && other >> 1 != side >> 1;
        }

        /// <summary>Half a block against a wall, and the piece that closes a corner.</summary>
        static void Boards(World world, Cell c, List<Box> all)
        {
            int side = Pose(world.Look(c)) & 3, first = all.Count;
            all.Add(new Box(8, 0, 0, 16, 16, 16));
            Turn(all, first, side);
            if (!Corner(world, c, Block.Panel, out int other)) return;
            Cell to = Cell.Sideways[Behind(side)] + Cell.Sideways[other];
            float x = to.X > 0 ? 8 : 0, z = to.Z > 0 ? 8 : 0;
            all.Add(new Box(x, 0, z, x + 8, 16, z + 8));
        }

        /// <summary>Stairs that meet others at a corner turn with them.</summary>
        static void Steps(World world, Cell c, ushort look, List<Box> all)
        {
            int from = all.Count, side = Pose(look) & 3, half = Pose(look) & 4;
            all.Add(new Box(0, 0, 0, 16, 8, 16));
            if (Next(side, out int other) && Free(Behind(other))) Quarter(side, other);
            else
            {
                int first = all.Count;
                all.Add(new Box(8, 8, 0, 16, 16, 16));
                Turn(all, first, side);
                if (Next(Behind(side), out other) && Free(other)) Quarter(Behind(side), other);
            }
            if (half != 0) Flip(all, from);

            bool Next(int at, out int faces)
            {
                Cell n = c + Cell.Sideways[at];
                ushort its = world.Look(n);
                faces = Pose(its) & 3;
                return world.Get(n) == Block.Stairs && (Pose(its) & 4) == half && faces >> 1 != side >> 1;
            }

            // The corner stays straight where the row of steps goes on.
            bool Free(int at)
            {
                Cell n = c + Cell.Sideways[at];
                return world.Get(n) != Block.Stairs || Pose(world.Look(n)) != Pose(look);
            }

            void Quarter(int a, int b)
            {
                Cell to = Cell.Sideways[a] + Cell.Sideways[b];
                float x = to.X > 0 ? 8 : 0, z = to.Z > 0 ? 8 : 0;
                all.Add(new Box(x, 8, z, x + 8, 16, z + 8));
            }
        }

        [ThreadStatic] static List<Box> parts;

        /// <summary>Everything one sees of a shape, in sixteenths of its cell.</summary>
        internal static List<Box> Draw(World world, Cell c, Block block)
        {
            parts ??= new List<Box>();
            parts.Clear();
            ushort look = world.Look(c);
            new Painter(world, c, block, look, parts).Draw();
            return parts;
        }

        /// <summary>The leaf of a door, two blocks high, or of a hatch, lying. Doors hang at x = 0 and lie along x.</summary>
        public static List<Box> Leaf(Block block, Stuff stuff)
        {
            var all = new List<Box>();
            new Painter(null, default, block, Look(stuff), all).Leaf();
            return all;
        }

        /// <summary>Puts a shape together from boxes.</summary>
        sealed class Painter
        {
            readonly World world;
            readonly Cell c;
            readonly Block block;
            readonly ushort look;
            readonly int pose;
            readonly List<Box> all;
            readonly Stuff stuff;
            readonly StuffInfo info;
            readonly StuffKind kind;
            /// <summary>A number that differs from place to place, for books and flowers.</summary>
            readonly int luck;

            const int GlowTile = (int)Block.Lamp, FireTile = (int)Block.Magma, EarthTile = (int)Block.Dirt, GreenTile = (int)Block.Leaves;
            const int RedTile = (int)Block.Cloth, BlueTile = Stuffs.BlueCloth, WhiteTile = Stuffs.WhiteCloth, GoldTile = Stuffs.GoldPlates, IronTile = Stuffs.IronPlates;

            public Painter(World world, Cell c, Block block, ushort look, List<Box> all)
            {
                this.world = world;
                this.c = c;
                this.block = block;
                this.look = look;
                this.all = all;
                pose = Pose(look);
                stuff = StuffOf(look);
                info = Stuffs.Info(stuff == Stuff.None || (int)stuff >= Stuffs.Count ? Stuff.Oak : stuff);
                kind = info.Kind;
                luck = c.GetHashCode() & 0x7fffffff;
            }

            /// <summary>A piece of the stuff itself, big enough to show how it is laid.</summary>
            void Big(float x0, float y0, float z0, float x1, float y1, float z1) => all.Add(new Box(x0, y0, z0, x1, y1, z1) { Side = info.Side, Top = info.Top });

            /// <summary>A bar or a board of the stuff, with the grain along it.</summary>
            void Bar(float x0, float y0, float z0, float x1, float y1, float z1) =>
                all.Add(new Box(x0, y0, z0, x1, y1, z1) { Side = info.Side, Top = info.Top, Fine = true, Along = kind == StuffKind.Wood });

            void Other(int tile, float x0, float y0, float z0, float x1, float y1, float z1) => all.Add(new Box(x0, y0, z0, x1, y1, z1) { Side = tile, Top = tile, Fine = true });

            void Pane(float x0, float y0, float z0, float x1, float y1, float z1)
            {
                int tile = kind == StuffKind.Crystal ? info.Side : Stuffs.GlassPane;
                all.Add(new Box(x0, y0, z0, x1, y1, z1) { Side = tile, Top = tile, Fine = true, Glass = true });
            }

            Block Beside(int side) => world.Get(c + Cell.Sideways[(side + 0) & 3]);
            bool Same(Cell at) => world.Get(at) == block && Pose(world.Look(at)) == pose;

            /// <summary>The side of the world that lies at a side of the shape before it is turned.</summary>
            int Turned(int side)
            {
                Cell s = Cell.Sideways[side];
                int x = s.X, z = s.Z;
                switch (pose & 3)
                {
                    case 1: (x, z) = (-x, -z); break;
                    case 2: (x, z) = (-z, x); break;
                    case 3: (x, z) = (z, -x); break;
                }
                return x > 0 ? 0 : x < 0 ? 1 : z > 0 ? 2 : 3;
            }

            bool SameAt(int side) => Same(c + Cell.Sideways[Turned(side)]);

            /// <summary>Whether a window or a lattice goes on at a side of the world.</summary>
            bool GoesOn(int side)
            {
                Cell n = c + Cell.Sideways[side];
                return world.Get(n) == block && (Arms(world, n, block, world.Look(n)) & 1 << Behind(side)) != 0;
            }

            public void Draw()
            {
                switch (block)
                {
                    case Block.Clear: all.Add(new Box(0, 0, 0, 16, 16, 16) { Side = info.Side, Top = info.Side, Fine = true, Glass = true }); break;
                    case Block.Slab: Big(0, pose == 1 ? 8 : 0, 0, 16, pose == 1 ? 16 : 8, 16); break;
                    case Block.Panel:
                        Boards(world, c, all);
                        Paint();
                        break;
                    case Block.Stairs:
                        Steps(world, c, look, all);
                        Paint();
                        break;
                    case Block.Arch:
                        Bow(all);
                        if (pose >= 4) Flip(all, 0);
                        Paint();
                        break;
                    case Block.Fence: Fence(); break;
                    case Block.Wall: Wall(); break;
                    case Block.Gate: Gate(false); break;
                    case Block.OpenGate: Gate(true); break;
                    case Block.Window: Window(); break;
                    case Block.Bars: Bars(); break;
                    case Block.Ladder: Ladder(); break;
                    case Block.Pillar: Pillar(); break;
                    case Block.Beam: Beam(); break;
                    case Block.Table: Table(); break;
                    case Block.Chair: Chair(); break;
                    case Block.Bench: Bench(); break;
                    case Block.Rack: Rack(); break;
                    case Block.Bed: Bed(false); break;
                    case Block.BedHead: Bed(true); break;
                    case Block.Carpet: Carpet(); break;
                    case Block.Lantern: Lantern(); break;
                    case Block.Chain: Chain(); break;
                    case Block.Planter: Planter(); break;
                    case Block.Banner: Banner(); break;
                    case Block.Vase: Vase(); break;
                    case Block.Brazier: Brazier(); break;
                    case Block.Barrel: Barrel(); break;
                }
                if (Turns(block)) Turn(all, 0, pose & 3);
                Settle(world, c, block, all, 0);
                // What stands over water dips into it.
                if (world.Water(c.Down) > 0 && !Blocks.IsOpaque(world.Get(c.Down)))
                    for (int i = 0; i < all.Count; i++)
                    {
                        Box b = all[i];
                        if (b.Y0 != 0) continue;
                        b.Y0 = -2;
                        all[i] = b;
                    }
            }

            void Paint()
            {
                for (int i = 0; i < all.Count; i++)
                {
                    Box b = all[i];
                    (b.Side, b.Top) = (info.Side, info.Top);
                    all[i] = b;
                }
            }

            void Fence()
            {
                int joins = Joins(world, c);
                // One upon the other they are a single high fence, and what lies on a post lies on its full width.
                Block over = world.Get(c.Up);
                bool higher = over == Block.Fence, lower = world.Get(c.Down) == Block.Fence, plain = higher || over != Block.Air && (Blocks.IsSolid(over) || GapAbove(world, c) > 0);
                if (plain && kind == StuffKind.Metal) Bar(6.8f, 0, 6.8f, 9.2f, 16, 9.2f);
                else if (plain && kind != StuffKind.Stone) Bar(6, 0, 6, 10, 16, 10);
                else if (kind == StuffKind.Stone)
                {
                    // A balustrade.
                    Bar(5, 0, 5, 11, 16, 11);
                    Bar(4, 14, 4, 12, 15.5f, 12);
                }
                else if (kind == StuffKind.Metal)
                {
                    Bar(6.8f, 0, 6.8f, 9.2f, 15, 9.2f);
                    Bar(6.3f, 15, 6.3f, 9.7f, 16, 9.7f);
                }
                else if (kind == StuffKind.Crystal)
                {
                    Bar(6, 0, 6, 10, 13, 10);
                    Bar(6.8f, 13, 6.8f, 9.2f, 16, 9.2f);
                }
                else
                {
                    Bar(6, 0, 6, 10, 15, 10);
                    Bar(6.6f, 15, 6.6f, 9.4f, 16, 9.4f);
                }
                for (int side = 0; side < 4; side++)
                {
                    if ((joins & 1 << side) == 0) continue;
                    int first = all.Count;
                    switch (kind)
                    {
                        case StuffKind.Stone:
                            Bar(11, 0, 5.5f, 16, 3, 10.5f);
                            Bar(11, 12.5f, 5.5f, 16, higher ? 16 : 15, 10.5f);
                            Bar(12.2f, 3, 6.7f, 14.8f, 12.5f, 9.3f);
                            break;
                        case StuffKind.Metal:
                            Bar(9.2f, 2.5f, 7.4f, 16, 3.6f, 8.6f);
                            Bar(9.2f, 11.5f, 7.4f, 16, 12.6f, 8.6f);
                            Bar(11.2f, lower ? 0 : 0.5f, 7.5f, 12.2f, higher ? 16 : 14.5f, 8.5f);
                            Bar(14.6f, lower ? 0 : 0.5f, 7.5f, 15.6f, higher ? 16 : 14.5f, 8.5f);
                            if (higher) break;
                            Bar(10.9f, 13.4f, 7.2f, 12.5f, 14, 8.8f);
                            Bar(14.3f, 13.4f, 7.2f, 15.9f, 14, 8.8f);
                            break;
                        default:
                            Bar(10, 4, 7, 16, 6.5f, 9);
                            Bar(10, 10.5f, 7, 16, 13, 9);
                            Bar(12, lower ? 0 : 1.5f, 6.4f, 14.4f, higher ? 16 : 14.5f, 7);
                            Bar(12, lower ? 0 : 1.5f, 9, 14.4f, higher ? 16 : 14.5f, 9.6f);
                            break;
                    }
                    // The end of a beam and the rails of a lattice lie between those of a fence: a post takes both.
                    Cell n = c + Cell.Sideways[side];
                    Block next = world.Get(n);
                    if (next == Block.Beam && Pose(world.Look(n)) != 0 || next == Block.Bars && Stuffs.Info(StuffOf(world.Look(n))).Kind != StuffKind.Wood) Bar(14, 0, 6.8f, 16, 15, 9.2f);
                    Stretch(all, first, 0, Gap(world, c, side));
                    Turn(all, first, side);
                }
            }

            void Wall()
            {
                int joins = Joins(world, c);
                Block above = world.Get(c.Up);
                bool straight = joins == 3 || joins == 12, tall = above == Block.Wall || Blocks.IsOpaque(above) || above == Block.Slab || above == Block.Stairs || GapAbove(world, c) > 0;
                bool post = !straight || (above != Block.Air && above != Block.Wall && !tall);
                float high = tall ? 16 : 14;
                if (post)
                {
                    Big(3.5f, 0, 3.5f, 12.5f, 16, 12.5f);
                }
                else Big(5, 0, 5, 11, high, 11);
                for (int side = 0; side < 4; side++)
                {
                    if ((joins & 1 << side) == 0) continue;
                    int first = all.Count;
                    Big(post ? 12.5f : 11, 0, 5, 16, high, 11);
                    if (!tall && kind != StuffKind.Hedge) Big(post ? 12.5f : 11, 12, 4.4f, 16, 14, 5);
                    if (!tall && kind != StuffKind.Hedge) Big(post ? 12.5f : 11, 12, 11, 16, 14, 11.6f);
                    Stretch(all, first, 0, Gap(world, c, side));
                    Turn(all, first, side);
                }
            }

            void Gate(bool open)
            {
                bool low = !Blocks.IsGate(world.Get(c.Down)), high = !Blocks.IsGate(world.Get(c.Up)) && !Blocks.IsSolid(world.Get(c.Up));
                float bottom = low ? 1 : 0, top = high ? 15 : 16;
                bool first = !Goes(3), last = !Goes(2);
                Post(0, first);
                Stretch(all, 0, 3, Gap(world, c, Turned(3)));
                Post(14, last);
                Stretch(all, 0, 2, Gap(world, c, Turned(2)));

                bool Goes(int side)
                {
                    Cell n = c + Cell.Sideways[Turned(side)];
                    return Blocks.IsGate(world.Get(n)) && Runs(world.Look(n), Turned(side));
                }

                for (int half = 0; half < 2; half++)
                {
                    bool shut = !open && !(half == 0 ? first : last);

                    // One half hangs at each end and opens away from who faces it.
                    void Leaf(float z0, float y0, float z1, float y1, float x0 = 7, float x1 = 9)
                    {
                        // Without a post between them the leaves of two gates meet.
                        if (shut && z0 == 2) z0 = 0;
                        if (half == 1) (z0, z1) = (16 - z1, 16 - z0);
                        if (!open) Bar(x0, y0, z0, x1, y1, z1);
                        else if (half == 0) Bar(9 + z0 - 2, y0, x0 - 7 + 0.4f, 9 + z1 - 2, y1, x1 - 7 + 0.4f);
                        else Bar(9 + 14 - z1, y0, 23 - x1 - 0.4f, 9 + 14 - z0, y1, 23 - x0 - 0.4f);
                    }

                    if (kind == StuffKind.Metal || kind == StuffKind.Crystal)
                    {
                        Leaf(2, bottom + 1, 8, bottom + 2.2f, 7.3f, 8.7f);
                        Leaf(2, top - 3.2f, 8, top - 2, 7.3f, 8.7f);
                        for (int k = shut ? -1 : 0; k < 3; k++) Leaf(2.6f + k * 1.9f, bottom, 3.6f + k * 1.9f, top, 7.5f, 8.5f);
                    }
                    else
                    {
                        Leaf(2, bottom, 4.8f, top, 7.4f, 8.6f);
                        Leaf(5.1f, bottom, 7.9f, top, 7.4f, 8.6f);
                        Leaf(2, bottom + 2, 7.9f, bottom + 4.4f, 6.9f, 7.4f);
                        Leaf(2, top - 4.4f, 7.9f, top - 2, 6.9f, 7.4f);
                        Leaf(2, bottom + 2, 7.9f, bottom + 4.4f, 8.6f, 9.1f);
                        Leaf(2, top - 4.4f, 7.9f, top - 2, 8.6f, 9.1f);
                    }
                }

                void Post(float z, bool there)
                {
                    if (there) Bar(6.2f, 0, z, 9.8f, 16, z + 2);
                }
            }

            void Window()
            {
                int arms = Arms(world, c, block, look);
                bool up = On(c.Up), down = On(c.Down), straight = arms == 3 || arms == 12;
                float y0 = down ? 0 : 2, y1 = up ? 16 : 14;
                if (!straight) Bar(6.4f, 0, 6.4f, 9.6f, 16, 9.6f);
                else Bar(arms == 3 ? 7.4f : 7.2f, y0, arms == 3 ? 7.2f : 7.4f, arms == 3 ? 8.6f : 8.8f, y1, arms == 3 ? 8.8f : 8.6f);
                // The frame runs around the whole opening, thin bars cross in every pane.
                for (int side = 0; side < 4; side++)
                {
                    if ((arms & 1 << side) == 0) continue;
                    int first = all.Count;
                    bool on = GoesOn(side);
                    float from = straight ? 8 : 9.6f, thin = straight ? 8.6f : 9.6f, to = on ? 16 : 14;
                    if (!down) Bar(from, 0, 6.4f, 16, 2, 9.6f);
                    if (!up) Bar(from, 14, 6.4f, 16, 16, 9.6f);
                    if (!on) Bar(14, y0, 6.4f, 16, y1, 9.6f);
                    Bar(thin, 7.4f, 7.3f, to, 8.6f, 8.7f);
                    if (up) Bar(thin, 15.4f, 7.3f, to, 16, 8.7f);
                    Pane(from, y0, 7.7f, to, y1, 8.3f);
                    if (!on) Stretch(all, first, 0, Gap(world, c, side));
                    Turn(all, first, side);
                }

                bool On(Cell at) => world.Get(at) == Block.Window && Arms(world, at, Block.Window, world.Look(at)) == arms;
            }

            void Bars()
            {
                int arms = Arms(world, c, block, look);
                bool up = world.Get(c.Up) == Block.Bars, down = world.Get(c.Down) == Block.Bars, straight = arms == 3 || arms == 12;
                if (!straight) Bar(6.6f, 0, 6.6f, 9.4f, 16, 9.4f);
                float from = straight ? 8 : 9.4f;
                for (int side = 0; side < 4; side++)
                {
                    if ((arms & 1 << side) == 0) continue;
                    int first = all.Count;
                    Cell n = c + Cell.Sideways[side];
                    if (kind == StuffKind.Wood)
                    {
                        // A lattice. Its boards lie on the same side as those of the next one.
                        int its = world.Get(n) == Block.Bars && Runs(world.Look(n), side) ? Pose(world.Look(n)) : pose;
                        bool near = (its & 1) == 0 == (side == 0 || side == 3);
                        float posts = near ? 8 : 7, boards = near ? 7 : 8;
                        for (int k = 2; k < 4; k++) Bar(1.2f + k * 4, 0, posts, 2.8f + k * 4, 16, posts + 1);
                        for (int k = 0; k < 4; k++) Bar(from, 1.2f + k * 4, boards, 16, 2.8f + k * 4, boards + 1);
                    }
                    else
                    {
                        for (int k = 2; k < 4; k++) Bar(1.3f + k * 4, 0, 7.3f, 2.7f + k * 4, 16, 8.7f);
                        // With something above or below the rail lies on it. It goes on under a second row until that has begun.
                        bool on = world.Get(n) == Block.Bars, lowest = !down || on && world.Get(n.Down) != Block.Bars, highest = !up || on && world.Get(n.Up) != Block.Bars;
                        if (lowest) Bar(from, world.Get(c.Down) == Block.Air ? 1 : 0, 6.9f, 16, 2.6f, 9.1f);
                        if (highest) Bar(from, 13.4f, 6.9f, 16, world.Get(c.Up) == Block.Air ? 15 : 16, 9.1f);
                        if (lowest == highest) Bar(from, 7.2f, 7, 16, 8.8f, 9);
                    }
                    if (!GoesOn(side)) Stretch(all, first, 0, Gap(world, c, side));
                    Turn(all, first, side);
                }
            }

            void Ladder()
            {
                Bar(13.6f, 0, 2.2f, 15.4f, 16, 4);
                Bar(13.6f, 0, 12, 15.4f, 16, 13.8f);
                for (int k = 0; k < 4; k++) Bar(13.9f, 1.4f + k * 4, 4, 15.1f, 2.7f + k * 4, 12);
            }

            void Pillar()
            {
                bool foot = world.Get(c.Down) != Block.Pillar, head = world.Get(c.Up) != Block.Pillar;
                float low = foot ? 4.5f : 0, high = head ? 11.5f : 16;
                if (foot)
                {
                    Big(1, 0, 1, 15, 3, 15);
                    Big(2, 3, 2, 14, 4.5f, 14);
                }
                if (head)
                {
                    Big(2, 11.5f, 2, 14, 13, 14);
                    Big(1, 13, 1, 15, 16, 15);
                }
                Big(4, low, 4, 12, high, 12);
                // A flat rib along each of the four sides.
                Big(5.5f, low, 3, 10.5f, high, 4);
                Big(5.5f, low, 12, 10.5f, high, 13);
                Big(3, low, 5.5f, 4, high, 10.5f);
                Big(12, low, 5.5f, 13, high, 10.5f);
                // A door needs a jamb.
                for (int side = 0; side < 4; side++)
                {
                    if (!Blocks.IsDoor(Beside(side)) || Gap(world, c, side) < 0) continue;
                    int first = all.Count;
                    Big(12, 0, 6, 16, 16, 10);
                    Turn(all, first, side);
                }
            }

            void Beam()
            {
                if (pose == 3)
                {
                    // Four canes stand side by side in the picture, and here is one of them. Those above each other stand in a line.
                    int lean = (c.X * 7 + c.Z * 13 & 3) * 4 % 8 + 4, aside = (c.X * 5 + c.Z * 3 >> 1 & 1) * 4 + 4;
                    all.Add(new Box(lean, 0, aside, lean + 4, 16, aside + 4) { Side = Stuffs.Cane, Top = Stuffs.Cane, Fine = true });
                    return;
                }
                if (pose == 1) Bar(0, 5, 5, 16, 11, 11);
                else if (pose == 2) Bar(5, 5, 0, 11, 11, 16);
                else Bar(5, 0, 5, 11, 16, 11);
                for (int side = (pose - 1) * 2; pose > 0 && side < Math.Min(4, pose * 2); side++) Stretch(all, 0, side, Gap(world, c, side));
            }

            void Table()
            {
                bool[] on = new bool[4];
                for (int side = 0; side < 4; side++) on[side] = Beside(side) == Block.Table;
                float x0 = on[1] ? 0 : 0.5f, x1 = on[0] ? 16 : 15.5f, z0 = on[3] ? 0 : 0.5f, z1 = on[2] ? 16 : 15.5f;
                Big(x0, 13.5f, z0, x1, 16, z1);
                if (kind == StuffKind.Stone || kind == StuffKind.Crystal)
                {
                    if (on[0] || on[1] || on[2] || on[3])
                    {
                        Big(5, 1.5f, 5, 11, 13.5f, 11);
                        Big(3.5f, 0, 3.5f, 12.5f, 1.5f, 12.5f);
                        return;
                    }
                    Big(5.5f, 2, 5.5f, 10.5f, 12, 10.5f);
                    Big(3.5f, 0, 3.5f, 12.5f, 2, 12.5f);
                    Big(4, 12, 4, 12, 13.5f, 12);
                    return;
                }
                foreach (int x in new[] { 0, 1 })
                foreach (int z in new[] { 2, 3 })
                {
                    // Tables side by side are one long table with legs at its ends.
                    if (on[x] || on[z]) continue;
                    float lx = x == 0 ? 12.2f : 1.4f, lz = z == 2 ? 12.2f : 1.4f;
                    Bar(lx, 0, lz, lx + 2.4f, 13.5f, lz + 2.4f);
                }
                if (!on[2]) Bar(on[1] ? 0 : 3.8f, 11, 12.8f, on[0] ? 16 : 12.2f, 13.5f, 14);
                if (!on[3]) Bar(on[1] ? 0 : 3.8f, 11, 2, on[0] ? 16 : 12.2f, 13.5f, 3.2f);
                if (!on[0]) Bar(12.8f, 11, on[3] ? 0 : 3.8f, 14, 13.5f, on[2] ? 16 : 12.2f);
                if (!on[1]) Bar(2, 11, on[3] ? 0 : 3.8f, 3.2f, 13.5f, on[2] ? 16 : 12.2f);
            }

            int Cushion => stuff == Stuff.Spruce || stuff == Stuff.Copper || stuff == Stuff.Birch ? Stuffs.GreenCloth : stuff == Stuff.Iron || stuff == Stuff.Stalk || stuff == Stuff.Crystal || stuff == Stuff.Ice ? BlueTile : stuff == Stuff.Amethyst || stuff == Stuff.Charwood ? WhiteTile : RedTile;

            void Chair()
            {
                Bar(3, 6.2f, 3, 13, 7.6f, 13);
                Other(Cushion, 3.6f, 7.6f, 3.6f, 11.4f, 8.6f, 12.4f);
                foreach (float z in new[] { 3f, 11.2f })
                {
                    Bar(3, 0, z, 4.8f, 6.2f, z + 1.8f);
                    Bar(11.6f, 0, z, 13, 6.2f, z + 1.8f);
                    Bar(11.6f, 7.6f, z, 13, 16, z + 1.8f);
                }
                Bar(11.8f, 13, 4.8f, 12.8f, 15.4f, 11.2f);
                Bar(11.8f, 9.6f, 4.8f, 12.8f, 11.2f, 11.2f);
            }

            void Bench()
            {
                // In a corner two rows of seats become one.
                bool corner = Corner(world, c, Block.Bench, out int other), low = corner && Turned(3) == other, left = SameAt(3) || low || Meets(3), right = SameAt(2) || corner && !low || Meets(2);
                if (corner)
                {
                    Bar(0, 6.4f, low ? 3 : 4, 4, 7.8f, low ? 7.3f : 8.3f);
                    Bar(0, 6.4f, low ? 7.7f : 8.7f, 4, 7.8f, low ? 12 : 13);
                    float back = low ? 1.8f : 13;
                    Bar(0, 9.6f, back, 13, 11.6f, back + 1.2f);
                    Bar(0, 12.8f, back, 13, 14.8f, back + 1.2f);
                }
                Bar(4, 6.4f, 0, 8.3f, 7.8f, 16);
                Bar(8.7f, 6.4f, 0, 13, 7.8f, 16);
                Bar(13, 9.6f, 0, 14.2f, 11.6f, 16);
                Bar(13, 12.8f, 0, 14.2f, 14.8f, 16);
                if (!left) End(0.6f);
                if (!right) End(13.4f);

                // The one beside it turns the corner.
                bool Meets(int side)
                {
                    Cell n = c + Cell.Sideways[Turned(side)];
                    return world.Get(n) == Block.Bench && (Pose(world.Look(n)) & 3) == Turned(side);
                }

                void End(float z)
                {
                    Bar(4.4f, 0, z, 6.2f, 6.4f, z + 2);
                    Bar(11.2f, 0, z, 13, 6.4f, z + 2);
                    Bar(14.2f, 5, z, 15.4f, 15.4f, z + 2);
                    Bar(4.4f, 10.6f, z, 13, 11.8f, z + 2);
                    Bar(4.4f, 7.8f, z, 5.8f, 10.6f, z + 2);
                }
            }

            void Rack()
            {
                Bar(8, 7, 0, 16, 8.4f, 16);
                if (Corner(world, c, Block.Rack, out int other)) Bar(0, 7, Turned(3) == other ? 0 : 8, 8, 8.4f, Turned(3) == other ? 8 : 16);
                Bar(14.6f, 3, 2, 16, 7, 3.6f);
                Bar(14.6f, 3, 12.4f, 16, 7, 14);
                Bar(10.4f, 5.6f, 2, 14.6f, 7, 3.6f);
                Bar(10.4f, 5.6f, 12.4f, 14.6f, 7, 14);
                // Books, a jug and a small box, differently each time.
                float z = 1;
                int[] covers = { RedTile, BlueTile, Stuffs.GreenCloth, (int)Block.Planks, WhiteTile };
                for (int k = 0; k < 5; k++)
                {
                    int luck = this.luck >> (k * 4);
                    float wide = 1.5f + (luck & 1) * 0.5f, high = 4.4f + (luck >> 1 & 3) * 0.6f;
                    Other(covers[(luck >> 3) % 5], 10.6f, 8.4f, z, 15.4f, 8.4f + high, z + wide);
                    Other(GoldTile, 10.5f, 8.4f + high * 0.6f, z + 0.1f, 10.6f, 8.4f + high * 0.75f, z + wide - 0.1f);
                    z += wide + 0.1f;
                }
                if ((luck & 32) != 0)
                {
                    Other((int)Block.Clay, 11.4f, 8.4f, 11.2f, 14.6f, 11.6f, 14.4f);
                    Other((int)Block.Clay, 12.2f, 11.6f, 12, 13.8f, 13, 13.6f);
                }
                else
                {
                    Other(Stuffs.CopperPlates, 11, 8.4f, 11, 14.8f, 10.8f, 14.8f);
                    Other(GoldTile, 10.8f, 9.4f, 12.3f, 11, 10.2f, 13.5f);
                }
            }

            void Bed(bool head)
            {
                int sheet = Cushion;
                if (head)
                {
                    Big(14.4f, 0, 0.4f, 16, 14, 15.6f);
                    Bar(14, 14, 0, 16, 15.4f, 16);
                    Bar(0, 3, 0.8f, 14.4f, 5.4f, 15.2f);
                    Other(WhiteTile, 0, 5.4f, 1.2f, 14.4f, 8, 14.8f);
                    Other(WhiteTile, 8.6f, 8, 2.4f, 13.6f, 9.8f, 13.6f);
                    Other(sheet, 0, 8, 0.8f, 6, 8.6f, 15.2f);
                    Other(sheet, 0, 4.4f, 0.6f, 6, 8, 1.2f);
                    Other(sheet, 0, 4.4f, 14.8f, 6, 8, 15.4f);
                    Other(WhiteTile, 6, 8, 0.8f, 7.6f, 8.7f, 15.2f);
                    return;
                }
                Big(0, 0, 0.4f, 1.6f, 9.6f, 15.6f);
                Bar(0, 9.6f, 0, 2, 10.8f, 16);
                Bar(1.6f, 3, 0.8f, 16, 5.4f, 15.2f);
                Other(WhiteTile, 1.6f, 5.4f, 1.2f, 16, 8, 14.8f);
                Other(sheet, 1.6f, 8, 0.8f, 16, 8.6f, 15.2f);
                Other(sheet, 1.6f, 4.4f, 0.6f, 16, 8, 1.2f);
                Other(sheet, 1.6f, 4.4f, 14.8f, 16, 8, 15.4f);
            }

            void Carpet()
            {
                Big(0, 0, 0, 16, 1, 16);
                if (kind != StuffKind.Cloth) return;
                // A border runs around the whole carpet.
                int border = stuff == Stuff.White ? RedTile : stuff == Stuff.Blue ? WhiteTile : GoldTile;
                float x0 = On(1) ? 0 : 1.2f, x1 = On(0) ? 16 : 14.8f, z0 = On(3) ? 0 : 1.2f, z1 = On(2) ? 16 : 14.8f;
                if (!On(0)) Other(border, 13.2f, 1, z0, 14.8f, 1.2f, z1);
                if (!On(1)) Other(border, 1.2f, 1, z0, 2.8f, 1.2f, z1);
                if (!On(2)) Other(border, On(1) ? 0 : 2.8f, 1, 13.2f, On(0) ? 16 : 13.2f, 1.2f, 14.8f);
                if (!On(3)) Other(border, On(1) ? 0 : 2.8f, 1, 1.2f, On(0) ? 16 : 13.2f, 1.2f, 2.8f);

                bool On(int side) => world.Get(c + Cell.Sideways[side]) == Block.Carpet && world.Look(c + Cell.Sideways[side]) == look;
            }

            void Lantern()
            {
                float up = pose == 1 ? 2.5f : pose >= 4 ? 1.5f : 0;
                Bar(4.8f, up, 4.8f, 11.2f, up + 1.4f, 11.2f);
                Other(GlowTile, 6, up + 1.4f, 6, 10, up + 7.6f, 10);
                foreach (float x in new[] { 5f, 9.8f })
                foreach (float z in new[] { 5f, 9.8f }) Bar(x, up + 1.4f, z, x + 1.2f, up + 7.6f, z + 1.2f);
                Bar(4.4f, up + 7.6f, 4.4f, 11.6f, up + 8.8f, 11.6f);
                Bar(5.8f, up + 8.8f, 5.8f, 10.2f, up + 10, 10.2f);
                if (pose == 0)
                {
                    Bar(7, 10, 7.5f, 7.6f, 11.6f, 8.5f);
                    Bar(8.4f, 10, 7.5f, 9, 11.6f, 8.5f);
                    Bar(7, 11.6f, 7.5f, 9, 12.2f, 8.5f);
                }
                else if (pose == 1) Bar(7.4f, 12.5f, 7.4f, 8.6f, 16, 8.6f);
                else
                {
                    int first = all.Count;
                    Bar(7.3f, 11.5f, 7.4f, 8.7f, 13, 8.6f);
                    Bar(7.3f, 13, 7.3f, 16, 14.4f, 8.7f);
                    Bar(14.8f, 9, 6.6f, 16, 15.6f, 9.4f);
                    Bar(12, 11.6f, 7.5f, 14.8f, 13, 8.5f);
                    Turn(all, first, pose & 3);
                }
            }

            void Chain()
            {
                for (int k = 0; k < 4; k++)
                {
                    float y = k * 4;
                    if (k % 2 == 0)
                    {
                        Bar(6.6f, y - 0.4f + (k == 0 ? 0.4f : 0), 7.6f, 7.4f, y + 4.4f, 8.4f);
                        Bar(8.6f, y - 0.4f + (k == 0 ? 0.4f : 0), 7.6f, 9.4f, y + 4.4f, 8.4f);
                        Bar(7.4f, y + 3.6f, 7.6f, 8.6f, y + 4.4f, 8.4f);
                    }
                    else
                    {
                        Bar(7.6f, y - 0.4f, 6.6f, 8.4f, Math.Min(16, y + 4.4f), 7.4f);
                        Bar(7.6f, y - 0.4f, 8.6f, 8.4f, Math.Min(16, y + 4.4f), 9.4f);
                        Bar(7.6f, y - 0.4f, 7.4f, 8.4f, y + 0.4f, 8.6f);
                    }
                }
            }

            void Planter()
            {
                bool[] on = new bool[4];
                for (int side = 0; side < 4; side++) on[side] = Beside(side) == Block.Planter;
                float x0 = on[1] ? 0 : 1.6f, x1 = on[0] ? 16 : 14.4f, z0 = on[3] ? 0 : 1.6f, z1 = on[2] ? 16 : 14.4f;
                Other(EarthTile, x0, 0.4f, z0, x1, 6.4f, z1);
                float o = 0.6f;
                if (!on[0]) Big(14.4f, 0, on[3] ? 0 : o, 16 - o, 8, on[2] ? 16 : 16 - o);
                if (!on[1]) Big(o, 0, on[3] ? 0 : o, 1.6f, 8, on[2] ? 16 : 16 - o);
                if (!on[2]) Big(x0, 0, 14.4f, x1, 8, 16 - o);
                if (!on[3]) Big(x0, 0, o, x1, 8, 1.6f);
                int[] blooms = { RedTile, WhiteTile, BlueTile, GoldTile, (int)Block.Blossom };
                int main = blooms[luck % 5];
                for (int k = 0; k < 5; k++)
                {
                    int l = luck >> (k * 3) & 63;
                    float x = k == 4 ? 8 : (k & 1) * 6.4f + 4.4f + (l & 1), z = k == 4 ? 8 : (k >> 1) * 6.4f + 4.4f + (l >> 1 & 1), high = 9.5f + (l >> 2 & 3) * 1.3f;
                    Other(GreenTile, x - 0.4f, 6.4f, z - 0.4f, x + 0.4f, high, z + 0.4f);
                    Other(GreenTile, x - 1.8f, 6.4f, z - 1.4f, x + 1.6f, 7.8f, z + 1.6f);
                    Other(k == 4 ? blooms[(luck >> 5) % 5] : main, x - 1.2f, high, z - 1.2f, x + 1.2f, high + 1.4f, z + 1.2f);
                    Other(GoldTile, x - 0.5f, high + 1.4f, z - 0.5f, x + 0.5f, high + 1.8f, z + 0.5f);
                }
            }

            void Banner()
            {
                bool up = Same(c.Up), down = Same(c.Down);
                int sign = stuff == Stuff.White ? RedTile : stuff == Stuff.Blue ? WhiteTile : GoldTile;
                float top = up ? 16 : 14, low = down ? 0 : 4;
                if (!up)
                {
                    Other((int)Block.Planks, 13.8f, 14, 0.4f, 15.2f, 15.4f, 15.6f);
                    Other(GoldTile, 13.6f, 13.8f, 0, 15.4f, 15.6f, 0.9f);
                    Other(GoldTile, 13.6f, 13.8f, 15.1f, 15.4f, 15.6f, 16);
                }
                Other(info.Side, 14.2f, low, 2, 15, top, 14);
                Other(sign, 14, low, 2, 14.2f, top, 3);
                Other(sign, 14, low, 13, 14.2f, top, 14);
                if (!down)
                {
                    // It ends in two tails.
                    Other(info.Side, 14.2f, 2, 2, 15, 4, 6.4f);
                    Other(info.Side, 14.2f, 2, 9.6f, 15, 4, 14);
                    Other(info.Side, 14.2f, 0.4f, 2, 15, 2, 4.4f);
                    Other(info.Side, 14.2f, 0.4f, 11.6f, 15, 2, 14);
                }
                if (up && down) return;
                // The sign of the deep: a cut stone.
                float m = down ? 7 : 9;
                Other(sign, 14, m - 1.2f, 5.2f, 14.2f, m + 1.2f, 10.8f);
                Other(sign, 14, m + 1.2f, 6.4f, 14.2f, m + 2.6f, 9.6f);
                Other(sign, 14, m - 2.6f, 6.4f, 14.2f, m - 1.2f, 9.6f);
                Other(sign, 14, m - 3.8f, 7.4f, 14.2f, m - 2.6f, 8.6f);
                Other(sign, 14, m + 2.6f, 7.4f, 14.2f, m + 3.8f, 8.6f);
            }

            void Vase()
            {
                Big(5, 0, 5, 11, 1.4f, 11);
                Big(4, 1.4f, 4, 12, 3, 12);
                Big(3, 3, 3, 13, 8.6f, 13);
                Big(4, 8.6f, 4, 12, 10.4f, 12);
                Big(5.4f, 10.4f, 5.4f, 10.6f, 12.4f, 10.6f);
                Big(4.6f, 12.4f, 4.6f, 11.4f, 13.8f, 11.4f);
                int belt = kind == StuffKind.Metal ? BlueTile : GoldTile;
                Other(belt, 2.8f, 5.6f, 2.8f, 13.2f, 6.6f, 13.2f);
                Other((int)Block.Ash, 5.4f, 13.8f, 5.4f, 10.6f, 13.9f, 10.6f);
            }

            void Brazier()
            {
                foreach (float x in new[] { 3f, 11.4f })
                foreach (float z in new[] { 3f, 11.4f }) Bar(x, 0, z, x + 1.6f, 6, z + 1.6f);
                Bar(4.6f, 2.4f, 7.4f, 11.4f, 3.6f, 8.6f);
                Big(2.4f, 6, 2.4f, 13.6f, 7.6f, 13.6f);
                Big(1.6f, 7.6f, 1.6f, 14.4f, 10.4f, 3);
                Big(1.6f, 7.6f, 13, 14.4f, 10.4f, 14.4f);
                Big(1.6f, 7.6f, 3, 3, 10.4f, 13);
                Big(13, 7.6f, 3, 14.4f, 10.4f, 13);
                Other(FireTile, 3, 7.6f, 3, 13, 9.6f, 13);
                Other(FireTile, 4, 9.6f, 5, 7, 11, 8.4f);
                Other(FireTile, 8.4f, 9.6f, 6.6f, 11.6f, 11.6f, 10);
                Other(FireTile, 5.4f, 9.6f, 9.4f, 8.2f, 10.6f, 12);
            }

            void Barrel()
            {
                Bar(3.4f, 0, 3.4f, 12.6f, 16, 12.6f);
                foreach (var (y0, y1, wide) in new[] { (0.6f, 2.6f, 2.8f), (2.6f, 13.4f, 2.2f), (13.4f, 15.4f, 2.8f) })
                {
                    Bar(wide, y0, 3.4f, 3.4f, y1, 12.6f);
                    Bar(12.6f, y0, 3.4f, 16 - wide, y1, 12.6f);
                    Bar(3.4f, y0, wide, 12.6f, y1, 3.4f);
                    Bar(3.4f, y0, 12.6f, 12.6f, y1, 16 - wide);
                }
                foreach (float y in new[] { 3f, 11.6f })
                {
                    Other(IronTile, 1.9f, y, 3, 2.2f, y + 1.4f, 13);
                    Other(IronTile, 13.8f, y, 3, 14.1f, y + 1.4f, 13);
                    Other(IronTile, 3, y, 1.9f, 13, y + 1.4f, 2.2f);
                    Other(IronTile, 3, y, 13.8f, 13, y + 1.4f, 14.1f);
                }
            }

            public void Leaf()
            {
                if (block == Block.Hatch)
                {
                    Big(0, 0, 0, 16, 2.4f, 16);
                    Bar(1, 2.4f, 2, 15, 3, 4.4f);
                    Bar(1, 2.4f, 11.6f, 15, 3, 14);
                    Other(kind == StuffKind.Metal ? GoldTile : IronTile, 6.4f, 3, 7.2f, 9.6f, 3.8f, 8.8f);
                    return;
                }
                // A door: 16 wide, 32 high, hinges at x = 0, its middle at z = 0.
                bool clear = kind == StuffKind.Crystal;
                Bar(0, 0, -1.4f, 2.6f, 32, 1.4f);
                Bar(13.4f, 0, -1.4f, 16, 32, 1.4f);
                Bar(2.6f, 0, -1.4f, 13.4f, 3, 1.4f);
                Bar(2.6f, 14, -1.4f, 13.4f, 16.6f, 1.4f);
                Bar(2.6f, 29, -1.4f, 13.4f, 32, 1.4f);
                if (clear)
                {
                    Pane(2.6f, 3, -0.4f, 13.4f, 14, 0.4f);
                    Pane(2.6f, 16.6f, -0.4f, 13.4f, 29, 0.4f);
                    Bar(7.4f, 3, -0.9f, 8.6f, 14, 0.9f);
                    Bar(7.4f, 16.6f, -0.9f, 8.6f, 29, 0.9f);
                }
                else if (kind == StuffKind.Metal || kind == StuffKind.Stone)
                {
                    Big(2.6f, 3, -0.8f, 13.4f, 14, 0.8f);
                    Big(2.6f, 16.6f, -0.8f, 13.4f, 23, 0.8f);
                    for (int k = 0; k < 4; k++) Bar(3.4f + k * 2.6f, 23, -0.6f, 4.6f + k * 2.6f, 29, 0.6f);
                    foreach (float y in new[] { 1f, 14.8f, 30f })
                    foreach (float x in new[] { 4f, 8f, 12f })
                    {
                        Other(GoldTile, x - 0.6f, y, 1.4f, x + 0.6f, y + 1.2f, 1.8f);
                        Other(GoldTile, x - 0.6f, y, -1.8f, x + 0.6f, y + 1.2f, -1.4f);
                    }
                }
                else
                {
                    Bar(2.6f, 3, -0.7f, 7.8f, 14, 0.7f);
                    Bar(8.2f, 3, -0.7f, 13.4f, 14, 0.7f);
                    Bar(2.6f, 16.6f, -0.7f, 13.4f, 20, 0.7f);
                    Pane(2.6f, 20, -0.3f, 13.4f, 29, 0.3f);
                    Bar(7.4f, 20, -0.7f, 8.6f, 29, 0.7f);
                    Bar(2.6f, 24, -0.7f, 13.4f, 25, 0.7f);
                }
                foreach (float z in new[] { -2.4f, 1.4f })
                {
                    Other(kind == StuffKind.Metal && stuff != Stuff.Iron ? IronTile : GoldTile, 12.6f, 14.4f, z, 14.2f, 17, z + 1);
                }
                foreach (float y in new[] { 4f, 26f })
                {
                    Other(IronTile, -0.4f, y, -1.8f, 5, y + 1.6f, -1.4f);
                    Other(IronTile, -0.4f, y, 1.4f, 5, y + 1.6f, 1.8f);
                }
            }
        }
    }
}
