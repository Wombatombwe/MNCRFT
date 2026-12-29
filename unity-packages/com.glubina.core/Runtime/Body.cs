using System;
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
            else
            {
                if (jump && Grounded) FallSpeed = -JumpSpeed;
                FallSpeed = Math.Min(MaxFall, FallSpeed + Gravity * seconds);
            }

            float dx = velocityX * seconds, dy = -FallSpeed * seconds, dz = velocityZ * seconds;
            // Small steps, so a slow frame cannot carry the box through a block.
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dy), Math.Max(Math.Abs(dx), Math.Abs(dz))) / 0.4f));
            Grounded = false;
            for (int i = 0; i < steps; i++)
            {
                if (!Hits(X + dx / steps, Y, Z)) X += dx / steps;
                if (!Hits(X, Y, Z + dz / steps)) Z += dz / steps;
                float to = Y + dy / steps;
                if (!Hits(X, to, Z))
                {
                    Y = to;
                    highest = Math.Max(highest, Y);
                    continue;
                }
                if (dy < 0f) Land(to);
                else Y = (float)Math.Floor(to + Height) - Height - Skin;
                FallSpeed = 0f;
                dy = 0f;
            }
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
            Y = (float)Math.Floor(to) + 1f;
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

        internal bool Stuck => Hits(X, Y + 0.01f, Z);

        bool Hits(float x, float y, float z)
        {
            int x0 = Floor(x - HalfWidth), x1 = Floor(x + HalfWidth);
            int y0 = Floor(y), y1 = Floor(y + Height);
            int z0 = Floor(z - HalfWidth), z1 = Floor(z + HalfWidth);
            for (int cy = y0; cy <= y1; cy++)
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                var c = new Cell(cx, cy, cz);
                if (world.IsSolid(c) || (cy >= world.SizeY && !world.Contains(new Cell(cx, 0, cz)))) return true;
            }
            return false;
        }

        static int Floor(float v) => (int)Math.Floor(v);
    }

    public static class Sight
    {
        /// <summary>Finds the first block along a ray, or the first solid one, and the empty cell in front of it.</summary>
        public static bool Find(World world, float x, float y, float z, float dx, float dy, float dz,
            float reach, out Cell hit, out Cell before, bool solid = false)
        {
            hit = before = new Cell((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            float length = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 1e-6f) return false;
            dx /= length;
            dy /= length;
            dz /= length;
            int sx = Math.Sign(dx), sy = Math.Sign(dy), sz = Math.Sign(dz);
            float tx = First(x, dx), ty = First(y, dy), tz = First(z, dz), t = 0f;
            while (t <= reach)
            {
                if (world.Contains(hit) && (solid ? world.IsSolid(hit) : world.Get(hit) != Block.Air)) return true;
                before = hit;
                if (tx <= ty && tx <= tz)
                {
                    t = tx;
                    tx += Math.Abs(1f / dx);
                    hit = new Cell(hit.X + sx, hit.Y, hit.Z);
                }
                else if (ty <= tz)
                {
                    t = ty;
                    ty += Math.Abs(1f / dy);
                    hit = new Cell(hit.X, hit.Y + sy, hit.Z);
                }
                else
                {
                    t = tz;
                    tz += Math.Abs(1f / dz);
                    hit = new Cell(hit.X, hit.Y, hit.Z + sz);
                }
            }
            return false;
        }

        static float First(float from, float direction)
        {
            if (Math.Abs(direction) < 1e-9f) return float.PositiveInfinity;
            float cell = (float)Math.Floor(from);
            return direction > 0f ? (cell + 1f - from) / direction : (cell - from) / direction;
        }
    }
}
