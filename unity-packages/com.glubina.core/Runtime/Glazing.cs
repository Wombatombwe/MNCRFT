using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>The parts of a greenhouse. The number goes into saves: new ones come at the end.</summary>
    public enum Pane : byte { Wall, Sill, Door, DoorTop, Roof, Ridge, Flat, Vent }

    /// <summary>
    /// Glass in frames of brass and steel, for greenhouses. In the world each is a cell <see cref="Block.Glazing"/> whose second byte
    /// holds the part, the side it stands at and whether it is open. Walls stand at the far edge of their cell and roofs rise from it,
    /// so a roof closes flush with the wall below. What makes a greenhouse of them: <see cref="Greenhouses"/>.
    /// </summary>
    public static class Glazing
    {
        public const int Count = 8;

        // ---- The second byte: the part in four bits, the side in two, then one for open

        public static ushort Look(Pane part, int side, bool open = false) => (ushort)((int)part | (side & 3) << 4 | (open ? 64 : 0));
        public static Pane PartOf(ushort look) => (Pane)(look & 7);
        /// <summary>As in <see cref="Cell.Sideways"/>: where a wall stands, and where a roof is low.</summary>
        public static int SideOf(ushort look) => look >> 4 & 3;
        public static bool IsOpen(ushort look) => (look & 64) != 0;

        public static bool IsAt(World world, Cell c) => world.Get(c) == Block.Glazing;
        public static bool IsDoor(Pane part) => part == Pane.Door || part == Pane.DoorTop;
        public static bool IsWall(Pane part) => part <= Pane.DoorTop;
        /// <summary>A roof that rises from one side to the other.</summary>
        public static bool IsSlope(Pane part) => part == Pane.Roof || part == Pane.Vent;
        internal static bool IsOpenDoor(ushort look) => IsOpen(look) && IsDoor(PartOf(look));
        internal static bool IsOpenVent(ushort look) => IsOpen(look) && PartOf(look) == Pane.Vent;

        // ---- In the bag

        const int FirstItem = (int)Block.Bucket + 8;
        public static Block Item(Pane part) => (Block)(FirstItem + (int)(part == Pane.DoorTop ? Pane.Door : part));
        public static bool IsItem(Block item) => (int)item >= FirstItem && (int)item < FirstItem + Count;
        public static Pane PartOf(Block item) => (Pane)((int)item - FirstItem);

        // ---- How they stand

        /// <summary>A wall at whose end another stands across has to go round the corner: the second side it takes, or -1.</summary>
        public static int Corner(World world, Cell c)
        {
            ushort look = world.Look(c);
            Pane part = PartOf(look);
            if (part != Pane.Wall && part != Pane.Sill) return -1;
            int side = SideOf(look);
            Cell inner = c + Cell.Sideways[Shapes.Behind(side)];
            if (!IsAt(world, inner) || !IsWall(PartOf(world.Look(inner)))) return -1;
            int other = SideOf(world.Look(inner));
            return other >> 1 != side >> 1 ? other : -1;
        }

        /// <summary>Whether a roof ends at one of its two ends, so that a gable closes it there.</summary>
        public static bool Ends(World world, Cell c, int end)
        {
            ushort look = world.Look(c);
            Cell next = c + Cell.Sideways[end];
            if (!IsAt(world, next)) return !Blocks.IsOpaque(world.Get(next));
            ushort other = world.Look(next);
            Pane part = PartOf(look), beside = PartOf(other);
            return !(part == Pane.Ridge ? beside == Pane.Ridge && SideOf(other) >> 1 == SideOf(look) >> 1 : IsSlope(beside) && SideOf(other) == SideOf(look));
        }

        /// <summary>What nobody can pass, in sixteenths, as if the part stood at the side +x.</summary>
        internal static void Walls(ushort look, List<Box> all)
        {
            switch (PartOf(look))
            {
                case Pane.Roof:
                case Pane.Vent:
                    for (int i = 0; i < 4; i++) all.Add(new Box(12 - i * 4, i * 4, 0, 16 - i * 4, i * 4 + 4, 16));
                    break;
                case Pane.Ridge:
                    all.Add(new Box(0, 0, 0, 16, 4, 16));
                    all.Add(new Box(4, 4, 0, 12, 8, 16));
                    break;
                case Pane.Flat: all.Add(new Box(0, 0, 0, 16, 3, 16)); break;
                case Pane.Door:
                case Pane.DoorTop:
                    all.Add(IsOpen(look) ? new Box(0, 0, 14, 16, 16, 16) : new Box(14, 0, 0, 16, 16, 16));
                    break;
                default: all.Add(new Box(13, 0, 0, 16, 16, 16)); break;
            }
        }

        /// <summary>
        /// Where a part goes and at which side it stands. Aimed at the ground, a wall stands at the far edge. Aimed at another part, it
        /// goes on where the nearest edge of that one is: beside it, above it, or up and down the slope.
        /// </summary>
        /// <returns>The cell, the side, and whether it goes on from another part.</returns>
        public static (Cell at, int side, bool joined) Fit(World world, Aim aim, Pane part, float lookX, float lookZ)
        {
            int ahead = Math.Abs(lookX) > Math.Abs(lookZ) ? lookX > 0f ? 0 : 1 : lookZ > 0f ? 2 : 3;
            bool roof = !IsWall(part);
            if (!IsAt(world, aim.Hit))
            {
                Cell c = aim.Before;
                if (!roof) return (c, ahead, false);
                // Over a wall a roof is low where that stands. Elsewhere it rises away from the player.
                if (IsAt(world, c.Down) && IsWall(PartOf(world.Look(c.Down)))) return (c, SideOf(world.Look(c.Down)), false);
                return (c, Shapes.Behind(ahead), false);
            }
            Cell hit = aim.Hit;
            ushort look = world.Look(hit);
            Pane from = PartOf(look);
            int side = SideOf(look);
            Cell low = Cell.Sideways[side], high = Cell.Sideways[Shapes.Behind(side)];
            float x = aim.X - hit.X - 0.5f, y = aim.Y - hit.Y - 0.5f, z = aim.Z - hit.Z - 0.5f;
            // How far along the part, and how far up the slope.
            float along = side < 2 ? z : x, rise = high.X * x + high.Z * z;
            Cell beside = side < 2 ? new Cell(0, 0, along > 0f ? 1 : -1) : new Cell(along > 0f ? 1 : -1, 0, 0);
            along = Math.Abs(along);
            if (IsWall(from))
            {
                if (roof) return (from == Pane.Door ? hit.Up.Up : hit.Up, side, true);
                return (part != Pane.Door && !IsDoor(from) && y > along ? hit.Up : from == Pane.DoorTop && part == Pane.Door ? hit.Down + beside : hit + beside, side, true);
            }
            if (!roof) return (aim.Before, ahead, false);
            if (IsSlope(from))
            {
                if (part == Pane.Flat) return (hit + high + Cell.Neighbours[2], side, true);
                if (part == Pane.Ridge || rise > along) return (hit + high + Cell.Neighbours[2], side, true);
                return (-rise > along ? hit + low + Cell.Neighbours[3] : hit + beside, side, true);
            }
            if (from == Pane.Ridge && part == Pane.Ridge) return (hit + beside, side, true);
            if (from == Pane.Flat && part == Pane.Flat) return (hit + (Math.Abs(rise) > along ? rise > 0f ? high : low : beside), side, true);
            return (aim.Before, Shapes.Behind(ahead), false);
        }
    }

    /// <summary>
    /// Finds out which plants stand in a greenhouse: in a closed room that is not too large, with glass right above them and the sky
    /// over that. What was found is kept until something is built or broken.
    /// </summary>
    public sealed class Greenhouses
    {
        /// <summary>A room with more cells than this is no greenhouse.</summary>
        public const int Largest = 6000;
        const int Highest = 32, Daylight = 7;

        readonly World world;
        readonly LightMap light;
        readonly Dictionary<Cell, bool> known = new Dictionary<Cell, bool>();
        readonly HashSet<Cell> room = new HashSet<Cell>();
        readonly Queue<Cell> open = new Queue<Cell>();

        internal Greenhouses(World world, LightMap light)
        {
            (this.world, this.light) = (world, light);
            world.Changed += (c, old, now) =>
            {
                if (known.Count > 0 && (Closes(old) || Closes(now))) known.Clear();
            };
        }

        /// <summary>Whether a block may be a wall of a room. Doors count as shut: whoever goes in and out does not let the winter in.</summary>
        static bool Closes(Block block) => block == Block.Glazing || Blocks.IsDoor(block) || Blocks.IsHatch(block) || Blocks.IsSolid(block) && !Shapes.IsLoose(block);

        bool IsGlass(Cell c)
        {
            Block block = world.Get(c);
            return block == Block.Glazing || Blocks.IsShape(block) && Shapes.StuffOf(world.Look(c)) == Stuff.Glass;
        }

        /// <summary>Whether a plant stands in a greenhouse, or null while a part of the land around it is away.</summary>
        public bool? Holds(Cell plant)
        {
            Cell roof = plant.Up;
            while (roof.Y - plant.Y < Highest && !Closes(world.Get(roof))) roof = roof.Up;
            if (!IsGlass(roof) || light.Sky(plant) < Daylight) return false;
            if (known.TryGetValue(plant, out bool found)) return found;
            room.Clear();
            open.Clear();
            room.Add(plant);
            open.Enqueue(plant);
            bool closed = true;
            while (open.Count > 0 && closed)
            {
                Cell c = open.Dequeue();
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell next = c + step;
                    if (!world.Contains(next) && next.Y < world.SizeY) return null;
                    if (Closes(world.Get(next)) || !room.Add(next)) continue;
                    open.Enqueue(next);
                    if (room.Count > Largest || next.Y - plant.Y > Highest) closed = false;
                }
            }
            // Nothing is known of the rest of a room that was not seen to its end, but of these cells it is.
            foreach (Cell c in room) known[c] = closed;
            return closed;
        }
    }

    public sealed partial class Run
    {
        bool PutPane(Aim aim, Block item, Cell feet, float lookX, float lookZ)
        {
            Pane part = Glazing.PartOf(item);
            var (at, side, joined) = Glazing.Fit(World, aim, part, lookX, lookZ);
            return Put(at, item, Glazing.Look(part, side), feet, joined);
        }
    }

    public sealed partial class Siege
    {
        /// <summary>Opens or shuts a door or a vent of a greenhouse.</summary>
        bool TurnPane(Cell c, Body player)
        {
            ushort look = world.Look(c);
            Pane part = Glazing.PartOf(look);
            if (part == Pane.Vent)
            {
                world.Set(c, Block.Glazing, (ushort)(look ^ 64));
                Note(Glazing.IsOpen(look) ? SiegeEvent.HatchCloses : SiegeEvent.HatchOpens, c);
                return true;
            }
            if (!Glazing.IsDoor(part)) return false;
            Cell low = part == Pane.DoorTop ? c.Down : c;
            // Nobody is shut into the leaf.
            if (Glazing.IsOpen(look) && player != null && (player.Feet.Equals(low) || player.Feet.Equals(low.Up))) return true;
            world.Set(low, Block.Glazing, (ushort)(world.Look(low) ^ 64));
            if (Glazing.IsAt(world, low.Up) && Glazing.PartOf(world.Look(low.Up)) == Pane.DoorTop) world.Set(low.Up, Block.Glazing, (ushort)(world.Look(low.Up) ^ 64));
            Note(Glazing.IsOpen(look) ? SiegeEvent.DoorCloses : SiegeEvent.DoorOpens, low);
            return true;
        }
    }
}
