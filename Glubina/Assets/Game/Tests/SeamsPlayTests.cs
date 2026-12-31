using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Glubina.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Glubina.Tests
{
    public sealed partial class PlayTests
    {
        /// <summary>
        /// Heaps of all kinds of blocks, one half near and made of parts, the other half far and flat. Looks at their joints from
        /// everywhere: nobody may see into the ground, neither between two blocks, nor where two only touch, nor between two chunks.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NothingShowsThroughTheJoints([Values(1, 2, 3)] int seed)
        {
            yield return null;
            Mesher.Use(Solids.Models);
            var random = new System.Random(seed);
            float Luck() => (float)random.NextDouble();
            SolidModel[] models = Solids.Models;
            var holes = new List<string>();
            int looks = 0;
            for (int round = 0; round < 24; round++)
            {
                var world = new World(32, 8, 8);
                // The first heaps are of one kind, as most ground is.
                int only = round < 8 ? random.Next(models.Length) : -1;
                for (int x = 11; x < 21; x++) for (int y = 1; y < 6; y++) for (int z = 1; z < 7; z++)
                {
                    if (Luck() < 0.12f * y) continue;
                    SolidModel model = models[only >= 0 ? only : random.Next(models.Length)];
                    if (model.Stuff == Stuff.None) world.Set(new Cell(x, y, z), model.Block);
                    else world.Set(new Cell(x, y, z), Block.Cube, Shapes.Look(model.Stuff, 0));
                }
                var light = new LightMap(world);
                var corners = new List<Vector3>();
                bool other = round % 4 == 3;
                for (int half = 0; half < 2; half++)
                {
                    var data = new MeshData();
                    Mesher.Build(world, light, new Cell(half, 0, 0), data, half == 0 || other);
                    var parts = new Solids.Parts();
                    parts.Make(data);
                    List<Vector3> at = new List<Vector3>(), normals = new List<Vector3>();
                    List<Vector4> uvs = new List<Vector4>(), shades = new List<Vector4>();
                    var triangles = new List<int>(data.Triangles);
                    for (int i = 0; i < data.VertexCount; i++) at.Add(new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]));
                    parts.AddTo(at, normals, uvs, shades, triangles);
                    Vector3 move = Vector3.right * half * World.ChunkSize;
                    foreach (int k in triangles) corners.Add(at[k] + move);
                }
                Vector3[] all = corners.ToArray();
                bool Filled(Vector3 p) => Blocks.IsOpaque(world.Get(new Cell(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z))));
                // Deeper in the ground than any joint.
                bool Deep(Vector3 p)
                {
                    const float d = 0.2f;
                    for (int k = 0; k < 8; k++) if (!Filled(p + new Vector3((k & 1) == 0 ? d : -d, (k & 2) == 0 ? d : -d, (k & 4) == 0 ? d : -d))) return false;
                    return true;
                }
                var rays = new List<(Vector3 from, Vector3 way, float most)>();
                for (int tries = 0; tries < 60000 && rays.Count < 500; tries++)
                {
                    // A place on an edge of the grid: there the joints are.
                    var aim = new Vector3(11 + Luck() * 10f, 1 + Luck() * 5f, 1 + Luck() * 6f);
                    int along = random.Next(3);
                    for (int axis = 0; axis < 3; axis++) if (axis != along) aim[axis] = Mathf.Round(aim[axis]) + (Luck() - 0.5f) * 0.02f;
                    var way = new Vector3(Luck() - 0.5f, Luck() - 0.5f, Luck() - 0.5f).normalized;
                    Vector3 from = aim - way * (0.3f + Luck());
                    if (way == Vector3.zero || Filled(from) || Filled(from + way * 0.05f)) continue;
                    // Through two that only touch at the edge one must not see either.
                    int filled = 0;
                    Vector3 one = Vector3.zero, two = Vector3.zero;
                    one[(along + 1) % 3] = 0.3f;
                    two[(along + 2) % 3] = 0.3f;
                    var middle = aim;
                    for (int axis = 0; axis < 3; axis++) if (axis != along) middle[axis] = Mathf.Round(aim[axis]);
                    for (int k = 0; k < 4; k++) if (Filled(middle + ((k & 1) == 0 ? one : -one) + ((k & 2) == 0 ? two : -two))) filled |= 1 << k;
                    float to = (aim - from).magnitude + 1f, most = 0f;
                    if ((filled == 6 || filled == 9) && (aim - middle).magnitude < 0.004f) most = (aim - from).magnitude + 0.3f;
                    else
                        for (float t = 0.02f; t < to; t += 0.01f)
                            if (Deep(from + way * t)) { most = t; break; }
                    if (most > 0f) rays.Add((from, way, most));
                }
                looks += rays.Count;
                var bad = new bool[rays.Count];
                Parallel.For(0, rays.Count, i =>
                {
                    var (from, way, most) = rays[i];
                    for (int k = 0; k < all.Length; k += 3)
                        if (Meets(from, way, all[k], all[k + 1], all[k + 2], out float t) && t <= most + 0.02f) return;
                    bad[i] = true;
                });
                for (int i = 0; i < bad.Length; i++)
                    if (bad[i])
                    {
                        Vector3 p = rays[i].from + rays[i].way * rays[i].most;
                        holes.Add($"round {round}{(only >= 0 ? " " + models[only].Block + models[only].Stuff : "")}: from {rays[i].from:F3} along {rays[i].way:F3} into {world.Get(new Cell((int)p.x, (int)p.y, (int)p.z))} at {p:F3}");
                    }
                yield return null;
            }
            Debug.Log($"SEAMS {looks} looks, {holes.Count} holes\n" + string.Join("\n", holes.Take(40)));
            Assert.That(looks, Is.GreaterThan(8000));
            Assert.That(holes.Count, Is.Zero, string.Join("\n", holes.Take(5)));
        }

        /// <summary>Whether a look meets the front of a triangle, whose corners go round like the hands of a clock.</summary>
        static bool Meets(Vector3 from, Vector3 way, Vector3 a, Vector3 b, Vector3 c, out float far)
        {
            Vector3 u = b - a, v = c - a, n = Vector3.Cross(u, v);
            far = 0f;
            float against = -Vector3.Dot(way, n);
            if (against <= 1e-9f) return false;
            Vector3 to = from - a;
            far = Vector3.Dot(to, n) / against;
            if (far < 0f) return false;
            Vector3 e = Vector3.Cross(to, way);
            float x = Vector3.Dot(v, e) / against, y = -Vector3.Dot(u, e) / against;
            const float little = 1e-4f;
            return x >= -little && y >= -little && x + y <= 1f + little;
        }
    }
}
