using System;
using System.Threading.Tasks;

namespace Glubina.Core
{
    public enum Layer { Surface, Roots, Stone, Crystal, Ember }

    /// <summary>Builds the same land for the same seed on every machine.</summary>
    public static partial class Generator
    {
        public const int SkyRows = 32;
        /// <summary>Free space around the Heart, and from its floor to the top of the dome.</summary>
        public const int HallRadius = 10, HallHeight = 8;
        const float CampRadius = 11f;

        /// <summary>Height of the camp: the first air row above flat ground.</summary>
        public static int Ground(World world) => world.Endless ? World.EndlessGround : world.SizeY - SkyRows;

        public static Layer LayerAt(World world, int y)
        {
            int ground = Ground(world);
            if (y >= ground - 4) return Layer.Surface;
            float depth = 1f - y / (float)ground;
            if (depth < 0.18f) return Layer.Roots;
            if (depth < 0.48f) return Layer.Stone;
            return depth < 0.76f ? Layer.Crystal : Layer.Ember;
        }

        public static World Create(int seed, int width = 256, int height = 160)
        {
            if (width < 32 || height < SkyRows + 48)
                throw new ArgumentException("World is too small for all layers.");
            var world = new World(width, height, width);
            int[] tops = Hills(world, seed);
            Fill(world, seed, tops);
            var random = new Random(seed);
            Trees(world, seed, random, tops);

            double angle = random.NextDouble() * Math.PI * 2;
            double away = width * (0.16 + 0.19 * random.NextDouble());
            world.Heart = new Cell(width / 2 + (int)(Math.Cos(angle) * away), 3, width / 2 + (int)(Math.Sin(angle) * away));
            OldMines(world, random);
            Hall(world);
            world.Hearth = new Cell(width / 2, Ground(world), width / 2);
            world.Set(world.Hearth, Block.Hearth);
            Sites(world, seed);
            Wet(world, seed);
            Grow(world, seed);
            return world;
        }

        /// <summary>The air cell next to the fire where the player's feet start. The fire may have been moved into a house or a mine.</summary>
        public static Cell SpawnCell(World world)
        {
            Cell wish = world.Hearth + new Cell(0, 0, -3), top = TopCell(world, wish.X, wish.Z);
            return Math.Abs(top.Y - wish.Y) <= 2 && world.Contains(wish) ? top : Beside(world, world.Hearth, wish, 4) ?? TopCell(world, world.Hearth.X, world.Hearth.Z);
        }

        /// <summary>First air cell above everything in a column.</summary>
        public static Cell TopCell(World world, int x, int z)
        {
            return new Cell(x, Math.Min(world.SizeY - 1, world.Top(x, z)), z);
        }

        static float FromCamp(World world, int x, int z)
        {
            float dx = x - world.SizeX / 2, dz = z - world.SizeZ / 2;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        static int[] Hills(World world, int seed)
        {
            int width = world.SizeX, ground = Ground(world);
            var broad = new Field(seed + 71, world, 30f, 30f);
            var fine = new Field(seed + 83, world, 11f, 11f);
            var tops = new int[width * width];
            for (int z = 0; z < width; z++)
            for (int x = 0; x < width; x++)
            {
                float rise = Smooth(Clamp((FromCamp(world, x, z) - CampRadius) / 18f));
                float hill = (broad.At(x, 0, z) - 0.36f) * 22f + (fine.At(x, 0, z) - 0.5f) * 4f;
                tops[x + z * width] = ground + (int)Math.Round(Math.Max(-4f, Math.Min(16f, hill)) * rise);
            }
            return tops;
        }

        static void Fill(World world, int seed, int[] tops)
        {
            int width = world.SizeX, ground = Ground(world);
            var bendA = new Field(seed + 11, world, 13f, 8f);
            var bendB = new Field(seed + 23, world, 13f, 8f);
            var vein = new Field(seed + 37, world, 4f, 4f);
            var other = new Field(seed + 53, world, 4f, 4f);
            var hall = new Field(seed + 97, world, 24f, 15f);
            var rocks = new Field(seed + 61, world, 19f, 19f);
            var all = new byte[world.CellCount];
            Parallel.For(0, world.SizeY, y =>
            {
                Layer layer = LayerAt(world, y);
                for (int z = 0; z < width; z++)
                for (int x = 0; x < width; x++)
                {
                    int top = tops[x + z * width];
                    if (y >= top) continue;
                    Block block;
                    if (y == 0 || (y == 1 && Hash(seed, x, y, z) < 0.5f))
                    {
                        block = Block.Bedrock;
                    }
                    else
                    {
                        // Tunnels wind where two fields are both near their middle; away from camp they reach daylight.
                        bool mayOpen = y > 4 && (y < ground - 10 || FromCamp(world, x, z) > 34f);
                        float a = bendA.At(x, y, z) - 0.5f, b = bendB.At(x, y, z) - 0.5f;
                        if (mayOpen && a * a + b * b < 0.0032f) continue;
                        if (y > 6 && y < ground - 24 && hall.At(x, y, z) > 0.78f) continue;

                        if (y == top - 1) block = rocks.At(x, 0, z) > 0.7f && FromCamp(world, x, z) > 16f ? Block.Stone : Block.Grass;
                        else if (y >= top - 4) block = Block.Dirt;
                        else block = Rock(layer, vein.At(x, y, z), other.At(x, y, z));
                    }
                    all[x + width * (z + width * y)] = (byte)block;
                }
            });
            world.Load(all, false);
        }

        internal static Block Rock(Layer layer, float vein, float other)
        {
            // Where both kinds of veins come near, there is something rarer.
            float both = Math.Min(vein, other);
            if (layer == Layer.Stone && both > 0.63f && vein < 0.79f && other < 0.79f) return Block.CopperOre;
            if (layer > Layer.Stone && both > 0.7f) return Block.GoldOre;
            switch (layer)
            {
                case Layer.Surface:
                case Layer.Roots:
                    if (vein > 0.76f) return Block.Timber;
                    if (other > 0.8f) return Block.Coal;
                    return vein < 0.2f ? Block.Gravel : Block.Dirt;
                case Layer.Stone:
                    if (vein > 0.79f) return Block.Coal;
                    if (other > 0.79f) return Block.Iron;
                    if (other < 0.17f) return Block.Timber;
                    return vein < 0.18f ? Block.Gravel : Block.Stone;
                case Layer.Crystal:
                    if (vein > 0.81f) return Block.Crystal;
                    if (other > 0.82f) return Block.Coal;
                    if (other < 0.15f) return Block.Timber;
                    return vein < 0.16f ? Block.Gravel : Block.Slate;
                default:
                    if (vein > 0.83f) return Block.Crystal;
                    if (other > 0.82f) return Block.Coal;
                    return vein < 0.2f ? Block.Rubble : Block.Basalt;
            }
        }

        static void Trees(World world, int seed, Random random, int[] tops)
        {
            int width = world.SizeX;
            var forest = new Field(seed + 41, world, 26f, 26f);
            for (int i = width * width / 90; i > 0; i--)
            {
                int x = random.Next(3, width - 3), z = random.Next(3, width - 3), tall = random.Next(4, 7);
                var root = new Cell(x, tops[x + z * width], z);
                if (FromCamp(world, x, z) < 17f || random.NextDouble() > forest.At(x, 0, z) * 1.6f - 0.45f) continue;
                if (world.Get(root.Down) != Block.Grass || root.Y + tall + 2 >= world.SizeY) continue;
                for (int y = tall - 2; y <= tall + 1; y++)
                {
                    int reach = y < tall ? 2 : 1;
                    for (int dz = -reach; dz <= reach; dz++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        Cell c = root + new Cell(dx, y, dz);
                        if (Math.Abs(dx) + Math.Abs(dz) < reach * 2 && world.Get(c) == Block.Air) world.Set(c, Block.Leaves);
                    }
                }
                for (int y = 0; y < tall; y++) world.Set(root + new Cell(0, y, 0), Block.Timber);
            }
        }

        // Straight galleries with props, a few torches still burning, and a chest at the far end.
        static void OldMines(World world, Random random)
        {
            int width = world.SizeX, ground = Ground(world);
            for (int i = width * width / 1500; i > 0; i--)
            {
                Cell along = Cell.Sideways[random.Next(4)], across = new Cell(along.Z, 0, along.X);
                int length = random.Next(14, 31);
                var start = new Cell(random.Next(5, width - 5), random.Next(12, ground - 16), random.Next(5, width - 5));
                Cell end = Along(start, along, length);
                if (end.X < 5 || end.Z < 5 || end.X >= width - 5 || end.Z >= width - 5) continue;
                for (int step = 0; step <= length; step++)
                for (int side = -1; side <= 1; side++)
                for (int y = 0; y < 3; y++)
                {
                    Cell c = Along(start, along, step) + new Cell(across.X * side, y, across.Z * side);
                    bool prop = side != 0 && step % 4 == 2;
                    world.Set(c, prop ? Block.Support : Block.Air);
                }
                for (int step = 4; step < length; step += 8)
                {
                    Cell c = Along(start, along, step) + across;
                    if (world.IsSolid(c.Down)) world.Set(c, Block.Torch);
                }
                if (world.IsSolid(end.Down)) world.Set(end, Block.Chest);
                // Rails to the chest, with gaps where the years have taken them.
                if ((start.X + start.Z) % 2 == 0)
                    for (int step = 1; step < length; step++)
                    {
                        Cell c = Along(start, along, step);
                        if (world.IsSolid(c.Down) && (step * 7 + start.X) % 9 != 0) world.Set(c, Block.Rail);
                    }
            }
        }

        static Cell Along(Cell from, Cell step, int count) => from + new Cell(step.X * count, 0, step.Z * count);

        /// <summary>The Keeper's hall around the Heart: a dome of runed stone that lights itself and never falls.</summary>
        internal static void Hall(World world)
        {
            for (int y = -1; y <= HallHeight; y++)
            for (int z = -HallRadius - 1; z <= HallRadius + 1; z++)
            for (int x = -HallRadius - 1; x <= HallRadius + 1; x++)
                if (HallAt(x, y, z) is Block block) world.Set(world.Heart + new Cell(x, y, z), block);
        }

        /// <summary>What stands at a place counted from the Heart, or null outside the hall.</summary>
        internal static Block? HallAt(int x, int y, int z)
        {
            const int outer = HallRadius + 1;
            if (x == 0 && y == 0 && z == 0) return Block.Heart;
            float flat = x * x + z * z, rise = Math.Max(0, y - 3) * HallRadius / (HallHeight - 2.5f);
            if (y >= 0 && y < HallHeight && flat + rise * rise < (HallRadius + 0.5f) * (HallRadius + 0.5f)) return Block.Air;
            float shell = Math.Max(0, y - 4) * HallRadius / (HallHeight - 2.5f);
            if (y >= -1 && y <= HallHeight && flat + shell * shell < (outer + 0.6f) * (outer + 0.6f)) return Block.Vault;
            return null;
        }

        internal static float Hash(int seed, int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u + (uint)x * 668265263u + (uint)y * 2147483647u + (uint)z * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return ((h ^ (h >> 13)) & 0xFFFFFF) / 16777216f;
            }
        }

        internal static float Clamp(float t) => Math.Max(0f, Math.Min(1f, t));
        internal static float Smooth(float t) => t * t * (3f - 2f * t);
        internal static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Smooth noise, 0..1, with its random lattice worked out in advance.</summary>
        sealed class Field
        {
            readonly float[] lattice;
            readonly int nx, ny;
            readonly float scale, scaleY;

            public Field(int seed, World world, float scale, float scaleY)
            {
                this.scale = scale;
                this.scaleY = scaleY;
                nx = (int)(world.SizeX / scale) + 2;
                ny = (int)(world.SizeY / scaleY) + 2;
                int nz = (int)(world.SizeZ / scale) + 2;
                lattice = new float[nx * ny * nz];
                for (int z = 0; z < nz; z++)
                for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                    lattice[x + nx * (y + ny * z)] = Hash(seed, x, y, z);
            }

            public float At(int px, int py, int pz)
            {
                float x = px / scale, y = py / scaleY, z = pz / scale;
                int ix = (int)x, iy = (int)y, iz = (int)z;
                float fx = Smooth(x - ix), fy = Smooth(y - iy), fz = Smooth(z - iz);
                int i = ix + nx * (iy + ny * iz), up = nx, far = nx * ny;
                float near = Mix(Mix(lattice[i], lattice[i + 1], fx), Mix(lattice[i + up], lattice[i + up + 1], fx), fy);
                i += far;
                float back = Mix(Mix(lattice[i], lattice[i + 1], fx), Mix(lattice[i + up], lattice[i + up + 1], fx), fy);
                return Mix(near, back, fz);
            }
        }
    }
}
