using System;

namespace Glubina.Core
{
    public enum Layer { Surface, Roots, Stone, Crystal, Ember }

    /// <summary>Builds the same mine for the same seed on every machine.</summary>
    public static class Generator
    {
        public const int SkyRows = 12;

        public static Layer LayerAt(World world, int y)
        {
            int ground = world.SizeY - SkyRows;
            if (y >= ground) return Layer.Surface;
            float depth = 1f - y / (float)ground;
            if (depth < 0.18f) return Layer.Roots;
            if (depth < 0.48f) return Layer.Stone;
            return depth < 0.76f ? Layer.Crystal : Layer.Ember;
        }

        public static World Create(int seed, int width = 48, int height = 112)
        {
            if (width < 16 || height < SkyRows + 32)
                throw new ArgumentException("World is too small for all layers.");
            var world = new World(width, height, width);
            int ground = height - SkyRows;
            Cell heart = HeartCell(world);

            for (int y = 0; y < ground; y++)
            for (int z = 0; z < width; z++)
            for (int x = 0; x < width; x++)
                world.Set(new Cell(x, y, z), Pick(world, seed, x, y, z, ground));

            // The Heart sits in its own chamber, lit from within.
            for (int y = 0; y <= 3; y++)
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (Math.Abs(x) + Math.Abs(z) + Math.Max(0, y - 1) <= 3)
                    world.Set(heart + new Cell(x, y, z), Block.Air);
            world.Set(heart, Block.Heart);
            return world;
        }

        public static Cell HeartCell(World world) => new Cell(world.SizeX / 2, 2, world.SizeZ / 2);

        /// <summary>The air cell where the player's feet start.</summary>
        public static Cell SpawnCell(World world)
        {
            var c = new Cell(world.SizeX / 2, world.SizeY - 1, world.SizeZ / 2);
            while (c.Y > 0 && !world.IsSolid(c.Down)) c = c.Down;
            return c;
        }

        static Block Pick(World world, int seed, int x, int y, int z, int ground)
        {
            if (y == 0 || (y == 1 && Hash(seed, x, y, z) < 0.5f)) return Block.Bedrock;
            if (y == ground - 1) return Block.Grass;
            if (y >= ground - 4) return Block.Dirt;

            // Winding tunnels, where two noise fields are both near their middle.
            float a = Noise(seed + 11, x, y * 1.6f, z, 13f) - 0.5f;
            float b = Noise(seed + 23, x, y * 1.6f, z, 13f) - 0.5f;
            if (y > 3 && y < ground - 8 && a * a + b * b < 0.0035f) return Block.Air;

            float vein = Noise(seed + 37, x, y, z, 4f);
            float other = Noise(seed + 53, x, y, z, 4f);
            switch (LayerAt(world, y))
            {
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

        static float Hash(int seed, int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u + (uint)x * 668265263u + (uint)y * 2147483647u + (uint)z * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return ((h ^ (h >> 13)) & 0xFFFFFF) / 16777216f;
            }
        }

        static float Noise(int seed, float x, float y, float z, float scale)
        {
            x /= scale;
            y /= scale;
            z /= scale;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            float fx = Smooth(x - ix), fy = Smooth(y - iy), fz = Smooth(z - iz);
            float Row(int dy, int dz) =>
                Mix(Hash(seed, ix, iy + dy, iz + dz), Hash(seed, ix + 1, iy + dy, iz + dz), fx);
            return Mix(Mix(Row(0, 0), Row(1, 0), fy), Mix(Row(0, 1), Row(1, 1), fy), fz);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
        static float Mix(float a, float b, float t) => a + (b - a) * t;
    }
}
