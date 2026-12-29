using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>The skin of the water in one chunk, as plain numbers.</summary>
    public sealed class WaterMesh
    {
        /// <summary>x, y, z per vertex, relative to the chunk corner.</summary>
        public readonly List<float> Positions = new List<float>();
        public readonly List<float> Normals = new List<float>();
        /// <summary>Sky light, lamp light, depth of the water below, nearness of a shore per vertex, each 0..1.</summary>
        public readonly List<float> Shade = new List<float>();
        public readonly List<int> Triangles = new List<int>();
        public int VertexCount => Positions.Count / 3;

        const int DeepAt = 5;
        static readonly int[] CornerX = { 0, 1, 1, 0 }, CornerZ = { 0, 0, 1, 1 };
        readonly float[] heights = new float[4], shades = new float[16];

        /// <summary>
        /// Heights at a corner come from the four cells around it, so neighbours always meet and a flow slopes down
        /// to where it ends.
        /// </summary>
        public void Build(World world, LightMap light, Cell chunk)
        {
            Positions.Clear();
            Normals.Clear();
            Shade.Clear();
            Triangles.Clear();
            const int size = World.ChunkSize;
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var c = new Cell(chunk.X * size + x, chunk.Y * size + y, chunk.Z * size + z);
                if (Level(world, c) == 0) continue;
                bool covered = Covered(world, c), measured = false;
                if (!covered)
                {
                    Measure(world, light, c);
                    measured = true;
                    float slopeX = (heights[0] + heights[3] - heights[1] - heights[2]) / 2f, slopeZ = (heights[0] + heights[1] - heights[3] - heights[2]) / 2f;
                    float length = (float)Math.Sqrt(slopeX * slopeX + slopeZ * slopeZ + 1f);
                    int first = VertexCount;
                    for (int k = 0; k < 4; k++) Add(x + CornerX[k], y + heights[k], z + CornerZ[k], slopeX / length, 1f / length, slopeZ / length, k);
                    // The fold goes along the smaller step.
                    if (Math.Abs(heights[0] - heights[2]) <= Math.Abs(heights[1] - heights[3])) Four(first, first + 3, first + 2, first + 1);
                    else Four(first + 1, first, first + 3, first + 2);
                }
                for (int side = 0; side < 6; side++)
                {
                    if (side == 2) continue;
                    Cell step = Cell.Neighbours[side], n = c + step;
                    if (!world.Contains(n) || Blocks.IsOpaque(world.Get(n)) || Level(world, n) > 0) continue;
                    if (!measured) Measure(world, light, c);
                    measured = true;
                    int first = VertexCount;
                    if (side == 3)
                    {
                        for (int k = 0; k < 4; k++) Add(x + CornerX[k], y, z + CornerZ[k], 0f, -1f, 0f, k);
                        Four(first, first + 1, first + 2, first + 3);
                        continue;
                    }
                    // The two corners of the cell on this side.
                    int a = step.X > 0 ? 1 : step.X < 0 ? 3 : step.Z > 0 ? 2 : 0, b = (a + 1) & 3;
                    Add(x + CornerX[a], y, z + CornerZ[a], step.X, 0f, step.Z, a);
                    Add(x + CornerX[b], y, z + CornerZ[b], step.X, 0f, step.Z, b);
                    Add(x + CornerX[b], y + heights[b], z + CornerZ[b], step.X, 0f, step.Z, b);
                    Add(x + CornerX[a], y + heights[a], z + CornerZ[a], step.X, 0f, step.Z, a);
                    Four(first, first + 3, first + 2, first + 1);
                }
            }
        }

        /// <summary>Water also closes over a pump or a keg that stands in it.</summary>
        static int Level(World world, Cell c)
        {
            int level = world.Water(c);
            Block block = world.Get(c);
            if (level > 0) return level;
            if (IsThin(world, c, block))
            {
                // A wall or a window that stands in a lake, not one that keeps it out.
                foreach (Cell side in Cell.Sideways)
                {
                    Block next = world.Get(c + side);
                    int its = world.Water(c + side);
                    if (its == 0 && !Blocks.IsOpaque(next) && next != Block.Clear && !IsThin(world, c + side, next)) return 0;
                    level = Math.Max(level, its);
                }
                return level;
            }
            if (!Blocks.IsSolid(block) || Blocks.IsOpaque(block) || (Blocks.IsMachine(block) && !Blocks.IsGate(block)) || (Blocks.IsShape(block) && !Shapes.IsLow(block, world.Look(c)) && world.Dams(c))) return level;
            foreach (Cell side in Cell.Sideways) level = Math.Max(level, world.Water(c + side));
            return level;
        }

        static bool IsThin(World world, Cell c, Block block) => Blocks.IsShape(block) && block != Block.Cube && block != Block.Clear && !Shapes.IsLow(block, world.Look(c)) && world.Dams(c);

        // More water above, or a ceiling right over a full cell.
        static bool Covered(World world, Cell c) => Level(world, c.Up) > 0 || (Level(world, c) == World.Full && Blocks.IsOpaque(world.Get(c.Up)));

        void Measure(World world, LightMap light, Cell c)
        {
            for (int k = 0; k < 4; k++)
            {
                float height = 0f, sky = 0f, lamp = 0f, depth = 0f;
                int open = 0, wet = 0, walls = 0;
                bool full = false;
                for (int i = 0; i < 4; i++)
                {
                    var n = new Cell(c.X + CornerX[k] - 1 + (i & 1), c.Y, c.Z + CornerZ[k] - 1 + (i >> 1));
                    if (!world.Contains(n) || Blocks.IsOpaque(world.Get(n)))
                    {
                        walls++;
                        continue;
                    }
                    open++;
                    sky += light.Sky(n);
                    lamp += light.Lamp(n);
                    int level = Level(world, n);
                    if (level == 0) continue;
                    if (Covered(world, n)) full = true;
                    height += level;
                    wet++;
                    int deep = 0;
                    for (Cell below = n.Down; deep < DeepAt && Level(world, below) > 0; below = below.Down) deep++;
                    depth += deep + level / (float)World.Full;
                }
                heights[k] = full ? 1f : Math.Max(0.02f, height / open * World.Surface / World.Full);
                shades[k * 4] = sky / (open * LightMap.Max);
                shades[k * 4 + 1] = lamp / (open * LightMap.Max);
                shades[k * 4 + 2] = Math.Min(1f, depth / wet / DeepAt);
                shades[k * 4 + 3] = walls > 0 ? 1f : wet < open ? 0.6f : 0f;
            }
        }

        void Add(float x, float y, float z, float nx, float ny, float nz, int corner)
        {
            Positions.Add(x);
            Positions.Add(y);
            Positions.Add(z);
            Normals.Add(nx);
            Normals.Add(ny);
            Normals.Add(nz);
            for (int k = 0; k < 4; k++) Shade.Add(shades[corner * 4 + k]);
        }

        void Four(int a, int b, int c, int d)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
            Triangles.Add(a);
            Triangles.Add(c);
            Triangles.Add(d);
        }
    }
}
