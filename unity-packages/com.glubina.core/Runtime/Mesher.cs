using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>Plain vertex data, so the engine side only has to copy it into a mesh.</summary>
    public sealed class MeshData
    {
        /// <summary>x, y, z per vertex, relative to the chunk corner.</summary>
        public readonly List<float> Positions = new List<float>();
        /// <summary>x, y, z per vertex.</summary>
        public readonly List<float> Normals = new List<float>();
        /// <summary>u, v per vertex, 0..1 inside one tile.</summary>
        public readonly List<float> Uvs = new List<float>();
        /// <summary>Atlas tile per vertex.</summary>
        public readonly List<int> Tiles = new List<int>();
        /// <summary>The side of its block a vertex belongs to, as in Cell.Neighbours. Normals bend at the edges, this does not.</summary>
        public readonly List<int> Sides = new List<int>();
        /// <summary>sky light, lamp light, ambient occlusion per vertex, each 0..1.</summary>
        public readonly List<float> Shade = new List<float>();
        public readonly List<int> Triangles = new List<int>();

        public int VertexCount => Tiles.Count;

        public void Clear()
        {
            Positions.Clear();
            Normals.Clear();
            Uvs.Clear();
            Tiles.Clear();
            Sides.Clear();
            Shade.Clear();
            Triangles.Clear();
        }
    }

    public static class Mesher
    {
        /// <summary>Atlas tile for the side of a grass block; other tiles equal the block value.</summary>
        public const int GrassSideTile = 63;
        /// <summary>Stone of the Keeper's hall with a glowing rune.</summary>
        public const int RuneTile = 62;

        // Right and up for each direction in Cell.Neighbours, with right x up = -normal,
        // which gives clockwise front faces as Unity expects.
        static readonly Cell[] Right =
        {
            new Cell(0, 0, 1), new Cell(0, 0, -1), new Cell(1, 0, 0),
            new Cell(-1, 0, 0), new Cell(-1, 0, 0), new Cell(1, 0, 0)
        };

        static readonly Cell[] Up =
        {
            new Cell(0, 1, 0), new Cell(0, 1, 0), new Cell(0, 0, 1),
            new Cell(0, 0, 1), new Cell(0, 1, 0), new Cell(0, 1, 0)
        };

        /// <summary>Builds visible faces of one chunk. Torches, traps and sites are drawn as models, not here.</summary>
        public static void Build(World world, LightMap light, Cell chunk, MeshData mesh)
        {
            mesh.Clear();
            around ??= new Around();
            const int size = World.ChunkSize;
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var local = new Cell(x, y, z);
                var c = new Cell(chunk.X * size + x, chunk.Y * size + y, chunk.Z * size + z);
                Block block = world.Get(c);
                if (!world.Contains(c) || !Blocks.IsOpaque(block)) continue;
                bool seen = false;
                for (int side = 0; side < 6; side++)
                {
                    Cell front = c + Cell.Neighbours[side];
                    if (Blocks.IsOpaque(world.Get(front))) continue;
                    if (!seen) around.Look(world, c);
                    seen = true;
                    AddFace(world, light, mesh, local, front, side, block == Block.Vault && Rune(world, c, side) ? RuneTile : Tile(block, side));
                }
            }
        }

        // A ring on the floor and a belt along the wall.
        static bool Rune(World world, Cell c, int side)
        {
            int x = c.X - world.Heart.X, y = c.Y - world.Heart.Y, z = c.Z - world.Heart.Z;
            if (side == 2) return y == -1 && Math.Abs(Math.Sqrt(x * x + z * z) - 7) < 0.5;
            return side != 3 && y == 3 && (x + z) % 2 == 0;
        }

        static int Tile(Block block, int side)
        {
            if (block != Block.Grass || side == 2) return (int)block;
            return side == 3 ? (int)Block.Dirt : GrassSideTile;
        }

        // Moves are whole parts of 2048 and places on a face whole parts of 16. Such numbers add up without any error,
        // so two chunks, or two faces that count from different corners, get the same point to the last bit.
        // How far from an edge the rounding begins, and how much of it crafted blocks get.
        const float Round = 5f / 16f, Crisp = 0.28f, Swell = 0.035f;
        // Natural ground is never quite even.
        const float Uneven = 0.045f;
        // By the number of filled cells out of eight around a point: how far it moves towards them, in units of Round.
        static readonly float[] Pull = { 0f, 1.05f, 0.68f, 0.34f, 0f, -0.26f, -0.52f, -0.85f, 0f };

        static bool Natural(Block block) => block <= Block.Bedrock && block != Block.Heart || block == Block.Leaves;

        /// <summary>
        /// The cells around the one that is being drawn. Where a point of the surface goes depends only on the place and on
        /// the cells that touch it, never on the block that asks, so neighbours always meet without a gap.
        /// </summary>
        sealed class Around
        {
            readonly bool[] filled = new bool[27], natural = new bool[27];
            Cell at;

            static int Index(int x, int y, int z) => (x + 1) + 3 * (z + 1) + 9 * (y + 1);

            public void Look(World world, Cell c)
            {
                at = c;
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    Block block = world.Get(new Cell(c.X + x, c.Y + y, c.Z + z));
                    int i = Index(x, y, z);
                    filled[i] = Blocks.IsOpaque(block);
                    natural[i] = !filled[i] || Natural(block);
                }
            }

            /// <summary>
            /// A point where cells meet: each part of the sign is -1 or 1 at that side of the cell, and 0 along an edge.
            /// Gives the move of the point, the direction out of the ground, and whether the ground is flat there.
            /// </summary>
            public bool Point(int sx, int sy, int sz, out Float3 move, out Float3 outward, out bool soft)
            {
                int count = 0;
                float x = 0f, y = 0f, z = 0f;
                soft = true;
                for (int i = 0; i < 8; i++)
                {
                    int ox = (i & 1) * 2 - 1, oy = (i & 2) - 1, oz = (i & 4) / 2 - 1;
                    // Out of the corner of this cell into the eight around it; along an edge both halves are the same.
                    int cell = Index(sx == 0 ? 0 : (sx + ox) / 2, sy == 0 ? 0 : (sy + oy) / 2, sz == 0 ? 0 : (sz + oz) / 2);
                    if (!natural[cell]) soft = false;
                    if (!filled[cell]) continue;
                    count++;
                    x += ox;
                    y += oy;
                    z += oz;
                }
                float length = (float)Math.Sqrt(x * x + y * y + z * z);
                move = outward = default;
                if (length < 0.1f) return false;
                outward = new Float3(-x / length, -y / length, -z / length);
                bool flat = count == 4 && length > 3.9f;
                float far = -Pull[count] * Round * (soft ? 1f : Crisp);
                move = new Float3(Exact(outward.X * far), Exact(outward.Y * far), Exact(outward.Z * far));
                return flat;
            }

            /// <summary>A little move that belongs to a corner of the grid. Crafted blocks stay straight.</summary>
            public Float3 Waver(int sx, int sy, int sz)
            {
                uint n = (uint)((at.X + (sx + 1) / 2) * 73856093 ^ (at.Y + (sy + 1) / 2) * 19349663 ^ (at.Z + (sz + 1) / 2) * 83492791);
                n = (n ^ n >> 13) * 1274126177u;
                n ^= n >> 16;
                return new Float3(Part(n), Part(n >> 8), Part(n >> 16));
            }

            static float Part(uint n) => Exact(((n & 255) / 127.5f - 1f) * Uneven);
        }

        readonly struct Float3
        {
            public readonly float X, Y, Z;

            public Float3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }

        [ThreadStatic] static Around around;
        [ThreadStatic] static Float3[] wavers;
        [ThreadStatic] static float[] lights;

        /// <summary>The visible faces of a single block, for example to draw cracks on it.</summary>
        public static void BuildOne(World world, LightMap light, Cell c, MeshData mesh)
        {
            mesh.Clear();
            around ??= new Around();
            around.Look(world, c);
            for (int side = 0; side < 6; side++)
            {
                Cell front = c + Cell.Neighbours[side];
                if (!Blocks.IsOpaque(world.Get(front))) AddFace(world, light, mesh, new Cell(0, 0, 0), front, side, 0);
            }
        }

        static void AddFace(World world, LightMap light, MeshData mesh, Cell local, Cell front, int side, int tile)
        {
            Cell n = Cell.Neighbours[side], r = Right[side], u = Up[side];
            wavers ??= new Float3[4];
            lights ??= new float[12];
            bool flat0 = true, flat1 = true, flat2 = true, flat3 = true;
            for (int corner = 0; corner < 4; corner++)
            {
                int cr = corner == 1 || corner == 2 ? 1 : -1;
                int cu = corner >= 2 ? 1 : -1;
                int sx = n.X + cr * r.X + cu * u.X, sy = n.Y + cr * r.Y + cu * u.Y, sz = n.Z + cr * r.Z + cu * u.Z;
                bool flat = around.Point(sx, sy, sz, out _, out _, out bool soft);
                wavers[corner] = soft ? around.Waver(sx, sy, sz) : default;
                if (corner == 0) flat0 = flat;
                else if (corner == 1) flat1 = flat;
                else if (corner == 2) flat2 = flat;
                else flat3 = flat;

                Cell a = front + new Cell(cr * r.X, cr * r.Y, cr * r.Z);
                Cell b = front + new Cell(cu * u.X, cu * u.Y, cu * u.Z);
                Cell d = a + new Cell(cu * u.X, cu * u.Y, cu * u.Z);
                bool sa = world.IsSolid(a), sb = world.IsSolid(b), sd = world.IsSolid(d);
                bool useD = !sd && !(sa && sb);
                int open = 1 + (sa ? 0 : 1) + (sb ? 0 : 1) + (useD ? 1 : 0);
                float sky = light.Sky(front) + (sa ? 0 : light.Sky(a)) + (sb ? 0 : light.Sky(b)) + (useD ? light.Sky(d) : 0);
                float lamp = light.Lamp(front) + (sa ? 0 : light.Lamp(a)) + (sb ? 0 : light.Lamp(b)) + (useD ? light.Lamp(d) : 0);
                lights[corner * 3] = sky / (open * LightMap.Max);
                lights[corner * 3 + 1] = lamp / (open * LightMap.Max);
                lights[corner * 3 + 2] = sa && sb ? 0f : (3 - (sa ? 1 : 0) - (sb ? 1 : 0) - (sd ? 1 : 0)) / 3f;
            }

            int c0 = Add(0f, 0f), c1 = Add(1f, 0f), c2 = Add(1f, 1f), c3 = Add(0f, 1f);
            if (flat0 && flat1 && flat2 && flat3)
            {
                // Split along the brighter diagonal, otherwise corner shadows look lopsided.
                if (lights[2] + lights[8] >= lights[5] + lights[11]) Four(c0, c1, c2, c3);
                else Four(c1, c2, c3, c0);
                return;
            }
            const float near = Round, far = 1f - Round;
            // Next to a rounded edge the face itself begins to bend. These points belong to this face alone.
            float s0 = Bend(-1, 0) + Bend(0, -1), s1 = Bend(1, 0) + Bend(0, -1), s2 = Bend(1, 0) + Bend(0, 1), s3 = Bend(-1, 0) + Bend(0, 1);
            int i0 = Add(near, near), i1 = Add(far, near), i2 = Add(far, far), i3 = Add(near, far);
            Four(i0, i1, i2, i3);
            Sink(i0, s0, -1, -1);
            Sink(i1, s1, 1, -1);
            Sink(i2, s2, 1, 1);
            Sink(i3, s3, -1, 1);
            // An edge between two flat corners stays one straight line: the face beyond it may be a single piece.
            Rim(c0, c1, i0, i1, flat0 && flat1, near, 0f, far, 0f);
            Rim(c1, c2, i1, i2, flat1 && flat2, 1f, near, 1f, far);
            Rim(c2, c3, i2, i3, flat2 && flat3, far, 1f, near, 1f);
            Rim(c3, c0, i3, i0, flat3 && flat0, 0f, far, 0f, near);

            // 1 where the ground falls away behind an edge, -1 where it rises.
            float Bend(int er, int eu)
            {
                bool flat = around.Point(n.X + er * r.X + eu * u.X, n.Y + er * r.Y + eu * u.Y, n.Z + er * r.Z + eu * u.Z, out Float3 move, out Float3 outward, out bool soft);
                float along = move.X * n.X + move.Y * n.Y + move.Z * n.Z;
                return flat || !soft || along == 0f ? 0f : along < 0f ? 1f : -1f;
            }

            void Sink(int point, float bend, int er, int eu)
            {
                if (bend == 0f) return;
                int at = point * 3;
                float down = Exact(-bend * Swell);
                mesh.Positions[at] += n.X * down;
                mesh.Positions[at + 1] += n.Y * down;
                mesh.Positions[at + 2] += n.Z * down;
                float lean = bend * 0.16f;
                float x = n.X + (er * r.X + eu * u.X) * lean, y = n.Y + (er * r.Y + eu * u.Y) * lean, z = n.Z + (er * r.Z + eu * u.Z) * lean;
                float length = (float)Math.Sqrt(x * x + y * y + z * z);
                mesh.Normals[at] = x / length;
                mesh.Normals[at + 1] = y / length;
                mesh.Normals[at + 2] = z / length;
            }

            void Rim(int from, int to, int inFrom, int inTo, bool straight, float ar, float au, float br, float bu)
            {
                if (straight)
                {
                    Four(from, to, inTo, inFrom);
                    return;
                }
                int a = Add(ar, au), b = Add(br, bu);
                Three(from, a, inFrom);
                Four(a, b, inTo, inFrom);
                Three(b, to, inTo);
            }

            void Four(int a, int b, int c, int d)
            {
                Three(a, b, c);
                Three(a, c, d);
            }

            void Three(int a, int b, int c)
            {
                mesh.Triangles.Add(a);
                mesh.Triangles.Add(c);
                mesh.Triangles.Add(b);
            }

            // A point of the face; right and up go from 0 to 1.
            int Add(float pr, float pu)
            {
                float w0 = (1f - pr) * (1f - pu), w1 = pr * (1f - pu), w2 = pr * pu, w3 = (1f - pr) * pu;
                float x = wavers[0].X * w0 + wavers[1].X * w1 + wavers[2].X * w2 + wavers[3].X * w3;
                float y = wavers[0].Y * w0 + wavers[1].Y * w1 + wavers[2].Y * w2 + wavers[3].Y * w3;
                float z = wavers[0].Z * w0 + wavers[1].Z * w1 + wavers[2].Z * w2 + wavers[3].Z * w3;
                float nx = n.X, ny = n.Y, nz = n.Z;
                int er = pr == 0f ? -1 : pr == 1f ? 1 : 0, eu = pu == 0f ? -1 : pu == 1f ? 1 : 0;
                if (er != 0 || eu != 0)
                {
                    around.Point(n.X + er * r.X + eu * u.X, n.Y + er * r.Y + eu * u.Y, n.Z + er * r.Z + eu * u.Z, out Float3 move, out Float3 outward, out bool soft);
                    x += move.X;
                    y += move.Y;
                    z += move.Z;
                    // Crafted blocks keep more of their faces and so look carved, not blown up.
                    float turn = soft ? 1f : 0.55f;
                    nx += (outward.X - nx) * turn;
                    ny += (outward.Y - ny) * turn;
                    nz += (outward.Z - nz) * turn;
                    float length = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    // Where nothing says which way is out, the face itself does.
                    if (length < 0.2f || nx * n.X + ny * n.Y + nz * n.Z < 0.05f)
                    {
                        nx = n.X;
                        ny = n.Y;
                        nz = n.Z;
                        length = 1f;
                    }
                    nx /= length;
                    ny /= length;
                    nz /= length;
                }
                pr -= 0.5f;
                pu -= 0.5f;
                mesh.Positions.Add(local.X + 0.5f + 0.5f * n.X + pr * r.X + pu * u.X + x);
                mesh.Positions.Add(local.Y + 0.5f + 0.5f * n.Y + pr * r.Y + pu * u.Y + y);
                mesh.Positions.Add(local.Z + 0.5f + 0.5f * n.Z + pr * r.Z + pu * u.Z + z);
                mesh.Normals.Add(nx);
                mesh.Normals.Add(ny);
                mesh.Normals.Add(nz);
                mesh.Uvs.Add(pr + 0.5f);
                mesh.Uvs.Add(pu + 0.5f);
                mesh.Tiles.Add(tile);
                mesh.Sides.Add(side);
                for (int k = 0; k < 3; k++) mesh.Shade.Add(lights[k] * w0 + lights[3 + k] * w1 + lights[6 + k] * w2 + lights[9 + k] * w3);
                return mesh.VertexCount - 1;
            }
        }

        static float Exact(float value) => (float)Math.Floor(value * 2048f + 0.5f) / 2048f;
    }
}
