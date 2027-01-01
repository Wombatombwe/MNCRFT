using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>The player's box in the world: walking, jumping, falling and landing.</summary>
    public sealed class Body
    {
        public const float EyeHeight = 1.55f;
        const float Gravity = 24f;
        const float JumpSpeed = 7.8f;
        const float MaxFall = 45f;
        const float SafeFall = 4f;
        const float DamagePerBlock = 9f;
        const float Skin = 0.001f;

        readonly World world;
        public readonly float HalfWidth, Height;

        /// <summary>Centre of the feet.</summary>
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Z { get; private set; }
        public float FallSpeed { get; private set; }
        public bool Grounded { get; private set; }
        /// <summary>Damage from a landing in the last step, otherwise zero.</summary>
        public float LandingDamage { get; private set; }
        float highest;
        /// <summary>Something was in the way in the last step.</summary>
        internal bool Bumped { get; private set; }
        /// <summary>Whether it can go up and down ladders. Those who attack cannot.</summary>
        internal bool Climbs = true;
        /// <summary>Holds on to a ladder.</summary>
        public bool Climbing { get; private set; }
        /// <summary>Half a block is stepped onto without a jump.</summary>
        const float StepUp = 0.55f, ClimbSpeed = 3.2f, SlideSpeed = 1.7f;
        /// <summary>How deep the feet are under water.</summary>
        public float Depth => world.WaterOver(X, Y + 0.01f, Z);
        /// <summary>Deep enough to swim.</summary>
        public bool Swimming => Depth > SwimFrom;
        /// <summary>The eyes, or what a creature has near the top of it, are under water.</summary>
        public bool Submerged => world.WaterOver(X, Y + Math.Min(EyeHeight, Height * 0.9f), Z) > 0f;
        const float SwimFrom = 0.95f, SwimUp = 3.4f, Sink = 1.5f, WaterHolds = 7f, ClimbOut = 7.2f;

        public Body(World world, Cell feet, float halfWidth = 0.3f, float height = 1.75f)
        {
            this.world = world;
            HalfWidth = halfWidth;
            Height = height;
            X = feet.X + 0.5f;
            Y = feet.Y;
            Z = feet.Z + 0.5f;
            highest = Y;
        }

        internal void Write(BinaryWriter to)
        {
            to.Write(X);
            to.Write(Y);
            to.Write(Z);
            to.Write(FallSpeed);
            to.Write(highest);
        }

        internal static Body Read(BinaryReader from, World world, float halfWidth = 0.3f, float height = 1.75f) =>
            new Body(world, new Cell(0, 0, 0), halfWidth, height)
        {
            X = from.ReadSingle(),
            Y = from.ReadSingle(),
            Z = from.ReadSingle(),
            FallSpeed = from.ReadSingle(),
            highest = from.ReadSingle()
        };

        public Cell Feet => new Cell(Floor(X), Floor(Y + 0.01f), Floor(Z));

        public void MoveTo(Cell feet)
        {
            X = feet.X + 0.5f;
            Y = highest = feet.Y;
            Z = feet.Z + 0.5f;
            FallSpeed = 0f;
        }

        /// <summary>Moves by a horizontal velocity in blocks per second.</summary>
        public void Step(float velocityX, float velocityZ, bool jump, float seconds)
        {
            LandingDamage = 0f;
            Unbury();
            Climbing = false;
            float depth = Depth;
            if (depth > 0.15f)
            {
                float slow = 1f - 0.42f * Math.Min(1f, depth / 1.2f);
                velocityX *= slow;
                velocityZ *= slow;
            }
            if (depth > SwimFrom)
            {
                // Water carries: up while the key is held, slowly down otherwise, and no fall hurts.
                FallSpeed += ((jump ? -SwimUp : Sink) - FallSpeed) * (1f - (float)Math.Exp(-WaterHolds * seconds));
                highest = Y;
                // At the edge of the water one pulls oneself out.
                bool shore = Hits(X + Math.Sign(velocityX) * 0.2f, Y, Z) || Hits(X, Y, Z + Math.Sign(velocityZ) * 0.2f);
                if (jump && shore && !Submerged) FallSpeed = -ClimbOut;
            }
            else if (Climbing = Climbs && OnLadder)
            {
                // Whoever pushes against the wall or jumps goes up, whoever lets go slides down slowly.
                FallSpeed = jump || (Bumped && (velocityX != 0f || velocityZ != 0f)) ? -ClimbSpeed : SlideSpeed;
                highest = Y;
            }
            else
            {
                if (jump && Grounded) FallSpeed = -JumpSpeed;
                FallSpeed = Math.Min(MaxFall, FallSpeed + Gravity * seconds);
            }

            float dx = velocityX * seconds, dy = -FallSpeed * seconds, dz = velocityZ * seconds;
            // Small steps, so a slow frame cannot carry the box through a block.
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dy), Math.Max(Math.Abs(dx), Math.Abs(dz))) / 0.4f));
            bool steady = Grounded || Climbing, stood = Grounded && !jump;
            Grounded = Bumped = false;
            for (int i = 0; i < steps; i++)
            {
                Go(dx / steps, 0f, steady);
                Go(0f, dz / steps, steady);
                float to = Y + dy / steps;
                if (!Hits(X, to, Z))
                {
                    Y = to;
                    highest = Math.Max(highest, Y);
                    continue;
                }
                if (dy < 0f) Land(to);
                else Y = Under(to) - Height - Skin;
                FallSpeed = 0f;
                dy = 0f;
            }
            // Down a stair one walks, one does not fall.
            if (!stood || Grounded || Climbing || depth > SwimFrom || !Hits(X, Y - StepUp, Z)) return;
            float floor = Over(Y - StepUp);
            if (floor > Y || Hits(X, floor, Z)) return;
            Y = highest = floor;
            Grounded = true;
            FallSpeed = 0f;
        }

        // One part of a step along the ground; low things are stepped onto.
        void Go(float dx, float dz, bool steady)
        {
            if (dx == 0f && dz == 0f) return;
            if (Hits(X + dx, Y, Z + dz))
            {
                float up = steady ? Top(X + dx, Y, Z + dz, Y + StepUp, true) : float.NaN;
                if (float.IsNaN(up) || up <= Y || Hits(X, up, Z) || Hits(X + dx, up, Z + dz))
                {
                    Bumped = true;
                    return;
                }
                Y = up;
                highest = Math.Max(highest, Y);
            }
            X += dx;
            Z += dz;
        }

        bool OnLadder => world.Get(Feet) == Block.Ladder || world.Get(new Cell(Floor(X), Floor(Y + 0.4f), Floor(Z))) == Block.Ladder;

        /// <summary>The top of whatever is met on the way down to a height.</summary>
        float Over(float to)
        {
            float top = Top(X, to, Z, Y + 0.02f, false);
            return float.IsNaN(top) ? (float)Math.Floor(to) + 1f : top;
        }

        /// <summary>The bottom of whatever is met on the way up.</summary>
        float Under(float to)
        {
            Hits(X, to, Z, true);
            float low = float.MaxValue;
            foreach (Box b in met)
                if (b.Y0 >= Y + Height - 0.02f) low = Math.Min(low, b.Y0);
            return low == float.MaxValue ? (float)Math.Floor(to + Height) : low;
        }

        /// <summary>Pulled or pushed along the ground by a velocity in blocks per second, up to what is in the way.</summary>
        internal void Drag(float velocityX, float velocityZ, float seconds)
        {
            float dx = velocityX * seconds, dz = velocityZ * seconds;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dz)) / 0.3f));
            for (int i = 0; i < steps; i++)
            {
                if (!Hits(X + dx / steps, Y, Z)) X += dx / steps;
                if (!Hits(X, Y, Z + dz / steps)) Z += dz / steps;
            }
        }

        /// <summary>Carried by something else.</summary>
        internal void Sit(float x, float y, float z)
        {
            X = x;
            Y = highest = y;
            Z = z;
            FallSpeed = LandingDamage = 0f;
            Grounded = true;
        }

        /// <summary>Flies by a velocity in blocks per second, without weight. Slides along what is in the way.</summary>
        internal void Float(float velocityX, float velocityY, float velocityZ, float seconds)
        {
            Unbury();
            Grounded = false;
            FallSpeed = 0f;
            float dx = velocityX * seconds, dy = velocityY * seconds, dz = velocityZ * seconds;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dy), Math.Max(Math.Abs(dx), Math.Abs(dz))) / 0.4f));
            for (int i = 0; i < steps; i++)
            {
                if (!Hits(X + dx / steps, Y, Z)) X += dx / steps;
                if (!Hits(X, Y, Z + dz / steps)) Z += dz / steps;
                if (!Hits(X, Y + dy / steps, Z)) Y += dy / steps;
            }
            highest = Y;
        }

        void Land(float to)
        {
            Y = Over(to);
            Grounded = true;
            float fell = highest - Y;
            if (fell > SafeFall) LandingDamage += (fell - SafeFall) * DamagePerBlock;
            highest = Y;
        }

        // A cave-in can drop a block onto the player: climb on top of it when there is room.
        void Unbury()
        {
            if (!Hits(X, Y, Z)) return;
            for (int up = 1; up <= 3; up++)
            {
                float y = (float)Math.Floor(Y) + up;
                if (Hits(X, y, Z)) continue;
                Y = y;
                highest = y;
                FallSpeed = 0f;
                return;
            }
        }

        internal bool Stuck => Hits(X, Y, Z);

        readonly List<Box> met = new List<Box>(), walls = new List<Box>();

        /// <summary>The highest top up to a limit of all that the box touches at a place, or NaN; also when it must not and does touch something higher.</summary>
        float Top(float x, float y, float z, float limit, bool only)
        {
            Hits(x, y, z, true);
            float top = float.NaN;
            foreach (Box b in met)
                if (b.Y1 > limit)
                {
                    if (only) return float.NaN;
                }
                else if (!(b.Y1 <= top)) top = b.Y1;
            return top;
        }

        /// <summary>Whether something is in the way at a place. With all of it asked for it is written down.</summary>
        bool Hits(float x, float y, float z, bool all = false)
        {
            met.Clear();
            int x0 = Floor(x - HalfWidth), x1 = Floor(x + HalfWidth);
            int y0 = Floor(y), y1 = Floor(y + Height);
            int z0 = Floor(z - HalfWidth), z1 = Floor(z + HalfWidth);
            for (int cy = y0; cy <= y1; cy++)
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                var c = new Cell(cx, cy, cz);
                Block block = world.Get(c);
                if (Boxed(block))
                {
                    if (!Blocks.IsSolid(block)) continue;
                    walls.Clear();
                    Shapes.Walls(world, c, block, walls);
                    foreach (Box b in walls)
                        if (x + HalfWidth > b.X0 && x - HalfWidth < b.X1 && z + HalfWidth > b.Z0 && z - HalfWidth < b.Z1 && y + Height > b.Y0 && y < b.Y1)
                        {
                            if (!all) return true;
                            met.Add(b);
                        }
                }
                else if (!Blocks.IsSolid(block) && (cy < world.SizeY || world.Contains(new Cell(cx, 0, cz)))) continue;
                else if (!all) return true;
                else met.Add(new Box(cx, cy, cz, cx + 1, cy + 1, cz + 1));
            }
            return met.Count > 0;
        }

        /// <summary>Does not fill its cell, so that its boxes have to be asked for.</summary>
        internal static bool Boxed(Block block) => Blocks.IsShape(block) || Blocks.IsTree(block) || block == Block.Glazing;

        static int Floor(float v) => (int)Math.Floor(v);
    }

    /// <summary>What a look has met: the cell, the point and the side that was hit, as in Cell.Neighbours, and the cell before it.</summary>
    public struct Aim
    {
        public Cell Hit, Before;
        public float X, Y, Z;
        public int Side;
    }

    public static class Sight
    {
        [ThreadStatic] static List<Box> parts;

        /// <summary>Finds the first block along a ray, or the first solid one, and the empty cell in front of it.</summary>
        public static bool Find(World world, float x, float y, float z, float dx, float dy, float dz,
            float reach, out Cell hit, out Cell before, bool solid = false)
        {
            bool found = Find(world, x, y, z, dx, dy, dz, reach, out Aim aim, solid);
            hit = aim.Hit;
            before = aim.Before;
            return found;
        }

        /// <summary>The same with the very point. A shape is only hit where there is something of it.</summary>
        public static bool Find(World world, float x, float y, float z, float dx, float dy, float dz, float reach, out Aim aim, bool solid = false)
        {
            aim = new Aim { X = x, Y = y, Z = z, Side = 2 };
            aim.Hit = aim.Before = new Cell((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            float length = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 1e-6f) return false;
            dx /= length;
            dy /= length;
            dz /= length;
            int sx = Math.Sign(dx), sy = Math.Sign(dy), sz = Math.Sign(dz);
            float tx = First(x, dx), ty = First(y, dy), tz = First(z, dz), t = 0f;
            Cell hit = aim.Hit;
            while (t <= reach)
            {
                Block block = world.Get(hit);
                // What stands on half a block reaches down into its cell.
                Block above = block == Block.Slab ? world.Get(hit.Up) : Block.Air;
                if (Blocks.IsShape(above) && above != Block.Slab && (!solid || world.IsSolid(hit.Up) && world.IsSolid(hit)) && Closest(hit, block, out float here, out int hereAt) | Closest(hit.Up, above, out float there, out int thereAt) && Math.Min(here, there) <= reach)
                {
                    aim.Hit = here <= there ? hit : hit.Up;
                    aim.Side = here <= there ? hereAt : thereAt;
                    aim.Before = aim.Hit + Cell.Neighbours[aim.Side];
                    float to = Math.Min(here, there);
                    (aim.X, aim.Y, aim.Z) = (x + dx * to, y + dy * to, z + dz * to);
                    return true;
                }
                if (Body.Boxed(block) && (!solid || world.IsSolid(hit)))
                {
                    Closest(hit, block, out float nearest, out int at);
                    if (nearest <= reach)
                    {
                        aim.Side = at;
                        aim.Hit = hit;
                        aim.Before = hit + Cell.Neighbours[aim.Side];
                        (aim.X, aim.Y, aim.Z) = (x + dx * nearest, y + dy * nearest, z + dz * nearest);
                        return true;
                    }
                }
                else if (world.Contains(hit) && (solid ? Blocks.IsSolid(block) && !Body.Boxed(block) : block != Block.Air))
                {
                    aim.Hit = hit;
                    (aim.X, aim.Y, aim.Z) = (x + dx * t, y + dy * t, z + dz * t);
                    return true;
                }
                aim.Before = hit;
                if (tx <= ty && tx <= tz)
                {
                    t = tx;
                    tx += Math.Abs(1f / dx);
                    hit = new Cell(hit.X + sx, hit.Y, hit.Z);
                    aim.Side = sx > 0 ? 1 : 0;
                }
                else if (ty <= tz)
                {
                    t = ty;
                    ty += Math.Abs(1f / dy);
                    hit = new Cell(hit.X, hit.Y + sy, hit.Z);
                    aim.Side = sy > 0 ? 3 : 2;
                }
                else
                {
                    t = tz;
                    tz += Math.Abs(1f / dz);
                    hit = new Cell(hit.X, hit.Y, hit.Z + sz);
                    aim.Side = sz > 0 ? 5 : 4;
                }
            }
            aim.Hit = hit;
            return false;

            bool Closest(Cell c, Block block, out float nearest, out int at)
            {
                parts ??= new List<Box>();
                parts.Clear();
                nearest = float.MaxValue;
                at = 2;
                if (Blocks.IsSolid(block)) Shapes.Walls(world, c, block, parts);
                else
                    foreach (Box b in Shapes.Draw(world, c, block))
                        parts.Add(new Box(c.X + b.X0 / 16f, c.Y + b.Y0 / 16f, c.Z + b.Z0 / 16f, c.X + b.X1 / 16f, c.Y + b.Y1 / 16f, c.Z + b.Z1 / 16f));
                foreach (Box b in parts)
                    if (Meets(b, x, y, z, dx, dy, dz, out float away, out int side) && away < nearest)
                    {
                        nearest = away;
                        at = side;
                    }
                return nearest < float.MaxValue;
            }
        }

        static bool Meets(Box b, float x, float y, float z, float dx, float dy, float dz, out float away, out int side)
        {
            float from = float.MinValue, to = float.MaxValue;
            side = 2;
            int at = side;
            bool met = Cut(b.X0, b.X1, x, dx, 1, 0) && Cut(b.Y0, b.Y1, y, dy, 3, 2) && Cut(b.Z0, b.Z1, z, dz, 5, 4);
            side = at;
            away = from;
            return met && from >= 0f;

            bool Cut(float low, float high, float start, float way, int below, int above)
            {
                if (Math.Abs(way) < 1e-9f) return start > low && start < high;
                float a = (low - start) / way, c = (high - start) / way;
                bool turned = a > c;
                if (turned) (a, c) = (c, a);
                if (a > from)
                {
                    from = a;
                    at = turned ? above : below;
                }
                to = Math.Min(to, c);
                return from <= to;
            }
        }

        static float First(float from, float direction)
        {
            if (Math.Abs(direction) < 1e-9f) return float.PositiveInfinity;
            float cell = (float)Math.Floor(from);
            return direction > 0f ? (cell + 1f - from) / direction : (cell - from) / direction;
        }
    }
}
