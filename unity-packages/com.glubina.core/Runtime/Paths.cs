using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// Shortest ways to the Hearth from everywhere around the camp. Going through a wall is allowed
    /// but costly, so attackers walk through a gap when there is one and break in when there is not.
    /// The map is rebuilt a little at a time after the land changes.
    /// </summary>
    public sealed class Paths
    {
        public const int Radius = 46;
        const int Below = 14, Above = 22;
        const int StepCost = 10, MaxDrop = 5, Never = int.MaxValue, Buckets = 1024;

        readonly World world;
        readonly Cell corner;
        readonly int sizeX, sizeY, sizeZ;
        int[] ready, building;
        readonly List<int>[] buckets = new List<int>[Buckets];
        int current, waiting;
        bool stale = true, working;

        public Paths(World world)
        {
            this.world = world;
            Cell h = world.Hearth;
            int x0 = Math.Max(0, h.X - Radius), z0 = Math.Max(0, h.Z - Radius), y0 = Math.Max(1, h.Y - Below);
            corner = new Cell(x0, y0, z0);
            sizeX = Math.Min(world.SizeX, h.X + Radius + 1) - x0;
            sizeZ = Math.Min(world.SizeZ, h.Z + Radius + 1) - z0;
            sizeY = Math.Min(world.SizeY - 2, h.Y + Above) - y0;
            ready = new int[sizeX * sizeY * sizeZ];
            building = new int[ready.Length];
            for (int i = 0; i < ready.Length; i++) ready[i] = Never;
            for (int i = 0; i < Buckets; i++) buckets[i] = new List<int>();
            world.Changed += (c, old, now) =>
            {
                if (Blocks.IsSolid(old) != Blocks.IsSolid(now) && IndexOf(c) >= 0) stale = true;
            };
        }

        int IndexOf(Cell c)
        {
            int x = c.X - corner.X, y = c.Y - corner.Y, z = c.Z - corner.Z;
            if ((uint)x >= (uint)sizeX || (uint)y >= (uint)sizeY || (uint)z >= (uint)sizeZ) return -1;
            return x + sizeX * (y + sizeY * z);
        }

        Cell CellOf(int i) => corner + new Cell(i % sizeX, i / sizeX % sizeY, i / (sizeX * sizeY));

        /// <summary>Cost of the solid block in a cell, 0 when free, <see cref="Never"/> when it cannot be broken.</summary>
        int Wall(Cell c)
        {
            Block block = world.Get(c);
            if (!Blocks.IsSolid(block)) return 0;
            if (block == Block.Hearth || block == Block.Bedrock) return Never;
            return 40 + (int)(Blocks.Info(block).Hardness * 60f);
        }

        /// <summary>Cost of moving one step, or <see cref="Never"/>.</summary>
        int Cost(Cell from, Cell to)
        {
            if (!world.IsSolid(to.Down)) return Never;
            int rise = to.Y - from.Y;
            int a = Wall(to), b = Wall(to.Up), c = rise > 0 ? Wall(from.Up.Up) : 0;
            if (a == Never || b == Never || c == Never) return Never;
            for (int y = to.Y + 2; y <= from.Y + 1; y++)
                if (world.IsSolid(new Cell(to.X, y, to.Z))) return Never;
            return StepCost + a + b + c + (rise > 0 ? 4 : 0);
        }

        /// <summary>Continues the rebuild, looking at no more than <paramref name="cells"/> cells.</summary>
        public void Work(int cells)
        {
            if (!working)
            {
                if (!stale) return;
                Begin();
            }
            while (waiting > 0 && cells > 0)
            {
                List<int> bucket = buckets[current % Buckets];
                if (bucket.Count == 0)
                {
                    current++;
                    continue;
                }
                int i = bucket[bucket.Count - 1];
                bucket.RemoveAt(bucket.Count - 1);
                waiting--;
                if (building[i] != current) continue;
                cells--;
                Cell to = CellOf(i);
                foreach (Cell side in Cell.Sideways)
                    for (int rise = -1; rise <= MaxDrop; rise++)
                    {
                        Cell from = to + side + new Cell(0, rise, 0);
                        int fi = IndexOf(from);
                        if (fi < 0 || !world.IsSolid(from.Down)) continue;
                        int cost = Cost(from, to);
                        if (cost == Never || building[fi] <= current + cost) continue;
                        Offer(fi, current + cost);
                    }
            }
            if (waiting > 0) return;
            working = false;
            (ready, building) = (building, ready);
        }

        void Begin()
        {
            stale = false;
            working = true;
            current = waiting = 0;
            for (int i = 0; i < building.Length; i++) building[i] = Never;
            foreach (Cell side in Cell.Sideways)
                for (int rise = -1; rise <= 1; rise++)
                {
                    Cell c = world.Hearth + side + new Cell(0, rise, 0);
                    if (IndexOf(c) >= 0 && world.IsSolid(c.Down)) Offer(IndexOf(c), 0);
                }
        }

        void Offer(int i, int cost)
        {
            building[i] = cost;
            buckets[cost % Buckets].Add(i);
            waiting++;
        }

        /// <summary>Cost of the way from here to the Hearth, or <see cref="int.MaxValue"/> when unknown.</summary>
        public int Far(Cell from)
        {
            int i = IndexOf(from);
            return i < 0 ? Never : ready[i];
        }

        /// <summary>The next cell on the way, or false when no way is known from here.</summary>
        public bool Next(Cell from, out Cell next)
        {
            next = from;
            int best = Never;
            foreach (Cell side in Cell.Sideways)
                for (int rise = 1; rise >= -MaxDrop; rise--)
                {
                    Cell to = from + side + new Cell(0, rise, 0);
                    int i = IndexOf(to);
                    if (i < 0 || ready[i] == Never) continue;
                    int cost = Cost(from, to);
                    if (cost == Never || ready[i] + cost >= best) continue;
                    best = ready[i] + cost;
                    next = to;
                }
            return best != Never;
        }
    }
}
