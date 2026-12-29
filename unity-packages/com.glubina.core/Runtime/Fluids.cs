using System;
using System.Collections.Generic;
using System.IO;

namespace Glubina.Core
{
    /// <summary>
    /// Water and gas. Both keep their amount: water runs down and levels out, gas does the same upside down.
    /// Thin puddles dry up and thin gas scatters. Only what moves takes any time.
    /// </summary>
    public sealed class Fluids
    {
        /// <summary>Gas this thick burns.</summary>
        public const int Burns = 2;
        const float WaterEvery = 0.1f, GasEvery = 0.2f, PumpEvery = 0.25f;
        /// <summary>Cells at most in one step, how far along a line levels are compared, cells in one fire.</summary>
        const int AtOnce = 1600, Along = 10, MostBurnt = 900;
        const int PumpTakes = 10, PumpCells = 2500, Hose = 8, PumpAir = 700;
        const float DriesUp = 0.03f, Scatters = 0.06f;

        readonly World world;
        readonly LightMap light;
        readonly Random random = new Random(11);
        readonly Moving water = new Moving(), gas = new Moving();
        readonly List<Pump> pumps = new List<Pump>();
        readonly Queue<Cell> open = new Queue<Cell>();
        readonly HashSet<Cell> seen = new HashSet<Cell>();
        readonly List<Cell> found = new List<Cell>();
        float waterIn, gasIn, pumpIn;

        public sealed class Pump
        {
            public readonly Cell Cell;
            /// <summary>Whether it has something to drink right now.</summary>
            public bool Working { get; internal set; }
            internal Pump(Cell cell) => Cell = cell;
        }

        sealed class Moving
        {
            public readonly Queue<Cell> Next = new Queue<Cell>();
            public readonly HashSet<Cell> Waiting = new HashSet<Cell>();

            public void Add(Cell c)
            {
                if (Waiting.Add(c)) Next.Enqueue(c);
            }

            public Cell Take()
            {
                Cell c = Next.Dequeue();
                Waiting.Remove(c);
                return c;
            }
        }

        /// <summary>Tells whether a pump is switched off.</summary>
        internal Func<Cell, bool> Stopped;

        public IReadOnlyList<Pump> Pumps => pumps;
        /// <summary>Cells that are still about to change.</summary>
        internal int Restless => water.Next.Count + gas.Next.Count;

        /// <summary>Raised when water has put out a torch.</summary>
        internal event Action<Cell> Drowned;
        /// <summary>Raised when gas has burnt: the cells with what each held, and the sum. The gas is gone already.</summary>
        internal event Action<List<(Cell cell, int gas)>, int> Burnt;

        public Fluids(World world, LightMap light)
        {
            this.world = world;
            this.light = light;
            world.Follow(block => block == Block.Pump, (c, block) => pumps.Add(new Pump(c)), gone => pumps.RemoveAll(p => gone(p.Cell)));
            world.Changed += (c, old, now) =>
            {
                if (old == Block.Pump) pumps.RemoveAll(p => p.Cell.Equals(c));
                if (now == Block.Pump) pumps.Add(new Pump(c));
                Wake(c);
            };
            world.Flowed += Wake;
        }

        void Wake(Cell c)
        {
            WakeOne(c);
            foreach (Cell side in Cell.Neighbours) WakeOne(c + side);
        }

        void WakeOne(Cell c)
        {
            if (!world.Contains(c)) return;
            if (world.Water(c) > 0) water.Add(c);
            if (world.Gas(c) > 0) gas.Add(c);
        }

        public void Tick(float seconds)
        {
            if ((waterIn -= seconds) <= 0f)
            {
                waterIn = WaterEvery;
                for (int left = Math.Min(AtOnce, water.Next.Count); left > 0; left--) Run(water.Take());
            }
            if ((gasIn -= seconds) <= 0f)
            {
                gasIn = GasEvery;
                for (int left = Math.Min(AtOnce, gas.Next.Count); left > 0; left--) Rise(gas.Take());
            }
            if (pumps.Count == 0 || (pumpIn -= seconds) > 0f) return;
            pumpIn = PumpEvery;
            foreach (Pump pump in pumps) Drink(pump);
        }

        bool Open(Cell c) => world.Contains(c) && !world.IsSolid(c);

        void Run(Cell c)
        {
            int level = world.Water(c);
            if (level == 0 || world.IsSolid(c)) return;
            Cell down = c.Down;
            if (Open(down))
            {
                int room = World.Full - world.Water(down);
                if (room > 0)
                {
                    int part = Math.Min(room, level);
                    Pour(down, part);
                    world.SetWater(c, level -= part);
                    if (level == 0) return;
                }
            }
            int first = random.Next(4);
            for (int k = 0; k < 4 && level > 0; k++)
            {
                Cell side = Cell.Sideways[(first + k) & 3], n = c + side;
                if (!Open(n)) continue;
                int there = world.Water(n);
                // Over a brink even the last drop goes.
                if (there < level && Open(n.Down) && world.Water(n.Down) < World.Full)
                {
                    int part = Math.Max(1, (level - there) / 2);
                    Pour(n, part);
                    world.SetWater(c, level -= part);
                    continue;
                }
                if (level - there >= 2)
                {
                    int part = (level - there) / 2;
                    Pour(n, part);
                    world.SetWater(c, level -= part);
                    continue;
                }
                // Nearly level here: is it lower further on?
                for (int far = 1; far < Along && there > 0; far++)
                {
                    n += side;
                    if (!Open(n)) break;
                    there = world.Water(n);
                    if (level - there < 2) continue;
                    Pour(n, 1);
                    world.SetWater(c, --level);
                    break;
                }
            }
            if (level != 1 || !world.IsSolid(down)) return;
            bool deeper = false;
            Cell? dry = null;
            foreach (Cell side in Cell.Sideways)
            {
                if (world.Water(c + side) > 1) deeper = true;
                else if (Open(c + side) && world.Water(c + side) == 0) dry = c + side;
            }
            if (deeper)
            {
                // The rim of a puddle makes way for what stands behind it, or the puddle would never spread and dry.
                if (!dry.HasValue) return;
                Pour(dry.Value, 1);
                world.SetWater(c, 0);
                return;
            }
            if (random.NextDouble() < DriesUp) world.SetWater(c, 0);
            else water.Add(c);
        }

        void Pour(Cell c, int amount)
        {
            int level = world.Water(c) + amount;
            world.SetWater(c, level);
            if (level < 2 || world.Get(c) != Block.Torch) return;
            world.Set(c, Block.Air);
            Drowned?.Invoke(c);
        }

        // Gas stands on its head.
        void Rise(Cell c)
        {
            int level = world.Gas(c);
            if (level == 0 || world.IsSolid(c)) return;
            if (level >= Burns && Flame(c))
            {
                Ignite(c);
                return;
            }
            // Under the sky the wind takes it.
            if (light.Sky(c) > 4)
            {
                world.SetGas(c, 0);
                return;
            }
            if (Airy(c.Up))
            {
                int room = World.Full - world.Gas(c.Up);
                if (room > 0)
                {
                    int part = Math.Min(room, level);
                    world.SetGas(c.Up, world.Gas(c.Up) + part);
                    world.SetGas(c, level -= part);
                    if (level == 0) return;
                }
            }
            int first = random.Next(4);
            for (int k = 0; k < 4 && level > 0; k++)
            {
                Cell side = Cell.Sideways[(first + k) & 3], n = c + side;
                if (!Airy(n)) continue;
                int there = world.Gas(n);
                bool goesUp = there < level && Airy(n.Up) && world.Gas(n.Up) < World.Full;
                if (level - there < 2 && !goesUp)
                {
                    for (int far = 1; far < Along && there > 0; far++)
                    {
                        n += side;
                        if (!Airy(n)) break;
                        there = world.Gas(n);
                        if (level - there < 2) continue;
                        world.SetGas(n, there + 1);
                        world.SetGas(c, --level);
                        break;
                    }
                    continue;
                }
                int part = Math.Max(1, (level - there) / 2);
                world.SetGas(n, there + part);
                world.SetGas(c, level -= part);
            }
            if (level != 1) return;
            foreach (Cell side in Cell.Sideways)
                if (world.Gas(c + side) > 1) return;
            if (random.NextDouble() < Scatters) world.SetGas(c, 0);
            else gas.Add(c);
        }

        bool Airy(Cell c) => Open(c) && world.Water(c) < World.Full / 2;

        bool Flame(Cell c)
        {
            if (Fire(world.Get(c))) return true;
            foreach (Cell side in Cell.Neighbours)
                if (Fire(world.Get(c + side))) return true;
            return false;
        }

        static bool Fire(Block block) => block == Block.Torch || block == Block.Hearth;

        /// <summary>Sets fire to the gas within reach of a point. False when there is none.</summary>
        internal bool Ignite(float x, float y, float z, float reach)
        {
            int far = (int)Math.Ceiling(reach);
            var middle = new Cell((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            for (int cy = -far; cy <= far; cy++)
            for (int cz = -far; cz <= far; cz++)
            for (int cx = -far; cx <= far; cx++)
            {
                Cell c = middle + new Cell(cx, cy, cz);
                if (world.Gas(c) < Burns || Generator.Between(c, middle) > reach) continue;
                // Not through a wall.
                if (Sight.Find(world, x, y, z, c.X + 0.5f - x, c.Y + 0.5f - y, c.Z + 0.5f - z, Generator.Between(c, middle), out Cell hit, out _, true) && !hit.Equals(c)) continue;
                Ignite(c);
                return true;
            }
            return false;
        }

        void Ignite(Cell start)
        {
            var burnt = new List<(Cell, int)>();
            int sum = 0;
            seen.Clear();
            open.Clear();
            open.Enqueue(start);
            seen.Add(start);
            while (open.Count > 0 && burnt.Count < MostBurnt)
            {
                Cell c = open.Dequeue();
                int amount = world.Gas(c);
                if (amount == 0) continue;
                burnt.Add((c, amount));
                sum += amount;
                foreach (Cell side in Cell.Neighbours)
                    if (world.Gas(c + side) > 0 && seen.Add(c + side)) open.Enqueue(c + side);
            }
            foreach (var (cell, _) in burnt) world.SetGas(cell, 0);
            Burnt?.Invoke(burnt, sum);
        }

        void Drink(Pump pump)
        {
            if (Stopped != null && Stopped(pump.Cell))
            {
                pump.Working = false;
                return;
            }
            seen.Clear();
            open.Clear();
            found.Clear();
            // Its hose hangs down over a brink.
            foreach (Cell side in Cell.Neighbours)
            {
                Cell c = pump.Cell + side;
                for (int down = 0; down < Hose && Open(c) && world.Water(c) == 0; down++) c = c.Down;
                if (world.Water(c) > 0 && seen.Add(c)) open.Enqueue(c);
            }
            int top = 0;
            while (open.Count > 0 && found.Count < PumpCells)
            {
                Cell c = open.Dequeue();
                found.Add(c);
                top = Math.Max(top, c.Y);
                foreach (Cell side in Cell.Neighbours)
                    if (world.Water(c + side) > 0 && seen.Add(c + side)) open.Enqueue(c + side);
            }
            int left = PumpTakes;
            // From the surface, here and there, so that it sinks evenly.
            for (int y = top; found.Count > 0 && left > 0 && y > top - 3; y--)
            {
                int start = random.Next(found.Count);
                for (int k = 0; k < found.Count && left > 0; k++)
                {
                    Cell c = found[(start + k) % found.Count];
                    if (c.Y != y || world.Water(c) == 0) continue;
                    world.SetWater(c, world.Water(c) - 1);
                    left--;
                }
            }
            if (left == PumpTakes) left = Breathe(pump, left);
            pump.Working = left < PumpTakes;
        }

        int Breathe(Pump pump, int left)
        {
            seen.Clear();
            open.Clear();
            foreach (Cell side in Cell.Neighbours)
                if (Open(pump.Cell + side) && seen.Add(pump.Cell + side)) open.Enqueue(pump.Cell + side);
            for (int places = 0; open.Count > 0 && places < PumpAir && left > 0; places++)
            {
                Cell c = open.Dequeue();
                int part = Math.Min(left, world.Gas(c));
                if (part > 0)
                {
                    world.SetGas(c, world.Gas(c) - part);
                    left -= part;
                }
                foreach (Cell side in Cell.Neighbours)
                    if (Open(c + side) && seen.Add(c + side)) open.Enqueue(c + side);
            }
            return left;
        }

        internal void Write(BinaryWriter to)
        {
            foreach (Moving moving in new[] { water, gas })
            {
                to.Write(moving.Next.Count);
                foreach (Cell c in moving.Next) to.Write(c);
            }
        }

        internal void Read(BinaryReader from, int version)
        {
            foreach (Moving moving in new[] { water, gas })
                for (int left = from.ReadInt32(); left > 0; left--)
                    moving.Add(from.ReadPlace(world, version));
        }
    }

    public static partial class Generator
    {
        const int PondCells = 420, PoolCells = 1300;

        /// <summary>
        /// Ponds in the hollows of the land, flooded caves, and closed bubbles of water and gas in the rock.
        /// Everything lies at rest until someone digs into it. Small worlds stay dry.
        /// </summary>
        internal static void Wet(World world, int seed, Func<Cell, bool> avoid = null)
        {
            if (world.SizeX < 128) return;
            var random = new Random(unchecked(seed * 31 + 5));
            float share = world.SizeX * world.SizeZ / 65536f;
            int ground = Ground(world);
            var places = new List<Cell>();
            bool Bad(Cell c)
            {
                if (Between(c, world.Heart) < HallRadius + 9 || (avoid != null && avoid(c))) return true;
                foreach (Site site in world.Sites)
                    if (Between(site.Cell, c) < 11) return true;
                return false;
            }

            int ponds = (int)(16 * share), pools = (int)(110 * share);
            for (int attempt = 0; attempt < 700 * share && ponds > 0; attempt++)
            {
                int x = random.Next(6, world.SizeX - 6), z = random.Next(6, world.SizeZ - 6);
                if (FromCamp(world, x, z) < CampRadius + 12) continue;
                Cell c = TopCell(world, x, z);
                // Down the slope to the lowest place around.
                for (bool lower = true; lower;)
                {
                    lower = false;
                    foreach (Cell side in Cell.Sideways)
                    {
                        Cell n = TopCell(world, c.X + side.X, c.Z + side.Z);
                        if (n.Y >= c.Y || n.X < 4 || n.Z < 4 || n.X > world.SizeX - 5 || n.Z > world.SizeZ - 5) continue;
                        c = n;
                        lower = true;
                    }
                }
                if (c.Y < ground - 8 || places.Exists(p => Between(p, c) < 26) || !Basin(world, c, PondCells, 14, 4, Bad)) continue;
                places.Add(c);
                ponds--;
            }
            for (int attempt = 0; attempt < 9000 * share && pools > 0; attempt++)
            {
                var c = new Cell(random.Next(6, world.SizeX - 6), random.Next(8, ground - 12), random.Next(6, world.SizeZ - 6));
                if (world.IsSolid(c)) continue;
                while (!world.IsSolid(c.Down)) c = c.Down;
                if (places.Exists(p => Between(p, c) < 16) || !Basin(world, c, PoolCells, 12, 9, Bad)) continue;
                places.Add(c);
                pools--;
            }
            int bubbles = (int)(2200 * share);
            for (int i = 0; i < bubbles; i++)
            {
                // Most of them where people dig: not far from the camp.
                int around = random.Next(4) == 0 ? world.SizeX / 2 - 8 : 52;
                var c = new Cell(world.SizeX / 2 + random.Next(-around, around), random.Next(10, ground - 14), world.SizeZ / 2 + random.Next(-around, around));
                bool gas = LayerAt(world, c.Y) >= Layer.Stone && random.Next(5) < 3;
                if (!gas && LayerAt(world, c.Y) == Layer.Ember) continue;
                Bubble(world, c, 1.8f + (float)random.NextDouble() * (gas ? 1f : 1.6f), gas, seed, Bad);
            }
        }

        /// <summary>Tells of a place whether anything made by hand is near it.</summary>
        internal static Func<Cell, bool> LivedIn(World world, Cell player)
        {
            const int part = 8;
            var used = new HashSet<Cell> { new Cell(player.X / part, player.Y / part, player.Z / part), new Cell(world.Hearth.X / part, world.Hearth.Y / part, world.Hearth.Z / part) };
            world.Find(block => block == Block.Support || block == Block.Planks || block == Block.Torch || Blocks.IsTrap(block), (c, block) => used.Add(new Cell(c.X / part, c.Y / part, c.Z / part)));
            return c =>
            {
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                    if (used.Contains(new Cell(c.X / part + x, c.Y / part + y, c.Z / part + z))) return true;
                return false;
            };
        }

        /// <summary>Fills a hollow from a place on its floor as high as it goes without running over.</summary>
        internal static bool Basin(World world, Cell start, int most, int least, int deepest, Func<Cell, bool> bad)
        {
            List<Cell> best = null;
            for (int height = 0; height < deepest; height++)
            {
                List<Cell> cells = Below(world, start, start.Y + height, most, bad);
                if (cells == null) break;
                best = cells;
            }
            if (best == null || best.Count < least) return false;
            foreach (Cell c in best)
            {
                if (world.Get(c) != Block.Air) world.Set(c, Block.Air);
                world.SetWater(c, World.Full);
            }
            return true;
        }

        static List<Cell> Below(World world, Cell start, int level, int most, Func<Cell, bool> bad)
        {
            var cells = new List<Cell> { start };
            var seen = new HashSet<Cell> { start };
            for (int i = 0; i < cells.Count; i++)
            {
                Cell c = cells[i];
                if (cells.Count > most || world.Water(c) > 0 || c.X < 2 || c.Z < 2 || c.X > world.SizeX - 3 || c.Z > world.SizeZ - 3) return null;
                Block block = world.Get(c);
                if ((block != Block.Air && !Blocks.IsPlant(block)) || bad(c)) return null;
                foreach (Cell side in Cell.Neighbours)
                {
                    Cell n = c + side;
                    if (n.Y <= level && !world.IsSolid(n) && seen.Add(n)) cells.Add(n);
                }
            }
            return cells;
        }

        /// <summary>A closed hollow. Only in whole rock, with a wall of it all around.</summary>
        static void Bubble(World world, Cell middle, float reach, bool gas, int seed, Func<Cell, bool> bad)
        {
            if (bad(middle)) return;
            int far = (int)reach + 3;
            for (int y = -far; y <= far; y++)
            for (int z = -far; z <= far; z++)
            for (int x = -far; x <= far; x++)
            {
                if (x * x + y * y + z * z > (reach + 1.8f) * (reach + 1.8f)) continue;
                Block block = world.Get(middle + new Cell(x, y, z));
                if (!Blocks.IsSolid(block) || block >= Block.Heart) return;
            }
            for (int y = -far; y <= far; y++)
            for (int z = -far; z <= far; z++)
            for (int x = -far; x <= far; x++)
            {
                Cell c = middle + new Cell(x, y, z);
                float wide = reach + (Hash(seed + 5, c.X, c.Y, c.Z) - 0.5f) * 0.7f;
                if (x * x + y * y * 1.5f + z * z > wide * wide) continue;
                world.Set(c, Block.Air);
                if (gas) world.SetGas(c, World.Full);
                else world.SetWater(c, World.Full);
            }
        }
    }
}
