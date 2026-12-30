using System.Collections.Generic;
using System.Threading.Tasks;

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
        readonly Queue<Cell> spread = new Queue<Cell>();
        readonly Queue<(Cell cell, byte level)> fade = new Queue<(Cell, byte)>();

        /// <summary>Chunks whose look may have changed. The view clears it after rebuilding them.</summary>
        public readonly HashSet<Cell> DirtyChunks = new HashSet<Cell>();

        public LightMap(World world)
        {
            this.world = world;
            // Always all of it: another light map may have been at work in a world with edges.
            Parallel.ForEach(world.Columns, column =>
            {
                if (!column.Lit || !world.Endless) First(column, world);
            });
            foreach (Column column in world.Columns)
            {
                Join(column, world.ColumnAt(column.X + 1, column.Z));
                Join(column, world.ColumnAt(column.X, column.Z + 1));
            }
            Settle();
            DirtyChunks.Clear();
            world.Changed += OnChanged;
            world.Came += (x, z) =>
            {
                Column column = world.ColumnAt(x, z);
                if (!column.Lit) First(column, world);
                foreach (Cell side in Cell.Sideways) Join(column, world.ColumnAt(x + side.X, z + side.Z));
                Settle();
            };
        }

        public int Sky(Cell c) => world.Sky(c);
        public int Lamp(Cell c) => world.Lamp(c);

        public int Level(Cell c)
        {
            int s = Sky(c), l = Lamp(c);
            return s > l ? s : l;
        }

        static readonly bool[] Dense = World.Wanted(Blocks.IsOpaque), Shading = World.Wanted(Blocks.Shades);

        /// <summary>The light inside one column, as if there were walls around it. Several threads may do this at once.</summary>
        internal static void First(Column column, World world)
        {
            int height = world.SizeY, layer = Column.Size * Column.Size;
            int wide = world.Endless ? Column.Size : System.Math.Min(Column.Size, world.SizeX - column.X * Column.Size);
            int deep = world.Endless ? Column.Size : System.Math.Min(Column.Size, world.SizeZ - column.Z * Column.Size);
            var sky = new byte[column.Blocks.Length * Column.Whole];
            var lamp = new byte[sky.Length];
            // A shading cell takes light but gives none away.
            var solid = new bool[sky.Length];
            bool[] shading = null;
            var next = new Queue<int>();
            for (int cube = 0; cube < column.Blocks.Length; cube++)
            {
                byte[] all = column.Blocks[cube];
                if (all == null) continue;
                for (int i = 0; i < Column.Whole; i++)
                {
                    if (all[i] == 0) continue;
                    int at = cube * Column.Whole + i;
                    solid[at] = Dense[all[i]];
                    if (Shading[all[i]]) (shading ??= new bool[sky.Length])[at] = true;
                    byte light = Blocks.Info(Blocks.Plain[all[i]]).Light;
                    if (light == 0) continue;
                    lamp[at] = light;
                    next.Enqueue(at);
                }
            }
            Flow(lamp, false);

            // First open row above the ground at each place.
            var open = new int[layer];
            for (int i = 0; i < layer; i++)
            {
                if ((i & 15) >= wide || i >> 4 >= deep) continue;
                int y = height;
                while (y > 0 && !solid[i + (y - 1) * layer])
                {
                    sky[i + --y * layer] = Max;
                    if (shading != null && shading[i + y * layer]) break;
                }
                open[i] = y;
            }
            // Full sky only spreads sideways where a neighbour is covered at that height.
            for (int z = 0; z < deep; z++)
            for (int x = 0; x < wide; x++)
            {
                int own = open[x + z * 16], highest = own;
                if (x > 0) highest = System.Math.Max(highest, open[x - 1 + z * 16]);
                if (x < wide - 1) highest = System.Math.Max(highest, open[x + 1 + z * 16]);
                if (z > 0) highest = System.Math.Max(highest, open[x + (z - 1) * 16]);
                if (z < deep - 1) highest = System.Math.Max(highest, open[x + (z + 1) * 16]);
                for (int y = own; y < highest; y++) next.Enqueue(x + z * 16 + y * layer);
            }
            Flow(sky, true);

            for (int cube = 0; cube < column.Blocks.Length; cube++)
            {
                byte? flat = Flat(sky, cube);
                column.Open[cube] = flat ?? 0;
                column.Sky[cube] = flat.HasValue ? null : Part(sky, cube);
                column.Lamp[cube] = Flat(lamp, cube) == 0 ? null : Part(lamp, cube);
            }
            column.Lit = true;

            void Flow(byte[] map, bool isSky)
            {
                while (next.Count > 0)
                {
                    int i = next.Dequeue(), level = map[i];
                    if (level <= 1 || (shading != null && shading[i])) continue;
                    int x = i & 15, z = i >> 4 & 15, y = i >> 8;
                    if (x > 0) Reach(i - 1, level - 1);
                    if (x < wide - 1) Reach(i + 1, level - 1);
                    if (z > 0) Reach(i - 16, level - 1);
                    if (z < deep - 1) Reach(i + 16, level - 1);
                    if (y > 0) Reach(i - layer, isSky && level == Max ? Max : level - 1);
                    if (y < height - 1) Reach(i + layer, level - 1);
                }

                void Reach(int i, int level)
                {
                    if (solid[i] || map[i] >= level) return;
                    map[i] = (byte)level;
                    next.Enqueue(i);
                }
            }
        }

        static byte? Flat(byte[] map, int cube)
        {
            int from = cube * Column.Whole;
            byte value = map[from];
            for (int i = from + 1; i < from + Column.Whole; i++)
                if (map[i] != value) return null;
            return value;
        }

        static byte[] Part(byte[] map, int cube)
        {
            var part = new byte[Column.Whole];
            System.Buffer.BlockCopy(map, cube * Column.Whole, part, 0, Column.Whole);
            return part;
        }

        readonly List<Cell> skyward = new List<Cell>(), lampward = new List<Cell>();

        // Light that goes over from one column to the one beside it.
        void Join(Column a, Column b)
        {
            if (a == null || b == null) return;
            const int size = Column.Size;
            bool alongX = a.X != b.X;
            int ax = a.X < b.X ? size - 1 : 0, az = a.Z < b.Z ? size - 1 : 0;
            for (int cube = 0; cube < a.Blocks.Length; cube++)
            {
                bool sky = a.Sky[cube] != null || b.Sky[cube] != null || a.Open[cube] != b.Open[cube], lamp = a.Lamp[cube] != null || b.Lamp[cube] != null;
                if (!sky && !lamp) continue;
                for (int row = 0; row < size; row++)
                for (int along = 0; along < size; along++)
                {
                    int y = cube * size + row;
                    if (y >= world.SizeY) break;
                    int x0 = alongX ? ax : along, z0 = alongX ? along : az, x1 = alongX ? size - 1 - ax : along, z1 = alongX ? along : size - 1 - az;
                    if (sky) Pair(a.SkyAt(x0, y, z0), b.SkyAt(x1, y, z1), skyward);
                    if (lamp) Pair(a.LampAt(x0, y, z0), b.LampAt(x1, y, z1), lampward);

                    void Pair(int one, int other, List<Cell> to)
                    {
                        if (one > other + 1) to.Add(new Cell(a.X * size + x0, y, a.Z * size + z0));
                        else if (other > one + 1) to.Add(new Cell(b.X * size + x1, y, b.Z * size + z1));
                    }
                }
            }
        }

        void Settle()
        {
            foreach (Cell c in skyward) spread.Enqueue(c);
            skyward.Clear();
            Spread(true);
            foreach (Cell c in lampward) spread.Enqueue(c);
            lampward.Clear();
            Spread(false);
        }

        void OnChanged(Cell c, Block old, Block now)
        {
            Touch(c);
            Update(true, c, 0);
            Update(false, c, Blocks.Info(now).Light);
        }

        // Faces read light and corners from the cells around them, so edge cells touch more chunks.
        void Touch(Cell c)
        {
            int x0 = c.X - 1 >> 4, x1 = c.X + 1 >> 4;
            int y0 = c.Y - 1 >> 4, y1 = c.Y + 1 >> 4;
            int z0 = c.Z - 1 >> 4, z1 = c.Z + 1 >> 4;
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                DirtyChunks.Add(new Cell(x, y, z));
        }

        void Update(bool isSky, Cell c, byte source)
        {
            var was = (byte)Level(isSky, c);
            world.SetLight(c, isSky, 0);
            if (was > 0) fade.Enqueue((c, was));
            while (fade.Count > 0)
            {
                var (cell, level) = fade.Dequeue();
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell n = cell + step;
                    if (!world.Contains(n)) continue;
                    var nl = (byte)Level(isSky, n);
                    if (nl == 0) continue;
                    bool fell = isSky && step.Y == -1 && level == Max && nl == Max;
                    if (nl < level || fell)
                    {
                        world.SetLight(n, isSky, 0);
                        Touch(n);
                        fade.Enqueue((n, nl));
                        byte own = isSky ? (byte)0 : Blocks.Info(world.Get(n)).Light;
                        if (own > 0)
                        {
                            world.SetLight(n, false, own);
                            spread.Enqueue(n);
                        }
                    }
                    else
                    {
                        spread.Enqueue(n);
                    }
                }
            }

            if (source > 0)
            {
                world.SetLight(c, isSky, source);
                spread.Enqueue(c);
            }

            // An opened cell pulls light in from whatever still surrounds it.
            if (!Opaque(c))
            {
                if (isSky && c.Y == world.SizeY - 1)
                {
                    world.SetLight(c, true, Max);
                    spread.Enqueue(c);
                }
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell n = c + step;
                    if (world.Contains(n) && Level(isSky, n) > 0) spread.Enqueue(n);
                }
            }
            Spread(isSky);
        }

        void Spread(bool isSky)
        {
            while (spread.Count > 0)
            {
                Cell c = spread.Dequeue();
                int level = Level(isSky, c);
                if (level <= 1 || Blocks.Shades(world.Get(c))) continue;
                foreach (Cell step in Cell.Neighbours)
                {
                    Cell n = c + step;
                    if (!world.Contains(n) || Opaque(n)) continue;
                    int next = isSky && step.Y == -1 && level == Max ? Max : level - 1;
                    if (Level(isSky, n) >= next) continue;
                    world.SetLight(n, isSky, next);
                    Touch(n);
                    spread.Enqueue(n);
                }
            }
        }

        int Level(bool isSky, Cell c) => isSky ? world.Sky(c) : world.Lamp(c);
        bool Opaque(Cell c) => Blocks.IsOpaque(world.Get(c));
    }
}
