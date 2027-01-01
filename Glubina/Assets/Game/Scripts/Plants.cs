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
        const int Pictures = 16, Fern = 3, Flower = 4, Sprig = 7, DryBush = 8, Reeds = 9, CaveFern = 10, Sprouts = 11, Shards = 12, EmberFlower = 13, PaleSprig = 14, NeedleSprig = 15,
            // The second row, of the sculpted look.
            Fringe = 16, Vine = 17, Daisies = 18, FlowerVine = 19, DeadRoots = 20, MapleSprig = 21, AcaciaSprig = 22, Frond = 23, CaneSprig = 24;
        static bool sculpted;
        static readonly Color32 White = new Color32(255, 255, 255, 255);

        static readonly List<Vector3> Roots = new List<Vector3>(), Normals = new List<Vector3>();
        static readonly List<Vector2> Uvs = new List<Vector2>();
        static readonly List<Vector4> Reaches = new List<Vector4>(), Shades = new List<Vector4>();
        static readonly List<Color32> Colours = new List<Color32>();
        static readonly List<int> Corners = new List<int>();

        static uint luck;

        static float Next()
        {
            luck ^= luck << 13;
            luck ^= luck >> 17;
            luck ^= luck << 5;
            return (luck & 0xffffff) / 16777216f;
        }

        /// <summary>Whether the chunk that was looked at last has leaves. Only they are another from near.</summary>
        public static bool Leafy { get; private set; }

        /// <summary>Collects the plants of a chunk. False when nothing grows there.</summary>
        /// <param name="near">Its leaves are put together from parts.</param>
        public static bool Grow(Run run, Cell chunk, bool near)
        {
            Roots.Clear();
            Normals.Clear();
            Uvs.Clear();
            Shades.Clear();
            Colours.Clear();
            Reaches.Clear();
            Corners.Clear();
            Leafy = false;
            if (run.World.IsEmpty(chunk)) return false;
            sculpted = Settings.Now.Sculpted;
            const int size = World.ChunkSize;
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var c = new Cell(chunk.X * size + x, chunk.Y * size + y, chunk.Z * size + z);
                Block block = run.World.Get(c);
                if (!Bears(block)) continue;
                luck = (uint)(c.X * 73856093 ^ c.Y * 19349663 ^ c.Z * 83492791) | 1u;
                Next();
                Next();
                if (sculpted) Hang(run, c, block, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                if (Blocks.IsLeaves(block)) Leafy = true;
                if (Blocks.IsLeaves(block)) Crown(run, c, block, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), near && sculpted);
                else if (run.World.Get(c.Up) == Block.Air) Ground(run, c, block, new Vector3(x + 0.5f, y + 1f, z + 0.5f));
            }
            return Corners.Count > 0;
        }

        static bool Bears(Block block)
        {
            switch (block)
            {
                case Block.Grass:
                case Block.Sand:
                case Block.RedSand:
                case Block.Gravel:
                case Block.Clay:
                case Block.Mud:
                case Block.Moss:
                case Block.MossStone:
                case Block.Mycelium:
                case Block.Amethyst:
                case Block.Frost:
                case Block.Snow:
                case Block.Ash: return true;
                default: return Blocks.IsLeaves(block);
            }
        }

        static void Ground(Run run, Cell c, Block block, Vector3 at)
        {
            Vector2 shade = Shade(run, c.Up);
            bool sky = shade.x > 0f;
            int water = run.World.Water(c.Up);
            if (water > 0)
            {
                // Weed on the bed of still water.
                if (water < World.Full || block == Block.Snow || block == Block.Ash || block == Block.Clay || run.World.Water(c.Up.Up) == 0) return;
                if (Next() < Mathf.PerlinNoise(c.X * 0.13f + 5f, c.Z * 0.13f + 9f) * 1.1f - 0.35f) Cross(at, (int)(Next() * 1.99f), 0.7f + Next() * 0.9f, 0.8f, shade, 0.3f, new Color32(120, 190, 150, 255));
                return;
            }
            float draw = Next(), thick = Mathf.PerlinNoise(c.X * 0.09f + 11.3f, c.Z * 0.09f + 4.7f);
            switch (block)
            {
                case Block.Grass: Meadow(run, c, at, shade, draw, thick); return;
                case Block.Sand:
                case Block.Mud:
                    if (sky && NearWater(run, c) && draw < (block == Block.Mud ? 0.5f : 0.22f)) Cross(at, Reeds, 1.2f + Next() * 0.6f, 1.05f, shade, 0.25f, White);
                    else if (sky && block == Block.Sand && draw > 0.988f) Cross(at, DryBush, 0.8f + Next() * 0.4f, 1.1f, shade, 0.2f, White);
                    return;
                case Block.RedSand:
                case Block.Clay:
                    if (sky && draw > 0.98f) Cross(at, DryBush, 0.8f + Next() * 0.4f, 1.1f, shade, 0.2f, White);
                    return;
                case Block.Moss:
                    if (sky)
                    {
                        if (draw < 0.3f) Cross(at, Fern, 0.7f + Next() * 0.4f, 1.1f, shade, 0.25f, White);
                        else if (draw < 0.65f) Cross(at, 1 + (int)(Next() * 1.99f), 0.35f + Next() * 0.3f, 0.95f, shade, 0.3f, new Color32(214, 236, 170, 255));
                        return;
                    }
                    if (draw < thick * 0.55f) Cross(at, CaveFern, 0.6f + Next() * 0.7f, 1.2f, shade, 0.25f, White, 0.12f);
                    else if (draw < thick * 0.95f) Cross(at, 1 + (int)(Next() * 1.99f), 0.35f + Next() * 0.35f, 0.95f, shade, 0.3f, new Color32(190, 240, 170, 255));
                    else if (draw > 0.965f) Cross(at, Sprouts, 0.55f + Next() * 0.4f, 0.7f, shade, 0.25f, new Color32(255, 236, 150, 255), 0.9f);
                    return;
                case Block.MossStone:
                    if (!sky && draw < 0.16f) Cross(at, CaveFern, 0.5f + Next() * 0.5f, 1.1f, shade, 0.25f, White, 0.12f);
                    return;
                case Block.Mycelium:
                    if (draw < 0.1f + thick * 0.35f)
                        Cross(at, Sprouts, 0.4f + Next() * 0.75f, 0.8f, shade, 0.3f, Mathf.PerlinNoise(c.X * 0.05f, c.Z * 0.05f + 20f) < 0.55f ? White : new Color32(255, 150, 220, 255), 1f);
                    return;
                case Block.Amethyst:
                    if (!sky && draw < 0.17f) Cross(at, Shards, 0.5f + Next() * 0.9f, 0.9f, shade, 0.2f, White, 0.75f, 0f);
                    return;
                case Block.Frost:
                    if (!sky && draw < 0.2f) Cross(at, Shards, 0.4f + Next() * 0.6f, 0.8f, shade, 0.2f, new Color32(120, 220, 255, 255), 0.6f, 0f);
                    return;
                case Block.Snow:
                    if (sky && draw > 0.985f) Cross(at, DryBush, 0.6f + Next() * 0.4f, 0.9f, shade, 0.2f, new Color32(200, 205, 215, 255));
                    else if (!sky && draw > 0.95f) Cross(at, Shards, 0.3f + Next() * 0.5f, 0.7f, shade, 0.2f, new Color32(140, 230, 255, 255), 0.45f, 0f);
                    return;
                case Block.Ash:
                    if (sky) return;
                    if (draw < 0.045f + thick * 0.05f) Cross(at, EmberFlower, 0.55f + Next() * 0.45f, 0.85f, shade, 0.25f, White, 0.85f);
                    else if (draw > 0.97f) Cross(at, DryBush, 0.6f + Next() * 0.5f, 1f, shade, 0.2f, new Color32(90, 80, 80, 255));
                    return;
            }
        }

        /// <summary>Blades over the brow of a step, and vines and roots down its side.</summary>
        static void Hang(Run run, Cell c, Block block, Vector3 at)
        {
            bool turf = block == Block.Grass || block == Block.Moss, leaves = block == Block.Leaves;
            if (!turf && !leaves) return;
            bool open = run.World.Get(c.Up) == Block.Air || !run.World.IsSolid(c.Up);
            foreach (Cell side in Cell.Sideways)
            {
                Cell front = c + side;
                if (run.World.IsSolid(front) || run.World.Water(front) > 0) continue;
                var outward = new Vector3(side.X, 0f, side.Z);
                Vector3 right = Vector3.Cross(Vector3.up, outward);
                Vector2 shade = Shade(run, front);
                Color32 tone = block == Block.Moss ? new Color32(214, 236, 150, 255) : White;
                // The sod of a block of turf has an edge of its own, made of cubes.
                if (block == Block.Moss && open) Drape(at + outward * 0.49f + Vector3.up * 0.505f, right * 1.06f, Vector3.down * (0.36f + Next() * 0.1f) + outward * 0.1f, Fringe, shade, tone, false);
                bool deep = !run.World.IsSolid(front.Down);
                float draw = Next();
                if (turf && open && deep && draw < 0.17f)
                    Drape(at + outward * 0.53f + Vector3.up * 0.45f, right * (0.8f + Next() * 0.2f), Vector3.down * (1.1f + Next() * 0.75f) + outward * 0.05f, draw < 0.05f ? FlowerVine : Vine, shade, tone, block == Block.Grass);
                else if (turf && open && deep && draw < 0.26f)
                    Drape(at + outward * 0.52f + Vector3.up * 0.15f, right * 0.8f, Vector3.down * (0.8f + Next() * 0.5f) + outward * 0.06f, DeadRoots, shade, White, false);
                else if (leaves && deep && draw < 0.05f)
                    Drape(at + outward * 0.5f + Vector3.down * 0.3f, right * 0.9f, Vector3.down * (0.9f + Next() * 1.1f), Vine, shade, White, true);
            }
        }

        /// <summary>A picture that hangs down from its upper edge.</summary>
        static void Drape(Vector3 at, Vector3 right, Vector3 down, int picture, Vector2 shade, Color32 colour, bool green)
        {
            int first = Roots.Count;
            Vector3 outward = Vector3.Cross(right, Vector3.up).normalized;
            for (int i = 0; i < 4; i++)
            {
                float u = i == 1 || i == 2 ? 1f : 0f, v = i >= 2 ? 1f : 0f;
                Vector3 reach = right * (u - 0.5f) + down * (1f - v);
                Roots.Add(at);
                Normals.Add((Vector3.up * 0.75f - outward * 0.65f).normalized);
                Uvs.Add(Place(picture, u, v));
                Reaches.Add(new Vector4(reach.x, reach.y, reach.z, v > 0f ? 0f : Mathf.Min(-down.y * 0.4f, 0.7f)));
                Shades.Add(new Vector4(shade.x, shade.y, -1f, green ? 1f : 0f));
                Colours.Add(colour);
            }
            Around(first);
        }

        /// <summary>A corner of a picture on the sheet.</summary>
        static Vector2 Place(int picture, float u, float v)
        {
            // Pictures of the first row stand below, as the only row of the old sheet does.
            v = Mathf.Lerp(0.004f, 0.985f, v);
            if (sculpted) v = (v + picture / Pictures) * 0.5f;
            return new Vector2((picture % Pictures + Mathf.Lerp(0.004f, 0.996f, u)) / Pictures, v);
        }

        static void Around(int first)
        {
            Corners.Add(first);
            Corners.Add(first + 2);
            Corners.Add(first + 1);
            Corners.Add(first);
            Corners.Add(first + 3);
            Corners.Add(first + 2);
        }

        static bool NearWater(Run run, Cell c)
        {
            foreach (Cell side in Cell.Sideways)
                if (run.World.Water(c + side) > 0 || run.World.Water(c + side + new Cell(0, -1, 0)) > 0 || run.World.Water(c + new Cell(side.X * 2, 0, side.Z * 2)) > 0) return true;
            return false;
        }

        static void Meadow(Run run, Cell c, Vector3 at, Vector2 shade, float draw, float thick)
        {
            // Thick in some places and bare in others; flowers keep together by colour.
            float flowers = Mathf.PerlinNoise(c.X * 0.06f + 71.3f, c.Z * 0.06f + 34.7f), many = 0.13f, ferns = 0.05f, high = 1f;
            if (run.World.Endless)
                switch (run.World.Land.BiomeAt(c.X, c.Z))
                {
                    case Biome.Meadow: many = 0.2f; flowers += 0.12f; high = 1.15f; break;
                    case Biome.Blossom: many = 0.18f; flowers += 0.1f; break;
                    case Biome.Forest: ferns = 0.16f; many = 0.08f; break;
                    case Biome.Taiga: ferns = 0.22f; many = 0.05f; high = 0.8f; break;
                    case Biome.Swamp: many = 0.03f; high = 1.3f; break;
                    case Biome.Snow:
                    case Biome.Peaks: many = 0.08f; thick *= 0.7f; high = 0.7f; break;
                }
            if (draw < many * Mathf.Clamp01(flowers * 4f - 1.9f))
                Cross(at, Flower + (int)(Mathf.PerlinNoise(c.X * 0.025f, c.Z * 0.025f + 50f) * 8f + Next() * 1.2f) % 3, 0.75f + Next() * 0.2f, 0.75f, shade, 0.3f, White);
            else if (sculpted && draw < many * 0.4f + 0.02f) Cross(at, Daisies, 0.45f + Next() * 0.2f, 0.8f, shade, 0.3f, White);
            else if (draw < 0.15f + ferns && thick > 0.75f - ferns * 4f) Cross(at, Fern, 0.75f + Next() * 0.35f, 1.1f, shade, 0.25f, White, 0f, 1f, true);
            else if (draw < 0.15f + thick * 1.05f)
            {
                high *= 0.35f + thick * 0.5f + Next() * 0.2f;
                Cross(at, (int)(Next() * 2.99f), high, 0.95f, shade, 0.3f, White, 0f, 1f, true);
                if (thick > 0.5f) Cross(at, 1 + (int)(Next() * 1.99f), high * 0.75f, 0.9f, shade, 0.42f, White, 0f, 1f, true);
            }
        }

        static bool Bamboo(World world, Cell c)
        {
            if (world.IsCane(c.Down)) return true;
            foreach (Cell side in Cell.Sideways)
                if (world.IsCane(c + side)) return true;
            return false;
        }

        static void Crown(Run run, Cell c, Block block, Vector3 at, bool near)
        {
            Cell? open = null;
            Vector3 outward = Vector3.zero;
            foreach (Cell side in Cell.Neighbours)
            {
                if (run.World.IsSolid(c + side)) continue;
                open = c + side;
                outward += new Vector3(side.X, side.Y, side.Z);
            }
            if (!open.HasValue) return;
            Vector2 shade = Shade(run, open.Value);
            float turn = Next() * 90f, size = 1.6f + Next() * 0.4f, tone = Next();
            int picture = block == Block.Leaves ? Sprig : block == Block.Needles ? NeedleSprig : PaleSprig;
            Color32 colour = block == Block.Blossom ? Color32.Lerp(new Color32(238, 150, 186, 255), new Color32(255, 226, 238, 255), tone)
                : block == Block.GoldLeaves ? Color32.Lerp(new Color32(222, 130, 22, 255), new Color32(255, 214, 84, 255), tone) : White;
            bool green = block == Block.Leaves;
            switch (block)
            {
                // The old sheet has no pictures for these, so there they borrow.
                case Block.RedLeaves:
                    if (sculpted) picture = MapleSprig;
                    colour = sculpted ? Color32.Lerp(White, new Color32(255, 206, 150, 255), tone) : Color32.Lerp(new Color32(190, 44, 26, 255), new Color32(255, 140, 60, 255), tone);
                    break;
                case Block.AcaciaLeaves:
                    if (sculpted) picture = AcaciaSprig;
                    colour = sculpted ? White : Color32.Lerp(new Color32(120, 140, 40, 255), new Color32(180, 190, 80, 255), tone);
                    break;
                case Block.PalmLeaves:
                    picture = sculpted ? Frond : Sprig;
                    green = !sculpted;
                    size *= 1.15f;
                    break;
                case Block.Leaves:
                    if (!sculpted || !Bamboo(run.World, c)) break;
                    picture = CaneSprig;
                    green = false;
                    break;
            }
            if (near)
            {
                // The sides have leaves of their own. Twigs only round off the edges, or one would see them cut through the sides.
                // Flowers need none.
                if (outward.sqrMagnitude < 1.5f || block == Block.Blossom) return;
                Quaternion away = Quaternion.LookRotation(outward);
                for (int i = 0; i < 2; i++)
                {
                    Quaternion look = away * Quaternion.Euler(Next() * 24f - 12f, Next() * 24f - 12f, turn + i * 80f);
                    Quad(at + outward.normalized * (0.5f + 0.06f * i), look * Vector3.right * (size * 0.62f), look * Vector3.up * (size * 0.62f), -0.5f, picture, shade, 0.5f, 0.5f, colour, 0f, green);
                }
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                Quaternion look = Quaternion.Euler(Next() * 30f - 15f, turn + i * 60f, Next() * 360f);
                Quad(at, look * Vector3.right * size, look * Vector3.up * size, -0.5f, picture, shade, 0.5f, 0.5f, colour, 0f, green);
            }
        }

        static Vector2 Shade(Run run, Cell c) => new Vector2(run.Light.Sky(c) / (float)LightMap.Max, run.Light.Lamp(c) / (float)LightMap.Max);

        static void Cross(Vector3 at, int picture, float high, float wide, Vector2 shade, float aside, Color32 colour, float glow = 0f, float sway = 1f, bool green = false)
        {
            at += new Vector3((Next() - 0.5f) * 2f * aside, -0.02f, (Next() - 0.5f) * 2f * aside);
            float turn = Next() * 90f;
            for (int i = 0; i < 2; i++) Quad(at, Quaternion.Euler(0f, turn + i * 90f, 0f) * Vector3.right * wide, Vector3.up * high, 0f, picture, shade, 0f, sway, colour, glow, green);
        }

        static void Quad(Vector3 at, Vector3 right, Vector3 up, float from, int picture, Vector2 shade, float swayLow, float swayHigh, Color32 colour, float glow, bool green)
        {
            int first = Roots.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i == 1 || i == 2 ? 1f : 0f, v = i >= 2 ? 1f : 0f;
                Vector3 reach = right * (u - 0.5f) + up * (v + from);
                Roots.Add(at);
                // Lit like the ground below it, a little rounded.
                Normals.Add((Vector3.up + reach.normalized * 0.45f).normalized);
                Uvs.Add(Place(picture, u, v));
                // Below zero for leaves: the crown of a tree is seen from further away than grass.
                Reaches.Add(new Vector4(reach.x, reach.y, reach.z, from < 0f ? -0.5f : v > 0f ? swayHigh : swayLow));
                Shades.Add(new Vector4(shade.x, shade.y, glow, green ? 1f : 0f));
                Colours.Add(colour);
            }
            Around(first);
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
            mesh.SetColors(Colours);
            mesh.SetTriangles(Corners, 0);
            // The corners reach out of their roots.
            Bounds bounds = mesh.bounds;
            bounds.Expand(2.5f);
            mesh.bounds = bounds;
        }
    }
}
