using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// One stretch of land of a kind, from border to border: this desert, not all deserts. Most stretches are empty, some
    /// have a town, and only a wide one may have two.
    /// </summary>
    public sealed class Patch
    {
        internal const int Step = 32;
        public const int MostTowns = 2;

        public readonly Biome Biome;
        internal readonly HashSet<(int x, int z)> Cells;
        /// <summary>The first of its cells, the same wherever one begins to look.</summary>
        internal readonly (int x, int z) First;
        /// <summary>Squares of the grid of towns that belong to it.</summary>
        internal HashSet<(int x, int z)> Peopled;

        internal Patch(Biome biome, HashSet<(int x, int z)> cells)
        {
            (Biome, Cells) = (biome, cells);
            First = (int.MaxValue, int.MaxValue);
            foreach (var c in cells)
                if (c.z < First.z || c.z == First.z && c.x < First.x) First = c;
        }

        /// <summary>How long a side would be if it were a square, in metres.</summary>
        public float Across => (float)Math.Sqrt(Cells.Count) * Step;
    }

    public sealed partial class Land
    {
        /// <summary>No stretch seen so far had a quarter of that. It only keeps a freak of the noise from taking for ever.</summary>
        const int MostCells = 4000;
        /// <summary>Towns of two stretches do not stand closer: the luckier one stays.</summary>
        internal const float TownsApart = 480f;

        readonly ConcurrentDictionary<(int x, int z), Patch> patches = new ConcurrentDictionary<(int, int), Patch>();

        Biome BiomeOf((int x, int z) cell) => Wild(cell.x * Patch.Step + Patch.Step / 2, cell.z * Patch.Step + Patch.Step / 2).Biome;

        /// <summary>The stretch of land a place belongs to, or null for a scrap between two of them.</summary>
        public Patch PatchAt(int x, int z, Biome biome)
        {
            int cx = Floor(x, Patch.Step), cz = Floor(z, Patch.Step);
            if (BiomeOf((cx, cz)) == biome) return PatchOf((cx, cz), biome);
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (BiomeOf((cx + dx, cz + dz)) == biome) return PatchOf((cx + dx, cz + dz), biome);
            return null;
        }

        Patch PatchOf((int x, int z) from, Biome biome)
        {
            if (patches.TryGetValue(from, out Patch known)) return known;
            var cells = new HashSet<(int x, int z)> { from };
            var next = new Queue<(int x, int z)>();
            next.Enqueue(from);
            while (next.Count > 0 && cells.Count < MostCells)
            {
                var (x, z) = next.Dequeue();
                foreach (var side in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
                    if (!cells.Contains(side) && BiomeOf(side) == biome)
                    {
                        cells.Add(side);
                        next.Enqueue(side);
                    }
            }
            var patch = new Patch(biome, cells);
            patch.Peopled = Choose(patch);
            foreach (var c in cells) patches[c] = patch;
            return patch;
        }

        /// <summary>Which places of a stretch have towns: none to two of them, by luck and by how wide it is.</summary>
        HashSet<(int x, int z)> Choose(Patch patch)
        {
            var chosen = new HashSet<(int x, int z)>();
            float across = patch.Across, luck = Luck(320, patch.First.x, 0, patch.First.z), some = 0.2f + 0.5f * Rise(across, 100f, 450f);
            int count = luck > some ? 0 : across > 330f && luck < some * 0.3f ? Patch.MostTowns : 1;
            if (count == 0) return chosen;
            var asked = new HashSet<(int x, int z)>();
            var found = new List<(float luck, TownSite site)>();
            // A place may lie a little beyond the last cell.
            foreach (var (x, z) in patch.Cells)
            for (int dz = -1; dz <= 1; dz += 2)
            for (int dx = -1; dx <= 1; dx += 2)
            {
                var square = (Floor((x + dx) * Patch.Step + Patch.Step / 2, TownStep), Floor((z + dz) * Patch.Step + Patch.Step / 2, TownStep));
                if (!asked.Add(square) || !(SiteIn(square.Item1, square.Item2) is TownSite site) || site.Biome != patch.Biome || !Holds(patch, site)) continue;
                found.Add((Luck(321, site.GridX, 0, site.GridZ), site));
            }
            found.Sort((a, b) => a.luck.CompareTo(b.luck));
            for (int i = 0; i < Math.Min(count, found.Count); i++) chosen.Add((found[i].site.GridX, found[i].site.GridZ));
            return chosen;
        }

        bool Holds(Patch patch, TownSite site)
        {
            int cx = Floor(site.Cell.X, Patch.Step), cz = Floor(site.Cell.Z, Patch.Step);
            if (BiomeOf((cx, cz)) == site.Biome) return patch.Cells.Contains((cx, cz));
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (BiomeOf((cx + dx, cz + dz)) == site.Biome) return patch.Cells.Contains((cx + dx, cz + dz));
            return false;
        }

        /// <summary>The stretch of land the middle of a town stands in, or null.</summary>
        public Patch PatchOf(TownSite site) => PatchAt(site.Cell.X, site.Cell.Z, site.Biome);

        /// <summary>Whether people have always lived in a place.</summary>
        bool IsPeopled(TownSite site)
        {
            Patch patch = PatchOf(site);
            if (patch == null || !patch.Peopled.Contains((site.GridX, site.GridZ))) return false;
            float luck = Luck(321, site.GridX, 0, site.GridZ);
            const int far = (int)TownsApart / TownStep + 1;
            for (int z = site.GridZ - far; z <= site.GridZ + far; z++)
            for (int x = site.GridX - far; x <= site.GridX + far; x++)
            {
                if (x == site.GridX && z == site.GridZ || !(SiteIn(x, z) is TownSite other) || Luck(321, x, 0, z) >= luck) continue;
                float dx = other.Cell.X - site.Cell.X, dz = other.Cell.Z - site.Cell.Z;
                if (dx * dx + dz * dz >= TownsApart * TownsApart) continue;
                Patch beside = PatchOf(other);
                if (beside != null && beside.First != patch.First && beside.Peopled.Contains((x, z))) return false;
            }
            return true;
        }
    }
}
