using System;
using System.Collections.Generic;

namespace Glubina.Core
{
    /// <summary>
    /// Shortest ways to the hunted player from everywhere around. Going through a wall is allowed
    /// but costly, so attackers walk through a gap when there is one and break in when there is not.
    /// The map is rebuilt a little at a time after the land changes or the player
    /// has moved on; until then the old one leads to where the player was.
    /// </summary>
    public sealed class Paths
    {
        public const int Radius = 44;
        const int Below = 20, Above = 20, Moved = 2;
        /// <summary>Dearer ways are not looked for.</summary>
        const int Dearest = 2600;
        const int StepCost = 10, MaxDrop = 5, Never = int.MaxValue, Buckets = 1024;

        readonly World world;
        const int SizeX = 2 * Radius + 1, SizeY = Below + Above + 1;
        /// <summary>The map in use and the one being built lie around different places.</summary>
        Cell corner, buildingCorner, target;
        int[] ready, building;
        readonly List<int>[] buckets = new List<int>[Buckets];
        int current, waiting;
        bool stale = true, working;

        int wary;
        /// <summary>What stepping on spikes costs those who know about them.</summary>
        internal int Wary
        {
            get => wary;
            set
            {
                if (wary != value) stale = true;
                wary = value;
            }
        }

        /// <summary>Tells whether spikes lie hidden: nobody goes round what cannot be seen.</summary>
        internal Func<Cell, bool> Hidden = c => false;
        internal void Forget() => stale = true;

        public Paths(World world)
        {
            this.world = world;
            ready = new int[SizeX * SizeY * SizeX];
            building = new int[ready.Length];
            for (int i = 0; i < ready.Length; i++) ready[i] = Never;
            for (int i = 0; i < Buckets; i++) buckets[i] = new List<int>();
            world.Changed += (c, old, now) =>
            {
                bool spikes = wary > 0 && (old == Block.Spikes || now == Block.Spikes);
                if ((spikes || Blocks.IsSolid(old) != Blocks.IsSolid(now) || Blocks.IsShape(old) || Blocks.IsShape(now) || now == Block.Glazing) && IndexOf(c, buildingCorner) >= 0) stale = true;
            };
        }

        static int IndexOf(Cell c, Cell corner)
        {
            int x = c.X - corner.X, y = c.Y - corner.Y, z = c.Z - corner.Z;
            if ((uint)x >= SizeX || (uint)y >= SizeY || (uint)z >= SizeX) return -1;
            return x + SizeX * (y + SizeY * z);
        }

        Cell CellOf(int i) => buildingCorner + new Cell(i % SizeX, i / SizeX % SizeY, i / (SizeX * SizeY));

        /// <summary>Cost of the solid block in a cell, 0 when free, <see cref="Never"/> when it cannot be broken.</summary>
        int Wall(Cell c)
        {
            Block block = world.Get(c);
            if (!world.IsSolid(c)) return 0;
            if (block == Block.Hearth || block == Block.Bedrock || block == Block.Vault || block == Block.Heart || block == Block.Site) return Never;
            return 40 + (int)(world.Hardness(c) * 60f);
        }

        /// <summary>Cost of moving one step, or <see cref="Never"/>.</summary>
        int Cost(Cell from, Cell to)
        {
            if (!world.Bears(to)) return Never;
            int rise = to.Y - from.Y;
            int a = Wall(to), b = Wall(to.Up), c = rise > 0 ? Wall(from.Up.Up) : 0;
            if (a == Never || b == Never || c == Never) return Never;
            for (int y = to.Y + 2; y <= from.Y + 1; y++)
                if (world.IsSolid(new Cell(to.X, y, to.Z))) return Never;
            return StepCost + (wary > 0 && world.Get(to) == Block.Spikes && !Hidden(to) ? wary : 0) + a + b + c + (rise > 0 ? 4 : 0);
        }

        /// <summary>Keeps the map up to date, looking at no more than <paramref name="cells"/> cells.</summary>
        public void Work(Cell prey, int cells)
        {
            if (!working)
            {
                if (!stale && Generator.Between(prey, target) <= Moved) return;
                target = prey;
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
                        int fi = IndexOf(from, buildingCorner);
                        if (fi < 0 || !world.Bears(from)) continue;
                        int cost = Cost(from, to);
                        if (cost == Never || current + cost > Dearest || building[fi] <= current + cost) continue;
                        Offer(fi, current + cost);
                    }
            }
            if (waiting > 0) return;
            working = false;
            (ready, building) = (building, ready);
            corner = buildingCorner;
        }

        void Begin()
        {
            stale = false;
            working = true;
            current = waiting = 0;
            for (int i = 0; i < building.Length; i++) building[i] = Never;
            buildingCorner = target + new Cell(-Radius, -Below, -Radius);
            if (world.Bears(target)) Offer(IndexOf(target, buildingCorner), 0);
            foreach (Cell side in Cell.Sideways)
                for (int rise = -1; rise <= 1; rise++)
                {
                    Cell c = target + side + new Cell(0, rise, 0);
                    if (world.Bears(c) && Wall(c) == 0 && Wall(c.Up) == 0) Offer(IndexOf(c, buildingCorner), 0);
                }
            // On top of a pillar: the way leads to its foot.
            foreach (Cell side in Cell.Sideways)
            {
                Cell c = target + side;
                if (Wall(c) != 0) continue;
                while (c.Y > target.Y - Below + 1 && !world.Bears(c)) c = c.Down;
                if (c.Y < target.Y - 1 && world.Bears(c)) Offer(IndexOf(c, buildingCorner), 30);
            }
        }

        void Offer(int i, int cost)
        {
            if (building[i] <= cost) return;
            building[i] = cost;
            buckets[cost % Buckets].Add(i);
            waiting++;
        }

        /// <summary>Cost of the way from here to the player, or <see cref="int.MaxValue"/> when unknown.</summary>
        public int Far(Cell from)
        {
            int i = IndexOf(from, corner);
            return i < 0 ? Never : ready[i];
        }

        /// <summary>The next free step that leads away from the player, or false in a dead end.</summary>
        internal bool Away(Cell from, out Cell next)
        {
            next = from;
            int most = Far(from);
            if (most == Never) return false;
            foreach (Cell side in Cell.Sideways)
                for (int rise = 1; rise >= -3; rise--)
                {
                    Cell to = from + side + new Cell(0, rise, 0);
                    int far = Far(to);
                    if (far == Never || far <= most || world.IsSolid(to) || world.IsSolid(to.Up) || (rise > 0 && world.IsSolid(from.Up.Up)) || Cost(from, to) == Never) continue;
                    most = far;
                    next = to;
                }
            return !next.Equals(from);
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
                    int i = IndexOf(to, corner);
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
