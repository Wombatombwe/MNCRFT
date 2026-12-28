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

        /// <summary>Builds visible faces of one chunk. Torches and sites are drawn as models, not here.</summary>
        public static void Build(World world, LightMap light, Cell chunk, MeshData mesh)
        {
            mesh.Clear();
            const int size = World.ChunkSize;
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var local = new Cell(x, y, z);
                var c = new Cell(chunk.X * size + x, chunk.Y * size + y, chunk.Z * size + z);
                Block block = world.Get(c);
                if (!world.Contains(c) || !Blocks.IsSolid(block) || block == Block.Site) continue;
                for (int side = 0; side < 6; side++)
                {
                    Cell front = c + Cell.Neighbours[side];
                    if (!world.IsSolid(front) || world.Get(front) == Block.Site) AddFace(world, light, mesh, local, front, side, block == Block.Vault && Rune(world, c, side) ? RuneTile : Tile(block, side));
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

        static void AddFace(World world, LightMap light, MeshData mesh, Cell local, Cell front, int side, int tile)
        {
            Cell n = Cell.Neighbours[side], r = Right[side], u = Up[side];
            int first = mesh.VertexCount;
            float ao0 = 0, ao1 = 0, ao2 = 0, ao3 = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                int cr = corner == 1 || corner == 2 ? 1 : -1;
                int cu = corner >= 2 ? 1 : -1;
                mesh.Positions.Add(local.X + 0.5f * (1 + n.X + cr * r.X + cu * u.X));
                mesh.Positions.Add(local.Y + 0.5f * (1 + n.Y + cr * r.Y + cu * u.Y));
                mesh.Positions.Add(local.Z + 0.5f * (1 + n.Z + cr * r.Z + cu * u.Z));
                mesh.Normals.Add(n.X);
                mesh.Normals.Add(n.Y);
                mesh.Normals.Add(n.Z);
                mesh.Uvs.Add(cr > 0 ? 1f : 0f);
                mesh.Uvs.Add(cu > 0 ? 1f : 0f);
                mesh.Tiles.Add(tile);

                Cell a = front + new Cell(cr * r.X, cr * r.Y, cr * r.Z);
                Cell b = front + new Cell(cu * u.X, cu * u.Y, cu * u.Z);
                Cell d = a + new Cell(cu * u.X, cu * u.Y, cu * u.Z);
                bool sa = world.IsSolid(a), sb = world.IsSolid(b), sd = world.IsSolid(d);
                bool useD = !sd && !(sa && sb);
                int open = 1 + (sa ? 0 : 1) + (sb ? 0 : 1) + (useD ? 1 : 0);
                float sky = light.Sky(front) + (sa ? 0 : light.Sky(a)) + (sb ? 0 : light.Sky(b)) + (useD ? light.Sky(d) : 0);
                float lamp = light.Lamp(front) + (sa ? 0 : light.Lamp(a)) + (sb ? 0 : light.Lamp(b)) + (useD ? light.Lamp(d) : 0);
                float ao = sa && sb ? 0f : (3 - (sa ? 1 : 0) - (sb ? 1 : 0) - (sd ? 1 : 0)) / 3f;
                mesh.Shade.Add(sky / (open * LightMap.Max));
                mesh.Shade.Add(lamp / (open * LightMap.Max));
                mesh.Shade.Add(ao);
                if (corner == 0) ao0 = ao;
                else if (corner == 1) ao1 = ao;
                else if (corner == 2) ao2 = ao;
                else ao3 = ao;
            }

            // Split along the brighter diagonal, otherwise corner shadows look lopsided.
            int[] order = ao0 + ao2 >= ao1 + ao3 ? Main : Flipped;
            foreach (int i in order) mesh.Triangles.Add(first + i);
        }

        static readonly int[] Main = { 0, 2, 1, 0, 3, 2 };
        static readonly int[] Flipped = { 1, 3, 2, 1, 0, 3 };
    }
}
