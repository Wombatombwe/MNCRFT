using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// Sky and block light, 0..15. Light loses one level per block, except sky light at full
    /// strength, which falls straight down without loss. Updates are incremental.
    /// </summary>
    public sealed class LightMap
    {
        public const int Max = 15;

        readonly World world;
        readonly byte[] sky;
        readonly byte[] lamp;
        readonly Queue<Cell> spread = new Queue<Cell>();
        readonly Queue<(Cell cell, byte level)> fade = new Queue<(Cell, byte)>();

        /// <summary>Chunks whose look may have changed. The view clears it after rebuilding them.</summary>
        public readonly HashSet<Cell> DirtyChunks = new HashSet<Cell>();

        public LightMap(World world)
        {
            this.world = world;
            sky = new byte[world.CellCount];
            lamp = new byte[world.CellCount];
            Rebuild();
            DirtyChunks.Clear();
            world.Changed += OnChanged;
        }

        public int Sky(Cell c) => world.Contains(c) ? sky[world.Index(c)] : (c.Y >= world.SizeY ? Max : 0);
        public int Lamp(Cell c) => world.Contains(c) ? lamp[world.Index(c)] : 0;

        public int Level(Cell c)
        {
            int s = Sky(c), l = Lamp(c);
            return s > l ? s : l;
        }

        void Rebuild()
        {
            int sizeX = world.SizeX, sizeZ = world.SizeZ, layer = sizeX * sizeZ;
            var solid = new bool[256];
            var glow = new byte[256];
            for (int i = 0; i < Blocks.Count; i++)
            {
                solid[i] = Blocks.IsOpaque((Block)i);
                glow[i] = Blocks.Info((Block)i).Light;
            }

            // First open row above the ground in each column.
            var open = new int[layer];
            for (int column = 0; column < layer; column++)
            {
                int y = world.SizeY;
                while (y > 0 && !solid[world.Raw[column + (y - 1) * layer]])
                {
                    y--;
                    sky[column + y * layer] = Max;
                }
                open[column] = y;
            }
            // Full sky only spreads sideways where a neighbour is covered at that height.
            for (int z = 0; z < sizeZ; z++)
            for (int x = 0; x < sizeX; x++)
            {
                int own = open[x + z * sizeX], highest = own;
                if (x > 0) highest = System.Math.Max(highest, open[x - 1 + z * sizeX]);
                if (x < sizeX - 1) highest = System.Math.Max(highest, open[x + 1 + z * sizeX]);
                if (z > 0) highest = System.Math.Max(highest, open[x + (z - 1) * sizeX]);
                if (z < sizeZ - 1) highest = System.Math.Max(highest, open[x + (z + 1) * sizeX]);
                for (int y = own; y < highest; y++) spread.Enqueue(new Cell(x, y, z));
            }
            Spread(sky, true);

            for (int i = 0; i < lamp.Length; i++)
            {
                byte light = glow[world.Raw[i]];
                if (light == 0) continue;
                lamp[i] = light;
                spread.Enqueue(world.CellAt(i));
            }
            Spread(lamp, false);
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            Touch(c);
            Update(sky, true, c, 0);
            Update(lamp, false, c, Blocks.Info(now).Light);
        }

        // Faces read light and corners from the cells around them, so edge cells touch more chunks.
        void Touch(Cell c)
        {
            const int size = World.ChunkSize;
            int x0 = (c.X - 1) / size, x1 = (c.X + 1) / size;
            int y0 = (c.Y - 1) / size, y1 = (c.Y + 1) / size;
            int z0 = (c.Z - 1) / size, z1 = (c.Z + 1) / size;
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                DirtyChunks.Add(new Cell(x, y, z));
        }

        void Update(byte[] map, bool isSky, Cell c, byte source)
        {
            int i = world.Index(c);
            byte was = map[i];
            map[i] = 0;
            if (was > 0) fade.Enqueue((c, was));
            while (fade.Count > 0)
            {
                var (cell, level) = fade.Dequeue();
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell n = cell + step;
                    if (!world.Contains(n)) continue;
                    int ni = world.Index(n);
                    byte nl = map[ni];
                    if (nl == 0) continue;
                    bool fell = isSky && step.Y == -1 && level == Max && nl == Max;
                    if (nl < level || fell)
                    {
                        map[ni] = 0;
                        Touch(n);
                        fade.Enqueue((n, nl));
                        byte own = isSky ? (byte)0 : Blocks.Info(world.Get(n)).Light;
                        if (own > 0)
                        {
                            map[ni] = own;
                            spread.Enqueue(n);
                        }
                    }
                    else
                    {
                        spread.Enqueue(n);
                    }
                }
            }

            if (source > map[i])
            {
                map[i] = source;
                spread.Enqueue(c);
            }

            // An opened cell pulls light in from whatever still surrounds it.
            if (!Opaque(c))
            {
                if (isSky && c.Y == world.SizeY - 1)
                {
                    map[i] = Max;
                    spread.Enqueue(c);
                }
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell n = c + step;
                    if (world.Contains(n) && map[world.Index(n)] > 0) spread.Enqueue(n);
                }
            }
            Spread(map, isSky);
        }

        void Spread(byte[] map, bool isSky)
        {
            while (spread.Count > 0)
            {
                Cell c = spread.Dequeue();
                int level = map[world.Index(c)];
                if (level <= 1) continue;
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell n = c + step;
                    if (!world.Contains(n) || Opaque(n)) continue;
                    int next = isSky && step.Y == -1 && level == Max ? Max : level - 1;
                    int ni = world.Index(n);
                    if (map[ni] >= next) continue;
                    map[ni] = (byte)next;
                    Touch(n);
                    spread.Enqueue(n);
                }
            }
        }

        bool Opaque(Cell c) => Blocks.IsOpaque(world.Get(c));
    }
}
