using System.Collections.Generic;
using Glubina.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Glubina
{
    /// <summary>
    /// Grass, flowers and leaves of one chunk, as crossed pictures. Only for the eye: the rules know nothing of them.
    /// Where they grow depends on the place alone, so they are the same after a save.
    /// </summary>
    static class Plants
    {
        const int Pictures = 8, Fern = 3, Flower = 4, Sprig = 7;

        static readonly List<Vector3> Roots = new List<Vector3>(), Normals = new List<Vector3>();
        static readonly List<Vector2> Uvs = new List<Vector2>(), Shades = new List<Vector2>();
        static readonly List<Vector4> Reaches = new List<Vector4>();
        static readonly List<int> Corners = new List<int>();

        static uint luck;

        static float Next()
        {
            luck ^= luck << 13;
            luck ^= luck >> 17;
            luck ^= luck << 5;
            return (luck & 0xffffff) / 16777216f;
        }

        /// <summary>Collects the plants of a chunk. False when nothing grows there.</summary>
        public static bool Grow(Run run, Cell chunk)
        {
            Roots.Clear();
            Normals.Clear();
            Uvs.Clear();
            Shades.Clear();
            Reaches.Clear();
            Corners.Clear();
            const int size = World.ChunkSize;
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var c = new Cell(chunk.X * size + x, chunk.Y * size + y, chunk.Z * size + z);
                Block block = run.World.Get(c);
                if (block != Block.Grass && block != Block.Leaves) continue;
                luck = (uint)(c.X * 73856093 ^ c.Y * 19349663 ^ c.Z * 83492791) | 1u;
                Next();
                Next();
                if (block == Block.Grass) Meadow(run, c, new Vector3(x + 0.5f, y + 1f, z + 0.5f));
                else Crown(run, c, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
            }
            return Corners.Count > 0;
        }

        static void Meadow(Run run, Cell c, Vector3 at)
        {
            if (run.World.Get(c.Up) != Block.Air) return;
            // Thick in some places and bare in others; flowers keep together by colour.
            float thick = Mathf.PerlinNoise(c.X * 0.09f + 11.3f, c.Z * 0.09f + 4.7f), flowers = Mathf.PerlinNoise(c.X * 0.06f + 71.3f, c.Z * 0.06f + 34.7f);
            Vector2 shade = Shade(run, c.Up);
            float draw = Next();
            if (draw < 0.13f * Mathf.Clamp01(flowers * 4f - 1.9f))
                Cross(at, Flower + (int)(Mathf.PerlinNoise(c.X * 0.025f, c.Z * 0.025f + 50f) * 8f + Next() * 1.2f) % 3, 0.75f + Next() * 0.2f, 0.75f, shade, 0.3f);
            else if (draw < 0.2f && thick > 0.55f) Cross(at, Fern, 0.75f + Next() * 0.35f, 1.1f, shade, 0.25f);
            else if (draw < 0.15f + thick * 1.05f)
            {
                float high = 0.35f + thick * 0.5f + Next() * 0.2f;
                Cross(at, (int)(Next() * 2.99f), high, 0.95f, shade, 0.3f);
                if (thick > 0.5f) Cross(at, 1 + (int)(Next() * 1.99f), high * 0.75f, 0.9f, shade, 0.42f);
            }
        }

        static void Crown(Run run, Cell c, Vector3 at)
        {
            Cell? open = null;
            foreach (Cell side in Cell.Neighbours)
                if (!run.World.IsSolid(c + side)) open = c + side;
            if (!open.HasValue) return;
            Vector2 shade = Shade(run, open.Value);
            float turn = Next() * 90f, size = 1.6f + Next() * 0.4f;
            for (int i = 0; i < 3; i++)
            {
                Quaternion look = Quaternion.Euler(Next() * 30f - 15f, turn + i * 60f, Next() * 360f);
                Quad(at, look * Vector3.right * size, look * Vector3.up * size, -0.5f, Sprig, shade, 0.5f, 0.5f);
            }
        }

        static Vector2 Shade(Run run, Cell c) => new Vector2(run.Light.Sky(c) / (float)LightMap.Max, run.Light.Lamp(c) / (float)LightMap.Max);

        static void Cross(Vector3 at, int picture, float high, float wide, Vector2 shade, float aside)
        {
            at += new Vector3((Next() - 0.5f) * 2f * aside, -0.02f, (Next() - 0.5f) * 2f * aside);
            float turn = Next() * 90f;
            for (int i = 0; i < 2; i++) Quad(at, Quaternion.Euler(0f, turn + i * 90f, 0f) * Vector3.right * wide, Vector3.up * high, 0f, picture, shade, 0f, 1f);
        }

        static void Quad(Vector3 at, Vector3 right, Vector3 up, float from, int picture, Vector2 shade, float swayLow, float swayHigh)
        {
            int first = Roots.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i == 1 || i == 2 ? 1f : 0f, v = i >= 2 ? 1f : 0f;
                Vector3 reach = right * (u - 0.5f) + up * (v + from);
                Roots.Add(at);
                // Lit like the ground below it, a little rounded.
                Normals.Add((Vector3.up + reach.normalized * 0.45f).normalized);
                Uvs.Add(new Vector2((picture + Mathf.Lerp(0.004f, 0.996f, u)) / Pictures, Mathf.Lerp(0.004f, 0.985f, v)));
                // Below zero for leaves: the crown of a tree is seen from further away than grass.
                Reaches.Add(new Vector4(reach.x, reach.y, reach.z, picture == Sprig ? -0.5f : v > 0f ? swayHigh : swayLow));
                Shades.Add(shade);
            }
            Corners.Add(first);
            Corners.Add(first + 2);
            Corners.Add(first + 1);
            Corners.Add(first);
            Corners.Add(first + 3);
            Corners.Add(first + 2);
        }

        /// <summary>Puts what was collected into a mesh.</summary>
        public static void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Roots);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.SetUVs(1, Reaches);
            mesh.SetUVs(2, Shades);
            mesh.SetTriangles(Corners, 0);
            // The corners reach out of their roots.
            Bounds bounds = mesh.bounds;
            bounds.Expand(2.5f);
            mesh.bounds = bounds;
        }
    }
}
